using System;
using System.Collections.Generic;
using System.Linq;
using DeepCloneableRandom = SabberStoneCore.Model.Util.DeepCloneableRandom;

namespace SabberStoneCore.Campaigns
{
    // One instance plans a chapter's entire set of sealed packs, including copies already waiting to be opened.
    internal sealed class CampaignPackTheme
    {
        private readonly CampaignRules _rules;
        private readonly CampaignMetaDeck _theme;
        private readonly Dictionary<string, int> _copies;
        private readonly string[][] _targetsByCost;

        internal CampaignPackTheme(CampaignRules origin, CampaignMetaDeck theme, IReadOnlyDictionary<string, int> owned,
            IEnumerable<string> unopened)
        {
            _rules = origin;
            _theme = theme;
            _copies = new Dictionary<string, int>(owned, StringComparer.Ordinal);
            foreach (string id in unopened) Record(id);
            _targetsByCost = origin.RewardPack.Pool.Where(theme.Cards.ContainsKey)
                .GroupBy(id => origin.TryGetCraftCost(id, out int cost) ? cost : int.MaxValue)
                .OrderByDescending(group => group.Key).Select(group => group.ToArray()).ToArray();
        }

        internal void Apply(string[] cards, DeepCloneableRandom random)
        {
            // First keep an era draw. The other four slots favor the direction's most expensive missing copies.
            for (int i = 0; i < cards.Length; i++)
            {
                string target = i == 0 ? null : MissingThemeCard(random);
                cards[i] = target ?? ProtectEraDraw(cards[i], random);
                Record(cards[i]);
            }
        }

        private string MissingThemeCard(DeepCloneableRandom random)
        {
            foreach (var group in _targetsByCost)
            {
                var missing = group.Where(id => _copies.GetValueOrDefault(id) < _theme.Cards[id]).ToArray();
                if (missing.Length != 0) return missing[random.Next(missing.Length)];
            }
            return null;
        }

        private string ProtectEraDraw(string card, DeepCloneableRandom random)
        {
            bool Missing(string id) => _copies.GetValueOrDefault(id) < CampaignRules.DeckCopyLimit(_rules.Cards.FromId(id));
            if (Missing(card)) return card;
            var offer = _rules.RewardPack;
            var missing = offer.ByRarity[_rules.Cards.FromId(card).Rarity].Where(Missing).ToArray();
            if (missing.Length == 0) missing = offer.Pool.Where(Missing).ToArray();
            return missing.Length == 0 ? card : missing[random.Next(missing.Length)];
        }

        private void Record(string id)
        {
            int count = _copies.GetValueOrDefault(id);
            if (count < 2) _copies[id] = count + 1;
        }
    }
}
