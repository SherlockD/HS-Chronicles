using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace SabberStoneCore.Campaigns
{
    public readonly struct CampaignRoadmapReward
    {
        public int Scrolls { get; }
        public int Packs { get; }
        public bool Unlocked { get; }
        public bool Claimed { get; }

        internal CampaignRoadmapReward(int scrolls, int packs, bool unlocked, bool claimed)
        {
            Scrolls = scrolls;
            Packs = packs;
            Unlocked = unlocked;
            Claimed = claimed;
        }
    }

    internal readonly struct CampaignRoadmap
    {
        internal const int ScrollScale = 10;
        private static readonly int[] Thresholds = { 2, 4, 8, 15, 25, 40, 60, 85, 110 };
        private static readonly int[] Packs = { 1, 1, 2, 2, 3, 3, 4, 4, 5, 6 };

        internal int Scrolls { get; }
        private int Claimed { get; }

        internal CampaignRoadmap(int scrolls, int claimed = 0)
        {
            Scrolls = scrolls;
            Claimed = claimed;
        }

        internal CampaignRoadmap Add(int scrolls) => new CampaignRoadmap(checked(Scrolls + scrolls), Claimed);

        internal CampaignRoadmapReward[] Rewards(CampaignEraContent content)
        {
            var thresholds = Thresholds.Select(threshold => threshold * ScrollScale)
                .Append(ClassicMissions.ScrollLimit(content)).ToArray();
            var rewards = new CampaignRoadmapReward[thresholds.Length];
            for (int i = 0; i < thresholds.Length; i++)
                rewards[i] = new CampaignRoadmapReward(thresholds[i], Packs[i], Scrolls >= thresholds[i], (Claimed & (1 << i)) != 0);
            return rewards;
        }

        internal CampaignRoadmap Claim(int level) => new CampaignRoadmap(Scrolls, Claimed | (1 << level));

        internal static CampaignRoadmap FromPackMissions(CampaignEraContent content, int scrolls)
        {
            // Earlier saves already received packs for these completed missions.
            var track = new CampaignRoadmap(scrolls);
            var rewards = track.Rewards(content);
            for (int i = 0; i < rewards.Length && rewards[i].Unlocked; i++) track = track.Claim(i);
            return track;
        }

        // The save format uses the original scroll units so existing balances and claims can be read directly.
        internal XElement Write(string era) => new XElement("Era", new XAttribute("id", era),
            new XAttribute("scrolls", Scrolls / ScrollScale), new XAttribute("claimed", Claimed));

        internal static CampaignRoadmap Read(CampaignEraContent content, XElement row)
        {
            int storedScrolls = CampaignRules.Number(row, "scrolls", 1, ClassicMissions.ScrollLimit(content) / ScrollScale);
            var track = new CampaignRoadmap(storedScrolls * ScrollScale,
                CampaignRules.Number(row, "claimed", 0, (1 << Packs.Length) - 1));
            if (track.Rewards(content).Any(reward => reward.Claimed && !reward.Unlocked))
                throw new InvalidDataException("A locked campaign reward was claimed.");
            return track;
        }
    }
}
