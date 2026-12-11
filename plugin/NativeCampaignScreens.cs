#if ENGINE_SOURCE
using System;
using System.Collections;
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
    private static MethodInfo achievementsLoaded, deckCreated, revertBoosterOpening;
    private static FieldInfo unopenedPacks, packLockRibbon, packDirector, massHighlights, massSummary;
    private static NativeCampaignProfile projectedProfile;
    private static CampaignRules projectedRules;
    private static string[] collectible = Array.Empty<string>();
    private static HashSet<string> pool = new HashSet<string>(StringComparer.Ordinal);
    private static Dictionary<string, string> campaignByNative = new Dictionary<string, string>(StringComparer.Ordinal);
    private static HashSet<TAG_CARD_SET> eraSets = new HashSet<TAG_CARD_SET>();
    private static Dictionary<int, int> boosters = new Dictionary<int, int>();
    private static (List<NetCache.BoosterCard> Cards, int Count, bool Delivered) boosterResponse;
    private static bool publishing, openingPack, tournamentInitialized;
    private static bool adventureDecksPublished;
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
        packLockRibbon = AccessTools.Field(typeof(UnopenedPack), "m_LockRibbon")
            ?? throw new MissingFieldException(nameof(UnopenedPack), "m_LockRibbon");
        packDirector = AccessTools.Field(typeof(PackOpening), "m_director")
            ?? throw new MissingFieldException(nameof(PackOpening), "m_director");
        massHighlights = AccessTools.Field(typeof(PackOpeningDirector), "m_massPackOpeningHighlights")
            ?? throw new MissingFieldException(nameof(PackOpeningDirector), "m_massPackOpeningHighlights");
        massSummary = AccessTools.Field(typeof(PackOpeningDirector), "m_massPackOpeningSummary")
            ?? throw new MissingFieldException(nameof(PackOpeningDirector), "m_massPackOpeningSummary");
        revertBoosterOpening = AccessTools.Method(typeof(PackOpening), "RevertBoosterOpeningAfterFailure", Type.EmptyTypes)
            ?? throw new MissingMethodException(nameof(PackOpening), "RevertBoosterOpeningAfterFailure");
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
        Patch(harmony, typeof(GameUtils), "IsCardGameplayEventActive", nameof(EraCardReleased), args: new[] { typeof(string) });
        Patch(harmony, typeof(GameUtils), "IsCardGameplayEventEverActive", nameof(EraCardReleased), args: new[] { typeof(string) });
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
        Patch(harmony, typeof(GameSaveDataManager), "SaveSubkeys", nameof(SavePackTooltip));
        Patch(harmony, typeof(UnopenedPack), "CanOpenPack", nameof(CanOpenPack),
            args: new[] { typeof(string).MakeByRefType() });
        Patch(harmony, typeof(UnopenedPack), "UpdateState", nameof(HidePackLock), postfix: true, args: Type.EmptyTypes);
        Patch(harmony, typeof(PackOpening), "HoldPack", nameof(HoldPack), args: new[] { typeof(UnopenedPack) });
        Patch(harmony, typeof(Network), "OpenBooster", nameof(RequestBooster), args: new[] { typeof(int), typeof(int) });
        Patch(harmony, typeof(Network), "OpenedBooster", nameof(ReadBoosterCards));
        Patch(harmony, typeof(Network), "GetNumPacksOpened", nameof(ReadBoosterCount));
        Patch(harmony, typeof(Network), "GetMassPackOpeningEnabledFromResponsePacket", nameof(KeepMassPackOpeningFeature));
        Patch(harmony, typeof(PackOpening), "OnBoosterOpened", nameof(BoosterDelivered), postfix: true);
        Patch(harmony, typeof(PackOpening), "OnDirectorFinished", nameof(PackFinished), postfix: true);
        Patch(harmony, typeof(PackOpening), "NavigateToBoxAfterDisconnect", nameof(KeepPackScene));
    }

    internal static void InstallDeckDeletionTransport(Harmony harmony) =>
        Patch(harmony, typeof(Network), "DeleteDeck", nameof(SkipTransport));

    private static void Patch(Harmony harmony, Type type, string method, string hook, bool postfix = false, Type[] args = null) =>
        NativeCampaignHub.Patch(harmony, type, method, hook, postfix, args, typeof(NativeCampaignScreens));

    internal static void Prepare()
    {
        // The crafting dialog adds its pending transactions to this settled balance.
        // Match rewards can change it without changing the profile or its rules.
        Publish(new NetCache.NetCacheArcaneDustBalance { Balance = Profile.Dust });
        if (projectedProfile == Profile && projectedRules == Profile.Rules)
        {
            if (adventureDecksPublished) PublishDecks();
            return;
        }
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

    private static IEnumerable<(string Id, TAG_PREMIUM Premium, int Count)> CardStacks(
        IReadOnlyDictionary<string, int> cards, IReadOnlyDictionary<string, int> golden)
    {
        foreach (var card in cards)
        {
            golden.TryGetValue(card.Key, out int goldCount);
            if (card.Value > goldCount) yield return (card.Key, TAG_PREMIUM.NORMAL, card.Value - goldCount);
            if (goldCount > 0) yield return (card.Key, TAG_PREMIUM.GOLDEN, goldCount);
        }
    }

    private static void SyncCollection()
    {
        var collection = new PegasusUtil.Collection();
        var unseen = new HashSet<string>(Profile.NewCards, StringComparer.Ordinal);
        foreach (var row in CardStacks(Profile.Collection, Profile.GoldenCollection)
            .GroupBy(card => (Id: CollectionCardId(card.Id), card.Premium)))
        {
            int asset = GameUtils.TranslateCardIdToDbId(row.Key.Id);
            if (asset <= 0) continue;
            int count = row.Sum(card => card.Count);
            collection.Stacks.Add(new CardStack
            {
                CardDef = new PegasusShared.CardDef { Asset = asset, Premium = (int)row.Key.Premium },
                Count = count,
                NumSeen = row.Key.Premium == TAG_PREMIUM.NORMAL && row.Any(card => unseen.Contains(card.Id)) ? 0 : count,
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

    internal static void PublishDecks() => PublishDecks(Profile.SavedDecks, FormatType.FT_STANDARD);

    internal static void PublishAdventureDecks(IReadOnlyList<NativeCampaignProfile.SavedDeck> choices) =>
        PublishDecks(choices, FormatType.FT_WILD);

    private static void PublishDecks(IReadOnlyList<NativeCampaignProfile.SavedDeck> decks, FormatType format)
    {
        var headers = new NetCache.NetCacheDecks();
        var contents = new List<PegasusUtil.DeckContents>();
        foreach (var saved in decks)
        {
            var header = DeckHeader(saved);
            header.FormatType = format;
            headers.Decks.Add(header);
            var deck = new PegasusUtil.DeckContents { DeckId = saved.Id, Success = true };
            foreach (var row in CardStacks(saved.Cards, saved.GoldenCards))
                deck.Cards.Add(new DeckCardData
                {
                    Def = new PegasusShared.CardDef { Asset = GameUtils.TranslateCardIdToDbId(CollectionCardId(row.Id)), Premium = (int)row.Premium },
                    Qty = row.Count
                });
            contents.Add(deck);
        }
        var manager = CollectionManager.Get();
        foreach (long id in manager.GetDecks().Keys.Except(decks.Select(deck => deck.Id)).ToArray())
            manager.OnDeckDeletedWhileOffline(id);
        Publish(headers);
        manager.OnInitialClientStateDeckContents(headers, contents);
        adventureDecksPublished = format == FormatType.FT_WILD;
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
                var entries = NativeUIProbe.DeckEntries(__instance);
                if (entries.Any(card => card.Premium != (int)TAG_PREMIUM.NORMAL && card.Premium != (int)TAG_PREMIUM.GOLDEN))
                    throw new InvalidOperationException("This card quality is unavailable in the campaign.");
                string CardId(LocalDeckCard card) => CampaignCollectionId(card.Id) ?? card.Id;
                var cards = entries.GroupBy(CardId).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
                var golden = entries.Where(card => card.Premium == (int)TAG_PREMIUM.GOLDEN).GroupBy(CardId)
                    .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
                Profile.SaveDeck(__instance.ID, __instance.Name, __instance.HeroCardID, cards, golden);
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
        if (NativeCampaignAdventure.PickerDecks != null)
        {
            NativeCampaignAdventure.PlaySelectedDeck(__instance);
            return false;
        }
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
        var choices = NativeCampaignAdventure.PickerDecks;
        if (!EraDeckScene && choices == null) return true;
        // Retail checks startup rewards first. Campaign deck headers and contents are delivered together locally.
        __result = projectedProfile == Profile && (choices ?? Profile.SavedDecks).All(deck => __instance.GetDeck(deck.Id)?.NetworkContentsLoaded() == true);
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
        if (!(EraDeckScene && __0 == FormatType.FT_STANDARD) && !(NativeCampaignAdventure.PickerDecks != null && __0 == FormatType.FT_WILD)) return true;
        __result = pool.Contains(__1);
        return false;
    }

    // Adding a card checks its launch event. Reopening the deck also checks whether the event ever ran.
    private static bool EraCardReleased(string __0, ref bool __result)
    {
        if (!EraDeckScene || !pool.Contains(__0)) return true;
        __result = true;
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
        var manager = CollectionManager.Get();
        var owned = CardStacks(Profile.Collection, Profile.GoldenCollection).Where(card => CollectionCardId(card.Id) == native)
            .ToLookup(card => card.Premium, card => card.Count);
        var changes = new List<CollectionManager.CardModification>();
        foreach (var premium in new[] { TAG_PREMIUM.NORMAL, TAG_PREMIUM.GOLDEN })
        {
            int delta = owned[premium].Sum() - manager.GetNumCopiesInCollection(native, premium);
            if (delta == 0) continue;
            changes.Add(new CollectionManager.CardModification {
                cardID = native, premium = premium, count = Math.Abs(delta), seenBefore = true,
                modificationType = delta > 0 ? CollectionManager.CardModification.ModificationType.Add
                    : CollectionManager.CardModification.ModificationType.Remove
            });
        }
        if (changes.Count > 0) manager.OnCardsModified(changes);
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

    private static bool RequestBooster(int __0, int __1)
    {
        if (!PackScene) return true;
        var screen = PackOpening.Get();
        if (screen != null && !openingPack)
        {
            openingPack = true;
            screen.StartCoroutine(DeliverBooster(screen, __0, __1));
        }
        return false;
    }

    private static IEnumerator DeliverBooster(PackOpening screen, int id, int count)
    {
        // The native drop finishes setting up the animation before the response arrives.
        yield return null;
        if (!PackScene || screen == null || screen != PackOpening.Get()) yield break;
        var director = packDirector.GetValue(screen) as PackOpeningDirector;
        float deadline = Time.realtimeSinceStartup + 15f;
        while (PackScene && screen != null && screen == PackOpening.Get() && director != null)
        {
            if (count < 2 || (massHighlights.GetValue(director) as UnityEngine.Object != null &&
                massSummary.GetValue(director) as UnityEngine.Object != null)) break;
            if (Time.realtimeSinceStartup >= deadline) break;
            yield return null;
        }
        if (!PackScene || screen == null || screen != PackOpening.Get()) yield break;

        bool saved = false;
        try
        {
            if (director == null || Time.realtimeSinceStartup >= deadline)
                throw new InvalidOperationException("The native pack reveal is unavailable.");
            if (count < 1 || count > screen.MassPackOpeningPackLimit(id) || !boosters.TryGetValue(id, out int stock) || count > stock)
                throw new InvalidOperationException("Invalid campaign booster request.");

            string key = Profile.SealedBoosters.First(booster => BoosterId(booster) == id);
            var opened = Profile.OpenBoosters(key, count);
            saved = true;
            long openedAt = DateTime.UtcNow.ToFileTimeUtc();
            var cards = opened.Select(card => new NetCache.BoosterCard
            {
                Def = new NetCache.CardDefinition { Name = CampaignCardId(card), Premium = TAG_PREMIUM.NORMAL },
                Date = openedAt
            }).ToList();
            boosterResponse = (cards, count, false);
            Network.Get().FakeHandleType((int)PegasusUtil.BoosterContent.PacketID.ID);
            if (!boosterResponse.Delivered) throw new InvalidOperationException("The native pack handler did not finish loading the campaign response.");
            log.LogInfo("CAMPAIGN_NATIVE pack started booster=" + id + " packs=" + count + " cards=" + cards.Count);
        }
        catch (Exception error)
        {
            log.LogError("CAMPAIGN_NATIVE pack refused " + error);
            try
            {
                revertBoosterOpening.Invoke(screen, null);
                // This exit also releases the client's input and popup locks before any cards are shown.
                if (director != null) director.FinishMassPackOpen();
            }
            catch (Exception recoveryError) { log.LogError("CAMPAIGN_NATIVE pack recovery failed " + recoveryError); }
            finally
            {
                PackFinished();
            }
            NativeCampaignText.Show("PACK_OPEN", NativeCampaignText.Packs,
                saved ? NativeCampaignText.PackRevealFailed : NativeCampaignText.PackFailed, NativeCampaignText.Back);
        }
        finally { boosterResponse = default; }
    }

    private static bool ReadBoosterCards(ref bool __0, ref List<NetCache.BoosterCard> __result)
    {
        if (boosterResponse.Cards == null) return true;
        __0 = false;
        __result = boosterResponse.Cards;
        return false;
    }

    private static void BoosterDelivered(PackOpening __instance)
    {
        if (boosterResponse.Cards != null && __instance == PackOpening.Get()) boosterResponse.Delivered = true;
    }

    private static bool ReadBoosterCount(ref int __0, ref bool __result)
    {
        if (boosterResponse.Cards == null) return true;
        __0 = boosterResponse.Count;
        __result = true;
        return false;
    }

    private static bool KeepMassPackOpeningFeature(ref bool __result)
    {
        if (boosterResponse.Cards == null) return true;
        __result = false;
        return false;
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

    private static bool SavePackTooltip(List<GameSaveDataManager.SubkeySaveRequest> __0,
        GameSaveDataManager.OnSaveDataResponseDelegate __1, ref bool __result)
    {
        if (!PackScene || __0?.Count != 1) return true;
        var request = __0[0];
        if (request?.Key != GameSaveKeyId.PLAYER_FLAGS ||
            request.Subkey != GameSaveKeySubkeyId.PLAYER_FLAGS_HAS_SEEN_MASS_PACK_OPENING_TOOLTIP) return true;
        NativeCampaignHub.SaveLocalPreference(request);
        __result = true;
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
