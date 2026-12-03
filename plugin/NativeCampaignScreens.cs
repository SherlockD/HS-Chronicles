#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using Blizzard.T5.Jobs;
using HarmonyLib;
using Hearthstone.Core;
using PegasusShared;
using SabberStoneCore.Campaigns;
using UnityEngine;

internal static class NativeCampaignScreens
{
    // The starter collection includes the Basic class cards unlocked through level 10.
    private const int StartingHeroLevel = 10;

    private static readonly Dictionary<Type, object> cache = new Dictionary<Type, object>();
    private static readonly HashSet<Type> missingCache = new HashSet<Type>();
    private static ManualLogSource log;
    private static MethodInfo achievementsLoaded, deckCreated;
    private static FieldInfo unopenedPacks, fakeBoosterCards, packLockRibbon;
    private static NativeCampaignProfile projectedProfile;
    private static CampaignRules projectedRules;
    private static string[] collectible = Array.Empty<string>();
    private static HashSet<string> pool = new HashSet<string>(StringComparer.Ordinal);
    private static Dictionary<string, string> campaignByNative = new Dictionary<string, string>(StringComparer.Ordinal);
    private static HashSet<TAG_CARD_SET> eraSets = new HashSet<TAG_CARD_SET>();
    private static Dictionary<int, int> boosters = new Dictionary<int, int>();
    private static bool publishing, openingPack, tournamentInitialized;
    internal static bool OpeningPack => PackScene && openingPack;

    private static NativeCampaignProfile Profile => NativeCampaignHub.Profile;
    private static bool PackScene => SceneMgr.Get()?.GetMode() == SceneMgr.Mode.PACKOPENING;
    internal static bool CollectionScene => SceneMgr.Get()?.GetMode() == SceneMgr.Mode.COLLECTIONMANAGER;
    private static bool TournamentScene => SceneMgr.Get()?.GetMode() == SceneMgr.Mode.TOURNAMENT;
    private static bool EraDeckScene => CollectionScene || TournamentScene;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        achievementsLoaded = AccessTools.Method(typeof(CollectionManager), "OnAchievesLoaded")
            ?? throw new MissingMethodException(nameof(CollectionManager), "OnAchievesLoaded");
        deckCreated = AccessTools.Method(typeof(CollectionManager), "OnDeckCreated", new[] { typeof(NetCache.DeckHeader), typeof(int?) })
            ?? throw new MissingMethodException(nameof(CollectionManager), "OnDeckCreated");
        unopenedPacks = AccessTools.Field(typeof(PackOpening), "m_unopenedPacks")
            ?? throw new MissingFieldException(nameof(PackOpening), "m_unopenedPacks");
        fakeBoosterCards = AccessTools.Field(typeof(PackOpening), "m_fakeBoosterCards")
            ?? throw new MissingFieldException(nameof(PackOpening), "m_fakeBoosterCards");
        packLockRibbon = AccessTools.Field(typeof(UnopenedPack), "m_LockRibbon")
            ?? throw new MissingFieldException(nameof(UnopenedPack), "m_LockRibbon");
        Patch(harmony, typeof(Options), "GetBoolImpl", nameof(CollectionSeen), args: new[] { typeof(Option), typeof(bool).MakeByRefType() });
        NativeCrafting.InitializeCampaign(harmony, logger);
        Patch(harmony, typeof(DeckPickerTrayDisplay), "OnPlayGameButtonReleased", nameof(Play), args: new[] { typeof(UIEvent) });
        Patch(harmony, typeof(CollectionManager), "AreAllDeckContentsReady", nameof(DecksReady));
        Patch(harmony, typeof(CollectionManager), "SendCreateDeck", nameof(CreateDeck));
        Patch(harmony, typeof(CollectionDeck), "SendChanges", nameof(SaveDeck));
        Patch(harmony, typeof(DeckTrayDeckListContent), "DeleteDeck", nameof(DeleteDeck));
        Patch(harmony, typeof(CollectionDeckTray), "DeleteEditingDeck", nameof(DeleteEditingDeck), args: new[] { typeof(bool) });
        // The campaign saves the deletion before the client queues it. Leave the native tray's offline acknowledgement intact.
        InstallDeckDeletionTransport(harmony);
        Patch(harmony, typeof(Network), "AckCardSeenBefore", nameof(AckCardSeen));
        Patch(harmony, typeof(CollectionManager), "AddTrialCardCounts", nameof(SkipRetailCollection));
        Patch(harmony, typeof(GameUtils), "GetCardSetFormat", nameof(EraSetFormat), args: new[] { typeof(TAG_CARD_SET) });
        Patch(harmony, typeof(GameUtils), "IsSetRotated", nameof(EraSetFlag), args: new[] { typeof(TAG_CARD_SET), typeof(DateTime) });
        Patch(harmony, typeof(GameUtils), "IsLegacySet", nameof(EraSetFlag), args: new[] { typeof(TAG_CARD_SET), typeof(DateTime) });
        Patch(harmony, typeof(GameUtils), "IsCardValidForFormat", nameof(EraCardFormat), args: new[] { typeof(FormatType), typeof(string) });
        Patch(harmony, typeof(CollectionManagerDisplay), "AddWildSetFilters", nameof(HideWildFilter));
        Patch(harmony, typeof(SetFilterTray), "AddHeader", nameof(EraFilterTitle), args: new[] { typeof(string), typeof(FormatType), typeof(bool) });
        Patch(harmony, typeof(TournamentDisplay), "UpdateHeaderText", nameof(EraPickerTitle), postfix: true);
        Patch(harmony, typeof(TournamentDisplay), "UpdateTourneyPage", nameof(TournamentCacheReady), postfix: true);
        Patch(harmony, typeof(AbsDeckPickerTrayDisplay), "FireDeckTrayLoadedEvent", nameof(TournamentTrayReady), postfix: true);
        Patch(harmony, typeof(GameUtils), "GetAllCollectibleCardIds", nameof(CollectiblePool));
        Patch(harmony, typeof(GameUtils), "IsCardCollectible", nameof(IsCollectible), args: new[] { typeof(string) });
        Patch(harmony, typeof(NetCache), "NetCacheMakeBatchRequest", nameof(UsePublishedBatch));
        Patch(harmony, typeof(NetCache), "RequestNetCacheObject", nameof(RequestCache));
        Patch(harmony, typeof(NetCache), "NetCacheReload_Internal", nameof(ReloadCache));
        Patch(harmony, typeof(Network), "RequestNetCacheObjectList", nameof(SkipTransport));
        Patch(harmony, typeof(Network), "RequestNetCacheObject", nameof(SkipTransport));
        Patch(harmony, typeof(GameSaveDataManager), "Request", nameof(Preferences),
            args: new[] { typeof(List<GameSaveKeyId>), typeof(GameSaveDataManager.OnRequestDataResponseDelegate) });
        Patch(harmony, typeof(GameUtils), "IsFakePackOpeningEnabled", nameof(FakePack));
        Patch(harmony, typeof(GameUtils), "GetFakePackCount", nameof(FakeCount));
        Patch(harmony, typeof(NetCache), "GetTestData", nameof(UsePublishedBoosters), args: new[] { typeof(Type) });
        Patch(harmony, typeof(UnopenedPack), "CanOpenPack", nameof(CanOpenPack),
            args: new[] { typeof(string).MakeByRefType() });
        Patch(harmony, typeof(UnopenedPack), "UpdateState", nameof(HidePackLock), postfix: true, args: Type.EmptyTypes);
        Patch(harmony, typeof(PackOpening), "HoldPack", nameof(HoldPack), args: new[] { typeof(UnopenedPack) });
        Patch(harmony, typeof(PackOpening), "OpenBooster", nameof(OpenBooster),
            args: new[] { typeof(UnopenedPack), typeof(int) });
        Patch(harmony, typeof(PackOpening), "OpenBooster", nameof(OpenedBooster), postfix: true,
            args: new[] { typeof(UnopenedPack), typeof(int) });
        Patch(harmony, typeof(PackOpening), "OnDirectorFinished", nameof(PackFinished), postfix: true);
        Patch(harmony, typeof(PackOpening), "NavigateToBoxAfterDisconnect", nameof(KeepPackScene));
        Patch(harmony, typeof(PackOpening), "IsMassPackOpenable", nameof(SinglePackOnly), postfix: true);
    }

    internal static void InstallDeckDeletionTransport(Harmony harmony) =>
        Patch(harmony, typeof(Network), "DeleteDeck", nameof(SkipTransport));

    private static void Patch(Harmony harmony, Type type, string method, string hook, bool postfix = false, Type[] args = null) =>
        NativeCampaignHub.Patch(harmony, type, method, hook, postfix, args, typeof(NativeCampaignScreens));

    internal static void Prepare()
    {
        if (projectedProfile == Profile && projectedRules == Profile.Rules) return;
        var rules = Profile.Rules;
        campaignByNative = rules.Cards.All.Where(card => card.Collectible)
            .GroupBy(card => CollectionCardId(card.Id)).ToDictionary(group => group.Key,
                group => group.FirstOrDefault(card => card.Id == group.Key)?.Id ?? group.First().Id, StringComparer.Ordinal);
        collectible = campaignByNative.Keys.ToArray();
        pool = new HashSet<string>(collectible, StringComparer.Ordinal);
        Publish(new NetCache.NetCachePlayerRecords());
        Publish(new NetCache.NetCacheHeroLevels
        {
            Levels = rules.HeroIds.Select(hero => new NetCache.HeroLevel
            {
                Class = (TAG_CLASS)(int)rules.Cards.FromId(hero).Class,
                CurrentLevel = new NetCache.HeroLevel.LevelInfo
                {
                    Level = StartingHeroLevel, MaxLevel = StartingHeroLevel, XP = 1, MaxXP = 1
                }
            }).GroupBy(level => level.Class).Select(group => group.First()).ToList()
        });
        Publish(new NetCache.NetCacheClientOptions());
        Publish(new NetCache.NetCacheProfileNotices());
        var favorites = new NetCache.NetCacheFavoriteHeroes();
        foreach (string hero in rules.HeroIds)
            favorites.FavoriteHeroes.Add(((TAG_CLASS)(int)rules.Cards.FromId(hero).Class,
                new NetCache.CardDefinition { Name = hero, Premium = TAG_PREMIUM.NORMAL }));
        Publish(favorites);
        PublishCosmetics();
        Publish(new NetCache.NetCacheArcaneDustBalance { Balance = Profile.Dust });
        if (CollectionManager.Get() == null) CollectionManager.Init();
        SyncCollection();
        if (!CollectionManager.Get().IsFullyLoaded()) achievementsLoaded.Invoke(CollectionManager.Get(), null);
        var sets = CollectionManager.Get().GetDisplayableCardSets();
        sets.Clear();
        sets.AddRange(collectible.Select(id => DefLoader.Get().GetEntityDef(id)).Where(def => def != null)
            .Select(def => def.GetCardSet()).Distinct());
        eraSets = new HashSet<TAG_CARD_SET>(sets);
        PublishDecks();
        PublishBoosters();
        if (!tournamentInitialized) { Tournament.Init(); tournamentInitialized = true; }
        projectedProfile = Profile;
        projectedRules = rules;
    }

    internal static void PublishCosmetics()
    {
        var backs = new NetCache.NetCacheCardBacks();
        backs.CardBacks.UnionWith(Profile.OwnedCosmetics(CampaignCosmeticKind.CardBack));
        Publish(backs);
        var coins = new NetCache.NetCacheCoins();
        coins.Coins.UnionWith(Profile.OwnedCosmetics(CampaignCosmeticKind.Coin));
        Publish(coins);
        // The native managers cache sorted rows with ownership from the preceding snapshot.
        CardBackManager.Get()?.SetShouldSort(true);
        CosmeticCoinManager.Get()?.SetShouldSort(true);
    }

    private static void SyncCollection()
    {
        var collection = new PegasusUtil.Collection();
        var unseen = new HashSet<string>(Profile.NewCards, StringComparer.Ordinal);
        foreach (var row in Profile.Collection.GroupBy(card => CollectionCardId(card.Key)))
        {
            int asset = GameUtils.TranslateCardIdToDbId(row.Key);
            if (asset <= 0) continue;
            int count = row.Sum(card => card.Value);
            collection.Stacks.Add(new CardStack
            {
                CardDef = new PegasusShared.CardDef { Asset = asset, Premium = (int)TAG_PREMIUM.NORMAL },
                Count = count,
                NumSeen = row.Any(card => unseen.Contains(card.Key)) ? 0 : count,
                LatestInsertDate = new Date { Year = 2026, Month = 1, Day = 1 }
            });
        }
        Publish(CollectionManager.Get().OnInitialCollectionReceived(collection));
    }

    private static bool AckCardSeen(int __0, TAG_PREMIUM __1)
    {
        if (CollectionScene && Profile != null && __1 == TAG_PREMIUM.NORMAL)
        {
            string native = GameUtils.TranslateDbIdToCardId(__0, false);
            var seen = Profile.NewCards.Where(id => CollectionCardId(id) == native).ToArray();
            try { Profile.MarkCardsSeen(seen); }
            catch (Exception error) { log.LogWarning("CAMPAIGN_NATIVE card acknowledgement failed " + error); }
        }
        return false;
    }

    internal static void OpenCollection()
    {
        Prepare();
        SyncCollection();
        PublishDecks();
        Options.SetFormatType(FormatType.FT_STANDARD);
        CollectionManager.Get().NotifyOfBoxTransitionStart();
        SceneMgr.Get().SetNextMode(SceneMgr.Mode.COLLECTIONMANAGER);
        log.LogInfo($"CAMPAIGN_NATIVE collection era={Profile.Rules.EraId} owned={Profile.Collection.Count} pool={collectible.Length}");
    }

    internal static void OpenTournament()
    {
        Prepare();
        PublishDecks();
        PublishLadder();
        Options.SetFormatType(FormatType.FT_STANDARD);
        Options.SetInRankedPlayMode(true);
        long selected = Options.Get().GetLong(Option.LAST_CUSTOM_DECK_CHOSEN, 0);
        if (Profile.SavedDecks.All(deck => deck.Id != selected))
            Options.Get().SetLong(Option.LAST_CUSTOM_DECK_CHOSEN, Profile.SavedDecks.FirstOrDefault()?.Id ?? 0);
        SceneMgr.Get().SetNextMode(SceneMgr.Mode.TOURNAMENT);
        log.LogInfo("CAMPAIGN_NATIVE tournament decks=" + Profile.SavedDecks.Count);
    }

    internal static void PublishDecks()
    {
        var headers = new NetCache.NetCacheDecks();
        var contents = new List<PegasusUtil.DeckContents>();
        foreach (var saved in Profile.SavedDecks)
        {
            headers.Decks.Add(DeckHeader(saved));
            var deck = new PegasusUtil.DeckContents { DeckId = saved.Id, Success = true };
            foreach (var row in saved.Cards)
                deck.Cards.Add(new DeckCardData
                {
                    Def = new PegasusShared.CardDef { Asset = GameUtils.TranslateCardIdToDbId(CollectionCardId(row.Key)), Premium = 0 },
                    Qty = row.Value
                });
            contents.Add(deck);
        }
        var manager = CollectionManager.Get();
        foreach (long id in manager.GetDecks().Keys.Except(Profile.SavedDecks.Select(deck => deck.Id)).ToArray())
            manager.OnDeckDeletedWhileOffline(id);
        Publish(headers);
        manager.OnInitialClientStateDeckContents(headers, contents);
    }

    private static NetCache.DeckHeader DeckHeader(NativeCampaignProfile.SavedDeck deck) => new NetCache.DeckHeader
    {
        ID = deck.Id, Name = deck.Name, Hero = deck.Hero, HeroPower = GameUtils.GetHeroPowerCardIdFromHero(deck.Hero),
        HeroOverridden = true, FormatType = FormatType.FT_STANDARD, Type = DeckType.NORMAL_DECK, SortOrder = deck.Id,
        SourceType = DeckSourceType.DECK_SOURCE_TYPE_NORMAL
    };

    private static bool CreateDeck(CollectionManager __instance, DeckType __0, string __1, string __2, DeckSourceType __3)
    {
        if (!CollectionScene) return true;
        if (__0 != DeckType.NORMAL_DECK || __3 != DeckSourceType.DECK_SOURCE_TYPE_NORMAL) return false;
        try
        {
            var profile = Profile;
            string name = string.IsNullOrWhiteSpace(__1)
                ? GameStrings.GetClassName(DefLoader.Get().GetEntityDef(__2).GetClass()) : __1;
            var draft = profile.CreateDeck(name, __2);
            ProjectDeckHeaders();
            Processor.ScheduleCallback(0.5f, false, _ =>
            {
                if (CollectionScene && Profile == profile && profile.SavedDecks.Contains(draft))
                    deckCreated.Invoke(__instance, new object[] { DeckHeader(draft), null });
            });
        }
        catch (Exception error) when (IsDeckError(error)) { ShowDeckError(error); }
        return false;
    }

    private static bool SaveDeck(CollectionDeck __instance)
    {
        if (!CollectionScene) return true;
        try
        {
            if (Profile.SavedDecks.Any(deck => deck.Id == __instance.ID))
            {
                var cards = __instance.GetSlots().Where(slot => slot.Count > 0)
                    .GroupBy(slot => campaignByNative.TryGetValue(slot.CardID, out string id) ? id : slot.CardID)
                    .ToDictionary(group => group.Key, group => group.Sum(slot => slot.Count), StringComparer.Ordinal);
                Profile.SaveDeck(__instance.ID, __instance.Name, __instance.HeroCardID, cards);
                ProjectDeckHeaders();
            }
        }
        catch (Exception error) when (IsDeckError(error)) { ShowDeckError(error); }
        finally
        {
            __instance.OnContentChangesComplete();
            __instance.OnNameChangeComplete();
        }
        return false;
    }

    private static bool DeleteEditingDeck()
    {
        var edited = CollectionScene ? CollectionManager.Get().GetEditedDeck() : null;
        return edited == null || DeleteDeck(edited.ID);
    }

    private static bool DeleteDeck(long __0)
    {
        if (!CollectionScene) return true;
        try
        {
            Profile.DeleteDeck(__0);
            ProjectDeckHeaders();
            return true;
        }
        catch (Exception error) when (IsDeckError(error))
        {
            ShowDeckError(error);
            return false;
        }
    }

    private static void ProjectDeckHeaders()
    {
        var headers = (NetCache.NetCacheDecks)cache[typeof(NetCache.NetCacheDecks)];
        headers.Decks.Clear();
        headers.Decks.AddRange(Profile.SavedDecks.Select(DeckHeader));
    }

    private static bool IsDeckError(Exception error) => error is InvalidOperationException || error is System.IO.InvalidDataException ||
        error is System.IO.IOException || error is UnauthorizedAccessException;

    private static void ShowDeckError(Exception error)
    {
        log.LogWarning("CAMPAIGN_NATIVE deck change refused: " + error);
        NativeCampaignText.Show("DECK_EDIT", NativeCampaignText.Deck, NativeCampaignText.DeckChangeFailed, NativeCampaignText.Back);
    }

    private static void PublishLadder()
    {
        var ladder = Profile.Ladder;
        foreach (var record in GameDbf.League.GetRecords().Where(r => r != null && r.ID > 0 && r.Ranks.Count > 0)
            .OrderByDescending(r => r.LeagueVersion).ThenBy(r => r.LeagueLevel))
        {
            int top = record.Ranks.Max(r => r.StarLevel);
            SabberStoneCore.Campaigns.LadderMedal rank;
            try
            {
                rank = SabberStoneCore.Campaigns.LadderRules.Medal(ladder, record.ID, record.Ranks.Select(r => new SabberStoneCore.Campaigns.LadderRankRow
                { StarLevel = r.StarLevel, Stars = r.Stars, Legend = r.StarLevel == top }));
            }
            catch (ArgumentException) { continue; }
            var medal = new NetCache.NetCacheMedalInfo();
            foreach (var format in new[] { FormatType.FT_STANDARD, FormatType.FT_WILD })
            {
                var row = new PegasusUtil.MedalInfoData
                {
                    FormatType = format, LeagueId = rank.LeagueId, Stars = rank.Stars,
                    StarLevel = rank.StarLevel, BestStarLevel = rank.BestStarLevel,
                    StarsPerWin = rank.StarsPerWin, Streak = rank.Streak
                };
                if (rank.IsLegend) row.LegendRank = 1;
                medal.MedalData.Add(format, row);
            }
            Publish(medal);
            return;
        }
        throw new InvalidOperationException("No native league matched the campaign ladder.");
    }

    private static bool Play(DeckPickerTrayDisplay __instance)
    {
        if (!TournamentScene) return true;
        long id = __instance.GetSelectedDeckID();
        var deck = Profile.SavedDecks.FirstOrDefault(saved => saved.Id == id);
        if (deck == null || ClientBridge.OwnsCampaignMatch)
            return false;
        try
        {
            NativeCampaignHub.PlaySelectedDeck(deck);
            log.LogInfo("CAMPAIGN_NATIVE play requested");
        }
        catch (InvalidOperationException error)
        {
            log.LogWarning("CAMPAIGN_NATIVE play refused: " + error);
            NativeCampaignText.Show("PLAY_DECK", NativeCampaignText.Deck,
                deck.Cards.Values.Sum() == Profile.Rules.DeckSize ? NativeCampaignText.MatchInterrupted : NativeCampaignText.ChooseCompleteDeck,
                NativeCampaignText.Back);
        }
        return false;
    }

    private static bool DecksReady(CollectionManager __instance, ref bool __result)
    {
        if (!EraDeckScene) return true;
        // Retail checks startup rewards first. Campaign deck headers and contents are delivered together locally.
        __result = projectedProfile == Profile && Profile.SavedDecks.All(deck => __instance.GetDeck(deck.Id)?.NetworkContentsLoaded() == true);
        return false;
    }

    private static bool SkipRetailCollection() => Profile == null;

    private static bool EraSetFormat(TAG_CARD_SET __0, ref FormatType __result)
    {
        if (!EraDeckScene || !eraSets.Contains(__0)) return true;
        __result = FormatType.FT_STANDARD;
        return false;
    }

    private static bool EraSetFlag(TAG_CARD_SET __0, ref bool __result)
    {
        if (!EraDeckScene || !eraSets.Contains(__0)) return true;
        __result = false;
        return false;
    }

    private static bool EraCardFormat(FormatType __0, string __1, ref bool __result)
    {
        if (!EraDeckScene || __0 != FormatType.FT_STANDARD) return true;
        __result = pool.Contains(__1);
        return false;
    }

    private static string EraTitle => NativeCampaignMenu.EraTitle(Profile.Rules.EraId);
    private static bool HideWildFilter() => !CollectionScene;
    private static void EraFilterTitle(ref string __0, FormatType __1)
    {
        if (CollectionScene && __1 == FormatType.FT_STANDARD) __0 = EraTitle;
    }

    private static void EraPickerTitle(DeckPickerTrayDisplay ___m_deckPickerTray)
    {
        if (TournamentScene && ___m_deckPickerTray != null) ___m_deckPickerTray.SetHeaderText(EraTitle);
    }

    private static void TournamentCacheReady() => log.LogInfo("CAMPAIGN_NATIVE tournament cache ready");
    private static void TournamentTrayReady(AbsDeckPickerTrayDisplay __instance)
    {
        if (TournamentScene && __instance is DeckPickerTrayDisplay tray)
            log.LogInfo("CAMPAIGN_NATIVE tournament tray ready selected=" + tray.GetSelectedDeckID());
    }

    private static bool CollectionSeen(Option __0, ref bool __1, ref bool __result)
    {
        switch (__0.ToString())
        {
            case "HAS_SEEN_COLLECTIONMANAGER":
            case "HAS_SEEN_COLLECTIONMANAGER_AFTER_PRACTICE":
            case "HAS_SEEN_SET_FILTER_TUTORIAL":
            case "HAS_STARTED_A_DECK":
                __1 = __result = true;
                return false;
            default: return true;
        }
    }

    internal static string CampaignCollectionId(string native) =>
        string.IsNullOrEmpty(native) || !campaignByNative.TryGetValue(native, out string id) ? null : id;

    internal static void RefreshCraftedCard(string native)
    {
        int owned = Profile.Collection.Where(row => CollectionCardId(row.Key) == native).Sum(row => row.Value);
        var manager = CollectionManager.Get();
        int delta = owned - manager.GetNumCopiesInCollection(native, TAG_PREMIUM.NORMAL);
        if (delta != 0)
            manager.OnCardsModified(new List<CollectionManager.CardModification> {
                new CollectionManager.CardModification {
                    cardID = native, premium = TAG_PREMIUM.NORMAL, count = Math.Abs(delta), seenBefore = true,
                    modificationType = delta > 0 ? CollectionManager.CardModification.ModificationType.Add
                        : CollectionManager.CardModification.ModificationType.Remove
                }
            });
    }

    internal static void OpenPacks()
    {
        try
        {
            Prepare();
            PublishBoosters();
            openingPack = false;
            SceneMgr.Get().SetNextMode(SceneMgr.Mode.PACKOPENING);
            log.LogInfo("CAMPAIGN_NATIVE packs");
        }
        catch (Exception error)
        {
            log.LogError("CAMPAIGN_NATIVE pack screen failed " + error);
            NativeCampaignText.Show("PACK_SCREEN", NativeCampaignText.Packs,
                NativeCampaignText.Local("Экран комплектов не открылся. Попробуйте открыть его снова.",
                    "The packs screen could not open. Try opening it again."), NativeCampaignText.Back);
        }
    }

    internal static int BoosterId(string key) => (int)NativeCampaignKey.Resolve<BoosterDbId>(key);

    internal static void PublishBoosters()
    {
        var stacks = Profile.SealedBoosters.GroupBy(BoosterId)
            .Select(group => (boosterId: group.Key, count: group.Count())).ToArray();
        boosters = stacks.ToDictionary(stack => stack.boosterId, stack => stack.count);
        var value = new NetCache.NetCacheBoosters();
        foreach (var stack in stacks)
            value.BoosterStacks.Add(new NetCache.BoosterStack {
                Id = stack.boosterId, Count = stack.count, EverGrantedCount = stack.count
            });

        // Native UpdatePacks visits only stacks in the new cache. Retire the tray actors whose counts reached zero.
        var screen = PackScene ? PackOpening.Get() : null;
        if (screen != null && unopenedPacks.GetValue(screen) is Blizzard.T5.Core.Map<int, UnopenedPack> actors)
        {
            foreach (int id in actors.Keys.Where(id => !boosters.ContainsKey(id)).ToArray())
            {
                var actor = actors[id];
                if (actor == null) continue;
                actor.SetCount(0);
                actor.gameObject.SetActive(false);
            }
        }
        Publish(value);
    }

    private static bool OpenBooster(PackOpening __instance, UnopenedPack __0, int __1, out int __state)
    {
        __state = 0;
        if (!PackScene || openingPack || __0 == null || __1 != 1 || !boosters.ContainsKey(__0.GetBoosterId())) return false;
        bool saved = false;
        try
        {
            int id = __0.GetBoosterId();
            if (!(fakeBoosterCards.GetValue(__instance) is System.Collections.IList list))
                throw new InvalidOperationException("The native pack reveal is unavailable.");
            var cards = Profile.OpenBooster(Profile.SealedBoosters.First(key => BoosterId(key) == id));
            saved = true;
            list.Clear();
            foreach (string card in cards) __instance.AddFakeBoosterCard(CampaignCardId(card), TAG_PREMIUM.NORMAL);
            openingPack = true;
            __state = id;
            log.LogInfo("CAMPAIGN_NATIVE pack started booster=" + id + " cards=" + cards.Count);
            return true;
        }
        catch (Exception error)
        {
            log.LogError("CAMPAIGN_NATIVE pack refused " + error);
            if (saved)
            {
                try { PublishBoosters(); }
                catch (Exception refreshError) { log.LogError("CAMPAIGN_NATIVE pack count refresh failed " + refreshError); }
            }
            if (saved)
            {
                try { SyncCollection(); }
                catch (Exception refreshError) { log.LogError("CAMPAIGN_NATIVE pack collection refresh failed " + refreshError); }
            }
            else NativeCampaignText.Show("PACK_OPEN", NativeCampaignText.Packs, NativeCampaignText.PackFailed, NativeCampaignText.Back);
            return false;
        }
    }

    private static void OpenedBooster(int __state, ref int ___m_lastOpenedBoosterId, ref int ___m_packOpeningId)
    {
        // The fake path defaults its animation to the Classic booster even when the dragged pack is from another set.
        if (__state == 0) return;
        ___m_lastOpenedBoosterId = ___m_packOpeningId = __state;
    }

    private static void PackFinished()
    {
        if (!openingPack) return;
        openingPack = false;
        try
        {
            SyncCollection();
        }
        catch (Exception error)
        {
            log.LogError("CAMPAIGN_NATIVE pack collection refresh failed " + error);
        }
        try
        {
            PublishBoosters();
            log.LogInfo("CAMPAIGN_NATIVE pack finished");
        }
        catch (Exception error) { log.LogError("CAMPAIGN_NATIVE pack count refresh failed " + error); }
    }

    private static bool CanOpenPack(UnopenedPack __instance, ref string __0, ref bool __result)
    {
        if (!PackScene) return true;
        // The native renderer and Space shortcut both need stock eligibility during a reveal.
        __result = HasPackStock(__instance);
        __0 = string.Empty;
        return false;
    }

    private static bool HasPackStock(UnopenedPack pack) =>
        pack != null && pack.GetCount() > 0 && boosters.ContainsKey(pack.GetBoosterId());

    private static bool HoldPack(UnopenedPack __0) => !PackScene || (!openingPack && HasPackStock(__0));

    private static void HidePackLock(UnopenedPack __instance)
    {
        if (PackScene && packLockRibbon.GetValue(__instance) is GameObject ribbon && ribbon != null)
            ribbon.SetActive(false);
    }

    private static bool FakePack(ref bool __result) { __result = PackScene; return false; }
    private static bool FakeCount(ref int __result) { __result = Profile?.UnopenedPacks ?? 0; return false; }
    private static bool UsePublishedBoosters(Type __0, ref object __result)
    {
        if (__0 != typeof(NetCache.NetCacheBoosters)) return true;
        __result = null;
        return false;
    }
    private static void SinglePackOnly(ref bool __result) => __result = false;
    private static bool KeepPackScene() => !PackScene;
    internal static string CollectionCardId(string id)
    {
        string native = Profile.Rules.Cards.ClientIdFor(id) ?? id;
        return GameUtils.TranslateCardIdToDbId(native) > 0 ? native : CampaignCardId(id);
    }

    private static string CampaignCardId(string id) => NativeMatch.TransportCardId(Profile.Rules.Cards.ClientIdFor(id) ?? id);

    internal static void Publish(object value)
    {
        cache[value.GetType()] = value;
        bool wasPublishing = publishing;
        try { publishing = true; NativeCampaignHub.Publish(value); }
        finally { publishing = wasPublishing; }
    }

    private static void UsePublishedBatch(object __0)
    {
        // The screens register reloads even for objects already published by the offline profile.
        // Keep the native batch completion callback, but let it consume those local objects.
        var requests = AccessTools.Field(__0.GetType(), "m_requests").GetValue(__0) as System.Collections.IEnumerable;
        foreach (object entry in requests)
        {
            var pair = entry.GetType();
            var type = (Type)pair.GetProperty("Key").GetValue(entry);
            if (!cache.ContainsKey(type))
            {
                if (missingCache.Add(type)) log.LogWarning("CAMPAIGN_NATIVE missing cache " + type.Name);
                continue;
            }
            var request = pair.GetProperty("Value").GetValue(entry);
            AccessTools.Field(request.GetType(), "m_reload").SetValue(request, false);
        }
    }

    private static bool RequestCache(Type __0)
    {
        if (!publishing && cache.TryGetValue(__0, out object value)) Publish(value);
        return false;
    }

    private static bool ReloadCache(Type __1) => RequestCache(__1);
    private static bool SkipTransport() => false;

    private static bool Preferences(List<GameSaveKeyId> __0, GameSaveDataManager.OnRequestDataResponseDelegate __1)
    {
        var manager = GameSaveDataManager.Get();
        if (__0 != null)
            foreach (var key in __0)
                if ((int)key != 0 && !manager.IsDataReady(key))
                    manager.ApplyGameSaveDataUpdate(new GameSaveDataUpdate { Tuple = new List<GameSaveKey> { new GameSaveKey { Id = (long)key } } });
        __1?.Invoke(true);
        return false;
    }

    private static bool CollectiblePool(ref List<string> __result)
    {
        if (projectedProfile == null && collectible.Length == 0) return true;
        __result = collectible.ToList();
        return false;
    }

    private static bool IsCollectible(string __0, ref bool __result)
    {
        if (projectedProfile == null && collectible.Length == 0) return true;
        __result = pool.Contains(__0);
        return false;
    }
}
#endif
