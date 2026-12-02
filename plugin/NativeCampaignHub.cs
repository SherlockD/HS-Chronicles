#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using Blizzard.T5.Jobs;
using HarmonyLib;
using Hearthstone.Core;
using PegasusShared;
using UnityEngine;

internal static class NativeCampaignHub
{
    private static ManualLogSource log;
    private static MethodInfo publisher, savePreference, storeStatus;
    private static NativeCampaignMenu menu;
    private static Box boundBox;
    private static Action opened;
    private static string matchResult;
    private static bool matchInterrupted, reopenModes;
    private static bool hubRequested, hubReady;
    private static int visibleBalance = -1;
    private static int currencyBindAttempts;
    private static CurrencyType barCurrency = CurrencyType.NONE;
    private static StoreButton sectionShopButton;
    private static Transform sectionShopAnchor;
    private static readonly FieldInfo FriendButton = AccessTools.Field(typeof(BnetBar), "m_friendButton");

    internal static bool Active => log != null;
    internal static NativeCampaignProfile Profile => menu?.Profile;
    internal static SabberStoneCore.Campaigns.CampaignCardCatalog Cards => Profile?.Rules.Cards;
    internal static bool StoreReady => hubReady && SceneMgr.Get()?.GetMode() == SceneMgr.Mode.HUB;
    private static bool IsShopSection(SceneMgr.Mode mode) => mode == SceneMgr.Mode.COLLECTIONMANAGER ||
        mode == SceneMgr.Mode.TOURNAMENT || mode == SceneMgr.Mode.PACKOPENING;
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
        NativeCampaignAdventure.Initialize(harmony, logger);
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
        NativeShop.UpdateCampaign();
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        if (scene == null) return;
        NativeCampaignAdventure.Update(scene);
        var mode = scene.GetMode();
        bool transitioning = scene.IsTransitionNowOrPending();
        UpdateSectionShop(!transitioning && Profile != null && IsShopSection(mode));
        if (transitioning) return;
        if (Profile != null && (StoreReady || IsShopSection(mode)))
            UpdateBar(mode == SceneMgr.Mode.COLLECTIONMANAGER ? CurrencyType.DUST : CurrencyType.GOLD);
        if (mode == SceneMgr.Mode.HUB && hubReady)
        {
            ConfirmOpened();
            RefreshStoreButton(boundBox);
            PrepareSectionShop(boundBox);
            if (menu.AtHub && !NativeProfileSelector.BlocksHome &&
                UniversalInputManager.Get()?.IsDialogActive() == false && DialogManager.Get()?.ShowingDialog() == false)
            {
                if (matchResult != null)
                {
                    if (NativeCampaignText.Show(matchInterrupted ? "MATCH_INTERRUPTED" : "REWARDS_SAVED",
                        matchInterrupted ? NativeCampaignText.Campaign : NativeCampaignText.Local("Полученные награды", "Rewards Received"),
                        matchResult, NativeCampaignText.Continue))
                        matchResult = null;
                }
                else if (reopenModes)
                {
                    reopenModes = false;
                    OpenModes();
                }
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

    private static void UpdateBar(CurrencyType currency)
    {
        var bar = BnetBar.Get();
        if (bar == null) return;
        if (!bar.gameObject.activeSelf)
        {
            NativeHubState.SetBarLayoutReady(bar, true);
            bar.ToggleActive(true);
            visibleBalance = -1;
            return;
        }

        int balance = currency == CurrencyType.DUST ? Profile.Dust : Profile.Gold;
        if (visibleBalance != balance || barCurrency != currency)
        {
            if (visibleBalance < 0) NativeHubState.SetBarLayoutReady(bar, true);
            bar.SetVisibleCurrencies(new List<CurrencyType> { currency });
            visibleBalance = balance;
            barCurrency = currency;
            currencyBindAttempts = 300;
        }
        else
        {
            if (currencyBindAttempts == 0) return;
            if (bar.TryGetRelevantCurrencyFrame(currency, out var frame) && frame.gameObject.activeInHierarchy)
            {
                currencyBindAttempts = 0;
                return;
            }
            // The currency frame and its balance can become available after the bar has appeared.
            currencyBindAttempts--;
        }
        NativeShop.PublishCampaignCurrency(Profile.Gold, Profile.Dust);
        bar.RefreshCurrency();
    }

    private static void PrepareHub()
    {
        var features = NativeHubState.CreateFeatures();
        features.Games.Tournament = true;
        features.Games.RankedStandard = true;
        features.Collection.Manager = true;
        features.Collection.Crafting = true;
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
        visibleBalance = -1;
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
        RefreshStoreButton(__instance);
        NativeHomeUI.RefreshDrawer(__instance, menu.UnopenedPacks, message => log.LogInfo(message), allowFeats: false);
    }

    private static void RefreshStoreButton(Box box)
    {
        var store = box?.m_StoreButton;
        if (store == null || !StoreReady) return;
        var label = store.transform.parent?.Find("ButtonName");
        bool hidden = !store.gameObject.activeSelf || label != null && !label.gameObject.activeSelf;
        if (hidden) box.EnableStoreButtonGO(true, "campaign shop");
        if (hidden || store.IsVisualClosed())
        {
            store.Load();
            if (store.IsVisualClosed()) storeStatus.Invoke(store, new object[] { true });
            NativeHomeUI.LabelShop(box, null);
        }
        if (CanOpen() && !store.IsEnabled()) box.EnableButton(store);
    }

    private static void PrepareSectionShop(Box box)
    {
        if (sectionShopButton != null || box?.m_StoreButton == null || BnetBar.Get() == null) return;
        if (!(FriendButton?.GetValue(BnetBar.Get()) is Component friend) || friend == null) return;
        // The offline bar has an unused slot where the social icon would sit.
        Transform anchor = friend.transform;
        var source = box.m_StoreButton;
        var button = UnityEngine.Object.Instantiate(source, anchor.parent, false);
        button.name = "CampaignSectionShop";
        button.transform.SetLocalPositionAndRotation(anchor.localPosition, anchor.localRotation);
        button.transform.localScale = anchor.localScale;
        foreach (var child in button.GetComponentsInChildren<Transform>(true))
            child.gameObject.layer = anchor.gameObject.layer;
        button.gameObject.SetActive(false);
        sectionShopButton = button;
        sectionShopAnchor = anchor;
    }

    private static void UpdateSectionShop(bool visible)
    {
        if (sectionShopButton == null || sectionShopAnchor == null) return;
        if (sectionShopButton.gameObject.activeSelf != visible)
        {
            sectionShopButton.gameObject.SetActive(visible);
            if (visible)
            {
                sectionShopButton.Load();
                storeStatus.Invoke(sectionShopButton, new object[] { true });
                sectionShopButton.AddEventListener(UIEventType.RELEASE, OnSectionShopReleased);
            }
            else
            {
                sectionShopButton.RemoveEventListener(UIEventType.RELEASE, OnSectionShopReleased);
                sectionShopButton.Unload();
            }
        }
        if (visible)
        {
            sectionShopButton.transform.SetLocalPositionAndRotation(sectionShopAnchor.localPosition, sectionShopAnchor.localRotation);
            sectionShopButton.transform.localScale = sectionShopAnchor.localScale;
        }
        bool enabled = visible && CanOpenSectionShop();
        if (sectionShopButton.IsEnabled() != enabled) sectionShopButton.SetEnabled(enabled);
    }

    internal static bool IsSectionShopButton(object value) =>
        sectionShopButton != null && ReferenceEquals(sectionShopButton, value);

    private static void OnSectionShopReleased(UIEvent _) => OpenShop();

    private static bool CanOpenSectionShop()
    {
        var scene = SceneMgr.Get();
        return scene != null && IsShopSection(scene.GetMode()) && !scene.IsTransitionNowOrPending()
            && Profile != null && AllowBoxInput() && !NativeCampaignScreens.OpeningPack
            && CraftingManager.Get()?.IsCardShowing() != true && Shop.Get()?.IsOpen() != true
            && UniversalInputManager.Get()?.IsDialogActive() == false;
    }

    private static void HideConnectionIndicator(ref bool __0) => __0 = false;

    private static void KeepStoreVisible(ref bool __0) { if (StoreReady) __0 = true; }
    private static void KeepStoreShown(StoreButton __instance, ref StoreButton.State __0)
    {
        if (__0 == StoreButton.State.HIDDEN && (StoreReady || IsSectionShopButton(__instance)))
            __0 = StoreButton.State.SHOWN;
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
        if (!CanOpen() && !CanOpenSectionShop()) return;
        NativeCampaignShop.Open();
    }

    internal static void OpenModes()
    {
        if (!ModesReady || !CanOpen()) return;
        menu.OpenModes();
        if (!menu.AtHub) NativeProfileSelector.ShowCampaign(menu);
    }

    internal static void OpenProfiles()
    {
        if (!CanOpen()) return;
        menu.OpenProfiles();
        NativeProfileSelector.ShowCampaign(menu);
    }

    internal static void ReopenModesAfterAdventureFailure() => reopenModes = true;

    internal static void ReturnFromMatch(string message, bool interrupted)
    {
        menu.CloseToHub();
        matchResult = message;
        matchInterrupted = interrupted;
    }
}
#endif
