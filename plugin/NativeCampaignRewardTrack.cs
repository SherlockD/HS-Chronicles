#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using Assets;
using BepInEx.Logging;
using HarmonyLib;
using Hearthstone.DataModels;
using Hearthstone.Progression;
using Hearthstone.UI;
using PegasusShared;
using SabberStoneCore.Campaigns;
using RewardTrackDisplayType = Assets.Achievement.RewardTrackType;
using ProgressionRewardTrack = Hearthstone.Progression.RewardTrack;

internal static class NativeCampaignRewardTrack
{
    private const int FirstTrackId = 1_941_000;
    private static int lastTrackId = FirstTrackId - 1;
    private static MethodInfo setPageData;
    private static ManualLogSource log;
    private static ProgressionRewardTrack track;
    private static NativeCampaignProfile owner;
    private static string era;
    private static JournalMetaDataModel journalMeta;
    private static WidgetInstance visiblePage;

    internal static bool Available { get; private set; }

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        var display = typeof(RewardTrackDisplay);
        setPageData = AccessTools.Method(display, "SetPageData", new[] { typeof(int), typeof(WidgetInstance) })
            ?? throw new MissingMethodException(display.Name, "SetPageData");
        var awake = AccessTools.Method(display, "Awake") ?? throw new MissingMethodException(display.Name, "Awake");
        harmony.Patch(awake, transpiler: new HarmonyMethod(typeof(NativeCampaignRewardTrack), nameof(BindDisplayTrack)));
        Patch(display, "InitializePages", nameof(OpenPage));
        Patch(display, "Update", nameof(UpdatePage));
        Patch(display, "SetPageData", nameof(PageChanged), postfix: true);
        Patch(typeof(ProgressionRewardTrack), "SetRewardTrackNodePage", nameof(BindPage));
        Patch(typeof(RewardTrackItemClaimListener), "ClaimReward", nameof(Claim));
        Available = true;

        void Patch(Type type, string target, string hook, bool postfix = false) =>
            NativeCampaignHub.Patch(harmony, type, target, hook, postfix, owner: typeof(NativeCampaignRewardTrack));
    }

    internal static void Open(NativeCampaignProfile profile, string eraId, JournalMetaDataModel meta)
    {
        owner = profile;
        era = eraId;
        journalMeta = meta;
        track = new ProgressionRewardTrack(Global.RewardTrackType.GLOBAL, RewardTrackManager.Get());
        track.TrackDataModel.RewardTrackId = ++lastTrackId;
        track.TrackDataModel.Name = NativeCampaignMenu.EraTitle(era);
        RefreshHeader();
    }

    internal static void Clear()
    {
        track = null;
        owner = null;
        era = null;
        journalMeta = null;
        visiblePage = null;
    }

    private static IEnumerable<CodeInstruction> BindDisplayTrack(IEnumerable<CodeInstruction> instructions)
    {
        var getTrack = AccessTools.Method(typeof(RewardTrackManager), nameof(RewardTrackManager.GetRewardTrack),
            new[] { typeof(RewardTrackDisplayType) });
        var body = instructions.ToArray();
        var call = body.Single(instruction => instruction.Calls(getTrack));
        call.opcode = OpCodes.Call;
        call.operand = AccessTools.Method(typeof(NativeCampaignRewardTrack), nameof(ResolveDisplayTrack));
        return body;
    }

    private static ProgressionRewardTrack ResolveDisplayTrack(RewardTrackManager manager, RewardTrackDisplayType type) =>
        track != null && type == RewardTrackDisplayType.GLOBAL ? track : manager.GetRewardTrack(type);

    private static void RefreshHeader()
    {
        var (scrolls, rewards) = owner.Roadmap(era);
        var model = track.TrackDataModel;
        int level = rewards.Count(reward => reward.Unlocked);
        int previous = level == 0 ? 0 : rewards[level - 1].Scrolls;
        int next = level == rewards.Count ? previous : rewards[level].Scrolls;
        model.Level = level;
        model.TotalXp = scrolls;
        model.Xp = next == previous ? 1 : scrolls - previous;
        model.XpNeeded = Math.Max(1, next - previous);
        model.XpProgress = NativeCampaignText.Local($"Свитки {scrolls}/{next}", $"Scrolls {scrolls}/{next}");
        model.LevelHardCap = model.LevelSoftCap = rewards.Count;
        // The native upper lane is enabled for every campaign profile.
        model.PaidRewardsUnlocked = true;
        model.Unclaimed = rewards.Count(reward => reward.Unlocked && !reward.Claimed);
        string description = NativeCampaignText.Local(
            "Выполняйте задания любым классом и забирайте комплекты за свитки.",
            "Complete quests with any class and claim packs as you earn scrolls.");
        if (rewards.Any(reward => reward.ChooseTheme))
            description += NativeCampaignText.Local(
                " В главах с выбором укажите колоду для тематических комплектов.",
                " In choice chapters, pick a deck for your themed packs.");
        model.ShortDescription = model.LongDescription = description;
        journalMeta.RewardTrackSeasonName = model.Name;
        journalMeta.RewardTrackHasUnclaimed = model.Unclaimed > 0;
        journalMeta.RewardTrackPaidUnlocked = true;
    }

    private static bool OpenPage(RewardTrackDisplay __instance, ProgressionRewardTrack ___m_rewardTrack,
        WidgetInstance ___m_activePageInstance, int ___m_numberOfItemsPerPage)
    {
        if (track == null || !ReferenceEquals(track, ___m_rewardTrack)) return true;
        var rewards = owner.Roadmap(era).Rewards;
        int first = rewards.TakeWhile(reward => reward.Claimed).Count();
        int page = Math.Min(first, rewards.Count - 1) / Math.Max(1, ___m_numberOfItemsPerPage) + 1;
        setPageData.Invoke(__instance, new object[] { page, ___m_activePageInstance });
        return false;
    }

    private static void PageChanged(WidgetInstance __1, ProgressionRewardTrack ___m_rewardTrack)
    {
        if (track != null && ReferenceEquals(track, ___m_rewardTrack)) visiblePage = __1;
    }

    private static bool UpdatePage(ProgressionRewardTrack ___m_rewardTrack, bool ___m_isChangingPage,
        ref bool ___m_fastPagingCountingPages)
    {
        if (track == null || !ReferenceEquals(track, ___m_rewardTrack)) return true;
        // The held-arrow preview reads retail DBF levels. The native arrow release still turns the page.
        if (___m_isChangingPage || InputCollection.GetMouseButtonUp(0)) ___m_fastPagingCountingPages = false;
        return false;
    }

    private static bool BindPage(ProgressionRewardTrack __instance, int __0, int __1)
    {
        if (track == null || !ReferenceEquals(track, __instance)) return true;
        var rewards = owner.Roadmap(era).Rewards;
        int size = Math.Max(1, __1);
        var page = track.PageDataModel;
        page.TotalPages = (rewards.Count + size - 1) / size;
        page.PageNumber = Math.Max(1, Math.Min(__0, page.TotalPages));
        page.ItemsPerPage = size;
        page.InfoText = GameStrings.Format("GLUE_PROGRESSION_REWARD_TRACK_PAGE_NUMBER", page.PageNumber, page.TotalPages);
        int start = (page.PageNumber - 1) * size;
        var nodes = new DataModelList<RewardTrackNodeDataModel>();
        for (int index = start; index < Math.Min(start + size, rewards.Count); ++index)
        {
            var reward = rewards[index];
            bool upperLane = index % 2 != 0;
            var pack = PackReward(index + 1, reward, upperLane);
            nodes.Add(new RewardTrackNodeDataModel
            {
                Level = index + 1,
                CumulativeXpNeeded = reward.Scrolls,
                FreeRewards = upperLane ? EmptyLane() : pack,
                PaidRewards = upperLane ? pack : EmptyLane(),
                PaidPremiumRewards = EmptyLane()
            });
        }
        track.NodesDataModel.Nodes = nodes;
        return false;
    }

    private static RewardTrackNodeRewardsDataModel EmptyLane() => new RewardTrackNodeRewardsDataModel
    {
        Items = new RewardListDataModel()
    };

    private static RewardTrackNodeRewardsDataModel PackReward(int level, CampaignRoadmapReward reward, bool upperLane)
    {
        var booster = new RewardItemDataModel
        {
            ItemType = RewardItemType.BOOSTER,
            ItemId = NativeCampaignScreens.BoosterId(owner.RewardPack(era).ClientBooster),
            Quantity = reward.Packs
        };
        if (!RewardUtils.InitializeRewardItemDataModel(booster, TAG_RARITY.INVALID, TAG_PREMIUM.NORMAL, out string reason))
            throw new InvalidOperationException("Campaign reward booster: " + reason);
        var items = new RewardListDataModel();
        items.Items.Add(booster);
        return new RewardTrackNodeRewardsDataModel
        {
            Level = level,
            RewardTrackId = track.RewardTrackId,
            RewardTrackType = (int)Global.RewardTrackType.GLOBAL,
            PaidType = upperLane ? RewardTrackPaidType.RTPT_PAID : RewardTrackPaidType.RTPT_FREE,
            IsPremium = upperLane,
            Items = items,
            IsClaimed = reward.Claimed,
            IsClaimable = reward.Unlocked && !reward.Claimed,
            Summary = reward.ChooseTheme
                ? NativeCampaignText.ThemeSummary(owner, era, reward) + " · " + reward.Scrolls
                : Summary(reward.Scrolls)
        };
    }

    private static string Summary(int scrolls) => NativeCampaignText.Local($"Отметка свитков · {scrolls}", $"Scroll milestone · {scrolls}");

    private static bool Claim(WidgetTemplate ___m_widget)
    {
        var reward = ___m_widget?.GetDataModel<RewardTrackNodeRewardsDataModel>();
        if (reward == null || reward.RewardTrackId < FirstTrackId || reward.RewardTrackId > lastTrackId) return true;
        if (track == null || reward.RewardTrackId != track.RewardTrackId ||
            !ReferenceEquals(owner, NativeCampaignHub.Profile) || !reward.IsClaimable) return false;
        int level = reward.Level;
        var rewards = owner.Roadmap(era).Rewards;
        if (level < 1 || level > rewards.Count) return false;
        if (rewards[level - 1].ChooseTheme)
        {
            NativeCampaignQuests.ChooseTheme(era, level - 1);
            return false;
        }
        try { owner.ClaimRoadmapReward(era, level - 1); }
        catch (Exception error) when (error is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            log.LogWarning("CAMPAIGN_TRACK claim: " + error);
            NativeCampaignText.Show("TRACK_REWARD_FAILED", NativeCampaignText.Roadmap,
                NativeCampaignText.Local("Не удалось забрать награду.", "The reward could not be claimed."), NativeCampaignText.Back);
            return false;
        }

        MarkClaimed(reward);
        MarkClaimed(track.NodesDataModel, level);
        if (visiblePage != null) MarkClaimed(visiblePage.GetDataModel<RewardTrackNodeListDataModel>(), level);
        RefreshHeader();
        NativeCampaignScreens.PublishBoosters();
        log.LogInfo($"CAMPAIGN_TRACK claimed era={era} level={level}");
        return false;
    }

    private static void MarkClaimed(RewardTrackNodeRewardsDataModel reward)
    {
        if (reward == null) return;
        reward.IsClaimed = true;
        reward.IsClaimable = false;
    }

    private static void MarkClaimed(RewardTrackNodeListDataModel list, int level)
    {
        var node = list?.Nodes?.FirstOrDefault(entry => entry.Level == level);
        if (node == null) return;
        MarkClaimed(node.FreeRewards.RewardTrackId == track.RewardTrackId ? node.FreeRewards : node.PaidRewards);
    }
}
#endif
