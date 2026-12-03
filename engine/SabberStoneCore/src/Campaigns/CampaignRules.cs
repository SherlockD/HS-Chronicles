using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Campaigns
{
    /// <summary>Validated acquisition rules and decks for one version of an era.</summary>
    public sealed class CampaignRules
    {
        private readonly Dictionary<string, Card> _heroes;
        private readonly Dictionary<string, Opponent> _opponents;
        private readonly Dictionary<string, CraftPrice> _craft;
        internal int StartingGold { get; }
        internal int StartingDust { get; }
        internal CampaignRuleRevision Revision { get; }
        internal string Hash => Revision.ProfileHash;
        private readonly Func<string, CampaignRules> previousRevision;

        public CampaignCardCatalog Cards { get; }
        public string EraId { get; }
        public CampaignEraContent Content { get; }
        public string RulesId { get; }
        public int DeckSize { get; }
        public int PackPrice => PackOffers[0].Gold;
        public IReadOnlyList<PackOffer> PackOffers { get; }
        public PackOffer RewardPack { get; }
        public IReadOnlyDictionary<string, int> Starter { get; }
        public IReadOnlyList<string> HeroIds { get; }
        public IReadOnlyList<string> OpponentIds { get; }
        public CampaignLadder LadderOpponents { get; }
        public IReadOnlyList<CampaignMetaDeck> MetaDecks { get; }
        public IReadOnlyList<CampaignEncounter> Encounters { get; }
        private readonly Dictionary<CampaignEncounter, CampaignEncounter> _previousEncounters =
            new Dictionary<CampaignEncounter, CampaignEncounter>();

        private CampaignRules(CampaignEra era, CampaignEraContent content, CampaignCardCatalog cards, XElement root,
            Func<string, CampaignRules> previousRevision)
        {
            Cards = cards;
            EraId = era.Id;
            Content = content;
            RulesId = content.RulesId;
            this.previousRevision = previousRevision;
            if (root == null || root.Name != "CampaignRules" || (string)root.Attribute("schemaVersion") != "1" ||
                (string)root.Attribute("id") != RulesId || root.Elements().Count() != 4)
                throw Invalid("Invalid rules for " + EraId);

            DeckSize = Number(root, "deckSize", 5, 30);
            var heroes = Section(root, "Heroes", content.HeroesId);
            _heroes = new Dictionary<string, Card>(StringComparer.Ordinal);
            foreach (var row in Children(heroes, "Hero"))
            {
                string id = Required(row, "id");
                var card = Cards.FromId(id);
                if (!Cards.IsStartingHero(card) || !Enum.IsDefined(typeof(CardClass), card.Class) ||
                    card.Class == CardClass.NEUTRAL || (int)card.Class == 0 || !_heroes.TryAdd(id, card))
                    throw Invalid("Invalid or repeated hero " + id);
            }
            if (_heroes.Count == 0) throw Invalid("The rules require at least one hero.");
            HeroIds = Array.AsReadOnly(_heroes.Keys.ToArray());

            var starter = ReadCardCounts(Section(root, "Collection", content.CollectionId));
            Starter = new ReadOnlyDictionary<string, int>(starter);
            if (FindDeck(Starter).HeroId == null) throw Invalid("The starter collection cannot build a legal deck.");

            var economy = Section(root, "Economy", content.EconomyId);
            Revision = new CampaignRuleRevision(root);
            if (economy.Elements().Any(row => row.Name != "Pack" && row.Name != "Craft"))
                throw Invalid("Unknown economy entry.");
            StartingGold = Number(economy, "startingGold", 0);
            StartingDust = Number(economy, "startingDust", 0);
            var packRows = economy.Elements("Pack").ToArray();
            if (packRows.Length == 0) throw Invalid("The rules require a pack pool.");
            var packs = new List<PackOffer>(packRows.Length);
            foreach (var row in packRows)
            {
                bool unnamed = packRows.Length == 1 && row.Attribute("id") == null && row.Attribute("name") == null;
                string id = unnamed ? null : CampaignEraCatalog.Identifier(row, "id");
                string name = unnamed ? null : Required(row, "name");
                if (packs.Any(pack => pack.Id == id)) throw Invalid("Repeated pack offer " + id);
                int gold = Number(row, "gold", 1);
                int size = Number(row, "size", 1, 30);
                var pool = Children(row, "Card").Select(card => Required(card, "id")).ToArray();
                if (pool.Length == 0 || pool.Distinct(StringComparer.Ordinal).Count() != pool.Length || pool.Any(card => !CanOwn(card)))
                    throw Invalid("The pack pool contains missing, uncollectible or repeated cards.");
                var binding = content.Packs.SingleOrDefault(pack => pack.OfferId == id);
                if (content.Packs.Count > 0 && binding == null) throw Invalid("Missing pack binding for " + id);
                var offer = new PackOffer(id, name, gold, size, pool.Select(Cards.FromId).ToArray(), binding?.ClientBooster);
                packs.Add(offer);
                if (binding?.Reward == true) RewardPack = offer;
            }
            if (content.Packs.Count > 0 && content.Packs.Count != packs.Count)
                throw Invalid("A pack binding references an unavailable offer in " + RulesId);
            if (content.Packs.Count == 0 && packs.Count == 1) RewardPack = packs[0];
            PackOffers = packs.AsReadOnly();

            _craft = new Dictionary<string, CraftPrice>(StringComparer.Ordinal);
            foreach (var row in economy.Elements("Craft"))
            {
                string id = Required(row, "id");
                int cost = Number(row, "dust", 1);
                int refund = Number(row, "refund", 0, cost - 1);
                if (!IsDeckCard(Cards.FromId(id)) || row.HasElements || !_craft.TryAdd(id, new CraftPrice(cost, refund)))
                    throw Invalid("Invalid or repeated craft rule for " + id);
            }

            if (_craft.Count == 0 || !(_craft.Values.Any(price => price.Cost <= StartingDust) ||
                PackOffers.SelectMany(pack => pack.Pool).Any(id => _craft.TryGetValue(id, out var price) && price.Refund > 0)))
                throw Invalid("The rules give the player no way to afford a craft.");

            _opponents = new Dictionary<string, Opponent>(StringComparer.Ordinal);
            foreach (var row in Children(Section(root, "Opponents", content.OpponentsId), "Opponent"))
            {
                string id = Required(row, "id");
                var deck = ReadCardCounts(row);
                string hero = Required(row, "hero");
                List<Card> cardsInDeck;
                try { cardsInDeck = ResolveDeck(hero, deck); }
                catch (InvalidOperationException error) { throw new InvalidDataException("Invalid deck for opponent " + id, error); }
                if (!_opponents.TryAdd(id, new Opponent(Required(row, "name"), _heroes[hero], cardsInDeck)))
                    throw Invalid("Repeated opponent " + id);
            }
            if (_opponents.Count == 0) throw Invalid("The rules require at least one opponent.");
            OpponentIds = Array.AsReadOnly(_opponents.Keys.ToArray());
            LadderOpponents = CampaignLadder.Load(this, ReadCardCounts);
            var meta = new List<CampaignMetaDeck>();
            if (content.MetaDeckGroup is int group)
            {
                meta.AddRange(LadderOpponents.Decks.Where(deck => deck.Group == group)
                    .Select(deck => new CampaignMetaDeck(deck.Id, deck.Name, deck.Hero.Id, deck.Cards)));
                if (meta.Count == 0) throw Invalid("No ladder decks in shop group " + group);
            }
            foreach (string id in content.MetaDeckIds)
            {
                if (!_opponents.TryGetValue(id, out var opponent) || meta.Any(deck => deck.Id == id))
                    throw Invalid("Unknown or duplicate deck recipe " + id);
                meta.Add(new CampaignMetaDeck(id, opponent.Name, opponent.Hero.Id, opponent.Deck));
            }
            MetaDecks = meta.AsReadOnly();

            Encounters = Array.AsReadOnly(era.Adventures.Where(adventure => content.AdventureIds.Contains(adventure.Id))
                .SelectMany(adventure => adventure.Encounters).ToArray());
            if (Encounters.Select(encounter => encounter.ScenarioId).Distinct().Count() != Encounters.Count)
                throw Invalid("Duplicate encounter scenario in " + EraId);
            foreach (var adventure in Encounters.GroupBy(encounter => encounter.AdventureId))
            {
                CampaignEncounter previous = null;
                foreach (var encounter in adventure)
                {
                    _previousEncounters.Add(encounter, previous);
                    ResolveEncounter(encounter);
                    previous = encounter;
                }
            }
        }

        internal bool CanStartEncounter(CampaignEncounter encounter, Func<CampaignEncounter, bool> hasWon) =>
            encounter != null && _previousEncounters.TryGetValue(encounter, out var previous) &&
            (previous == null || hasWon(previous));

        internal (Card Hero, IReadOnlyList<Card> Deck) ResolveEncounter(CampaignEncounter encounter)
        {
            if (encounter == null || !_previousEncounters.ContainsKey(encounter))
                throw new InvalidOperationException("The encounter is unavailable in " + EraId);
            var hero = Cards.FromId(encounter.HeroId);
            var power = Cards.FromId(encounter.HeroPowerId);
            if (hero?.Type != CardType.HERO || hero.Health <= 0 || HeroIds.Contains(hero.Id) ||
                power?.Type != CardType.HERO_POWER || hero[GameTag.HERO_POWER] != power.AssetId ||
                (power.HideStat ? power.Power?.Trigger == null : power.Power?.PowerTask == null))
                throw Invalid("Invalid boss or hero power for scenario " + encounter.ScenarioId);
            int bossDeckSize = encounter.BossDeckSize ?? DeckSize;
            if (encounter.Deck.Values.Sum(count => (long)count) != bossDeckSize ||
                encounter.Dependencies.Any(id => Cards.FromId(id) == null) ||
                encounter.BossWeaponId != null && Cards.FromId(encounter.BossWeaponId)?.Type != CardType.WEAPON ||
                encounter.PlayerBoard.Count > 7 || encounter.BossBoard.Count > 7 ||
                encounter.PlayerBoard.Concat(encounter.BossBoard).Any(id => Cards.FromId(id)?.Type != CardType.MINION))
                throw Invalid("Incomplete deck or dependencies for scenario " + encounter.ScenarioId);
            var deck = new List<Card>(bossDeckSize);
            foreach (var row in encounter.Deck)
            {
                var card = Cards.FromId(row.Key);
                if (card?.Implemented != true || !(card.Type is CardType.MINION or CardType.SPELL or CardType.WEAPON))
                    throw Invalid("Invalid boss deck card " + row.Key);
                deck.AddRange(Enumerable.Repeat(card, row.Value));
            }
            foreach (var reward in encounter.Rewards)
            {
                var card = Cards.FromId(reward.CardId);
                if (!IsDeckCard(card) || reward.Copies > DeckCopyLimit(card))
                    throw Invalid("Invalid reward " + reward.CardId + " for scenario " + encounter.ScenarioId);
            }
            return (hero, deck.AsReadOnly());
        }

        private static string ResourceName(CampaignEraContent content) => "SabberStoneCore.Resources.CampaignRules." + content.RulesId + ".xml";

        private static bool HasResources(CampaignEraContent content) => content != null &&
            CampaignCardCatalog.IsInstalled(content.CardPoolId) &&
            typeof(CampaignRules).Assembly.GetManifestResourceInfo(ResourceName(content)) != null;

        public static CampaignEraContent ActiveContent(CampaignEra era) =>
            era?.Revisions.LastOrDefault(HasResources) ?? era?.Content;

        public static bool IsInstalled(CampaignEra era) => HasResources(ActiveContent(era));

        public static CampaignRules Load(CampaignEra era, Func<string, CardType, int> resolveClientId)
        {
            if (!IsInstalled(era)) throw Invalid("Campaign rules are unavailable for " + era?.Id);
            var active = ActiveContent(era);
            var revisions = era.Revisions.TakeWhile(content => content != active).Where(HasResources)
                .ToDictionary(content => content.RulesId, content => new Lazy<CampaignRules>(() => LoadContent(content, null)));
            return LoadContent(active, id => revisions.TryGetValue(id, out var previous) ? previous.Value : null);

            CampaignRules LoadContent(CampaignEraContent content, Func<string, CampaignRules> previous)
            {
                using var stream = typeof(CampaignRules).Assembly.GetManifestResourceStream(ResourceName(content));
                return Read(era, CampaignCardCatalog.Load(content.CardPoolId, resolveClientId), stream, previous);
            }
        }

        internal CampaignRules FindRevision(string id)
        {
            if (id == RulesId) return this;
            if (id == null) return null;
            var revision = previousRevision?.Invoke(id);
            return revision?.EraId == EraId && revision.RulesId == id ? revision : null;
        }

        internal CampaignRules SavedRevision(string id, string hash)
        {
            var revision = FindRevision(id);
            return revision?.Revision.Recognizes(hash) == true ? revision : null;
        }

        public bool TryGetCraftCost(string id, out int cost) => TryGetCraftCost(id, out cost, false);

        public bool TryGetCraftCost(string id, out int cost, bool golden)
        {
            bool priced = TryPrice(id, golden, out var price);
            cost = price.Cost;
            return priced;
        }

        public bool TryGetDisenchantValue(string id, out int refund) => TryGetDisenchantValue(id, out refund, false);

        public bool TryGetDisenchantValue(string id, out int refund, bool golden)
        {
            TryPrice(id, golden, out var price);
            refund = price.Refund;
            return refund > 0;
        }

        private bool TryPrice(string id, bool golden, out CraftPrice price)
        {
            price = default;
            if (id == null || !_craft.TryGetValue(id, out price)) return false;
            if (!golden) return true;
            int cost = Cards.FromId(id).Rarity switch
            {
                Rarity.COMMON => 400,
                Rarity.RARE => 800,
                Rarity.EPIC => 1600,
                Rarity.LEGENDARY => 3200,
                _ => 0
            };
            // Campaign crafting refunds half the price. Preserve any era restriction on selling the card.
            price = new CraftPrice(cost, price.Refund == 0 ? 0 : cost / 2);
            return cost > 0;
        }

        public static CampaignRules Read(CampaignEra era, CampaignCardCatalog cards, Stream stream) =>
            Read(era, cards, stream, null);

        public static CampaignRules Read(CampaignEra era, CampaignCardCatalog cards, Stream stream,
            Func<string, CampaignRules> previousRevision)
        {
            if (era == null) throw new ArgumentNullException(nameof(era));
            if (cards == null) throw new ArgumentNullException(nameof(cards));
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = 2 * 1024 * 1024 }))
            {
                var root = XDocument.Load(reader).Root;
                var content = era.Revisions.FirstOrDefault(entry => entry.RulesId == (string)root?.Attribute("id") && entry.CardPoolId == cards.Id);
                if (content == null) throw Invalid("The era has no matching rules revision and card catalog.");
                var earlier = era.Revisions.TakeWhile(entry => entry != content).Select(entry => entry.RulesId).ToArray();
                return new CampaignRules(era, content, cards, root,
                    id => earlier.Contains(id, StringComparer.Ordinal) ? previousRevision?.Invoke(id) : null);
            }
        }

        internal (string HeroId, IReadOnlyDictionary<string, int> Cards) FindDeck(IReadOnlyDictionary<string, int> collection, string heroId = null)
        {
            foreach (string id in heroId == null ? HeroIds : new[] { heroId })
            {
                var hero = Hero(id);
                var deck = new Dictionary<string, int>(StringComparer.Ordinal);
                int remaining = DeckSize;
                var basic = LadderOpponents?.Decks.FirstOrDefault(candidate => candidate.Group == 0 && candidate.Hero.Id == id);
                if (basic != null)
                {
                    foreach (var group in basic.Cards.GroupBy(card => card.Id))
                        if (collection.TryGetValue(group.Key, out int owned) && owned > 0)
                        {
                            int copies = Math.Min(owned, group.Count());
                            deck.Add(group.Key, copies);
                            remaining -= copies;
                        }
                    if (remaining == 0)
                        return (id, new ReadOnlyDictionary<string, int>(deck));
                }
                foreach (var row in collection)
                {
                    var card = Cards.FromId(row.Key);
                    if (!CardClassRules.IsAllowedInDeck(card, hero.Class)) continue;
                    deck.TryGetValue(card.Id, out int included);
                    int copies = Math.Min(remaining, Math.Min(row.Value, DeckCopyLimit(card)) - included);
                    if (copies <= 0) continue;
                    deck[card.Id] = included + copies;
                    remaining -= copies;
                    if (remaining == 0)
                        return (id, new ReadOnlyDictionary<string, int>(deck));
                }
            }
            return (null, null);
        }

        internal bool CanOwn(string id) => IsDeckCard(Cards.FromId(id));
        internal Card Hero(string id) => id != null && _heroes.TryGetValue(id, out var hero)
            ? hero : throw new InvalidOperationException("Hero is unavailable in this era: " + id);
        internal Opponent OpponentById(string id) => id != null && _opponents.TryGetValue(id, out var opponent)
            ? opponent : throw new InvalidOperationException("Opponent is unavailable in this era: " + id);
        internal CraftPrice Price(string id, bool golden) => TryPrice(id, golden, out var price)
            ? price : throw new InvalidOperationException("Crafting is unavailable for " + id);

        internal List<Card> ResolveDeck(string heroId, IReadOnlyDictionary<string, int> rows, bool requireComplete = true)
        {
            if (rows == null) throw new ArgumentNullException(nameof(rows));
            Card hero = Hero(heroId);
            var deck = new List<Card>(DeckSize);
            foreach (var row in rows)
            {
                var card = Cards.FromId(row.Key);
                if (!IsDeckCard(card) || !CardClassRules.IsAllowedInDeck(card, hero.Class) ||
                    row.Value <= 0 || row.Value > DeckCopyLimit(card) || row.Value > DeckSize - deck.Count)
                    throw new InvalidOperationException("Card or copy count is illegal for this deck: " + row.Key);
                for (int copy = 0; copy < row.Value; copy++) deck.Add(card);
            }
            if (requireComplete && deck.Count != DeckSize) throw new InvalidOperationException("The deck must have exactly " + DeckSize + " cards.");
            return deck;
        }

        private static bool IsDeckCard(Card card) => card?.Collectible == true &&
            (card.Type == CardType.MINION || card.Type == CardType.SPELL || card.Type == CardType.WEAPON);

        internal static int DeckCopyLimit(Card card) => card.Rarity == Rarity.LEGENDARY ? 1 : 2;

        private Dictionary<string, int> ReadCardCounts(XElement element)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var row in Children(element, "Card"))
            {
                string id = Required(row, "id");
                if (!CanOwn(id) || !counts.TryAdd(id, Number(row, "count", 1, 30)))
                    throw Invalid("Invalid or repeated card " + id);
            }
            return counts;
        }

        private static XElement Section(XElement root, string name, string expectedId)
        {
            var rows = root.Elements(name).ToArray();
            if (rows.Length != 1 || (string)rows[0].Attribute("id") != expectedId)
                throw Invalid("Missing or repeated rules section " + name + " for " + expectedId);
            return rows[0];
        }

        private static IEnumerable<XElement> Children(XElement root, string name)
        {
            if (root.Elements().Any(row => row.Name != name)) throw Invalid("Expected only " + name + " entries in " + root.Name);
            return root.Elements(name);
        }

        internal static string Required(XElement row, string name)
        {
            string value = (string)row.Attribute(name);
            return string.IsNullOrWhiteSpace(value) ? throw Invalid("Missing " + name + " on " + row.Name) : value;
        }

        internal static int Number(XElement row, string name, int min, int max = int.MaxValue)
        {
            if (!int.TryParse(Required(row, name), NumberStyles.None, CultureInfo.InvariantCulture, out int value) || value < min || value > max)
                throw Invalid("Invalid " + name + " on " + row.Name);
            return value;
        }

        private static InvalidDataException Invalid(string message) => new InvalidDataException(message);

        public sealed class PackOffer
        {
            public string Id { get; }
            public string Name { get; }
            public string ClientBooster { get; }
            public int Gold { get; }
            internal int Size { get; }
            internal IReadOnlyList<string> Pool { get; }
            internal IReadOnlyDictionary<Rarity, string[]> ByRarity { get; }
            internal bool HasNormalRarities => Size > 1 && ByRarity.ContainsKey(Rarity.COMMON)
                && ByRarity.ContainsKey(Rarity.RARE) && ByRarity.ContainsKey(Rarity.EPIC) && ByRarity.ContainsKey(Rarity.LEGENDARY);

            internal PackOffer(string id, string name, int gold, int size, Card[] pool, string clientBooster)
            {
                Id = id;
                Name = name;
                ClientBooster = clientBooster;
                Gold = gold;
                Size = size;
                Pool = Array.AsReadOnly(pool.Select(card => card.Id).ToArray());
                ByRarity = pool.GroupBy(card => card.Rarity)
                    .ToDictionary(group => group.Key, group => group.Select(card => card.Id).ToArray());
            }
        }

        internal sealed class Opponent
        {
            internal string Name { get; }
            internal Card Hero { get; }
            internal IReadOnlyList<Card> Deck { get; }

            internal Opponent(string name, Card hero, List<Card> deck)
            {
                Name = name;
                Hero = hero;
                Deck = deck.AsReadOnly();
            }
        }

        internal readonly struct CraftPrice
        {
            internal int Cost { get; }
            internal int Refund { get; }

            internal CraftPrice(int cost, int refund)
            {
                Cost = cost;
                Refund = refund;
            }
        }
    }
}
