#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using Blizzard.T5.Jobs;
using HarmonyLib;
using Hearthstone.Core;
using PegasusShared;

internal static class NativeCampaignHub
{
    private static ManualLogSource log;
    private static MethodInfo publisher, savePreference, storeStatus;
    private static NativeCampaignMenu menu;
    private static Box boundBox;
    private static Action opened;
    private static string matchResult;
    private static bool hubRequested, hubReady;
    private static int visibleGold = -1;
    private static int goldBindAttempts;

    internal static bool Active => log != null;
    internal static NativeCampaignProfile Profile => menu?.Profile;
    internal static SabberStoneCore.Campaigns.CampaignCardCatalog Cards => Profile?.Rules.Cards;
    internal static bool StoreReady => hubReady && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.HUB;
    internal static bool ModesReady => StoreReady && menu.HasModes;
    internal static string ModesLabel => NativeLanguageOption.Running == "ruRU" ? "Кампания" : "Campaign";

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        publisher = NativeUIProjection.CachePublisher.Resolve(typeof(NetCache));
        savePreference = AccessTools.Method(typeof(GameSaveDataManager), "SaveSubkeyToLocalCache")
            ?? throw new MissingMethodException(nameof(GameSaveDataManager), "SaveSubkeyToLocalCache");
        storeStatus = AccessTools.Method(typeof(StoreButton), "OnStoreStatusChanged", new[] { typeof(bool) })
            ?? throw new MissingMethodException(nameof(StoreButton), "OnStoreStatusChanged");
        NativeHubState.InstallMenuHighlightGuard(harmony);
        NativeHiddenEntries.Initialize(harmony, logger, campaign: true);
        NativeProfileSelector.InitializeCampaign(harmony, logger);
        NativeCampaignScreens.Initialize(harmony, logger);
        NativeCampaignShop.Initialize(harmony, logger);
        Patch(harmony, typeof(Hub), "Start", nameof(StartHub));
        Patch(harmony, typeof(ConnectionIndicator), "SetIndicator", nameof(HideConnectionIndicator), args: new[] { typeof(bool) });
        Patch(harmony, typeof(Box), "UpdateUIEvents", nameof(ConfigureButtons), postfix: true);
        Patch(harmony, typeof(Box), "OnButtonPressed", nameof(AllowBoxInput), args: new[] { typeof(UIEvent) });
        Patch(harmony, typeof(Box), "OnOpenPacksButtonPressed", nameof(OnOpenPacks), args: new[] { typeof(UIEvent) });
        Patch(harmony, typeof(Box), "EnableStoreButtonGO", nameof(KeepStoreVisible), args: new[] { typeof(bool), typeof(string) });
        Patch(harmony, typeof(StoreButton), "UpdateState", nameof(KeepStoreShown), args: new[] { typeof(StoreButton.State) });
        Patch(harmony, typeof(StoreButton), "OnButtonOver", nameof(StoreHover), postfix: true, args: new[] { typeof(UIEvent) });
    }

    internal static void Patch(Harmony harmony, Type type, string method, string hook, bool postfix = false, Type[] args = null, Type owner = null)
    {
        var target = AccessTools.Method(type, method, args) ?? throw new MissingMethodException(type.Name, method);
        var callback = new HarmonyMethod(owner ?? typeof(NativeCampaignHub), hook);
        if (postfix) harmony.Patch(target, postfix: callback);
        else harmony.Patch(target, prefix: callback);
    }

    internal static void Start(NativeCampaignMenu campaignMenu, Action ready)
    {
        menu = campaignMenu;
        opened = ready;
        menu.ResumeLastProfile();
        if (!menu.HasProfile) NativeProfileSelector.ShowCampaign(menu, ConfirmOpened);
    }

    internal static void Update()
    {
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        if (scene == null || scene.IsTransitionNowOrPending()) return;
        if (scene.GetMode() == SceneMgr.Mode.HUB && hubReady)
        {
            ConfirmOpened();
            UpdateBar();
            if (matchResult != null && menu.AtHub && !NativeProfileSelector.BlocksHome &&
                UniversalInputManager.Get()?.IsDialogActive() == false)
            {
                NativeProfileSelector.ShowNotice(matchResult, "Кампания");
                matchResult = null;
            }
        }
        else if (menu.HasProfile && menu.AtHub && !menu.Playing && !hubRequested &&
            scene.GetMode() == SceneMgr.Mode.LOGIN && !NativeProfileSelector.BlocksHome)
        {
            PrepareHub();
            hubRequested = true;
            var job = new JobDefinition("Offline.CampaignHub", EnterHub(), Array.Empty<IJobDependency>());
            var splash = SplashScreen.Get();
            if (splash != null && splash.gameObject.activeInHierarchy)
                Processor.QueueJob("Offline.HideSplashForCampaignHub", splash.Hide(job), Array.Empty<IJobDependency>());
            else Processor.QueueJob(job);
        }
    }

    private static void UpdateBar()
    {
        var bar = BnetBar.Get();
        if (bar == null) return;
        if (!bar.gameObject.activeSelf)
        {
            NativeHubState.SetBarLayoutReady(bar, true);
            bar.ToggleActive(true);
            visibleGold = -1;
            return;
        }

        int gold = Profile.Gold;
        if (visibleGold != gold)
        {
            if (visibleGold < 0) NativeHubState.SetBarLayoutReady(bar, true);
            bar.SetVisibleCurrencies(new List<CurrencyType> { CurrencyType.GOLD });
            visibleGold = gold;
            goldBindAttempts = 300;
        }
        else
        {
            if (goldBindAttempts == 0) return;
            if (bar.TryGetRelevantCurrencyFrame(CurrencyType.GOLD, out var frame) && frame.gameObject.activeInHierarchy)
            {
                goldBindAttempts = 0;
                return;
            }
            // The currency frame and its balance can become available after the bar has appeared.
            goldBindAttempts--;
        }
        NativeShop.PublishCampaignCurrency(gold, Profile.Dust);
        bar.RefreshCurrency();
    }

    private static void PrepareHub()
    {
        var features = NativeHubState.CreateFeatures();
        features.Games.Tournament = true;
        features.Games.RankedStandard = true;
        features.Collection.Manager = true;
        NativeCampaignScreens.Publish(features);
        NativeCampaignScreens.Publish(new NetCache.NetCacheProfileProgress { TutorialComplete = true });

        var saves = GameSaveDataManager.Get();
        var flags = GameSaveKeyId.PLAYER_FLAGS;
        if (!saves.IsDataReady(flags))
            saves.ApplyGameSaveDataUpdate(new GameSaveDataUpdate { Tuple = new List<GameSaveKey> { new GameSaveKey { Id = (long)flags } } });
        savePreference.Invoke(saves, new object[]
        {
            new GameSaveDataManager.SubkeySaveRequest(flags, GameSaveKeySubkeyId.PLAYER_FLAGS_HAS_COMPLETED_APPRENTICE, 1L)
        });

        NativeCampaignScreens.Prepare();
    }

    private static IEnumerator<IAsyncJobResult> EnterHub()
    {
        SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
        yield break;
    }

    internal static void Publish(object value) => publisher.MakeGenericMethod(value.GetType()).Invoke(NetCache.Get(), new[] { value });

    private static void ConfirmOpened()
    {
        var callback = opened;
        opened = null;
        callback?.Invoke();
    }

    private static bool StartHub()
    {
        var box = Box.Get() ?? throw new InvalidOperationException("Campaign HUB has no Box.");
        if (boundBox != box)
        {
            if (boundBox != null) boundBox.RemoveButtonPressListener(OnButton);
            box.AddButtonPressListener(OnButton);
            boundBox = box;
        }
        hubRequested = false;
        hubReady = true;
        visibleGold = -1;
        SceneMgr.Get().NotifySceneLoaded();
        NativeHomeUI.BeginHub();
        ConfigureButtons(box);
        StartupTiming.Milestone("campaign-hub");
        return false;
    }

    private static void ConfigureButtons(Box __instance)
    {
        if (!hubReady || __instance == null || SceneMgr.Get()?.GetMode() != SceneMgr.Mode.HUB) return;
        __instance.DisableAllButtons();
        __instance.SetBoxButtonInteractions(true, __instance.m_PlayButton, true);
        if (__instance.m_ArenaButton != null)
        {
            __instance.m_ArenaButton.gameObject.SetActive(true);
            NativeHomeUI.DisableMode(__instance, __instance.m_ArenaButton);
            var title = NativeStrings.Get("GLOBAL_ARENA", "Arena");
            if (__instance.m_ArenaButton.GetText() != title) __instance.m_ArenaButton.SetText(title);
        }
        __instance.SetButtonEnabled(true, __instance.m_OpenPacksButton);
        __instance.SetButtonEnabled(true, __instance.m_CollectionButton);
        NativeHiddenEntries.Apply(__instance);
        var store = __instance.m_StoreButton;
        if (store != null)
        {
            if (!store.gameObject.activeSelf) __instance.EnableStoreButtonGO(true, "campaign shop");
            store.Load();
            if (store.IsVisualClosed()) storeStatus.Invoke(store, new object[] { true });
            __instance.EnableButton(store);
            NativeHomeUI.LabelShop(__instance, null);
        }
        NativeHomeUI.RefreshDrawer(__instance, menu.UnopenedPacks, message => log.LogInfo(message), allowFeats: false);
    }

    private static void HideConnectionIndicator(ref bool __0) => __0 = false;

    private static void KeepStoreVisible(ref bool __0) { if (StoreReady) __0 = true; }
    private static void KeepStoreShown(ref StoreButton.State __0)
    {
        if (StoreReady && __0 == StoreButton.State.HIDDEN) __0 = StoreButton.State.SHOWN;
    }
    private static void StoreHover(StoreButton __instance)
    {
        if (StoreReady) NativeHomeUI.StoreTooltip(__instance, NativeLanguageOption.Running == "ruRU"
            ? "Покупка комплектов за золото." : "Buy packs with gold.");
    }
    private static bool AllowBoxInput() => !NativeProfileSelector.BlocksHome && !ClientBridge.OwnsCampaignMatch;

    private static bool OnOpenPacks(Box __instance)
    {
        if (CanOpen()) __instance.FireButtonPressEvent(Box.ButtonType.OPEN_PACKS);
        return false;
    }

    private static bool CanOpen() => hubReady && menu.AtHub && AllowBoxInput() &&
        SceneMgr.Get()?.GetMode() == SceneMgr.Mode.HUB && !SceneMgr.Get().IsTransitionNowOrPending();

    private static void OnButton(Box.ButtonType button, bool tutorialPreview, object userData)
    {
        if (tutorialPreview || !CanOpen()) return;
        var route = NativeMenuFlow.HomeRoute(button == Box.ButtonType.TRADITIONAL ? NativeHomeControl.Traditional
            : button == Box.ButtonType.COLLECTION ? NativeHomeControl.Collection
            : button == Box.ButtonType.OPEN_PACKS ? NativeHomeControl.OpenPacks : NativeHomeControl.Unsupported);
        switch (route)
        {
            case NativeMenuTarget.Picker: NativeCampaignScreens.OpenTournament(); return;
            case NativeMenuTarget.Collection: NativeCampaignScreens.OpenCollection(); return;
            case NativeMenuTarget.Pack: NativeCampaignScreens.OpenPacks(); return;
            default: return;
        }
    }

    internal static void PlaySelectedDeck(NativeCampaignProfile.SavedDeck deck) => menu.StartSelectedMatch(deck);

    internal static void OpenShop()
    {
        if (!CanOpen()) return;
        NativeCampaignShop.Open();
    }

    internal static void OpenModes()
    {
        if (!ModesReady || !CanOpen()) return;
        menu.OpenModes();
        NativeProfileSelector.ShowCampaign(menu);
    }

    internal static void OpenProfiles()
    {
        if (!CanOpen()) return;
        menu.OpenProfiles();
        NativeProfileSelector.ShowCampaign(menu);
    }

    internal static void ReturnFromMatch(string message)
    {
        menu.CloseToHub();
        matchResult = message;
    }
}
#endif
