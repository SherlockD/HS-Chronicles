using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Campaigns
{
    public sealed partial class CampaignRun
    {
        private readonly HashSet<(string Adventure, int FirstScenario)> _paidWings = new();

        private bool OwnsWing(CampaignEncounter encounter) =>
            encounter.WingGold == 0 || _paidWings.Contains((encounter.AdventureId, encounter.WingFirstScenario));

        private bool TryGetRewardPrice(string id, bool golden, out CampaignRules.CraftPrice price)
        {
            price = default;
            if (!golden || id == null || _rules.Cards.FromId(id) is not { } card) return false;
            foreach (var win in _adventureWins)
            {
                var adventure = _eras.FindAdventure(win.AdventureId);
                if (!adventure.GoldenRewards || !adventure.Encounters.Any(e => e.ScenarioId == win.ScenarioId &&
                    e.Rewards.Any(reward => reward.CardId == id))) continue;
                int refund = card.Rarity switch { Rarity.COMMON => 50, Rarity.RARE => 100, Rarity.EPIC => 400,
                    Rarity.LEGENDARY => 1600, _ => 0 };
                price = new CampaignRules.CraftPrice(CampaignRules.GoldenCraftCost(card.Rarity), refund);
                return price.Cost > 0;
            }
            return false;
        }

        public bool TryGetCraftCost(string id, out int cost, bool golden = false)
        {
            lock (_gate)
            {
                if (Rules.TryGetCraftCost(id, out cost, golden)) return true;
                if (!TryGetRewardPrice(id, golden, out var price)) return false;
                cost = price.Cost;
                return true;
            }
        }

        public bool TryGetDisenchantValue(string id, out int refund, bool golden = false)
        {
            lock (_gate)
            {
                if (Rules.TryGetDisenchantValue(id, out refund, golden)) return true;
                if (!TryGetRewardPrice(id, golden, out var price)) return false;
                refund = price.Refund;
                return true;
            }
        }

        public bool CanBuyWing(CampaignEncounter encounter)
        {
            lock (_gate) return _rules.HasEncounter(encounter) && !OwnsWing(encounter) &&
                _match == null && _gold >= encounter.WingGold && (encounter.PreviousPaidWing == 0 ||
                _paidWings.Contains((encounter.AdventureId, encounter.PreviousPaidWing)));
        }

        public void BuyWing(CampaignEncounter encounter, Action<CampaignRun> commit = null)
        {
            lock (_gate)
            {
                if (!CanBuyWing(encounter)) throw new InvalidOperationException("The adventure wing cannot be purchased.");
                var key = (encounter.AdventureId, encounter.WingFirstScenario);
                _paidWings.Add(key);
                _gold -= encounter.WingGold;
                try { commit?.Invoke(this); }
                catch
                {
                    _gold += encounter.WingGold;
                    _paidWings.Remove(key);
                    throw;
                }
            }
        }

        private bool MeetsEncounterRequirements(string era, CampaignEncounter encounter) => OwnsWing(encounter) &&
            (encounter.RequiredScenario == 0 || _adventureWins.Contains((era, encounter.AdventureId, encounter.RequiredScenario)));

        private XElement WritePaidWings() => _paidWings.Count == 0 ? null : new XElement("AdventureWings",
            _paidWings.OrderBy(row => row.Adventure, StringComparer.Ordinal).ThenBy(row => row.FirstScenario)
                .Select(row => new XElement("Wing", new XAttribute("adventure", row.Adventure), new XAttribute("first", row.FirstScenario))));

        private void ReadPaidWings(XElement section)
        {
            if (section == null) return;
            foreach (var row in section.Elements())
            {
                var adventure = _eras.FindAdventure(CampaignRules.Required(row, "adventure"));
                int first = CampaignRules.Number(row, "first", 1);
                var wing = adventure?.Encounters.FirstOrDefault(e => e.ScenarioId == first && e.WingFirstScenario == first);
                if (row.Name != "Wing" || row.HasElements || wing == null || wing.WingGold == 0 ||
                    !IsCurrentOrEarlierEra(adventure.EraId) || !_paidWings.Add((adventure.Id, first)))
                    throw new InvalidDataException("Invalid adventure wing purchase.");
            }
            foreach (var key in _paidWings)
            {
                var first = _eras.FindAdventure(key.Adventure).Encounters.First(e => e.ScenarioId == key.FirstScenario);
                if (first.PreviousPaidWing != 0 && !_paidWings.Contains((key.Adventure, first.PreviousPaidWing)))
                    throw new InvalidDataException("Missing earlier adventure wing purchase.");
            }
        }
    }
}
