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
        internal CampaignEncounter First;
        internal Dictionary<int, CampaignEncounter> Encounters = new Dictionary<int, CampaignEncounter>();
        internal Dictionary<int, Wing> Wings = new Dictionary<int, Wing>();
        internal List<Network.AdventureProgress> Progress = new List<Network.AdventureProgress>();
        internal Action<CampaignEncounter> Play;
        internal float Deadline;
        internal bool Loaded;
    }

    private static ManualLogSource log;
    private static MethodInfo projectProgress;
    private static Route route;
    private static (CampaignRules Rules, string AdventureId) unavailable;
    private static bool AtAdventure => route != null && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.ADVENTURE;

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        projectProgress = AccessTools.Method(typeof(AdventureProgressMgr), "OnAdventureProgress", Type.EmptyTypes)
            ?? throw new MissingMethodException(nameof(AdventureProgressMgr), "OnAdventureProgress");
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
        Patch(harmony, typeof(AdventureMissionDisplay), "ShowAdventureStore", nameof(ShowStore), new[] { typeof(AdventureWing) });
        Patch(harmony, typeof(AdventureMissionDisplay), "ChangeToDeckPicker", nameof(ChooseBoss), Type.EmptyTypes);
        Patch(harmony, typeof(AdventureMissionDisplay), "ShowAdventureCompletePopup", nameof(ShowCompletionReward), Type.EmptyTypes);
        Patch(harmony, typeof(GameMgr), "FindGameInternal", nameof(AllowRetailGame), null);
    }

    private static void Patch(Harmony harmony, Type type, string method, string hook, Type[] args, bool postfix = false) =>
        NativeCampaignHub.Patch(harmony, type, method, hook, postfix, args, typeof(NativeCampaignAdventure));

    internal static bool TryOpen(NativeCampaignProfile profile, string adventureId, Action<CampaignEncounter> play)
    {
        var adventure = CampaignEraCatalog.Installed.FindAdventure(adventureId);
        if (adventure?.ClientAdventure == null || unavailable == (profile.Rules, adventureId)) return false;
        try
        {
            var next = BuildRoute(profile, adventure);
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
            if (profile.IsAdventureUnlocked(wing.First)) wing.Flags |= 1UL;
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
        if (route.Deadline != 0 && AtAdventure && !scene.IsTransitionNowOrPending() && AdventureMissionDisplay.Get() != null)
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
            __instance.SetSelectedAdventureMode(route.ClientAdventure, AdventureModeDbId.LINEAR);
            __instance.SetMission((ScenarioDbId)route.First.ScenarioId, showDetails: false);
            __instance.ResetSubScene(SubScene.MISSION_DISPLAY);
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

    private static bool ShowStore()
    {
        if (!AtAdventure) return true;
        NativeCampaignText.Show("WING_LOCKED", NativeCampaignText.Adventures,
            NativeCampaignText.Local("Крыло закрыто. Победите боссов предыдущего крыла.",
                "This wing is locked. Defeat the bosses in the previous wing."), NativeCampaignText.Back);
        return false;
    }

    private static bool ShowCompletionReward() => !AtAdventure;

    private static bool AllowRetailGame() => !AtAdventure;

    private static bool ChooseBoss()
    {
        if (!AtAdventure) return true;
        if (ClientBridge.OwnsCampaignMatch || SceneMgr.Get().IsTransitionNowOrPending()) return false;
        route.Loaded = true;
        int mission = (int)AdventureConfig.Get().GetMission();
        if (!route.Encounters.TryGetValue(mission, out var encounter) || !route.Profile.IsAdventureUnlocked(encounter))
        {
            NativeCampaignText.Show("BOSS_LOCKED", NativeCampaignText.Adventures,
                NativeCampaignText.Local("Бой закрыт. Победите предыдущего босса.", "This fight is locked. Defeat the previous boss."),
                NativeCampaignText.Back);
            return false;
        }
        if (!route.Profile.HasCompleteAdventureDeck)
            NativeCampaignText.Show("BOSS_DECK", NativeCampaignText.Deck, NativeCampaignText.ChooseCompleteDeck, NativeCampaignText.Back);
        else
        {
            try { route.Play(encounter); }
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
