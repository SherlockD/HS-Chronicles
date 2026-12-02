#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Assets;
using BepInEx.Logging;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using PegasusUtil;
using SabberStoneCore.Campaigns;
using UnityEngine;
using ProgressionQuestLog = Hearthstone.Progression.QuestLog;

internal static class NativeCampaignQuests
{
    private const int FirstQuestId = 1_940_000;
    private static readonly FieldInfo DailyList = AccessTools.Field(typeof(ProgressionQuestLog), "m_dailyQuestsListWidget");
    private static readonly FieldInfo WeeklyList = AccessTools.Field(typeof(ProgressionQuestLog), "m_weeklyQuestsListWidget");
    private static readonly FieldInfo MaxPerRow = AccessTools.Field(typeof(ProgressionQuestLog), "m_maxQuestsPerRow");
    private static readonly MethodInfo OnProgress = AccessTools.Method(typeof(QuestToastManager), "OnQuestProgress");
    private static readonly Dictionary<int, CampaignMissionProgress> models = new Dictionary<int, CampaignMissionProgress>();
    private static readonly List<CampaignMissionProgress> notices = new List<CampaignMissionProgress>();
    private static ManualLogSource log;
    private static NativeCampaignProfile owner, noticeOwner;
    private static WidgetInstance widget;
    private static JournalPopup popup;
    private static float readyWait, nextDrawerRefresh;
    private static bool enabled;
    private static string[] icons;

    internal static bool Available => enabled && NativeCampaignHub.Profile?.HasMissions == true;
    internal static bool BlocksHome => widget != null;
    internal static string JournalLabel => NativeStrings.Get("GLUE_BOX_JOURNAL", NativeCampaignText.Local("Журнал", "Journal"));

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        Patch(typeof(JournalButton), "HandleEvent", nameof(DrawerClick));
        Patch(typeof(JournalPopup), "HandleEvent", nameof(PopupEvent));
        Patch(typeof(JournalPopup), "UpdateJournalMeta", nameof(KeepLocalMeta));
        Patch(typeof(JournalPopup), "OnDestroy", nameof(PopupDestroyed), postfix: true);
        Patch(typeof(JournalTrayDisplay), "HandleTabSelected", nameof(KeepQuestTab));
        Patch(typeof(ProgressionQuestLog), "UpdateDailyWeeklyQuestLists", nameof(UseLocalLists));
        Patch(typeof(QuestManager), "CreateQuestDataModelById", nameof(UseLocalQuest));
        Patch(typeof(QuestManager), "GetPlayerQuestStateById", nameof(UseLocalQuestState));
        Patch(typeof(QuestManager), "CreateRewardScrollDataModelByQuestId", nameof(UseLocalRewardScroll));
        foreach (string method in new[] { "RerollQuest", "AbandonQuest", "AckQuest" })
            Patch(typeof(QuestManager), method, nameof(KeepLocalQuest));
        if (DailyList == null || WeeklyList == null || MaxPerRow == null || OnProgress == null)
            throw new MissingMemberException("Native journal quest binding unavailable.");
        enabled = true;

        void Patch(Type type, string target, string hook, bool postfix = false) =>
            NativeCampaignHub.Patch(harmony, type, target, hook, postfix, owner: typeof(NativeCampaignQuests));
    }

    private static bool DrawerClick(JournalButton __instance, string eventName)
    {
        if (!Available || eventName != "BUTTON_CLICKED" || Box.Get()?.m_journalButtonWidget is not WidgetInstance drawer ||
            !__instance.transform.IsChildOf(drawer.transform))
            return true;
        Open();
        return false;
    }

    private static void Open()
    {
        if (!Available || BlocksHome || JournalPopup.s_isShowing || !NativeCampaignHub.CanOpenJournal ||
            Box.Get()?.IsInStateWithButtons() != true) return;
        try
        {
            owner = NativeCampaignHub.Profile;
            models.Clear();
            var missions = owner.Missions;
            for (int i = 0; i < missions.Count; i++) models.Add(FirstQuestId + i, missions[i]);
            JournalTrayDisplay.SetActiveTabForTrackType(Global.RewardTrackType.GLOBAL, JournalTrayDisplay.JournalTab.Quest);
            var meta = new JournalMetaDataModel
            {
                TabIndex = (int)JournalTrayDisplay.JournalTab.Quest,
                HidingAllBadges = true,
                HasSeenWelcomeApprentice = true,
                HasPassedTavernGuideButtonIntro = true
            };
            var created = WidgetInstance.Create(NativeAchievements.JournalPrefab)
                ?? throw new InvalidOperationException("Journal widget unavailable.");
            widget = created;
            readyWait = 0;
            created.BindDataModel(meta);
            created.RegisterReadyListener(_ =>
            {
                if (!ReferenceEquals(widget, created)) return;
                try
                {
                    popup = created.GetComponentInChildren<JournalPopup>(true)
                        ?? throw new InvalidOperationException("Journal popup unavailable.");
                    HideOtherTabs();
                    popup.Show();
                }
                catch (Exception error) { CloseFailed(error); }
            });
        }
        catch (Exception error) { CloseFailed(error); }
    }

    private static bool Owns(Component target) =>
        widget != null && target != null && target.transform.IsChildOf(widget.transform);

    private static bool PopupEvent(JournalPopup __instance, string eventName) =>
        !Owns(__instance) || eventName == "CODE_CLOSE";

    private static bool KeepLocalMeta(JournalPopup __instance) => !Owns(__instance);
    private static bool KeepQuestTab(JournalTrayDisplay __instance) => !Owns(__instance) ||
        __instance.GetActiveJournalTab() == JournalTrayDisplay.JournalTab.Quest;

    private static void HideOtherTabs()
    {
        var tabs = popup.GetComponentsInChildren<Transform>(true).FirstOrDefault(node => node.name == "ButtonManager");
        if (tabs == null) return;
        foreach (Transform tab in tabs)
            if (tab.name != "QuestButton" && tab.gameObject.activeSelf) tab.gameObject.SetActive(false);
    }

    private static void PopupDestroyed(JournalPopup __instance)
    {
        if (!ReferenceEquals(__instance, popup) && !Owns(__instance)) return;
        Clear();
    }

    private static void CloseFailed(Exception error)
    {
        log?.LogWarning("CAMPAIGN_QUESTS journal: " + error);
        var oldWidget = widget;
        var oldPopup = popup;
        Clear();
        if (oldPopup != null && JournalPopup.s_isShowing) oldPopup.Close();
        else if (oldWidget != null) UnityEngine.Object.Destroy(oldWidget.gameObject);
    }

    private static void Clear()
    {
        widget = null;
        popup = null;
        owner = null;
        models.Clear();
    }

    private static bool UseLocalLists(ProgressionQuestLog __instance)
    {
        if (!Owns(__instance)) return true;
        int slots = Math.Max(1, (int)MaxPerRow.GetValue(__instance));
        var pending = models.Where(entry => !entry.Value.Completed).OrderBy(entry => entry.Key).ToArray();
        var hero = owner.Rules.Cards.FromId(owner.HeroId)?.Class;

        var usual = pending.Where(entry => !LongQuest(entry.Value.Mission))
            .OrderBy(entry => entry.Value.Mission.Group == CampaignMissionGroup.Class && entry.Value.Mission.HeroClass != hero)
            .ThenByDescending(entry => (double)entry.Value.Value / entry.Value.Mission.Target)
            .ThenBy(entry => entry.Value.Mission.Scrolls).Take(slots).ToArray();
        var longer = pending.Where(entry => LongQuest(entry.Value.Mission))
            .GroupBy(entry => entry.Value.Mission.Group)
            .Select(group => new Queue<KeyValuePair<int, CampaignMissionProgress>>(group)).ToArray();
        var chosen = new List<KeyValuePair<int, CampaignMissionProgress>>();
        while (chosen.Count < slots && longer.Any(queue => queue.Count > 0))
            foreach (var queue in longer)
                if (queue.Count > 0 && chosen.Count < slots) chosen.Add(queue.Dequeue());

        Bind((Widget)DailyList.GetValue(__instance), usual);
        Bind((Widget)WeeklyList.GetValue(__instance), chosen);
        log?.LogInfo($"CAMPAIGN_QUESTS bound native rows {usual.Length}/{chosen.Count}; icons={string.Join(",", icons ?? Array.Empty<string>())}");
        var textType = GameTypes.ByName("UberText");
        var textProperty = AccessTools.Property(textType, "Text");
        if (textType != null && textProperty != null)
            foreach (var label in __instance.GetComponentsInChildren(textType, true))
                log?.LogInfo($"CAMPAIGN_QUESTS native text {label.transform.parent?.name}/{label.name} = {textProperty.GetValue(label, null)}");
        return false;
    }

    private static bool LongQuest(CampaignMission mission) => mission.Group == CampaignMissionGroup.Rank ||
        mission.Group == CampaignMissionGroup.Arena || mission.Scrolls >= 5;

    private static void Bind(Widget list, IEnumerable<KeyValuePair<int, CampaignMissionProgress>> quests)
    {
        var model = new QuestListDataModel();
        foreach (var quest in quests) model.Quests.Add(Project(quest.Key, quest.Value));
        list.BindDataModel(model);
    }

    private static bool UseLocalQuest(int questId, ref QuestDataModel __result)
    {
        if (!models.TryGetValue(questId, out var progress)) return true;
        __result = Project(questId, progress);
        return false;
    }

    private static bool UseLocalQuestState(int questId, ref PlayerQuestState __result)
    {
        if (!models.TryGetValue(questId, out var progress)) return true;
        __result = new PlayerQuestState { QuestId = questId, Progress = progress.Value, Status = (int)Status(progress) };
        return false;
    }

    private static bool UseLocalRewardScroll(int questId, ref RewardScrollDataModel __result)
    {
        if (!models.TryGetValue(questId, out var progress)) return true;
        __result = new RewardScrollDataModel
        {
            DisplayName = Title(progress.Mission),
            Description = GoalWithReward(progress.Mission),
            RewardList = Rewards(progress.Mission),
            RewardOriginData = questId
        };
        return false;
    }

    private static bool KeepLocalQuest(int questId, ref bool __result)
    {
        if (!Available || questId < FirstQuestId || questId >= FirstQuestId + NativeCampaignHub.Profile.Missions.Count) return true;
        __result = false;
        return false;
    }

    private static QuestDataModel Project(int id, CampaignMissionProgress progress)
    {
        var mission = progress.Mission;
        var model = new QuestDataModel
        {
            QuestId = id,
            Name = Title(mission),
            Description = GoalWithReward(mission),
            ToastDescription = GoalWithReward(mission),
            Progress = progress.Value,
            Quota = mission.Target,
            ProgressMessage = ProgressUtils.FormatProgressMessage(progress.Value, mission.Target),
            Status = Status(progress),
            Rewards = Rewards(mission),
            PoolType = QuestPool.QuestPoolType.EVENT,
            RewardTrackType = Global.RewardTrackType.GLOBAL
        };
        var nativeIcons = icons ??= GameDbf.Quest.GetRecords().Where(record => !string.IsNullOrEmpty(record?.Icon))
            .SelectMany(record => record.Icon.Split(',')).Select(icon => icon.Trim()).Where(icon => icon.Length > 0)
            .GroupBy(icon => icon, StringComparer.Ordinal).OrderByDescending(group => group.Count())
            .Take(4).Select(group => group.Key).ToArray();
        if (nativeIcons.Length > 0) model.Icon.Add(nativeIcons[(id - FirstQuestId) % nativeIcons.Length]);
        return model;
    }

    private static string Title(CampaignMission mission) => NativeCampaignText.Local(mission.TitleRu, mission.TitleEn);
    private static string Goal(CampaignMission mission) => NativeCampaignText.Local(mission.GoalRu, mission.GoalEn);
    private static string GoalWithReward(CampaignMission mission) => Goal(mission) + "\n" +
        NativeCampaignText.Local($"Свитки ×{mission.Scrolls}", $"Scrolls ×{mission.Scrolls}");
    private static QuestManager.QuestStatus Status(CampaignMissionProgress progress) => progress.Completed
        ? QuestManager.QuestStatus.REWARD_GRANTED : QuestManager.QuestStatus.ACTIVE;

    private static RewardListDataModel Rewards(CampaignMission mission)
    {
        var model = new RewardListDataModel();
        model.Items.Add(new RewardItemDataModel
        {
            ItemType = RewardItemType.REWARD_TRACK_XP, Quantity = mission.Scrolls
        });
        return model;
    }

    internal static void QueueProgress(NativeCampaignProfile profile, IReadOnlyList<CampaignMissionProgress> changes)
    {
        if (!enabled || changes.Count == 0) return;
        if (!ReferenceEquals(profile, noticeOwner))
        {
            noticeOwner = profile;
            notices.Clear();
        }
        notices.AddRange(changes.Where(progress => progress.Completed));
        notices.AddRange(changes.Where(progress => !progress.Completed && progress.Mission.Group != CampaignMissionGroup.Rank).Take(2));
    }

    internal static void Update(SceneMgr.Mode mode, Box box)
    {
        if (!enabled) return;
        if (widget != null)
        {
            if (!ReferenceEquals(owner, NativeCampaignHub.Profile))
                CloseFailed(new InvalidOperationException("Journal owner changed."));
            else if (popup == null && Application.isFocused && Time.timeScale > 0f)
            {
                readyWait += Math.Min(Time.unscaledDeltaTime, NativeAchievements.MaxCountedFrameSeconds);
                if (readyWait > NativeAchievements.ReadyTimeoutSeconds)
                    CloseFailed(new TimeoutException("Journal did not finish loading."));
            }
            else if (popup != null) HideOtherTabs();
        }

        if (mode == SceneMgr.Mode.HUB && Available && box?.m_journalButtonWidget != null &&
            Time.realtimeSinceStartup >= nextDrawerRefresh)
        {
            nextDrawerRefresh = Time.realtimeSinceStartup + .5f;
            NativeHomeUI.ShowJournalDrawer(box, JournalLabel, null);
            foreach (var clickable in box.m_journalButtonWidget.GetComponentsInChildren<Clickable>(false))
                if (!clickable.Active) clickable.Active = true;
        }

        if (!ReferenceEquals(noticeOwner, NativeCampaignHub.Profile)) notices.Clear();
        if (notices.Count == 0 || BlocksHome || NativeProfileSelector.BlocksHome ||
            mode != SceneMgr.Mode.HUB && mode != SceneMgr.Mode.DRAFT ||
            DialogManager.Get()?.ShowingDialog() != false || NativeCampaignHub.Profile?.ActiveArena?.Phase == ArenaPhase.RewardPending)
            return;

        var manager = QuestToastManager.Get();
        if (manager == null || manager.AreToastsActive()) return;
        var order = noticeOwner.Missions.Select((progress, index) => (progress.Mission.Key, Id: FirstQuestId + index))
            .ToDictionary(item => item.Key, item => item.Id, StringComparer.Ordinal);
        int count = Math.Min(3, notices.Count);
        try
        {
            for (int i = 0; i < count; i++)
                OnProgress.Invoke(manager, new object[] { Project(order[notices[i].Mission.Key], notices[i]) });
            manager.ShowNextQuestProgress();
        }
        catch (Exception error) { log?.LogWarning("CAMPAIGN_QUESTS toast: " + error); }
        notices.RemoveRange(0, count);
    }
}
#endif
