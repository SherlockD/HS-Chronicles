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
        public bool ChooseTheme { get; }
        public string ClaimedTheme { get; }
        public bool Unlocked { get; }
        public bool Claimed { get; }

        internal CampaignRoadmapReward(int scrolls, int packs, bool chooseTheme, string claimedTheme, bool unlocked, bool claimed)
        {
            Scrolls = scrolls;
            Packs = packs;
            ChooseTheme = chooseTheme;
            ClaimedTheme = claimedTheme;
            Unlocked = unlocked;
            Claimed = claimed;
        }
    }

    internal readonly struct CampaignRoadmap
    {
        internal const int ScrollScale = 10;
        private const int FirstChapter = 2, SecondChapter = 3;
        private static readonly int[] Thresholds = { 2, 4, 8, 15, 25, 40, 60, 85, 110 };
        private static readonly int[] Packs = { 1, 1, 2, 2, 3, 3, 4, 4, 5, 6, 3 };

        internal int Scrolls { get; }
        private int Claimed { get; }
        private readonly string _firstTheme, _secondTheme;

        internal CampaignRoadmap(int scrolls, int claimed = 0, string firstTheme = null, string secondTheme = null)
        {
            Scrolls = scrolls;
            Claimed = claimed;
            _firstTheme = firstTheme;
            _secondTheme = secondTheme;
        }

        internal CampaignRoadmap Add(int scrolls) => new CampaignRoadmap(checked(Scrolls + scrolls), Claimed, _firstTheme, _secondTheme);

        internal CampaignRoadmapReward[] Rewards(CampaignEraContent content)
        {
            var milestones = Thresholds.Select(threshold => threshold * ScrollScale)
                .Append(ClassicMissions.ScrollLimit(content, includeAdventure: false));
            if (content.HasAdventureMissions) milestones = milestones.Append(ClassicMissions.ScrollLimit(content));
            var thresholds = milestones.ToArray();
            var rewards = new CampaignRoadmapReward[thresholds.Length];
            for (int i = 0; i < thresholds.Length; i++)
            {
                bool claimed = (Claimed & (1 << i)) != 0;
                string theme = i == FirstChapter ? _firstTheme : i == SecondChapter ? _secondTheme : null;
                // Claimed chapters in older profiles paid ordinary packs and retain their original quantities.
                bool chooseTheme = claimed ? theme != null : (i == FirstChapter || i == SecondChapter) &&
                    (content.MetaDeckGroup.HasValue || content.MetaDeckIds.Count > 0);
                rewards[i] = new CampaignRoadmapReward(thresholds[i], chooseTheme ? 5 : Packs[i], chooseTheme,
                    theme, Scrolls >= thresholds[i], claimed);
            }
            return rewards;
        }

        internal CampaignRoadmap Claim(int level, string theme = null) => new CampaignRoadmap(Scrolls, Claimed | (1 << level),
            level == FirstChapter ? theme : _firstTheme, level == SecondChapter ? theme : _secondTheme);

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
            new XAttribute("scrolls", Scrolls / ScrollScale), new XAttribute("claimed", Claimed),
            _firstTheme == null ? null : new XAttribute("firstTheme", _firstTheme),
            _secondTheme == null ? null : new XAttribute("secondTheme", _secondTheme));

        internal static CampaignRoadmap Read(CampaignEraContent content, XElement row)
        {
            int storedScrolls = CampaignRules.Number(row, "scrolls", 1, ClassicMissions.ScrollLimit(content) / ScrollScale);
            int levels = Thresholds.Length + (content.HasAdventureMissions ? 2 : 1);
            int claimed = CampaignRules.Number(row, "claimed", 0, (1 << levels) - 1);
            string ReadTheme(string name, int level)
            {
                if (row.Attribute(name) == null) return null;
                if ((claimed & (1 << level)) == 0) throw new InvalidDataException("An unclaimed chapter has a deck theme.");
                return CampaignEraCatalog.Identifier(row, name);
            }
            var track = new CampaignRoadmap(storedScrolls * ScrollScale, claimed,
                ReadTheme("firstTheme", FirstChapter), ReadTheme("secondTheme", SecondChapter));
            if (track.Rewards(content).Any(reward => reward.Claimed && !reward.Unlocked))
                throw new InvalidDataException("A locked campaign reward was claimed.");
            return track;
        }
    }
}
