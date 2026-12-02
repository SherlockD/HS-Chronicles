#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using System.Collections;
using Blizzard.T5.Services;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.Store;
using PegasusShared;
using SabberStoneCore.Campaigns;

internal static class NativeCampaignShop
{
    private static ManualLogSource log;
    private static CampaignRules catalog;
    private static System.Reflection.FieldInfo productStatusesReady;
    private static readonly Dictionary<long, CampaignRules.PackOffer> offers = new Dictionary<long, CampaignRules.PackOffer>();
    private static BuyProductEventArgs lastPurchase;
    internal static bool Opening { get; private set; }
    private static NativeCampaignProfile Profile => NativeCampaignHub.Profile;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        productStatusesReady = AccessTools.Field(typeof(ProductCatalog), "m_hasUpdatedProductStatusOnce")
            ?? throw new MissingFieldException(nameof(ProductCatalog), "m_hasUpdatedProductStatusOnce");
        Patch(typeof(ShopInitialization), "StartInitializing", nameof(BlockRetail));
        Patch(typeof(ShopInitialization), "InitializeShopCoroutine", nameof(NoRetailInit));
        Patch(typeof(StoreManager), "Load", nameof(LoadStore));
        Patch(typeof(StoreManager), "IsOpen", nameof(StoreAvailable));
        Patch(typeof(StoreManager), "StartStoreBuy", nameof(Buy));
        Patch(typeof(ProductCatalog), "UpdateProductStatus", nameof(UpdateOffers));
        Patch(typeof(Network), "FlushVirtualCurrencyPending", nameof(BlockRetail));
        NativeCampaignHub.Patch(harmony, typeof(ProductExtensions), "ProductSupportsQuantitySelect",
            nameof(PackQuantitySelect), postfix: true, owner: typeof(NativeCampaignShop));
        NativeCampaignHub.Patch(harmony, typeof(ProductExtensions), "GetMaxBulkPurchaseCount",
            nameof(PackBuyCap), postfix: true, owner: typeof(NativeCampaignShop));
        NativeShop.InitializeCampaign(harmony, logger);

        void Patch(Type type, string method, string hook) =>
            NativeCampaignHub.Patch(harmony, type, method, hook, owner: typeof(NativeCampaignShop));
    }

    internal static void Open()
    {
        if (Profile == null || Shop.Get()?.IsOpen() == true) return;
        try
        {
            var store = StoreManager.Get() ?? throw new InvalidOperationException("The native shop is unavailable.");
            if (catalog != Profile.Rules) PrepareCatalog();
            NativeShop.PublishCampaignCurrency(Profile.Gold, Profile.Dust);
            NativeShop.SetCampaignShopReady(store);
            Opening = true;
            store.StartGeneralTransaction(NativeShopTabs.Cards);
            log.LogInfo("CAMPAIGN_NATIVE shop offers=" + offers.Count);
        }
        catch (Exception error)
        {
            log.LogError("CAMPAIGN_NATIVE shop failed " + error);
            NativeCampaignText.Show("SHOP_OPEN", NativeCampaignText.Shop, NativeCampaignText.ShopUnavailable, NativeCampaignText.Back);
        }
        finally { Opening = false; }
    }

    private static void PrepareCatalog()
    {
        var data = ServiceManager.Get<IProductDataService>() as ProductDataService
            ?? throw new InvalidOperationException("The native product catalog is unavailable.");
        var features = NetCache.Get().GetNetObject<NetCache.NetCacheFeatures>().Store;
        features.Store = true;
        features.BuyWithGold = true;
        features.VirtualCurrencyEnabled = true;
        features.BattlePay = false;
        features.SimpleCheckout = false;
        features.EnableVirtualCurrencyMenu = false;
        var rules = Profile.Rules;
        offers.Clear();
        var bundles = new List<Network.Bundle>();
        foreach (var offer in rules.PackOffers)
        {
            int booster = NativeCampaignScreens.BoosterId(rules.EraId, offer.Id);
            long id = 80700000 + booster;
            offers.Add(id, offer);
            bundles.Add(new Network.Bundle
            {
                PMTProductID = id,
                DisplayName = NativeShop.CampaignStoreText(offer.Name ?? NativeStrings.Get("GLUE_STORE_MODE_CARDS", "Card pack")),
                DisplayDescription = NativeShop.CampaignStoreText(offer.Gold.ToString()),
                GoldCost = new Network.Bundle.CostInfo { CurrentCost = offer.Gold, OriginalCost = offer.Gold },
                VirtualCurrencyCode = "XSH",
                Attributes = NativeShop.CampaignStoreAttributes("tags", "booster,booster_allow_no_gold"),
                Items = new List<Network.BundleItem> { new Network.BundleItem
                {
                    ItemType = PegasusUtil.ProductType.PRODUCT_TYPE_BOOSTER, ProductData = booster, Quantity = 1, BaseQuantity = 1
                } }
            });
        }
        string tab = NativeShopTabs.Cards;
        string label = NativeStrings.Get("GLUE_STORE_MODE_CARDS", "Cards");
        string packs = NativeStrings.Get("GLUE_BOX_PACKS", "Packs");
        NativeShop.LoadCampaignCatalog(data, bundles, new[]
        {
            new Network.ShopSection
            {
                InternalName = tab, Label = NativeShop.CampaignStoreText(label), SortOrder = 0,
                Attributes = NativeShop.CampaignStoreAttributes("tab_id", tab, "tab_order", "0", "tab_enabled", "true",
                    "tab_icon", NativeShopTabs.Icon(tab)), ProductOrder = new List<Tuple<long, uint>>()
            },
            new Network.ShopSection
            {
                InternalName = "packs", Label = NativeShop.CampaignStoreText(packs), SortOrder = 1,
                Attributes = NativeShop.CampaignStoreAttributes("subtab_id", "packs", "tab_order", "0", "tab_enabled", "true"),
                ProductOrder = new List<Tuple<long, uint>>()
            },
            new Network.ShopSection
            {
                InternalName = "local-campaign-packs", Label = NativeShop.CampaignStoreText(packs), SortOrder = 2,
                Attributes = NativeShop.CampaignStoreAttributes("tags", "hide_marketing_images,show_if_all_owned",
                    "max_layout_count", NativeShopLayout.MaxRows.ToString()),
                ProductOrder = offers.Keys.Select((id, index) => Tuple.Create(id, (uint)index)).ToList()
            }
        });
        catalog = rules;
    }

    private static bool StoreAvailable(ref bool __result) { __result = Profile != null; return false; }
    private static bool LoadStore(StoreManager __instance, ShopType __0) => NativeShop.LoadCampaignStore(__instance, __0);
    private static bool BlockRetail() => false;
    private static bool NoRetailInit(ref IEnumerator __result)
    { __result = Enumerable.Empty<object>().GetEnumerator(); return false; }

    private static bool UpdateOffers(ProductCatalog __instance)
    {
        productStatusesReady.SetValue(__instance, true);
        bool visibilityChanged = false;
        foreach (var product in __instance.Products)
        {
            var previous = product.Availability;
            product.Availability = offers.ContainsKey(product.PmtId) ? ProductAvailability.CAN_PURCHASE : ProductAvailability.RESTRICTED;
            visibilityChanged |= (previous == ProductAvailability.RESTRICTED) != (product.Availability == ProductAvailability.RESTRICTED);
        }
        if (visibilityChanged) __instance.MarkProductDataAsDirty();
        return false;
    }

    private static void PackQuantitySelect(ProductDataModel __0, ref bool __result)
    {
        if (__0 != null && offers.ContainsKey(__0.PmtId)) __result = true;
    }

    private static void PackBuyCap(ProductDataModel __0, ref int __result)
    {
        if (__0 != null && Profile != null && offers.TryGetValue(__0.PmtId, out var offer))
            __result = Math.Max(1, Math.Min(CampaignRun.MaxPackPurchase, Profile.Gold / offer.Gold));
    }

    private static bool Buy(StoreManager __instance, BuyProductEventArgs __0)
    {
        if (ReferenceEquals(lastPurchase, __0) || Shop.Get()?.IsOpen() != true || Profile?.Rules != catalog || __0 == null ||
            __0.PaymentCurrency != CurrencyType.GOLD || __0.Quantity < 1 || __0.Quantity > CampaignRun.MaxPackPurchase ||
            !offers.TryGetValue(__0.PmtProductId, out var offer))
            return false;
        lastPurchase = __0;
        var profile = Profile;
        int quantity = __0.Quantity;
        if (quantity > profile.Gold / offer.Gold)
        {
            NativeCampaignText.Show("SHOP_GOLD", NativeCampaignText.Shop, NativeCampaignText.NotEnoughGold, NativeCampaignText.Back);
            return false;
        }
        try
        {
            NativeShop.StartCampaignPurchase(__instance, __0, () =>
            {
                if (!ReferenceEquals(profile, Profile) || profile.Rules != catalog || Shop.Get()?.IsOpen() != true)
                    throw new InvalidOperationException("The campaign shop changed before the purchase completed.");
                profile.BuyPack(offer.Id, quantity);
                log.LogInfo("CAMPAIGN_NATIVE packs bought quantity=" + quantity);
            }, NativeCampaignScreens.PublishBoosters);
        }
        catch (Exception error)
        {
            log.LogWarning("CAMPAIGN_NATIVE purchase refused " + error);
            NativeCampaignText.Show("SHOP_PURCHASE", NativeCampaignText.Shop, NativeCampaignText.PurchaseFailed, NativeCampaignText.Back);
        }
        return false;
    }
}
#endif
