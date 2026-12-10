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
    private static readonly Dictionary<long, CampaignMetaDeck> deckOffers = new Dictionary<long, CampaignMetaDeck>();
    private static readonly Dictionary<long, (CampaignCosmeticKind Kind, int Id)> cosmeticOffers =
        new Dictionary<long, (CampaignCosmeticKind, int)>();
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
            PrepareCatalog();
            NativeShop.PublishCampaignCurrency(Profile.Gold, Profile.Dust);
            NativeShop.SetCampaignShopReady(store);
            Opening = true;
            store.StartGeneralTransaction(NativeShopTabs.Cards);
            log.LogInfo($"CAMPAIGN_NATIVE shop packs={offers.Count} recipes={deckOffers.Count} cosmetics={cosmeticOffers.Count}");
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
        deckOffers.Clear();
        cosmeticOffers.Clear();
        var bundles = new List<Network.Bundle>();
        foreach (var offer in rules.PackOffers)
        {
            int booster = NativeCampaignScreens.BoosterId(offer.ClientBooster);
            long id = 80700000L + offers.Count;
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
        var sections = new List<Network.ShopSection>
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
        };
        AddDecks(rules, bundles, sections);
        AddCosmetics(bundles, sections);
        NativeShop.LoadCampaignCatalog(data, bundles, sections);
        catalog = rules;
    }

    private static void AddDecks(CampaignRules rules, List<Network.Bundle> bundles, List<Network.ShopSection> sections)
    {
        string instructions = NativeCampaignText.Local("Сохраняет колоду из ваших карт. Полный список показывает, какие карты нужно собрать.",
            "Saves a deck using your cards. The full list shows what you still need to collect.");
        if (rules.Encounters.Count != 0)
            instructions += " " + NativeCampaignText.Local("Карты Наксрамаса можно получить в приключении или создать за пыль.",
                "Earn Naxxramas cards in the adventure or craft them with Dust.");
        int eraNumber = CampaignEraCatalog.Installed.Eras.TakeWhile(era => era.Id != rules.EraId).Count();
        var collection = Profile.Collection;
        for (int i = 0; i < rules.MetaDecks.Count; i++)
        {
            var entry = rules.MetaDecks[i];
            try
            {
                var recipe = new DeckRecipe
                {
                    Name = NativeCampaignText.ThemeName(entry), Hero = entry.HeroId,
                    Cards = entry.Cards.Select(card => new RecipeCard
                        { Id = NativeCampaignScreens.CollectionCardId(card.Key), Count = card.Value }).ToList()
                };
                int id = NativeShopDecks.InjectCampaign(eraNumber * 100 + i, recipe,
                    (int)rules.Cards.FromId(entry.HeroId).Class, instructions);
                long productId = 80800000L + eraNumber * 100 + i;
                deckOffers.Add(productId, entry);
                int owned = entry.OwnedCopies(collection).Values.Sum();
                int total = entry.Cards.Values.Sum();
                string details = NativeCampaignText.Local($"В коллекции {owned}/{total}.", $"You own {owned}/{total}.") + "\n" + instructions;
                bundles.Add(new Network.Bundle
                {
                    PMTProductID = productId,
                    DisplayName = NativeShop.CampaignStoreText(recipe.Name),
                    DisplayDescription = NativeShop.CampaignStoreText(details),
                    GoldCost = new Network.Bundle.CostInfo { CurrentCost = CampaignRun.MetaDeckPrice, OriginalCost = CampaignRun.MetaDeckPrice },
                    VirtualCurrencyCode = "XSH",
                    Attributes = NativeShop.CampaignStoreAttributes("tags", "sellable_deck,standalone_variant,show_price"),
                    Items = new List<Network.BundleItem> { new Network.BundleItem
                    {
                        ItemType = PegasusUtil.ProductType.PRODUCT_TYPE_SELLABLE_DECK, ProductData = id, Quantity = 1, BaseQuantity = 1
                    } }
                });
            }
            catch (Exception error) { log.LogWarning("CAMPAIGN_NATIVE shop recipe unavailable " + entry.Id + " " + error); }
        }
        if (deckOffers.Count == 0) return;

        string tab = NativeShopTabs.Decks1;
        string label = NativeCampaignText.Local("Колоды", "Decks");
        sections.Add(new Network.ShopSection
        {
            InternalName = tab, Label = NativeShop.CampaignStoreText(label), SortOrder = (uint)sections.Count,
            Attributes = NativeShop.CampaignStoreAttributes("tab_id", tab, "tab_order", "1", "tab_enabled", "true",
                "tab_icon", NativeShopTabs.Icon(tab)), ProductOrder = new List<Tuple<long, uint>>()
        });
        const string subtab = "campaign-meta";
        string eraTitle = NativeCampaignMenu.EraTitle(rules.EraId);
        sections.Add(new Network.ShopSection
        {
            InternalName = subtab, Label = NativeShop.CampaignStoreText(eraTitle), SortOrder = (uint)sections.Count,
            Attributes = NativeShop.CampaignStoreAttributes("subtab_id", subtab, "tab_order", "0", "tab_enabled", "true"),
            ProductOrder = new List<Tuple<long, uint>>()
        });
        var products = deckOffers.Keys.ToArray();
        const string style = NativeShopLayout.DefaultDeckRowStyle;
        for (int offset = 0; offset < products.Length;)
        {
            int size = NativeShopLayout.Chunks(products.Length - offset, style).First();
            sections.Add(new Network.ShopSection
            {
                InternalName = "local-campaign-meta-" + offset, Label = NativeShop.CampaignStoreText(eraTitle),
                SortOrder = (uint)sections.Count,
                Attributes = NativeShop.CampaignStoreAttributes("style", style, "tags", "hide_marketing_images,show_if_all_owned"),
                ProductOrder = products.Skip(offset).Take(size).Select((id, index) => Tuple.Create(id, (uint)index)).ToList()
            });
            offset += size;
        }
    }

    private static void AddCosmetics(List<Network.Bundle> bundles, List<Network.ShopSection> sections)
    {
        foreach (var product in LocalShop.ReadCampaignCosmetics())
        {
            CampaignCosmeticKind kind;
            int id;
            string name, description;
            if (product.CardBack is int cardBack && product.Kind == "CardBack")
            {
                if (Profile.IsAdventureCardBack(cardBack)) continue;
                var record = GameDbf.CardBack.GetRecord(cardBack);
                if (record == null || !record.Enabled || record.IsRandomCardBack) continue;
                kind = CampaignCosmeticKind.CardBack;
                id = cardBack;
                name = record.Name?.GetString();
                description = record.Description?.GetString();
            }
            else if (product.Coin is int coin && product.Kind == "Coin")
            {
                var record = GameDbf.CosmeticCoin.GetRecord(coin);
                if (record?.CardRecord == null || !record.Enabled) continue;
                kind = CampaignCosmeticKind.Coin;
                id = coin;
                name = record.Name?.GetString();
                description = (record.GetVar("DESCRIPTION") as DbfLocValue)?.GetString();
            }
            else continue;

            var bundle = NativeShop.BuildBundle(product, CampaignRun.CosmeticPrice(kind));
            if (!string.IsNullOrEmpty(name)) bundle.DisplayName = NativeShop.CampaignStoreText(name);
            bundle.DisplayDescription = NativeShop.CampaignStoreText(description ?? string.Empty);
            if (kind == CampaignCosmeticKind.CardBack)
                bundle.Attributes = NativeShop.CampaignStoreAttributes("tags", "card_back,show_price");
            cosmeticOffers.Add(bundle.PMTProductID.Value, (kind, id));
            bundles.Add(bundle);
        }
        if (cosmeticOffers.Count == 0) return;

        string tab = NativeShopTabs.Skins;
        sections.Add(new Network.ShopSection
        {
            InternalName = tab, Label = NativeShop.CampaignStoreText(NativeCampaignText.Local("Косметика", "Cosmetics")),
            SortOrder = (uint)sections.Count, ProductOrder = new List<Tuple<long, uint>>(),
            Attributes = NativeShop.CampaignStoreAttributes("tab_id", tab, "tab_order", deckOffers.Count == 0 ? "1" : "2",
                "tab_enabled", "true", "tab_icon", NativeShopTabs.Icon(tab))
        });
        AddCosmeticSubTab(sections, CampaignCosmeticKind.CardBack, NativeShopTabs.CardBacks,
            NativeCampaignText.Local("Рубашки", "Card Backs"), 0);
        AddCosmeticSubTab(sections, CampaignCosmeticKind.Coin, NativeShopTabs.Coins,
            NativeCampaignText.Local("Монетки", "Coins"), 1);
    }

    private static void AddCosmeticSubTab(List<Network.ShopSection> sections, CampaignCosmeticKind kind, string tab,
        string label, int order)
    {
        var products = cosmeticOffers.Where(row => row.Value.Kind == kind).Select(row => row.Key).ToArray();
        if (products.Length == 0) return;
        var title = NativeShop.CampaignStoreText(label);
        sections.Add(new Network.ShopSection
        {
            InternalName = tab, Label = title, SortOrder = (uint)sections.Count, ProductOrder = new List<Tuple<long, uint>>(),
            Attributes = NativeShop.CampaignStoreAttributes("subtab_id", tab, "tab_order", order.ToString(), "tab_enabled", "true")
        });
        const string style = "standardsingle";
        int offset = 0;
        foreach (int size in NativeShopLayout.Chunks(products.Length, style))
        {
            sections.Add(new Network.ShopSection
            {
                InternalName = "local-campaign-" + tab + "-" + offset, Label = title, SortOrder = (uint)sections.Count,
                Attributes = NativeShop.CampaignStoreAttributes("style", style, "tags", "show_if_all_owned"),
                ProductOrder = products.Skip(offset).Take(size).Select((id, index) => Tuple.Create(id, (uint)index)).ToList()
            });
            offset += size;
        }
    }

    private static bool StoreAvailable(ref bool __result) { __result = Profile != null; return false; }
    private static bool LoadStore(StoreManager __instance, ShopType __0) => NativeShop.LoadCampaignStore(__instance, __0);
    private static bool BlockRetail() => false;
    private static bool NoRetailInit(ref IEnumerator __result)
    { __result = Enumerable.Empty<object>().GetEnumerator(); return false; }

    private static bool UpdateOffers(ProductCatalog __instance)
    {
        productStatusesReady.SetValue(__instance, true);
        bool availabilityChanged = false;
        foreach (var product in __instance.Products)
        {
            var previous = product.Availability;
            product.Availability = offers.ContainsKey(product.PmtId) ? ProductAvailability.CAN_PURCHASE
                : deckOffers.TryGetValue(product.PmtId, out var deck) ? DeckAvailability(deck)
                : cosmeticOffers.TryGetValue(product.PmtId, out var cosmetic) ? CosmeticAvailability(cosmetic)
                : ProductAvailability.RESTRICTED;
            availabilityChanged |= previous != product.Availability;
        }
        if (availabilityChanged) __instance.MarkProductDataAsDirty();
        return false;
    }

    private static ProductAvailability DeckAvailability(CampaignMetaDeck deck) => Profile == null
        ? ProductAvailability.RESTRICTED
        : Profile.OwnsRecipe(deck.Id) ? ProductAvailability.ALREADY_OWNED
        : Profile.SavedDecks.Count >= NativeCampaignProfile.MaximumDecks ? ProductAvailability.LOCKED : ProductAvailability.CAN_PURCHASE;

    private static ProductAvailability CosmeticAvailability((CampaignCosmeticKind Kind, int Id) cosmetic) => Profile == null
        ? ProductAvailability.RESTRICTED
        : Profile.OwnsCosmetic(cosmetic.Kind, cosmetic.Id) ? ProductAvailability.ALREADY_OWNED : ProductAvailability.CAN_PURCHASE;

    private static void PackQuantitySelect(ProductDataModel __0, ref bool __result)
    {
        if (__0 != null && offers.ContainsKey(__0.PmtId)) __result = true;
    }

    private static void PackBuyCap(ProductDataModel __0, ref int __result)
    {
        if (__0 != null && offers.ContainsKey(__0.PmtId))
            __result = CampaignRun.MaxPackPurchase;
    }

    private static bool Buy(StoreManager __instance, BuyProductEventArgs __0)
    {
        var profile = Profile;
        if (__0 == null || ReferenceEquals(lastPurchase, __0) || Shop.Get()?.IsOpen() != true || profile == null || profile.Rules != catalog ||
            __0.PaymentCurrency != CurrencyType.GOLD || __0.Quantity < 1)
            return false;
        offers.TryGetValue(__0.PmtProductId, out var offer);
        deckOffers.TryGetValue(__0.PmtProductId, out var deck);
        bool isCosmetic = cosmeticOffers.TryGetValue(__0.PmtProductId, out var cosmetic);
        int quantity = __0.Quantity;
        if (offer == null && (quantity != 1 || deck == null && !isCosmetic) ||
            offer != null && quantity > CampaignRun.MaxPackPurchase ||
            deck != null && DeckAvailability(deck) != ProductAvailability.CAN_PURCHASE ||
            isCosmetic && CosmeticAvailability(cosmetic) != ProductAvailability.CAN_PURCHASE) return false;
        lastPurchase = __0;
        int price = offer?.Gold ?? (isCosmetic ? CampaignRun.CosmeticPrice(cosmetic.Kind) : CampaignRun.MetaDeckPrice);
        if (quantity > profile.Gold / price)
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
                if (offer != null)
                {
                    profile.BuyPack(offer.Id, quantity);
                    log.LogInfo("CAMPAIGN_NATIVE packs bought quantity=" + quantity);
                }
                else if (isCosmetic)
                {
                    profile.BuyCosmetic(cosmetic.Kind, cosmetic.Id);
                    log.LogInfo($"CAMPAIGN_NATIVE cosmetic purchased {cosmetic.Kind}={cosmetic.Id} gold={profile.Gold}");
                }
                else
                {
                    var draft = profile.BuyMetaDeck(deck.Id, NativeCampaignText.ThemeName(deck));
                    log.LogInfo($"CAMPAIGN_NATIVE recipe purchased {deck.Id} copies={draft.Cards.Values.Sum()} gold={profile.Gold}");
                }
            }, () =>
            {
                if (offer != null) NativeCampaignScreens.PublishBoosters();
                else
                {
                    if (isCosmetic) NativeCampaignScreens.PublishCosmetics();
                    else NativeCampaignScreens.PublishDecks();
                    ServiceManager.Get<IProductDataService>()?.UpdateProductStatus();
                }
            });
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
