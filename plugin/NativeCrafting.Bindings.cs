using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Logging;
using HarmonyLib;
using PegasusShared;
using UnityEngine;

internal static partial class NativeCrafting
{
    private static ManualLogSource log;
    private static Action<object> publish;

#if ENGINE_SOURCE
    internal static void InitializeCampaign(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Prefix(harmony, typeof(CraftingManager), "GetCardValue", nameof(CampaignPrice),
            typeof(string), typeof(TAG_PREMIUM), typeof(CardValueDbfRecord).MakeByRefType());
        Prefix(harmony, typeof(CraftingManager), "CanCraftCardRightNow", nameof(CampaignCanCraft));
        Prefix(harmony, typeof(FixedRewardsMgr), "CanCraftCard", nameof(CampaignPermission));
        Prefix(harmony, typeof(CraftingUI), "IsCraftingEventForCardActive", nameof(CampaignEvent),
            typeof(string), typeof(TAG_PREMIUM), typeof(bool).MakeByRefType());
        Prefix(harmony, typeof(CraftingManager), "TellServerAboutWhatUserDid", nameof(CloseCampaignCard));
        Prefix(harmony, typeof(Network), "CraftingTransaction", nameof(BlockCampaignTransport));
        Prefix(harmony, typeof(Network), "MassDisenchant", nameof(BlockCampaignTransport));
        Prefix(harmony, typeof(MassDisenchant), "ExecuteMassDisenchant", nameof(BlockCampaignTransport));
        Prefix(harmony, typeof(MassDisenchant), "UpdateContents", nameof(CampaignMassPreview));
        Prefix(harmony, typeof(CraftingUI), "DoDisenchant", nameof(CampaignCanDisenchant));
        InstallLoginHooks(harmony);
        PatchMissingCardSet(harmony);
    }

    private static NativeCampaignProfile CampaignProfile => NativeCampaignHub.Profile;
    private static bool CampaignCrafting => CampaignProfile != null && NativeCampaignScreens.CollectionScene;
    private static bool BlockCampaignTransport() => false;

    private static void CampaignMassPreview(ref List<CollectibleCard> __0) => __0 = new List<CollectibleCard>();

    private static bool CampaignEligible(string native, TAG_PREMIUM premium) => CampaignCrafting
        && (premium == TAG_PREMIUM.NORMAL || premium == TAG_PREMIUM.GOLDEN)
        && CampaignProfile.Rules.TryGetCraftCost(NativeCampaignScreens.CampaignCollectionId(native), out _, premium == TAG_PREMIUM.GOLDEN);

    private static bool CampaignPrice(string __0, TAG_PREMIUM __1, ref CardValueDbfRecord __2, ref NetCache.CardValue __result)
    {
        if (!CampaignCrafting) return true;
        __2 = null;
        var rules = CampaignProfile.Rules;
        string id = NativeCampaignScreens.CampaignCollectionId(__0);
        int buy = 0, sell = 0;
        bool priced = false;
        if (__1 == TAG_PREMIUM.NORMAL || __1 == TAG_PREMIUM.GOLDEN)
        {
            priced = rules.TryGetCraftCost(id, out buy, __1 == TAG_PREMIUM.GOLDEN);
            rules.TryGetDisenchantValue(id, out sell, __1 == TAG_PREMIUM.GOLDEN);
        }
        __result = priced || __1 != TAG_PREMIUM.NORMAL
            ? new NetCache.CardValue { BaseBuyValue = buy, BaseSellValue = sell, OverrideEvent = EventTimingType.SPECIAL_EVENT_NEVER }
            : null;
        return false;
    }

    private static bool CampaignCanCraft(CraftingManager __instance, EntityDef __0, TAG_PREMIUM __1, ref CraftingManager.CanCraftCardResult __result)
    {
        if (!CampaignCrafting) return true;
        string native = __0?.GetCardId();
        if (!CampaignEligible(native, __1)) __result = CraftingManager.CanCraftCardResult.NotCraftable;
        else if (__instance.GetNumOwnedIncludePending(native, __1) >= (__0.IsElite() ? 1 : 2))
            __result = CraftingManager.CanCraftCardResult.TooManyCopies;
        else
        {
            CampaignProfile.Rules.TryGetCraftCost(NativeCampaignScreens.CampaignCollectionId(native), out int cost, __1 == TAG_PREMIUM.GOLDEN);
            __result = NetCache.Get().GetArcaneDustBalance() < cost ? CraftingManager.CanCraftCardResult.NotEnoughDust
                : CraftingManager.CanCraftCardResult.CanCraft;
        }
        return false;
    }

    private static bool CampaignPermission(string __0, TAG_PREMIUM __1, ref bool __result)
    {
        if (!CampaignCrafting) return true;
        __result = CampaignEligible(__0, __1);
        return false;
    }

    private static bool CampaignEvent(string __0, TAG_PREMIUM __1, ref bool __2, ref bool __result)
    {
        __2 = false;
        return CampaignPermission(__0, __1, ref __result);
    }

    private static bool CampaignCanDisenchant()
    {
        if (!CampaignCrafting) return true;
        var manager = CraftingManager.Get();
        var pending = manager?.GetPendingClientTransaction();
        if (pending?.GetLastTransactionWasCrafting() == true) return true;
        return manager != null && manager.GetShownCardInfo(out EntityDef card, out TAG_PREMIUM premium)
            && CampaignEligible(card?.GetCardId(), premium)
            && CampaignProfile.Rules.TryGetDisenchantValue(NativeCampaignScreens.CampaignCollectionId(card.GetCardId()), out _, premium == TAG_PREMIUM.GOLDEN);
    }

    private static bool CloseCampaignCard(CraftingManager __instance)
    {
        if (CampaignProfile == null) return true;
        var pending = __instance.GetPendingClientTransaction();
        if (pending?.HasPendingTransactions() != true) return true;
        bool saved = false;
        string native = pending.CardID;
        try
        {
            if (!TryReadCampaignBatch(pending, out bool disenchant, out int normalCount, out int goldenCount) ||
                (normalCount > 0 && !CampaignEligible(native, TAG_PREMIUM.NORMAL)) ||
                (goldenCount > 0 && !CampaignEligible(native, TAG_PREMIUM.GOLDEN)))
                throw new InvalidOperationException("This campaign card cannot be crafted or disenchanted.");
            string id = NativeCampaignScreens.CampaignCollectionId(native);
            if (disenchant && ((normalCount > 0 && !CampaignProfile.Rules.TryGetDisenchantValue(id, out _)) ||
                (goldenCount > 0 && !CampaignProfile.Rules.TryGetDisenchantValue(id, out _, golden: true))))
                throw new InvalidOperationException("This campaign card cannot be disenchanted.");
            CampaignProfile.ChangeCollection(id, normalCount, goldenCount, disenchant);
            saved = true;
        }
        catch (Exception error)
        {
            SafeStep("campaign refusal", () => ShowError(error.Message));
        }
        finally
        {
            bool refreshed = ClearPending(__instance);
            if (!string.IsNullOrEmpty(native))
                refreshed &= SafeStep("campaign collection", () => NativeCampaignScreens.RefreshCraftedCard(native));
            refreshed &= SafeStep("campaign dust", () => {
                NativeCampaignScreens.Publish(new NetCache.NetCacheArcaneDustBalance { Balance = CampaignProfile.Dust });
                NativeShop.PublishCampaignCurrency(CampaignProfile.Gold, CampaignProfile.Dust);
                __instance.UpdateBankText();
            });
            refreshed &= RefreshPage();
            if (saved && !refreshed) SafeStep("campaign refresh error", ShowRefreshError);
        }
        return false;
    }
#endif

    internal static void Initialize(Harmony harmony, ManualLogSource logger, Action<object> publisher)
    {
        log = logger;
        publish = publisher;
        harmony.Patch(Required(typeof(LocalProfile), "Settle"),
            postfix: new HarmonyMethod(typeof(NativeCrafting), nameof(SettlementDust)));
        Prefix(harmony, typeof(Network), "CraftingTransaction", nameof(CommitBatch));
        Prefix(harmony, typeof(Network), "MassDisenchant", nameof(CommitMass));
        Prefix(harmony, typeof(Network), "GetMassDisenchantResponse", nameof(MassResponse));
        Prefix(harmony, typeof(CollectionManager), "OnMassDisenchantResponse", nameof(MassCompleted));
        Prefix(harmony, typeof(MassDisenchant), "UpdateContents", nameof(PreviewMass));
        Prefix(harmony, typeof(CraftingManager), "GetCardValue", nameof(Price),
            typeof(string), typeof(TAG_PREMIUM), typeof(CardValueDbfRecord).MakeByRefType());
        Prefix(harmony, typeof(CraftingManager), "CanCraftCardRightNow", nameof(CanCraft));
        Prefix(harmony, typeof(CraftingUI), "DoCreate", nameof(BeforeCreate), typeof(bool));
        Prefix(harmony, typeof(CraftingUI), "DoDisenchant", nameof(BeforeDisenchant));
        Prefix(harmony, typeof(UpgradeToGoldenPopup), "HandleEvent", nameof(BeforeUpgradeEvent), typeof(string));
        harmony.Patch(Required(typeof(CraftingUI), "UpdateCraftingButtonsAndSoulboundText"),
            postfix: new HarmonyMethod(typeof(NativeCrafting), nameof(ProtectPremiumButton)));
        harmony.Patch(Required(typeof(CraftingUI), "UpdateCraftingButtonsAndSoulboundText"),
            postfix: new HarmonyMethod(typeof(NativeCrafting), nameof(ShowTokenCraft)));
        Prefix(harmony, typeof(FixedRewardsMgr), "CanCraftCard", nameof(Permission));
        Prefix(harmony, typeof(CraftingUI), "IsCraftingEventForCardActive", nameof(CraftingEvent));
        Prefix(harmony, typeof(CollectionManager), "RequestDeckContentsForDecksWithoutContentsLoaded", nameof(DeckContentsReady));
        Prefix(harmony, typeof(CollectionDeck), "SendChanges", nameof(PreserveRecipe));
        // These transports otherwise run as side effects of options, warnings and reconciliation.
        foreach (string name in new[] { "ValidateAchieve", "SetClientOptions", "SendDeckData", "RequestDeckContents" })
            Prefix(harmony, typeof(Network), name, nameof(LocalOnly));
        harmony.Patch(Required(typeof(CraftingManager), "TellServerAboutWhatUserDid"),
            prefix: new HarmonyMethod(typeof(NativeCrafting), nameof(BeforeClose)),
            postfix: new HarmonyMethod(typeof(NativeCrafting), nameof(AfterClose)),
            finalizer: new HarmonyMethod(typeof(NativeCrafting), nameof(CloseFailed)));
        InstallLoginHooks(harmony);
        // FX uses temporary int/float currency text. Restore the long authoritative balance at unblock.
        harmony.Patch(Required(typeof(MassDisenchant), "BlockUI"),
            postfix: new HarmonyMethod(typeof(NativeCrafting), nameof(MassUnblocked)));
        // Cosmetic only (card-set label of cards without a set), so it is last and fails soft: a patch-time throw here
        // must never skip the required hooks above or the rest of NativeUIProbe.Initialize.
        PatchMissingCardSet(harmony);
    }

    private static void InstallLoginHooks(Harmony harmony)
    {
        foreach (var target in new[] {
            Required(typeof(CreateButton), "OnRelease"), Required(typeof(DisenchantButton), "OnRelease"),
            Required(typeof(CraftingUI), "UpdateCraftingButtonsAndSoulboundText") })
            harmony.Patch(target, transpiler: new HarmonyMethod(typeof(NativeCrafting), nameof(CraftingLogin)));
    }

    private static void PatchMissingCardSet(Harmony harmony)
    {
        MethodInfo target = null;
        try
        {
            target = Required(typeof(CraftingUI), "UpdateCraftingButtonsAndSoulboundText");
            harmony.Patch(target, transpiler: new HarmonyMethod(typeof(NativeCrafting), nameof(MissingCardSet)));
        }
        catch (Exception error)
        {
            log.LogWarning("CRAFTING_MISSING_CARD_SET_PATCH_SKIPPED (cosmetic card-set label stays native): " + error);
            try { if (target != null) harmony.Unpatch(target, AccessTools.Method(typeof(NativeCrafting), nameof(MissingCardSet))); }
            catch (Exception cleanup) { log.LogWarning("CRAFTING_MISSING_CARD_SET_UNPATCH_FAILED: " + cleanup.Message); }
        }
    }

    private static MethodInfo Required(Type type, string name, Type[] args = null) =>
        (args == null ? AccessTools.Method(type, name) : AccessTools.Method(type, name, args))
        ?? throw new MissingMethodException(type.FullName, name);

    private static void Prefix(Harmony harmony, Type type, string name, string patch, params Type[] args) =>
        harmony.Patch(Required(type, name, args.Length == 0 ? null : args),
            prefix: new HarmonyMethod(typeof(NativeCrafting), patch) { priority = Priority.First });

#if !SOLOSTONE_RELEASE
    // Live evidence for the retail Upgrade entry: native's own verdict for the shown card plus each input it reads
    // (feature flag, Golden permission, Normal upgrade tariff, pending pack reveal, dust). Read-only.
    internal static string UpgradeEntryStatus()
    {
        try
        {
            var manager = CraftingManager.Get();
            if (manager == null || !manager.GetShownCardInfo(out EntityDef card, out TAG_PREMIUM premium) || card == null)
                return "craftUpgrade=none";
            string id = card.GetCardId();
            var golden = CollectionManager.Get()?.GetCard(id, TAG_PREMIUM.GOLDEN);
            return "craftUpgrade=" + id + "/" + premium + ",flag=" + manager.HasUpgradeToGoldenEnabled()
                + ",canUpgrade=" + manager.CanUpgradeCardToGolden(id, premium, card) + ",canCraft=" + manager.CanCraftCardRightNow(card, premium)
                + ",goldenCraftable=" + (golden?.IsCraftable.ToString() ?? "missing")
                + ",tariff=" + (CraftingManager.GetCardValue(id, TAG_PREMIUM.NORMAL)?.BaseUpgradeValue.ToString() ?? "none")
                + ",packPending=" + CraftingLedgerRegistry.Current?.PackRevealPending + ",dust=" + NetCache.Get()?.GetArcaneDustBalance()
                + ",button=" + CraftingManager.Get()?.m_craftingUI?.m_buttonCreate?.GetCraftingState();
        }
        catch (Exception error) { return "craftUpgrade=error:" + error.GetType().Name; }
    }
#endif

#if !SOLOSTONE_RELEASE
    // Test control (crafting-state craftView): the shown card's native craft controls as drawn, the in-view dust overlay,
    // its pending counts and whether a craft token pays for its Normal craft. Read-only; null without a shown card.
    internal static MiniJSON.JsonNode CraftViewState()
    {
        var manager = CraftingManager.IsInitialized ? CraftingManager.Get() : null;
        if (manager == null || !manager.GetShownCardInfo(out EntityDef card, out TAG_PREMIUM premium) || card == null) return null;
        string id = card.GetCardId();
        var ui = manager.m_craftingUI;
        var pending = manager.GetPendingClientTransaction();
        bool same = pending != null && pending.CardID == id;
        return new MiniJSON.JsonNode {
            { "cardId", id }, { "premium", premium.ToString() },
            { "tokenCraft", Enabled && premium == TAG_PREMIUM.NORMAL && CraftingLedgerRegistry.Current.CraftsWithToken(id) },
            { "craftValue", ui == null ? null : UiText(ui, false) },
            { "disenchantValue", ui == null ? null : UiText(ui, true) },
            { "createState", ui?.m_buttonCreate?.GetCraftingState().ToString() },
            { "createEnabled", ui?.m_buttonCreate?.IsButtonEnabled() },
            { "canCraft", manager.CanCraftCardRightNow(card, premium).ToString() },
            { "uncommittedDust", manager.GetUnCommitedArcaneDustChanges() },
            { "pendingCreates", same ? pending.NormalCreateCount : 0 },
            { "pendingDisenchants", same ? pending.NormalDisenchantCount : 0 }
        };
    }
#endif

    private static IEnumerable<CodeInstruction> CraftingLogin(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var code = instructions.ToList();
        MethodInfo original = Required(typeof(Network), "IsLoggedIn");
        MethodInfo replacement = Required(typeof(NativeCrafting), nameof(LoggedInForCrafting));
        int count = 0;
        foreach (CodeInstruction instruction in code)
        {
            if (!instruction.Calls(original)) continue;
            instruction.opcode = OpCodes.Call;
            instruction.operand = replacement;
            count++;
        }
        int expected = __originalMethod.DeclaringType == typeof(CraftingUI) ? 3 : 1;
        if (count != expected) throw new InvalidOperationException("Crafting login call sites changed: " + __originalMethod + ": " + count);
        return code;
    }

    private static bool LoggedInForCrafting() => Enabled
#if ENGINE_SOURCE
        || CampaignCrafting
#endif
        || Network.IsLoggedIn();

    // Offline, EntityDef.GetCardSet() is INVALID for cards whose set comes only from server event timings (Core
    // reprints such as First Flame). GameDbf has no record for it, and the native soulbound text dereferenced that null
    // for every owned copy: the card view threw NullReferenceException before its buttons were drawn.
    private static IEnumerable<CodeInstruction> MissingCardSet(IEnumerable<CodeInstruction> instructions)
    {
        var code = instructions.ToList();
        var replacements = new Dictionary<MethodInfo, MethodInfo> {
            [AccessTools.PropertyGetter(typeof(CardSetDbfRecord), "IsFeaturedCardSet")] = Required(typeof(NativeCrafting), nameof(FeaturedCardSet)),
            [AccessTools.PropertyGetter(typeof(CardSetDbfRecord), "IsCoreCardSet")] = Required(typeof(NativeCrafting), nameof(CoreCardSet))
        };
        if (replacements.Keys.Any(getter => getter == null)) throw new InvalidOperationException("Card set record getters changed.");
        var counts = replacements.Keys.ToDictionary(getter => getter, getter => 0);
        foreach (CodeInstruction instruction in code)
            foreach (var replacement in replacements)
            {
                if (!instruction.Calls(replacement.Key)) continue;
                instruction.opcode = OpCodes.Call;
                instruction.operand = replacement.Value;
                counts[replacement.Key]++;
            }
        if (counts.Values.Any(count => count != 1)) throw new InvalidOperationException("Crafting card set call sites changed: "
            + string.Join(",", counts.Values));
        return code;
    }

    private static bool DeckContentsReady(CollectionManager __instance, CollectionManager.DelOnAllDeckContents __0, ref bool __result)
    {
        if (!Enabled) return true;
        foreach (DeckType type in new[] { DeckType.NORMAL_DECK, DeckType.TAVERN_BRAWL_DECK })
            foreach (CollectionDeck deck in __instance.GetDecks(type))
            {
                deck.MarkNetworkContentsLoaded();
                __instance.GetBaseDeck(deck.ID)?.MarkNetworkContentsLoaded();
            }
        __result = false;
        __0?.Invoke();
        return false;
    }

    private static bool PreserveRecipe(CollectionDeck.ChangeSource __0) =>
        !Enabled || __0 != CollectionDeck.ChangeSource.ReconcileCardOwnership;

    private static bool LocalOnly() => !Enabled;
}
