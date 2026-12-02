using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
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
        internal string Hash { get; }

        public CampaignCardCatalog Cards { get; }
        public string EraId { get; }
        public string RulesId { get; }
        public int DeckSize { get; }
        public int PackPrice => PackOffers[0].Gold;
        public IReadOnlyList<PackOffer> PackOffers { get; }
        public IReadOnlyDictionary<string, int> Starter { get; }
        public IReadOnlyList<string> HeroIds { get; }
        public IReadOnlyList<string> OpponentIds { get; }
        public CampaignLadder LadderOpponents { get; }
        public IReadOnlyList<CampaignMetaDeck> MetaDecks { get; }
        public IReadOnlyList<CampaignEncounter> Encounters { get; }
        private readonly Dictionary<CampaignEncounter, CampaignEncounter> _previousEncounters =
            new Dictionary<CampaignEncounter, CampaignEncounter>();

        private CampaignRules(CampaignEra era, CampaignCardCatalog cards, XElement root)
        {
            Cards = cards;
            EraId = era.Id;
            RulesId = era.Content.RulesId;
            if (root == null || root.Name != "CampaignRules" || (string)root.Attribute("schemaVersion") != "1" ||
                (string)root.Attribute("id") != RulesId || root.Elements().Count() != 4)
                throw Invalid("Invalid rules for " + EraId);

            using (var sha = SHA256.Create())
                Hash = Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(root.ToString(SaveOptions.DisableFormatting))));
            DeckSize = Number(root, "deckSize", 5, 30);
            var heroes = Section(root, "Heroes", era.Content.HeroesId);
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

            var starter = ReadCardCounts(Section(root, "Collection", era.Content.CollectionId));
            Starter = new ReadOnlyDictionary<string, int>(starter);
            if (FindDeck(Starter).HeroId == null) throw Invalid("The starter collection cannot build a legal deck.");

            var economy = Section(root, "Economy", era.Content.EconomyId);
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
                packs.Add(new PackOffer(id, name, gold, size, pool.Select(Cards.FromId).ToArray()));
            }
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
            foreach (var row in Children(Section(root, "Opponents", era.Content.OpponentsId), "Opponent"))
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
            var meta = LadderOpponents?.Decks.Where(deck => deck.Group == 2)
                .Select(deck => new CampaignMetaDeck(deck.Id, deck.Name, deck.Hero.Id, deck.Cards));
            if (meta == null)
            {
                string[] ids = EraId switch
                {
                    "curse-of-naxxramas" => new[] { "deathrattle-hunter", "secret-mage" },
                    "goblins-vs-gnomes" => new[] { "gvg-mech-mage", "gvg-recruit-paladin" },
                    _ => Array.Empty<string>()
                };
                meta = ids.Where(_opponents.ContainsKey).Select(id =>
                {
                    var opponent = _opponents[id];
                    return new CampaignMetaDeck(id, opponent.Name, opponent.Hero.Id, opponent.Deck);
                });
            }
            MetaDecks = Array.AsReadOnly(meta.ToArray());

            Encounters = Array.AsReadOnly(era.Adventures.Where(adventure => era.Content.AdventureIds.Contains(adventure.Id))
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

        private static string ResourceName(CampaignEra era) => "SabberStoneCore.Resources.CampaignRules." + era.Content.RulesId + ".xml";

        public static bool IsInstalled(CampaignEra era) => era?.Content != null &&
            CampaignCardCatalog.IsInstalled(era.Content.CardPoolId) &&
            typeof(CampaignRules).Assembly.GetManifestResourceInfo(ResourceName(era)) != null;

        public static CampaignRules Load(CampaignEra era, Func<string, CardType, int> resolveClientId)
        {
            if (!IsInstalled(era)) throw Invalid("Campaign rules are unavailable for " + era?.Id);
            using var stream = typeof(CampaignRules).Assembly.GetManifestResourceStream(ResourceName(era));
            return Read(era, CampaignCardCatalog.Load(era.Content.CardPoolId, resolveClientId), stream);
        }

        public bool TryGetCraftCost(string id, out int cost)
        {
            if (id != null && _craft.TryGetValue(id, out var price))
            {
                cost = price.Cost;
                return true;
            }
            cost = 0;
            return false;
        }

        public bool TryGetDisenchantValue(string id, out int refund)
        {
            refund = id != null && _craft.TryGetValue(id, out var price) ? price.Refund : 0;
            return refund > 0;
        }

        public static CampaignRules Read(CampaignEra era, CampaignCardCatalog cards, Stream stream)
        {
            if (era == null) throw new ArgumentNullException(nameof(era));
            if (cards == null) throw new ArgumentNullException(nameof(cards));
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (era.Content == null || era.Content.CardPoolId != cards.Id)
                throw Invalid("The era has no matching card catalog.");
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = 2 * 1024 * 1024 }))
                return new CampaignRules(era, cards, XDocument.Load(reader).Root);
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
        internal CraftPrice Price(string id) => id != null && _craft.TryGetValue(id, out var price)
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

        private static int DeckCopyLimit(Card card) => card.Rarity == Rarity.LEGENDARY ? 1 : 2;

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
            public int Gold { get; }
            internal int Size { get; }
            internal IReadOnlyList<string> Pool { get; }
            internal IReadOnlyDictionary<Rarity, string[]> ByRarity { get; }
            internal bool HasNormalRarities => Size > 1 && ByRarity.ContainsKey(Rarity.COMMON)
                && ByRarity.ContainsKey(Rarity.RARE) && ByRarity.ContainsKey(Rarity.EPIC) && ByRarity.ContainsKey(Rarity.LEGENDARY);

            internal PackOffer(string id, string name, int gold, int size, Card[] pool)
            {
                Id = id;
                Name = name;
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
