#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using PegasusShared;
using SabberStoneCore.Campaigns;
using UnityEngine;
using SubScene = Assets.AdventureData.Adventuresubscene;

internal static class NativeCampaignAdventure
{
    private sealed class Wing
    {
        internal int Id;
        internal CampaignEncounter First;
        internal int Progress;
        internal ulong Flags;
    }

    private sealed class Route
    {
        internal NativeCampaignProfile Profile;
        internal CampaignAdventure Adventure;
        internal AdventureDbId ClientAdventure;
        internal CampaignEncounterMode Mode;
        internal CampaignEncounter First;
        internal Dictionary<int, CampaignEncounter> Encounters = new Dictionary<int, CampaignEncounter>();
        internal Dictionary<int, Wing> Wings = new Dictionary<int, Wing>();
        internal List<Network.AdventureProgress> Progress = new List<Network.AdventureProgress>();
        internal Action<CampaignEncounter, NativeCampaignProfile.SavedDeck> Play;
        internal int DeckMission;
        internal IReadOnlyList<NativeCampaignProfile.SavedDeck> DeckChoices;
        internal float Deadline;
        internal bool Loaded;
    }

    private static ManualLogSource log;
    private static MethodInfo projectProgress;
    private static FieldInfo selectedClassScenario;
    private static Route route;
    private static (CampaignRules Rules, string AdventureId) unavailable;
    private static bool AtAdventure => route != null && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.ADVENTURE;
    internal static IReadOnlyList<NativeCampaignProfile.SavedDeck> PickerDecks =>
        AtAdventure && AdventureConfig.Get()?.CurrentSubScene == SubScene.MISSION_DECK_PICKER ? route.DeckChoices : null;

    internal static bool UsesDeckPicker(CampaignEncounter encounter) =>
        encounter.AdventureId == "blackrock-mountain" && encounter.PlayerHeroId == null;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        projectProgress = AccessTools.Method(typeof(AdventureProgressMgr), "OnAdventureProgress", Type.EmptyTypes)
            ?? throw new MissingMethodException(nameof(AdventureProgressMgr), "OnAdventureProgress");
        selectedClassScenario = AccessTools.Field(typeof(AdventureClassChallenge), "m_SelectedScenario")
            ?? throw new MissingFieldException(nameof(AdventureClassChallenge), "m_SelectedScenario");
        Patch(harmony, typeof(Network), "RequestAdventureProgress", nameof(RequestProgress), Type.EmptyTypes);
        Patch(harmony, typeof(Network), "GetAdventureProgressResponse", nameof(ProgressResponse), Type.EmptyTypes);
        Patch(harmony, typeof(AdventureConfig), "OnAdventureSceneAwake", nameof(SceneAwake), Type.EmptyTypes, postfix: true);
        Patch(harmony, typeof(AdventureConfig), "IsMissionAvailable", nameof(MissionAvailable), new[] { typeof(int) });
        Patch(harmony, typeof(AdventureProgressMgr), "CanPlayScenario", nameof(CanPlayScenario), new[] { typeof(int), typeof(bool) });
        Patch(harmony, typeof(AdventureProgressMgr), "IsWingLocked", nameof(WingLocked), new[] { typeof(AdventureWingDef) });
        Patch(harmony, typeof(AdventureProgressMgr), "IsWingEventActive", nameof(WingEventActive), new[] { typeof(int) });
        Patch(harmony, typeof(AdventureProgressMgr), "HasDefeatedScenario", nameof(HasDefeatedScenario), new[] { typeof(int), typeof(bool).MakeByRefType() });
        Patch(harmony, typeof(AdventureProgressMgr), "SetWingAck", nameof(SetWingAck), new[] { typeof(int), typeof(int) });
        Patch(harmony, typeof(AdventureMissionDisplay), "OnNavigateBack", nameof(Back), Type.EmptyTypes);
        Patch(harmony, typeof(AdventureClassChallenge), "OnNavigateBack", nameof(Back), Type.EmptyTypes);
        Patch(harmony, typeof(AdventureClassChallenge), "Play", nameof(PlayChallenge), Type.EmptyTypes);
        Patch(harmony, typeof(AdventureMissionDisplay), "ShowAdventureStore", nameof(ShowStore), new[] { typeof(AdventureWing) });
        Patch(harmony, typeof(AdventureMissionDisplay), "ChangeToDeckPicker", nameof(ChooseBoss), Type.EmptyTypes);
        Patch(harmony, typeof(AdventureMissionDisplay), "ShowAdventureCompletePopup", nameof(ShowCompletionReward), Type.EmptyTypes);
        Patch(harmony, typeof(GameMgr), "FindGameInternal", nameof(FindGame), null);
        Patch(harmony, typeof(GameUtils), "IsFormatPlayable", nameof(PickerFormat), new[] { typeof(VisualsFormatType) });
    }

    private static void Patch(Harmony harmony, Type type, string method, string hook, Type[] args, bool postfix = false) =>
        NativeCampaignHub.Patch(harmony, type, method, hook, postfix, args, typeof(NativeCampaignAdventure));

    internal static bool TryOpen(NativeCampaignProfile profile, string adventureId, Action<CampaignEncounter, NativeCampaignProfile.SavedDeck> play,
        CampaignEncounterMode mode = CampaignEncounterMode.Normal)
    {
        var adventure = CampaignEraCatalog.Installed.FindAdventure(adventureId);
        if (adventure?.ClientAdventure == null || unavailable == (profile.Rules, adventureId)) return false;
        try
        {
            var next = BuildRoute(profile, adventure);
            next.Mode = mode;
            next.First = next.Encounters.Values.First(e => e.Mode == mode);
            next.Play = play;
            next.Deadline = Time.realtimeSinceStartup + 45f;
            route = next;
            RequestProgress();
            if (adventure.ClientSaveKey != null)
                EnsurePreferences(NativeCampaignKey.Resolve<GameSaveKeyId>(adventure.ClientSaveKey));
            SceneMgr.Get().SetNextMode(SceneMgr.Mode.ADVENTURE);
            return true;
        }
        catch (Exception error)
        {
            log.LogWarning("CAMPAIGN_ADVENTURE_OPEN " + error);
            route = null;
            unavailable = (profile.Rules, adventureId);
            return false;
        }
    }

    private static void EnsurePreferences(GameSaveKeyId key)
    {
        var saves = GameSaveDataManager.Get();
        if (!saves.IsDataReady(key))
            saves.ApplyGameSaveDataUpdate(new GameSaveDataUpdate { Tuple = new List<GameSaveKey> {
                new GameSaveKey { Id = (long)key }
            } });
    }

    private static Route BuildRoute(NativeCampaignProfile profile, CampaignAdventure adventure)
    {
        var next = new Route { Profile = profile, Adventure = adventure,
            ClientAdventure = NativeCampaignKey.Resolve<AdventureDbId>(adventure.ClientAdventure) };
        var missions = GameDbf.AdventureMission.GetRecords().ToLookup(mission => mission.ScenarioId);
        foreach (var group in profile.Rules.Encounters.Where(boss => boss.AdventureId == adventure.Id).GroupBy(boss => boss.WingTitle))
        {
            var wing = new Wing { First = group.First() };
            foreach (var encounter in group)
            {
                var mission = missions[encounter.ScenarioId].SingleOrDefault();
                if (mission == null || mission.ReqWingId <= 0 || mission.ReqWingId != mission.GrantsWingId ||
                    (wing.Id != 0 && wing.Id != mission.ReqWingId) ||
                    GameDbf.Wing.GetRecord(mission.ReqWingId)?.AdventureId != (int)next.ClientAdventure)
                    throw new InvalidOperationException("No matching native wing for campaign scenario " + encounter.ScenarioId);
                wing.Id = mission.ReqWingId;
                next.Encounters.Add(encounter.ScenarioId, encounter);
                if (profile.HasWonAdventure(encounter))
                {
                    wing.Progress = Math.Max(wing.Progress, mission.GrantsProgress);
                    wing.Flags |= mission.GrantsFlags;
                }
            }
            next.Wings.Add(wing.Id, wing);
            if (profile.IsAdventureUnlocked(wing.First))
            {
                wing.Flags |= 1UL;
                if (wing.First.WingGold > 0) wing.Progress = Math.Max(wing.Progress, 1);
            }
            next.Progress.Add(new Network.AdventureProgress {
                Wing = wing.Id, Flags = wing.Flags, Progress = wing.Progress, Ack = wing.Progress
            });
            next.First ??= wing.First;
        }
        if (next.First == null) throw new InvalidOperationException("No campaign encounters for " + adventure.Id);
        return next;
    }

    internal static void Update(SceneMgr scene)
    {
        if (route == null) return;
        if (route.Deadline != 0 && AtAdventure && !scene.IsTransitionNowOrPending() &&
            (AdventureMissionDisplay.Get() != null || route.Mode == CampaignEncounterMode.ClassChallenge &&
                AdventureConfig.Get()?.CurrentSubScene == SubScene.CLASS_CHALLENGE))
            route.Loaded = true;
        if (route.Loaded)
        {
            if (!AtAdventure && !scene.IsTransitionNowOrPending()) route = null;
            return;
        }
        if (Time.realtimeSinceStartup < route.Deadline) return;
        log.LogWarning("CAMPAIGN_ADVENTURE_LOAD_TIMEOUT");
        unavailable = (route.Profile.Rules, route.Adventure.Id);
        route = null;
        SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
        NativeCampaignHub.ReopenModesAfterAdventureFailure();
    }

    private static bool RequestProgress()
    {
        var manager = AdventureProgressMgr.Get();
        if (manager != null) projectProgress.Invoke(manager, null);
        return false;
    }

    private static bool ProgressResponse(ref List<Network.AdventureProgress> __result)
    {
        __result = route?.Progress ?? new List<Network.AdventureProgress>();
        return false;
    }

    private static void SceneAwake(AdventureConfig __instance)
    {
        if (route == null) return;
        try
        {
            RequestProgress();
            var mode = route.Mode switch
            {
                CampaignEncounterMode.Heroic => AdventureModeDbId.LINEAR_HEROIC,
                CampaignEncounterMode.ClassChallenge => AdventureModeDbId.CLASS_CHALLENGE,
                _ => AdventureModeDbId.LINEAR
            };
            __instance.SetSelectedAdventureMode(route.ClientAdventure, mode);
            __instance.SetMission((ScenarioDbId)route.First.ScenarioId, showDetails: false);
            __instance.ResetSubScene(route.Mode == CampaignEncounterMode.ClassChallenge ? SubScene.CLASS_CHALLENGE : SubScene.MISSION_DISPLAY);
        }
        catch (Exception error)
        {
            log.LogWarning("CAMPAIGN_ADVENTURE_SCENE " + error);
            route.Deadline = 0;
        }
    }

    private static bool MissionAvailable(int __0, ref bool __result) => CanPlayScenario(__0, ref __result);

    private static bool CanPlayScenario(int __0, ref bool __result)
    {
        if (route == null) return true;
        __result = route.Encounters.TryGetValue(__0, out var encounter) && route.Profile.IsAdventureUnlocked(encounter);
        return false;
    }

    private static bool WingLocked(AdventureWingDef __0, ref bool __result)
    {
        if (route == null || __0?.GetAdventureId() != route.ClientAdventure) return true;
        __result = !route.Wings.TryGetValue((int)__0.GetWingId(), out var wing) || !route.Profile.IsAdventureUnlocked(wing.First);
        return false;
    }

    private static bool WingEventActive(int __0, ref bool __result)
    {
        if (route == null || !route.Wings.ContainsKey(__0)) return true;
        __result = true;
        return false;
    }

    private static bool HasDefeatedScenario(int __0, ref bool __1, ref bool __result)
    {
        if (route == null) return true;
        __result = route.Encounters.TryGetValue(__0, out var encounter) && route.Profile.HasWonAdventure(encounter);
        __1 = false;
        return false;
    }

    private static bool SetWingAck(int __0, int __1, ref bool __result)
    {
        if (route == null) return true;
        __result = route.Wings.TryGetValue(__0, out var wing) && __1 >= 0 && __1 <= wing.Progress;
        return false;
    }

    private static bool Back(ref bool __result)
    {
        if (!AtAdventure) return true;
        route.Loaded = true;
        if (!ClientBridge.OwnsCampaignMatch) SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
        __result = true;
        return false;
    }

    private static bool ShowStore(AdventureWing __0)
    {
        if (!AtAdventure) return true;
        if (__0 != null && route.Wings.TryGetValue((int)__0.GetWingId(), out var wing) && wing.First.WingGold > 0)
        {
            var active = route;
            ConfirmWing(active.Profile, wing.First, () =>
            {
                if (active != route) return;
                var refreshed = BuildRoute(active.Profile, active.Adventure);
                active.Progress = refreshed.Progress;
                active.Wings = refreshed.Wings;
                RequestProgress();
                AdventureConfig.Get().ResetSubScene(SubScene.MISSION_DISPLAY);
            });
            return false;
        }
        NativeCampaignText.Show("WING_LOCKED", NativeCampaignText.Adventures,
            NativeCampaignText.Local("Крыло закрыто. Победите боссов предыдущего крыла.",
                "This wing is locked. Defeat the bosses in the previous wing."), NativeCampaignText.Back);
        return false;
    }

    internal static void ConfirmWing(NativeCampaignProfile profile, CampaignEncounter first, Action refresh)
    {
        string title = NativeCampaignText.Local(first.WingTitle, first.EnglishWingTitle);
        if (!profile.CanBuyWing(first))
        {
            NativeCampaignText.Show("WING_PRICE", title, NativeCampaignText.Local(
                $"Крылья покупаются по порядку. Цена: {first.WingGold} золота. У вас: {profile.Gold}.",
                $"Purchase wings in order. Cost: {first.WingGold} gold. You have {profile.Gold}."), NativeCampaignText.Back);
            return;
        }
        DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = "HS_CHRONICLES_BUY_WING", m_headerText = title,
            m_text = NativeCampaignText.Local($"Открыть крыло за {first.WingGold} золота?", $"Unlock this wing for {first.WingGold} gold?"),
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL, m_keyboardEscIsCancel = true,
            m_confirmText = NativeCampaignText.Local("Открыть", "Unlock"), m_cancelText = NativeCampaignText.Back,
            m_responseCallback = (response, _) => {
                if (response != AlertPopup.Response.CONFIRM || NativeCampaignHub.Profile != profile || !profile.CanBuyWing(first)) return;
                try { profile.BuyWing(first); refresh(); }
                catch (Exception error)
                {
                    log.LogWarning("CAMPAIGN_WING_PURCHASE " + error);
                    NativeCampaignText.Show("WING_FAILED", title, NativeCampaignText.Local("Проверьте состояние крыла в меню приключения.",
                        "Check the wing in the adventure menu."), NativeCampaignText.Back);
                }
            }
        });
    }

    private static bool ShowCompletionReward() => !AtAdventure;

    private static bool PickerFormat(VisualsFormatType __0, ref bool __result)
    {
        if (PickerDecks == null || __0 != VisualsFormatType.VFT_WILD) return true;
        __result = true;
        return false;
    }

    private static bool FindGame(int __2, long __4)
    {
        if (!AtAdventure) return true;
        var tray = DeckPickerTrayDisplay.Get();
        if (PickerDecks != null && route.DeckMission == __2 && tray != null && tray.GetSelectedDeckID() == __4)
            PlaySelectedDeck(tray);
        return false;
    }

    internal static void PlaySelectedDeck(DeckPickerTrayDisplay tray)
    {
        if (PickerDecks == null || tray != DeckPickerTrayDisplay.Get() || tray.GetSelectedDeckTemplateID() != 0 ||
            (int)AdventureConfig.Get().GetMissionToPlay() != route.DeckMission) return;
        long selected = tray.GetSelectedDeckID();
        var deck = route.DeckChoices.FirstOrDefault(choice => choice.Id == selected);
        if (deck == null)
            NativeCampaignText.Show("BOSS_DECK", NativeCampaignText.Deck, NativeCampaignText.ChooseCompleteDeck, NativeCampaignText.Back);
        else PlayMission(route.DeckMission, deck);
    }

    private static bool ChooseBoss()
    {
        if (!AtAdventure) return true;
        int mission = (int)AdventureConfig.Get().GetMission();
        if (!route.Encounters.TryGetValue(mission, out var encounter) || !UsesDeckPicker(encounter) ||
            encounter.Mode != route.Mode || !route.Profile.IsAdventureUnlocked(encounter) || !route.Profile.HasCompleteAdventureDeck)
            return PlayMission(mission);
        route.DeckMission = mission;
        route.DeckChoices = route.Profile.AdventureDeckChoices();
        NativeCampaignScreens.PublishAdventureDecks(route.DeckChoices);
        return true;
    }

    private static bool PlayChallenge(AdventureClassChallenge __instance) =>
        !AtAdventure || PlayMission((int)selectedClassScenario.GetValue(__instance));

    private static bool PlayMission(int mission, NativeCampaignProfile.SavedDeck deck = null)
    {
        if (ClientBridge.OwnsCampaignMatch || SceneMgr.Get().IsTransitionNowOrPending()) return false;
        route.Loaded = true;
        if (!route.Encounters.TryGetValue(mission, out var encounter) || encounter.Mode != route.Mode || !route.Profile.IsAdventureUnlocked(encounter))
        {
            NativeCampaignText.Show("BOSS_LOCKED", NativeCampaignText.Adventures,
                NativeCampaignText.Local("Бой закрыт. Победите предыдущего босса.", "This fight is locked. Defeat the previous boss."),
                NativeCampaignText.Back);
            return false;
        }
        if (encounter.PlayerHeroId == null && (!route.Profile.HasCompleteAdventureDeck || UsesDeckPicker(encounter) && deck == null))
            NativeCampaignText.Show("BOSS_DECK", NativeCampaignText.Deck, NativeCampaignText.ChooseCompleteDeck, NativeCampaignText.Back);
        else
        {
            try { route.Play(encounter, deck); }
            catch (Exception error)
            {
                log.LogWarning("CAMPAIGN_ADVENTURE_START " + error);
                NativeCampaignText.Show("BOSS_START", NativeCampaignText.Adventures, NativeCampaignText.MatchInterrupted, NativeCampaignText.Back);
            }
        }
        return false;
    }
}
#endif
