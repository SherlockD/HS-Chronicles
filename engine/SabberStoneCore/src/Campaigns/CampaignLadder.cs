
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using SabberStoneCore.Model;

namespace SabberStoneCore.Campaigns
{
    public enum CampaignDeckPlan
    {
        Tempo, Zoo, FaceHunter, BeastHunter, Ramp, Token, Shaman, Warrior, Shockadin,
        Miracle, Handlock, Freeze, Backspace, Paladin, Priest, Murloc
    }

    public sealed class CampaignMetaDeck
    {
        public string Id { get; }
        public string Name { get; }
        public string HeroId { get; }
        public IReadOnlyDictionary<string, int> Cards { get; }

        internal CampaignMetaDeck(string id, string name, string heroId, IReadOnlyList<Card> cards)
        {
            Id = id;
            Name = name;
            HeroId = heroId;
            Cards = new System.Collections.ObjectModel.ReadOnlyDictionary<string, int>(
                cards.GroupBy(card => card.Id, StringComparer.Ordinal).ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal));
        }

        public IReadOnlyDictionary<string, int> OwnedCopies(IReadOnlyDictionary<string, int> collection) =>
            Cards.Where(row => collection.TryGetValue(row.Key, out int count) && count > 0)
                .ToDictionary(row => row.Key, row => Math.Min(row.Value, collection[row.Key]), StringComparer.Ordinal);
    }

    public sealed class CampaignLadderDeck
    {
        public string Id { get; }
        public string Name { get; }
        public Card Hero { get; }
        public IReadOnlyList<Card> Cards { get; }
        public CampaignDeckPlan Plan { get; }
        public int Group { get; }
        public int FirstStar { get; }
        public double Strength { get; }
        internal double Weight { get; }
        internal CampaignDeckStrategy Strategy { get; }

        internal CampaignLadderDeck(string id, string name, Card hero, List<Card> cards, CampaignDeckPlan plan, CampaignDeckStrategy strategy,
            int group, int firstStar, double strength, double weight)
        {
            Id = id;
            Name = name;
            Hero = hero;
            Cards = cards.AsReadOnly();
            Plan = plan;
            Strategy = strategy;
            Group = group;
            FirstStar = firstStar;
            Strength = strength;
            Weight = weight;
        }
    }

    public sealed class CampaignLadder
    {
        private const int GroupCount = 4;
        private static readonly int[] Stars = { 0, 15, 30, 45, 59, 60, 75, 87, 90, 105, 120, 135, 150 };
        private static readonly int[,] Weights =
        {
            { 95,  5,  0,  0 }, { 80, 20,  0,  0 },
            { 60, 40,  0,  0 }, { 30, 70,  0,  0 }, { 15, 85,  0,  0 },
            { 15, 65, 17,  3 }, {  5, 55, 30, 10 }, {  2, 43, 39, 16 },
            {  0, 40, 42, 18 }, {  0, 25, 50, 25 },
            {  0, 15, 47, 38 }, {  0, 10, 45, 45 }, {  0,  5, 30, 65 }
        };

        public IReadOnlyList<CampaignLadderDeck> Decks { get; }

        private CampaignLadder(CampaignLadderDeck[] decks) => Decks = Array.AsReadOnly(decks);

        internal static CampaignLadder Load(CampaignRules rules, Func<XElement, Dictionary<string, int>> readDeck)
        {
            if (rules.Content.LadderId == null) return null;
            string resource = "SabberStoneCore.Resources.CampaignLadder." + rules.Content.LadderId + ".xml";
            using var stream = typeof(CampaignLadder).Assembly.GetManifestResourceStream(resource);
            if (stream == null) throw new InvalidDataException("Missing ladder catalog " + rules.Content.LadderId);
            using var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = 128 * 1024
            });
            var root = XDocument.Load(reader).Root;
            if (root?.Name != "CampaignLadder" || (string)root.Attribute("schemaVersion") != "1" ||
                root.Elements().Any(row => row.Name != "Deck"))
                throw new InvalidDataException("Invalid campaign ladder catalog.");

            var ids = new HashSet<string>(StringComparer.Ordinal);
            var decks = new List<CampaignLadderDeck>();
            foreach (var row in root.Elements())
            {
                string id = CampaignEraCatalog.Identifier(row, "id");
                string hero = CampaignRules.Required(row, "hero");
                int group = CampaignRules.Number(row, "group", 0, GroupCount - 2);
                int firstStar = CampaignRules.Number(row, "firstStar", 0, LadderRules.LegendIndex);
                if (!ids.Add(id) ||
                    !Enum.TryParse(CampaignRules.Required(row, "plan"), out CampaignDeckPlan plan) ||
                    !Enum.IsDefined(typeof(CampaignDeckPlan), plan) ||
                    !double.TryParse(CampaignRules.Required(row, "strength"), NumberStyles.AllowDecimalPoint,
                        CultureInfo.InvariantCulture, out double strength) || strength < 0 || strength > 1)
                    throw new InvalidDataException("Invalid campaign ladder deck " + id);
                string weightValue = (string)row.Attribute("weight") ?? "1";
                if (!double.TryParse(weightValue, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double weight) ||
                    weight <= 0 || weight > 1)
                    throw new InvalidDataException("Invalid campaign ladder deck weight " + id);
                try
                {
                    var cards = rules.ResolveDeck(hero, readDeck(row));
                    decks.Add(new CampaignLadderDeck(id, CampaignRules.Required(row, "name"), rules.Hero(hero),
                        cards, plan, CampaignDeckStrategy.Load(row, plan, cards), group, firstStar, strength, weight));
                }
                catch (InvalidOperationException error)
                {
                    throw new InvalidDataException("Invalid campaign ladder deck " + id, error);
                }
            }
            for (int group = 0; group < GroupCount - 1; group++)
            {
                int first = Enumerable.Range(0, Stars.Length).First(index => Weights[index, group] > 0);
                if (decks.Where(deck => deck.Group == group && deck.FirstStar <= Stars[first])
                    .Select(deck => deck.Plan).Distinct().Count() < (group == 2 ? 5 : 1))
                    throw new InvalidDataException("Campaign ladder group has no deck at its first eligible rank: " + group);
            }
            return new CampaignLadder(decks.ToArray());
        }

        public static double[] Distribution(int stars)
        {
            if (stars < 0 || stars > LadderRules.LegendIndex) throw new ArgumentOutOfRangeException(nameof(stars));
            int upper = Array.FindIndex(Stars, star => star >= stars);
            int lower = Math.Max(0, upper - 1);
            double progress = upper == lower ? 0 : (double)(stars - Stars[lower]) / (Stars[upper] - Stars[lower]);
            var result = new double[GroupCount];
            for (int group = 0; group < GroupCount; group++)
                result[group] = (Weights[lower, group] + progress * (Weights[upper, group] - Weights[lower, group])) / 100;
            return result;
        }

        public CampaignLadderDeck Pick(int stars, int seed)
        {
            var random = new Random(unchecked(seed ^ 0x5a26aa19));
            var distribution = Distribution(stars);
            double draw = random.NextDouble();
            int group = 0;
            while (group < GroupCount - 1 && (draw -= distribution[group]) >= 0) group++;
            var pool = Eligible(stars, group).GroupBy(deck => deck.Plan)
                .Select(variants => variants.ToArray()).ToArray();
            var weights = pool.Select(variants => variants.Average(deck => DeckWeight(deck, group, stars))).ToArray();
            draw = random.NextDouble() * weights.Sum();
            int archetype = 0;
            while (archetype < pool.Length - 1 && (draw -= weights[archetype]) >= 0) archetype++;
            var chosen = pool[archetype];
            draw = random.NextDouble() * chosen.Sum(deck => DeckWeight(deck, group, stars));
            foreach (var deck in chosen)
                if ((draw -= DeckWeight(deck, group, stars)) < 0) return deck;
            return chosen[chosen.Length - 1];
        }

        private IEnumerable<CampaignLadderDeck> Eligible(int stars, int group)
        {
            var decks = Decks.Where(deck => deck.FirstStar <= stars && deck.Group == Math.Min(group, 2));
            if (group < 2) return decks;
            var leaders = decks.OrderByDescending(deck => deck.Strength).ThenBy(deck => deck.Id, StringComparer.Ordinal)
                .GroupBy(deck => deck.Plan).Take(4).Select(variants => variants.First()).ToArray();
            return group == 3 ? leaders : decks.Except(leaders);
        }

        private static double DeckWeight(CampaignLadderDeck deck, int group, int stars)
        {
            // Early budget opponents skew toward the lower-scoring lists. As ranks rise, the draw
            // increasingly favors lists that scored well against the shared reference field.
            double emphasis = group switch
            {
                0 => (stars - 30) * .06,
                1 => (stars - 85) * .30,
                2 => 3 + (stars - 60) * .48,
                _ => 4 + (stars - 60) * .20
            };
            return deck.Weight * Math.Exp(emphasis * (deck.Strength - .5));
        }
    }
}
