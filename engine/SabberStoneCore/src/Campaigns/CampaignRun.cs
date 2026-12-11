using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Campaigns
{
    /// <summary>Local profile progress and match entry points for an era with a validated rules bundle.</summary>
    public sealed partial class CampaignRun
    {
        public const int MaxPackPurchase = 50;
        public const int MetaDeckPrice = 100;

        private readonly object _gate = new object();
        private readonly CampaignEraCatalog _eras;
        private readonly int _seed;
        private readonly HashSet<string> _legendEras = new HashSet<string>(StringComparer.Ordinal);
        private readonly HashSet<(string EraId, string AdventureId, int ScenarioId)> _adventureWins =
            new HashSet<(string, string, int)>();
        private Dictionary<string, int> _owned;
        // _owned counts every playable copy. _golden is the subset with golden presentation.
        private readonly Dictionary<string, int> _golden = new Dictionary<string, int>(StringComparer.Ordinal);
        private HashSet<string> _newCards = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<SealedPack> _packs = new Queue<SealedPack>();
        private readonly Dictionary<string, PackOdds> _packOdds = new Dictionary<string, PackOdds>(StringComparer.Ordinal);
        private readonly Dictionary<string, CampaignRoadmap> _roadmaps = new Dictionary<string, CampaignRoadmap>(StringComparer.Ordinal);
        private int _gold;
        private int _dust;
        private int _packSequence;
        private CampaignRules _rules;
        private LadderPosition _ladder = LadderRules.Fresh();
        private Game _match;
        private CampaignEncounter _encounter;
        private CampaignLadderDeck _rankedOpponent;
        private ClassicMissions _missions = new ClassicMissions();

        public CampaignLadderDeck RankedOpponent { get { lock (_gate) return _rankedOpponent; } }
        public CampaignRules Rules { get { lock (_gate) return _rules; } }
        public int Gold { get { lock (_gate) return _gold; } }
        public int Dust { get { lock (_gate) return _dust; } }
        public int UnopenedPacks { get { lock (_gate) return _packs.Count; } }
        public IReadOnlyList<(string EraId, string OfferId)> SealedPacks
        {
            get { lock (_gate) return _packs.Select(pack => (pack.EraId, pack.OfferId)).ToArray(); }
        }
        public IReadOnlyList<string> SealedBoosters
        {
            get { lock (_gate) return _packs.Select(pack => pack.ClientBooster).ToArray(); }
        }
        public bool HasMissions { get { lock (_gate) return _rules.Content.HasMissions; } }
        public IReadOnlyList<CampaignMissionProgress> Missions
        {
            get { lock (_gate) return _rules.Content.HasMissions ? _missions.View(_rules.Content) : Array.Empty<CampaignMissionProgress>(); }
        }

        public IReadOnlyList<CampaignMissionProgress> ActiveMissions(CardClass defaultHero = CardClass.INVALID, CardClass? arenaHero = null)
        {
            lock (_gate)
                return _rules.Content.HasMissions
                    ? _missions.ActiveView(_rules.Content)
                    : Array.Empty<CampaignMissionProgress>();
        }

        public IReadOnlyList<string> NewCards { get { lock (_gate) return _newCards.ToArray(); } }

        private CampaignEraContent MissionContent(string eraId)
        {
            if (eraId == _rules.EraId) return _rules.Content;
            return CampaignRules.ActiveContent(_eras.Find(eraId));
        }

        public (int Scrolls, IReadOnlyList<CampaignRoadmapReward> Rewards) Roadmap(string era)
        {
            lock (_gate)
            {
                var content = MissionContent(era);
                if (content?.HasMissions != true || !IsCurrentOrEarlierEra(era))
                    throw new InvalidOperationException("This campaign roadmap is unavailable.");
                _roadmaps.TryGetValue(era, out var roadmap);
                return (roadmap.Scrolls, roadmap.Rewards(content));
            }
        }

        public void ClaimRoadmapReward(CampaignRules origin, int level) => ClaimRoadmapReward(origin, level, null);

        public void ClaimRoadmapReward(CampaignRules origin, int level, string themeId)
        {
            lock (_gate)
            {
                if (_match != null || origin == null || !origin.Content.HasMissions)
                    throw new InvalidOperationException("This campaign reward is unavailable.");
                string era = origin.EraId;
                var rewards = Roadmap(era).Rewards;
                if (level < 0 || level >= rewards.Count || !rewards[level].Unlocked || rewards[level].Claimed)
                    throw new InvalidOperationException("This campaign reward is unavailable.");
                var offer = origin.RewardPack;
                if (offer.Pool.Any(id => !_rules.CanOwn(id)))
                    throw new InvalidOperationException("This reward pack is unavailable in the current era.");
                var theme = origin.MetaDecks.SingleOrDefault(deck => deck.Id == themeId);
                if (rewards[level].ChooseTheme ? theme == null : themeId != null)
                    throw new InvalidOperationException("Choose a deck theme offered by this campaign reward.");
                AddPacks(offer, rewards[level].Packs, origin, theme);
                _roadmaps[era] = _roadmaps[era].Claim(level, themeId);
            }
        }

        public bool MarkCardsSeen(IEnumerable<string> ids)
        {
            lock (_gate)
            {
                int previous = _newCards.Count;
                _newCards.ExceptWith(ids);
                return previous != _newCards.Count;
            }
        }

        public int MigratedAdventureRewardCopies { get; private set; }
        public bool MigratedAdventureProgress { get; private set; }
        public LadderPosition Ladder { get { lock (_gate) return _ladder.Copy(); } }
        public string RankLabel { get { lock (_gate) return LadderRules.RankName(_ladder.StarIndex); } }

        public IReadOnlyDictionary<string, int> Collection
        {
            get
            {
                lock (_gate) return new ReadOnlyDictionary<string, int>(
                    new Dictionary<string, int>(_owned, StringComparer.Ordinal));
            }
        }

        public IReadOnlyDictionary<string, int> GoldenCollection
        {
            get { lock (_gate) return new ReadOnlyDictionary<string, int>(new Dictionary<string, int>(_golden, StringComparer.Ordinal)); }
        }

        public CampaignRun(CampaignRules rules, int seed, CampaignEraCatalog eras = null)
        {
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            if (seed < 0) throw new ArgumentOutOfRangeException(nameof(seed));
            _eras = eras ?? CampaignEraCatalog.Installed;
            _seed = seed;
            _gold = rules.StartingGold;
            _dust = rules.StartingDust;
            _owned = new Dictionary<string, int>(rules.Starter, StringComparer.Ordinal);
        }

        public bool CanAdvanceTo(CampaignRules rules)
        {
            lock (_gate)
            {
                if (_match != null || rules == null || !_legendEras.Contains(_rules.EraId)) return false;
                var next = _eras.Next(_rules.EraId);
                var content = CampaignRules.ActiveContent(next);
                return content != null && next.Id == rules.EraId &&
                    content.RulesId == rules.RulesId && content.CardPoolId == rules.Cards.Id;
            }
        }

        public void AdvanceTo(CampaignRules rules, Action<CampaignRun> commit = null)
        {
            lock (_gate)
            {
                if (!CanAdvanceTo(rules)) throw new InvalidOperationException("The next campaign era is not available.");
                if (_owned.Keys.Any(id => !rules.CanOwn(id)) || rules.FindDeck(_owned).HeroId == null ||
                    _packs.Any(pack => pack.Cards.Any(id => !rules.CanOwn(id))))
                    throw new InvalidOperationException("The next campaign era cannot load this collection and its unopened packs.");

                var previousRules = _rules;
                var previousLadder = _ladder;
                var previousMissions = _missions;
                _rules = rules;
                _ladder = LadderRules.Fresh();
                _missions = new ClassicMissions();
                try { commit?.Invoke(this); }
                catch { _rules = previousRules; _ladder = previousLadder; _missions = previousMissions; throw; }
            }
        }

        public bool HasWonAdventure(CampaignEncounter encounter)
        {
            lock (_gate) return encounter != null && _adventureWins.Contains(AdventureKey(encounter));
        }

        public bool IsAdventureUnlocked(CampaignEncounter encounter)
        {
            lock (_gate) return _rules.HasEncounter(encounter) && MeetsEncounterRequirements(_rules.EraId, encounter);
        }

        public void BuyPack() => BuyPack(null);
        public void BuyPack(string offerId) => BuyPack(offerId, 1);

        public void BuyPack(string offerId, int quantity)
        {
            lock (_gate)
            {
                var offers = Rules.PackOffers;
                var offer = (offerId == null && offers.Count == 1 ? offers[0] : offers.SingleOrDefault(pack => pack.Id == offerId))
                    ?? throw new InvalidOperationException("Choose an available pack offer.");
                if (quantity < 1 || quantity > MaxPackPurchase) throw new ArgumentOutOfRangeException(nameof(quantity));
                if (quantity > _gold / offer.Gold) throw new InvalidOperationException("Not enough gold for these packs.");
                AddPacks(offer, quantity);
                _gold -= offer.Gold * quantity;
            }
        }

        public IReadOnlyDictionary<string, int> BuyMetaDeck(CampaignMetaDeck offer)
        {
            lock (_gate)
            {
                if (_match != null || offer == null || !_rules.MetaDecks.Contains(offer))
                    throw new InvalidOperationException("This deck recipe is unavailable.");
                if (_gold < MetaDeckPrice) throw new InvalidOperationException("Not enough gold.");
                var cards = offer.OwnedCopies(_owned);
                ValidateDeck(offer.HeroId, cards);
                _gold -= MetaDeckPrice;
                return cards;
            }
        }

        public void PayArenaEntry(int gold)
        {
            lock (_gate)
            {
                if (gold <= 0) throw new ArgumentOutOfRangeException(nameof(gold));
                if (_gold < gold) throw new InvalidOperationException("Not enough gold to enter the Arena.");
                _gold -= gold;
            }
        }

        public void GrantArenaReward(int gold, int dust, int packs)
        {
            lock (_gate)
            {
                if (gold < 0 || dust < 0 || packs < 1 || packs > MaxPackPurchase)
                    throw new ArgumentOutOfRangeException(nameof(packs), "Invalid Arena reward.");
                int balance = checked(_gold + gold);
                int newDust = checked(_dust + dust);
                AddPacks(_rules.RewardPack ?? throw new InvalidOperationException("No Arena reward pack is available."), packs);
                _gold = balance;
                _dust = newDust;
            }
        }

        private void AddPacks(CampaignRules.PackOffer offer, int quantity, CampaignRules origin = null, CampaignMetaDeck theme = null)
        {
            origin ??= _rules;
            int last = checked(_packSequence + quantity);
            // Classic remains the same booster when Naxxramas and Goblins vs Gnomes become available.
            string oddsKey = offer.Id ?? "classic";
            var odds = default(PackOdds);
            CampaignPackTheme picks = null;
            if (theme == null) _packOdds.TryGetValue(oddsKey, out odds);
            else picks = new CampaignPackTheme(origin, theme, _owned, _packs.SelectMany(pack => pack.Cards));
            var sealedPacks = new SealedPack[quantity];
            for (int i = 0; i < quantity; i++)
            {
                int sequence = _packSequence + i + 1;
                var random = new Util.DeepCloneableRandom(((long)_seed << 32) | (uint)sequence);
                var cards = RollPack(offer, random, ref odds);
                picks?.Apply(cards, random);
                sealedPacks[i] = new SealedPack(origin, offer, cards);
            }
            foreach (var pack in sealedPacks) _packs.Enqueue(pack);
            if (picks == null && offer.HasNormalRarities) _packOdds[oddsKey] = odds;
            _packSequence = last;
        }

        private static string[] RollPack(CampaignRules.PackOffer offer, Util.DeepCloneableRandom random, ref PackOdds odds)
        {
            if (!offer.HasNormalRarities)
                return Enumerable.Range(0, offer.Size).Select(_ => offer.Pool[random.Next(offer.Pool.Count)]).ToArray();

            var rarities = PackRarityRules.Roll(offer.Size, random.Next, odds.SinceLegendary, odds.SinceEpic,
                odds.Packs == PackRarityRules.FirstLegendaryLimit - 1 && odds.Packs == odds.SinceLegendary);
            var cards = new List<string>(offer.Size);
            foreach (var rarity in rarities)
            {
                var bucket = offer.ByRarity[rarity];
                int cap = rarity == Rarity.LEGENDARY ? 1 : 2;
                var available = bucket.Where(id => cards.Count(card => card == id) < cap).ToArray();
                if (available.Length == 0) available = bucket;
                cards.Add(available[random.Next(available.Length)]);
            }
            odds = new PackOdds(odds.Packs + 1, rarities.Contains(Rarity.LEGENDARY) ? 0 : odds.SinceLegendary + 1,
                rarities.Contains(Rarity.EPIC) ? 0 : odds.SinceEpic + 1);
            for (int i = cards.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (cards[i], cards[j]) = (cards[j], cards[i]);
            }
            return cards.ToArray();
        }

        private readonly struct PackOdds
        {
            internal readonly int Packs, SinceLegendary, SinceEpic;
            internal PackOdds(int packs, int sinceLegendary, int sinceEpic)
            {
                Packs = packs;
                SinceLegendary = sinceLegendary;
                SinceEpic = sinceEpic;
            }
        }

        public IReadOnlyList<string> OpenPack() => OpenPack(null);

        public IReadOnlyList<string> OpenPack(Func<string, string, bool> select) =>
            OpenSealedPack(pack => select == null || select(pack.EraId, pack.OfferId));

        public IReadOnlyList<string> OpenBooster(string clientBooster)
        {
            if (string.IsNullOrEmpty(clientBooster)) throw new ArgumentException("Missing booster key.", nameof(clientBooster));
            return OpenSealedPack(pack => pack.ClientBooster == clientBooster);
        }

        private IReadOnlyList<string> OpenSealedPack(Predicate<SealedPack> select)
        {
            lock (_gate)
            {
                var packs = _packs.ToArray();
                int index = Array.FindIndex(packs, select);
                if (index < 0) throw new InvalidOperationException("No unopened pack of the chosen type.");
                var cards = packs[index].Cards;
                var updated = new Dictionary<string, int>(_owned, StringComparer.Ordinal);
                foreach (string id in cards) updated[id] = checked(Count(updated, id) + 1);
                _packs.Clear();
                for (int i = 0; i < packs.Length; i++)
                    if (i != index) _packs.Enqueue(packs[i]);
                _owned = updated;
                _newCards.UnionWith(cards);
                if (_rules.Content.HasMissions) _missions.RecordAcquisition(cards);
                return Array.AsReadOnly(cards);
            }
        }

        public void Craft(string id) => Craft(id, false);

        public void Craft(string id, bool golden)
        {
            lock (_gate)
            {
                if (!TryGetCraftCost(id, out int cost, golden)) throw new InvalidOperationException("Crafting is unavailable for " + id);
                if (_dust < cost) throw new InvalidOperationException("Not enough dust.");
                _owned[id] = checked(Count(_owned, id) + 1);
                if (golden) _golden[id] = Count(_golden, id) + 1;
                _dust -= cost;
                if (_rules.Content.HasMissions) _missions.RecordAcquisition(new[] { id });
            }
        }

        public void Disenchant(string id) => Disenchant(id, false);

        public void Disenchant(string id, bool golden)
        {
            lock (_gate)
            {
                if (!TryGetDisenchantValue(id, out int refund, golden))
                    throw new InvalidOperationException("Disenchanting is unavailable for " + id);
                int count = Count(_owned, id);
                int goldCount = Count(_golden, id);
                if ((golden ? goldCount : count - goldCount) == 0)
                    throw new InvalidOperationException("The profile does not own a copy of this quality.");
                int dust = checked(_dust + refund);
                var updated = new Dictionary<string, int>(_owned, StringComparer.Ordinal);
                if (count == 1) updated.Remove(id);
                else updated[id] = count - 1;
                if (Rules.FindDeck(updated).HeroId == null)
                    throw new InvalidOperationException("Keep enough cards to build a legal deck before disenchanting this card.");
                _owned = updated;
                if (golden)
                {
                    if (goldCount == 1) _golden.Remove(id);
                    else _golden[id] = goldCount - 1;
                }
                if (!golden && count - goldCount == 1) _newCards.Remove(id);
                _dust = dust;
            }
        }

        public (string HeroId, IReadOnlyDictionary<string, int> Cards) DefaultDeck(string heroId = null)
        {
            lock (_gate) return Rules.FindDeck(_owned, heroId);
        }

        public void ValidateDeck(string heroId, IReadOnlyDictionary<string, int> deck)
        {
            lock (_gate) ResolveOwnedDeck(heroId, deck, requireComplete: false);
        }

        public void ValidateDeck(string heroId, IReadOnlyDictionary<string, int> deck, IReadOnlyDictionary<string, int> golden)
        {
            lock (_gate)
            {
                ResolveOwnedDeck(heroId, deck, requireComplete: false);
                if (golden == null) throw new ArgumentNullException(nameof(golden));
                if (golden.Any(row => row.Value < 1 || row.Value > Count(deck, row.Key) || row.Value > Count(_golden, row.Key)) ||
                    deck.Any(row => row.Value - Count(golden, row.Key) > Count(_owned, row.Key) - Count(_golden, row.Key)))
                    throw new InvalidOperationException("The profile does not own the selected card qualities.");
            }
        }

        private List<Card> ResolveOwnedDeck(string heroId, IReadOnlyDictionary<string, int> deck, bool requireComplete)
        {
            var cards = Rules.ResolveDeck(heroId, deck, requireComplete);
            if (deck.Any(row => row.Value > Count(_owned, row.Key)))
                throw new InvalidOperationException("The deck contains cards the profile does not own.");
            return cards;
        }

        public Game StartMatch(string heroId, IReadOnlyDictionary<string, int> deck, string opponentId, int seed, bool openingMulligan = false)
        {
            lock (_gate)
            {
                if (_match != null) throw new InvalidOperationException("Settle the current match first.");
                var opponent = _rules.OpponentById(opponentId);
                return StartMatch(heroId, deck, opponent.Hero, opponent.Deck, opponent.Name, seed, openingMulligan, null);
            }
        }

        public Game StartRankedMatch(string heroId, IReadOnlyDictionary<string, int> deck, int seed, bool openingMulligan = false,
            string opponentName = null)
        {
            lock (_gate)
            {
                if (_match != null) throw new InvalidOperationException("Settle the current match first.");
                if (_rules.LadderOpponents == null)
                {
                    var fallback = _rules.OpponentById(_rules.OpponentIds[(int)((uint)seed % (uint)_rules.OpponentIds.Count)]);
                    return StartMatch(heroId, deck, fallback.Hero, fallback.Deck, opponentName ?? fallback.Name, seed, openingMulligan, null);
                }
                var opponent = _rules.LadderOpponents.Pick(_ladder.StarIndex, seed);
                var match = StartMatch(heroId, deck, opponent.Hero, opponent.Cards, opponentName ?? opponent.Name, seed, openingMulligan, null);
                _rankedOpponent = opponent;
                return match;
            }
        }

        public Game StartAdventure(string heroId, IReadOnlyDictionary<string, int> deck, CampaignEncounter encounter,
            int seed, bool openingMulligan = false, string opponentName = null)
        {
            lock (_gate)
            {
                if (_match != null) throw new InvalidOperationException("Settle the current match first.");
                if (!IsAdventureUnlocked(encounter))
                    throw new InvalidOperationException("Сначала победите предыдущего босса.");
                var (hero, cards) = _rules.ResolveEncounter(encounter);
                return StartMatch(heroId, deck, hero, cards, opponentName ?? encounter.HeroId, seed, openingMulligan, encounter);
            }
        }

        public Game CreateArenaMatch(string heroId, IReadOnlyList<string> deck, string opponentHeroId,
            IReadOnlyList<string> opponentDeck, string opponentName, int seed, bool openingMulligan = false)
        {
            lock (_gate)
            {
                if (_match != null) throw new InvalidOperationException("Settle the current match first.");
                var hero = _rules.Hero(heroId);
                var opponent = _rules.Hero(opponentHeroId);
                var game = CreateMatch(hero, ResolveDraftDeck(hero, deck), opponent, ResolveDraftDeck(opponent, opponentDeck),
                    opponentName, seed, openingMulligan);
                game.StartGame();
                return game;
            }
        }

        private List<Card> ResolveDraftDeck(Card hero, IReadOnlyList<string> deck)
        {
            if (deck == null || deck.Count != _rules.DeckSize)
                throw new InvalidOperationException("An Arena deck must be complete.");
            var cards = deck.Select(_rules.Cards.FromId).ToList();
            if (cards.Any(card => card == null || !card.Implemented || !_rules.CanOwn(card.Id) ||
                !Actions.CardClassRules.IsAllowedInDeck(card, hero.Class)))
                throw new InvalidOperationException("The draft contains a card unavailable to this hero.");
            return cards;
        }

        private Game StartMatch(string heroId, IReadOnlyDictionary<string, int> deck, Card opponentHero,
            IReadOnlyList<Card> opponentDeck, string opponentName, int seed, bool openingMulligan, CampaignEncounter encounter)
        {
            var cards = encounter?.PlayerHeroId == null ? ResolveOwnedDeck(heroId, deck, requireComplete: true)
                : _rules.ScenarioDeck(encounter.PlayerDeck);
            var hero = _rules.Hero(encounter?.PlayerHeroId ?? heroId);
            var game = CreateMatch(hero, cards, opponentHero, opponentDeck, opponentName, seed, openingMulligan,
                encounter?.AdventureId == "blackrock-mountain" ? 1 : GameConfig.START_PLAYER_DEFAULT);
            if (encounter != null)
            {
                if (encounter.SkipBossDraw) Actions.DrawReplacementRules.SuppressOpeningAndTurnDraw(game.Player2);
                var boss = game.Player2.Hero;
                if (encounter.BossHealth is int health) boss.BaseHealth = health;
                if (encounter.BossArmor > 0) boss.Armor = encounter.BossArmor;
                if (encounter.BossWeaponId != null)
                    boss.AddWeapon((Weapon)Entity.FromCard(game.Player2, _rules.Cards.FromId(encounter.BossWeaponId)));
                SetupBoard(game.Player1, encounter.PlayerBoard);
                SetupBoard(game.Player2, encounter.BossBoard);
                var power = boss.HeroPower;
                CampaignBlackrockEncounter.Setup(game);
                if (power.IsPassiveHeroPower) power.Power.Trigger?.Activate(power);
            }
            game.StartGame();
            _match = game;
            _encounter = encounter;
            return game;
        }

        private Game CreateMatch(Card hero, List<Card> cards, Card opponentHero, IReadOnlyList<Card> opponentDeck,
            string opponentName, int seed, bool openingMulligan, int startPlayer = GameConfig.START_PLAYER_DEFAULT) => ClassicMissionMatch.Track(new Game(new GameConfig
        {
            CampaignCards = _rules.Cards,
            Player1HeroCard = hero,
            Player1HeroClass = hero.Class,
            Player1Deck = cards,
            Player2Name = opponentName,
            Player2HeroCard = opponentHero,
            Player2HeroClass = opponentHero.Class,
            Player2Deck = opponentDeck.ToList(),
            RandomSeed = seed,
            StartPlayer = startPlayer,
            SkipMulligan = !openingMulligan,
            Logging = false
        }), _rules.Content.HasMissions);

        private void SetupBoard(Controller controller, IReadOnlyList<string> board)
        {
            foreach (string id in board)
                controller.BoardZone.Add((Minion)Entity.FromCard(controller, _rules.Cards.FromId(id)));
        }

        public bool StepOpponent()
        {
            lock (_gate)
            {
                if (_match == null || _match.State != State.RUNNING || _match.CurrentPlayer != _match.Player2)
                    return false;
                var options = _match.Player2.Options();
                if (_rankedOpponent != null)
                {
                    var rankedAction = CampaignPilot.Choose(_rankedOpponent, _match.Player2, options);
                    return rankedAction != null && _match.Process(rankedAction);
                }
                if (_encounter != null)
                {
                    var bossAction = _encounter.ChooseAction(_match.Player2, options);
                    return bossAction != null && _match.Process(bossAction);
                }
                var action = options.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
                    task.ActionTarget == _match.Player1.Hero)
                    ?? options.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK ||
                        task.PlayerTaskType == PlayerTaskType.HERO_ATTACK)
                    ?? options.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD)
                    ?? options.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER)
                    ?? options.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.CHOOSE ||
                        task.PlayerTaskType == PlayerTaskType.END_TURN);
                return action != null && _match.Process(action);
            }
        }

        public int SettleMatch(Action<CampaignRun> commit = null) => SettleMatchWithReward(commit).Gold;

        public CampaignMatchReward SettleMatchWithReward(Action<CampaignRun> commit = null)
        {
            lock (_gate)
            {
                if (_match?.State != State.COMPLETE) throw new InvalidOperationException("No completed match to settle.");
                var completed = _match;
                var encounter = _encounter;
                var previousLadder = _ladder;
                var previousCollection = _owned;
                var outcome = completed.Player1.PlayState == PlayState.WON ? LadderOutcome.Win :
                    completed.Player1.PlayState == PlayState.TIED ? LadderOutcome.Tie : LadderOutcome.Loss;
                int oldGold = _gold, oldDust = _dust;
                bool hadRoadmap = _roadmaps.TryGetValue(_rules.EraId, out var previousRoadmap);
                var previousMissions = _missions;
                var rankedOpponent = _rankedOpponent;
                IReadOnlyList<CampaignCardReward> rewards = Array.Empty<CampaignCardReward>();
                var missionChanges = Array.Empty<CampaignMissionProgress>();
                bool reachedLegend = false;
                bool firstAdventureWin = false;
                int grantedCardBack = 0;
                try
                {
                    if (encounter == null)
                    {
                        var award = RankedCurrencies(completed, outcome);
                        _gold += Math.Min(award.Gold, int.MaxValue - _gold);
                        _dust += Math.Min(award.Dust, int.MaxValue - _dust);
                        var step = LadderRules.Apply(_ladder, outcome, LadderRules.RatingForIndex(_ladder.StarIndex));
                        _ladder = step.After;
                        if (step.LegendReachedNow) reachedLegend = _legendEras.Add(_rules.EraId);
                        if (_rules.Content.HasMissions)
                            missionChanges = ApplyMissions(completed, award.Gold > 0, outcome, previousLadder);
                    }
                    else
                    {
                        if (outcome == LadderOutcome.Win && _adventureWins.Add(AdventureKey(encounter)))
                        {
                            firstAdventureWin = true;
                            rewards = encounter.Rewards;
                            GrantAdventureRewards(rewards);
                            AddDust(encounter.DustReward);
                            if (encounter.Mode == CampaignEncounterMode.Heroic)
                            {
                                var adventure = _eras.FindAdventure(encounter.AdventureId);
                                if (adventure.HeroicCardBack > 0 && adventure.Encounters
                                    .Where(e => e.Mode == CampaignEncounterMode.Heroic).All(HasWonAdventure) &&
                                    _cardBacks.Add(adventure.HeroicCardBack))
                                    grantedCardBack = adventure.HeroicCardBack;
                            }
                        }
                        if (_rules.Content.HasMissions)
                            missionChanges = ApplyMissions(completed, RankedCurrencies(completed, outcome).Gold > 0, outcome,
                                null, adventure: _rules.Content.HasAdventureMissions
                                    ? AdventureMissionProgress(_rules.EraId, _rules.Encounters) : default);
                    }
                    _rankedOpponent = null;
                    _match = null;
                    _encounter = null;
                    commit?.Invoke(this);
                }
                catch
                {
                    _match = completed;
                    _rankedOpponent = rankedOpponent;
                    _encounter = encounter;
                    _gold = oldGold;
                    _dust = oldDust;
                    _ladder = previousLadder;
                    _owned = previousCollection;
                    _missions = previousMissions;
                    if (hadRoadmap) _roadmaps[_rules.EraId] = previousRoadmap;
                    else _roadmaps.Remove(_rules.EraId);
                    if (reachedLegend) _legendEras.Remove(_rules.EraId);
                    if (firstAdventureWin) _adventureWins.Remove(AdventureKey(encounter));
                    if (grantedCardBack > 0) _cardBacks.Remove(grantedCardBack);
                    throw;
                }
                return new CampaignMatchReward(_gold - oldGold, _dust - oldDust, rewards, missionChanges, grantedCardBack);
            }
        }

        public CampaignMatchReward SettleArenaMissions(Game match, int runWins, bool runEnded)
        {
            lock (_gate)
            {
                if (!_rules.Content.HasArena ||
                    !ReferenceEquals(match?.CampaignCards, _rules.Cards) ||
                    match.State != State.COMPLETE || runWins < 0 || runWins > 12)
                    throw new InvalidOperationException("Invalid completed Classic Arena match.");
                if (!_rules.Content.HasMissions) return new CampaignMatchReward(0, 0, null);
                var outcome = match.Player1.PlayState == PlayState.WON ? LadderOutcome.Win :
                    match.Player1.PlayState == PlayState.TIED ? LadderOutcome.Tie : LadderOutcome.Loss;
                var changes = ApplyMissions(match, RankedCurrencies(match, outcome).Gold > 0, outcome,
                    null, runWins, runEnded);
                return new CampaignMatchReward(0, 0, null, changes);
            }
        }

        private CampaignMissionProgress[] ApplyMissions(Game match, bool qualified, LadderOutcome outcome,
            LadderPosition before, int? runWins = null, bool runEnded = false,
            (bool WonBoss, bool ClosedWing, bool ClearedAdventure) adventure = default)
        {
            _missions = _missions.WithMatch(_rules.Content, match, qualified, outcome, before, _ladder, runWins, runEnded,
                adventure, out var changes);
            UpdateRoadmap();
            return changes;
        }

        private (bool WonBoss, bool ClosedWing, bool ClearedAdventure) AdventureMissionProgress(
            string era, IEnumerable<CampaignEncounter> encounters)
        {
            bool Won(CampaignEncounter encounter) => _adventureWins.Contains((era, encounter.AdventureId, encounter.ScenarioId));
            var adventures = encounters.Where(encounter => encounter.Mode == CampaignEncounterMode.Normal)
                .GroupBy(encounter => encounter.AdventureId).ToArray();
            var won = adventures.SelectMany(adventure => adventure).Where(Won).ToArray();
            return (won.Length > 0, won.Any(encounter => encounter.ClosesWing), adventures.Any(adventure => adventure.All(Won)));
        }

        private void UpdateRoadmap()
        {
            string era = _rules.EraId;
            _roadmaps.TryGetValue(era, out var roadmap);
            int earned = _missions.EarnedScrolls(_rules.Content);
            if (earned > roadmap.Scrolls)
                _roadmaps[era] = roadmap.Add(earned - roadmap.Scrolls);
        }

        private void AddDust(long amount) => _dust += (int)Math.Min(amount, int.MaxValue - _dust);

        private static (int Gold, int Dust) RankedCurrencies(Game match, LadderOutcome outcome)
        {
            if (outcome != LadderOutcome.Win)
            {
                int player = match.Player1.Id;
                if (match.PowerHistory.Full.OfType<PowerHistoryTagChange>().Any(tag =>
                    tag.EntityId == player && tag.Tag == GameTag.PLAYSTATE && tag.Value == (int)PlayState.CONCEDED))
                    return default;
                int activeTurns = match.HistoryFacts.Query.PlayerActions()
                    .Where(action => action.ControllerId == player && action.ActiveControllerId == player)
                    .Select(action => action.Turn).Distinct().Take(2).Count();
                if (activeTurns < 2) return default;
            }

            // The engine counts individual turns. Both turns of a round have the same payout.
            int round = (Math.Min(match.Turn, 60) + 1) / 2;
            int gold = 30 + 12 * Math.Min(round, 10) + 9 * Math.Min(Math.Max(round - 10, 0), 10)
                + 6 * Math.Max(round - 20, 0);
            int dust = gold * 2 / 3;
            return outcome == LadderOutcome.Win ? (gold, dust) : ((gold + 1) / 2, dust / 2);
        }

        private void GrantAdventureRewards(IReadOnlyList<CampaignCardReward> rewards)
        {
            if (rewards.Count == 0) return;
            var updated = new Dictionary<string, int>(_owned, StringComparer.Ordinal);
            foreach (var reward in rewards)
                updated[reward.CardId] = checked(Count(updated, reward.CardId) + reward.Copies);
            _owned = updated;
        }

        public void CancelMatch(Game match)
        {
            lock (_gate)
            {
                if (match == null || !ReferenceEquals(match, _match)) throw new InvalidOperationException("Unknown campaign match.");
                _match = null;
                _encounter = null;
                _rankedOpponent = null;
            }
        }

        public void Write(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            lock (_gate)
            {
                if (_match != null) throw new InvalidOperationException("Settle the current match before saving progress.");
                new XDocument(new XElement("CampaignRun", new XAttribute("schemaVersion", 7),
                    new XAttribute("era", Rules.EraId), new XAttribute("rules", Rules.RulesId),
                    new XAttribute("rulesHash", Rules.Hash),
                    new XAttribute("catalog", Rules.Cards.ProfileCatalogHash), new XAttribute("seed", _seed),
                    new XAttribute("gold", _gold), new XAttribute("dust", _dust), new XAttribute("packSequence", _packSequence),
                    new XElement("Collection", _owned.OrderBy(row => row.Key, StringComparer.Ordinal).Select(row =>
                        new XElement("Card", new XAttribute("id", row.Key), new XAttribute("count", row.Value),
                            _golden.TryGetValue(row.Key, out int golden) ? new XAttribute("golden", golden) : null))),
                    new XElement("Packs", _packs.Select(pack =>
                        new XElement("Pack", new XAttribute("era", pack.EraId), new XAttribute("rules", pack.RulesId),
                            new XAttribute("rulesHash", pack.RulesHash), pack.OfferId == null ? null : new XAttribute("offer", pack.OfferId),
                            pack.Cards.Select(id => new XElement("Card", new XAttribute("id", id)))))),
                    new XElement("PackOdds", _packOdds.OrderBy(row => row.Key, StringComparer.Ordinal).Select(row =>
                        new XElement("Offer", new XAttribute("id", row.Key), new XAttribute("packs", row.Value.Packs),
                            new XAttribute("legendary", row.Value.SinceLegendary), new XAttribute("epic", row.Value.SinceEpic)))),
                    new XElement("Ladder", new XAttribute("rulesVersion", LadderRules.RuleVersion),
                        new XAttribute("stars", _ladder.StarIndex), new XAttribute("bestStars", _ladder.BestStarIndex),
                        new XAttribute("multiplier", _ladder.Multiplier), new XAttribute("streak", _ladder.StreakWins),
                        new XAttribute("placementGames", _ladder.PlacementGames), new XAttribute("rating", _ladder.Rating)),
                    new XElement("LegendEras", _legendEras.OrderBy(id => id, StringComparer.Ordinal).Select(id =>
                        new XElement("Era", new XAttribute("id", id)))),
                    new XElement("AdventureWins", _adventureWins.OrderBy(win => win.EraId, StringComparer.Ordinal)
                        .ThenBy(win => win.AdventureId, StringComparer.Ordinal).ThenBy(win => win.ScenarioId).Select(win =>
                            new XElement("Encounter", new XAttribute("era", win.EraId),
                                new XAttribute("adventure", win.AdventureId), new XAttribute("scenario", win.ScenarioId)))),
                    _missions.Write(),
                    WritePaidWings(),
                    new XElement("Roadmaps", _roadmaps.OrderBy(row => row.Key, StringComparer.Ordinal)
                        .Select(row => row.Value.Write(row.Key))),
                    WriteCosmetics(),
                    new XElement("NewCards", _newCards.OrderBy(id => id, StringComparer.Ordinal)
                        .Select(id => new XElement("Card", new XAttribute("id", id)))))).Save(stream);
            }
        }

        public static CampaignRun Read(CampaignRules rules, Stream stream, CampaignEraCatalog eras = null,
            Func<string, CampaignRules> resolvePackRules = null)
        {
            if (rules == null) throw new ArgumentNullException(nameof(rules));
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            XElement root;
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit,
                MaxCharactersInDocument = 8 * 1024 * 1024 }))
                root = XDocument.Load(reader).Root;
            string version = (string)root?.Attribute("schemaVersion");
            bool legacy = version == "1";
            bool hasRoadmaps = version is "6" or "7";
            string[] sections = legacy ? new[] { "Collection", "Packs" } :
                new[] { "Collection", "Packs", "Ladder", "LegendEras", "AdventureWins" };
            if ((version is "4" or "5") || hasRoadmaps) sections = sections.Append("PackOdds").ToArray();
            if (version == "5" || hasRoadmaps) sections = sections.Append("Missions").ToArray();
            if (hasRoadmaps) sections = sections.Concat(new[] { "Roadmaps", "NewCards" }).ToArray();
            if (hasRoadmaps && root?.Element("Cosmetics") != null) sections = sections.Append("Cosmetics").ToArray();
            if (version == "7" && root?.Element("AdventureWings") != null) sections = sections.Append("AdventureWings").ToArray();
            var savedRules = rules.SavedRevision((string)root?.Attribute("rules"), (string)root?.Attribute("rulesHash"));
            if (root == null || root.Name != "CampaignRun" || version is not ("1" or "2" or "3" or "4" or "5" or "6" or "7") ||
                (string)root.Attribute("era") != rules.EraId || savedRules == null ||
                savedRules.Revision.CompatibilityHash != rules.Revision.CompatibilityHash ||
                (string)root.Attribute("catalog") != rules.Cards.ProfileCatalogHash ||
                savedRules.Cards.ProfileCatalogHash != rules.Cards.ProfileCatalogHash ||
                root.Elements().Count() != sections.Length || sections.Any(name => root.Elements(name).Count() != 1))
                throw new InvalidDataException("The profile is incompatible with the selected era.");

            var run = new CampaignRun(rules, CampaignRules.Number(root, "seed", 0), eras)
            {
                _gold = CampaignRules.Number(root, "gold", 0),
                _dust = CampaignRules.Number(root, "dust", 0),
                _packSequence = CampaignRules.Number(root, "packSequence", 0)
            };
            run._owned.Clear();
            foreach (var row in root.Element("Collection").Elements())
            {
                string id = CampaignRules.Required(row, "id");
                if (row.Name != "Card" || row.HasElements || !rules.CanOwn(id) ||
                    !run._owned.TryAdd(id, CampaignRules.Number(row, "count", 1)))
                    throw new InvalidDataException("Invalid collection entry " + id);
                if (row.Attribute("golden") != null)
                    run._golden.Add(id, CampaignRules.Number(row, "golden", 1, run._owned[id]));
            }
            if (rules.FindDeck(run._owned).HeroId == null) throw new InvalidDataException("Profile cannot build a legal deck.");
            foreach (var pack in root.Element("Packs").Elements())
            {
                if (pack.Name != "Pack" || pack.Elements().Any(row => row.Name != "Card" || row.HasElements))
                    throw new InvalidDataException("Invalid unopened pack.");
                string era = legacy ? rules.EraId : CampaignRules.Required(pack, "era");
                if (!run.IsCurrentOrEarlierEra(era)) throw new InvalidDataException("Invalid unopened pack era.");
                var eraRules = era == rules.EraId ? rules : resolvePackRules?.Invoke(era);
                var origin = legacy ? savedRules : eraRules?.SavedRevision((string)pack.Attribute("rules"), (string)pack.Attribute("rulesHash"));
                if (origin?.EraId != era)
                    throw new InvalidDataException("Invalid unopened pack rules.");
                var ids = pack.Elements("Card").Select(row => CampaignRules.Required(row, "id")).ToArray();
                // A saved pack contains the draws from the pool that was active when it was bought.
                var offer = origin.PackOffers.SingleOrDefault(entry => entry.Id == (string)pack.Attribute("offer"));
                if (offer == null || ids.Length != offer.Size || ids.Any(id => !offer.Pool.Contains(id) || !rules.CanOwn(id)))
                    throw new InvalidDataException("Unopened pack has an invalid size or card.");
                run._packs.Enqueue(new SealedPack(origin, offer, ids));
            }
            if (run._packs.Count > run._packSequence) throw new InvalidDataException("Invalid pack sequence.");
            if ((version is "4" or "5") || hasRoadmaps) run.ReadPackOdds(root.Element("PackOdds"));
            run.ReadPaidWings(root.Element("AdventureWings"));
            if (!legacy) run.ReadProgress(root);
            if (hasRoadmaps) run.ReadRoadmaps(root);
            else if (version == "5") run.MigratePackMissions(root.Element("Missions"));
            else if (rules.Content.HasMissions)
                run._missions.RecordAcquisition(run._owned.Where(pair => pair.Value > Count(rules.Starter, pair.Key)).Select(pair => pair.Key));
            if (version == "2") run.MigrateAdventureRewards();
            if (version != "7") run.MigrateAdventureProgress();
            run.ReadCosmetics(root.Element("Cosmetics"));
            return run;
        }

        private void MigratePackMissions(XElement missions)
        {
            const string classic = CampaignEraCatalog.FirstEraId;
            var content = MissionContent(classic);
            var old = ClassicMissions.Read(missions, _rules, content);
            int scrolls = old.EarnedScrolls(content);
            if (scrolls > 0 && IsCurrentOrEarlierEra(classic))
                _roadmaps.Add(classic, CampaignRoadmap.FromPackMissions(content, scrolls));
            if (_rules.EraId == classic) _missions = old;
        }

        private void ReadRoadmaps(XElement root)
        {
            _missions = ClassicMissions.Read(root.Element("Missions"), _rules, _rules.Content);
            foreach (var row in root.Element("Roadmaps").Elements())
            {
                string era = CampaignRules.Required(row, "id");
                var content = MissionContent(era);
                if (row.Name != "Era" || row.HasElements || content?.HasMissions != true || !IsCurrentOrEarlierEra(era) ||
                    !_roadmaps.TryAdd(era, CampaignRoadmap.Read(content, row)))
                    throw new InvalidDataException("Invalid campaign roadmap.");
            }
            _roadmaps.TryGetValue(_rules.EraId, out var current);
            if (current.Scrolls != _missions.EarnedScrolls(_rules.Content))
                throw new InvalidDataException("Campaign missions and roadmap disagree.");
            foreach (var row in root.Element("NewCards").Elements())
            {
                string id = CampaignRules.Required(row, "id");
                if (row.Name != "Card" || row.HasElements || !_owned.ContainsKey(id) || !_newCards.Add(id))
                    throw new InvalidDataException("Invalid new campaign card.");
            }
        }

        private void ReadPackOdds(XElement root)
        {
            long total = 0;
            foreach (var row in root.Elements())
            {
                string id = CampaignEraCatalog.Identifier(row, "id");
                int packs = CampaignRules.Number(row, "packs", 1, _packSequence);
                int legendary = CampaignRules.Number(row, "legendary", 0, Math.Min(packs, PackRarityRules.LegendaryLimit - 1));
                int epic = CampaignRules.Number(row, "epic", 0, Math.Min(packs, PackRarityRules.EpicLimit - 1));
                total += packs;
                if (row.Name != "Offer" || row.HasElements || total > _packSequence ||
                    packs == legendary && packs >= PackRarityRules.FirstLegendaryLimit ||
                    !_packOdds.TryAdd(id, new PackOdds(packs, legendary, epic)))
                    throw new InvalidDataException("Invalid pack rarity counters.");
            }
        }

        private void ReadProgress(XElement root)
        {
            var ladder = root.Element("Ladder");
            if (ladder.HasElements || (string)ladder.Attribute("rulesVersion") != LadderRules.RuleVersion.ToString(CultureInfo.InvariantCulture) ||
                !double.TryParse((string)ladder.Attribute("rating"), NumberStyles.Float, CultureInfo.InvariantCulture, out double rating))
                throw new InvalidDataException("Invalid campaign ladder position.");
            int stars = CampaignRules.Number(ladder, "stars", 0, LadderRules.LegendIndex);
            try
            {
                _ladder = LadderRules.Validate(new LadderPosition
                {
                    StarIndex = stars,
                    BestStarIndex = CampaignRules.Number(ladder, "bestStars", stars, LadderRules.LegendIndex),
                    Multiplier = CampaignRules.Number(ladder, "multiplier", 1, LadderRules.MaximumMultiplier),
                    StreakWins = CampaignRules.Number(ladder, "streak", 0),
                    PlacementGames = CampaignRules.Number(ladder, "placementGames", 0, LadderRules.PlacementLength),
                    Rating = rating,
                    LegendReached = stars == LadderRules.LegendIndex
                });
            }
            catch (ArgumentException error) { throw new InvalidDataException("Invalid campaign ladder position.", error); }

            foreach (var row in root.Element("LegendEras").Elements())
            {
                string era = CampaignRules.Required(row, "id");
                if (row.Name != "Era" || row.HasElements || !IsCurrentOrEarlierEra(era) || !_legendEras.Add(era))
                    throw new InvalidDataException("Invalid campaign Legend milestone.");
            }
            if (_legendEras.Contains(_rules.EraId) != _ladder.LegendReached)
                throw new InvalidDataException("The campaign ladder and Legend milestone disagree.");

            foreach (var row in root.Element("AdventureWins").Elements())
            {
                string era = CampaignRules.Required(row, "era");
                string adventure = CampaignRules.Required(row, "adventure");
                int scenario = CampaignRules.Number(row, "scenario", 1);
                var registered = _eras.FindAdventure(adventure);
                if (row.Name != "Encounter" || row.HasElements || !IsCurrentOrEarlierEra(era) || registered?.EraId != era ||
                    !registered.Encounters.Any(encounter => encounter.ScenarioId == scenario) ||
                    !_adventureWins.Add((era, adventure, scenario)))
                    throw new InvalidDataException("Invalid campaign adventure win.");
            }
            foreach (var adventure in _adventureWins.Select(win => win.AdventureId).Distinct(StringComparer.Ordinal))
            {
                var registered = _eras.FindAdventure(adventure);
                if (registered.Encounters.Any(encounter => _adventureWins.Contains((registered.EraId, adventure, encounter.ScenarioId)) &&
                    !MeetsEncounterRequirements(registered.EraId, encounter)))
                    throw new InvalidDataException("Campaign adventure wins skip an encounter.");
            }
        }

        private void MigrateAdventureProgress()
        {
            long dust = _adventureWins.Sum(win => (long)_eras.FindAdventure(win.AdventureId).Encounters
                .Single(encounter => encounter.ScenarioId == win.ScenarioId).DustReward);
            AddDust(dust);
            MigratedAdventureProgress = dust > 0;
            foreach (string era in _adventureWins.Select(win => win.EraId).Distinct(StringComparer.Ordinal))
            {
                var content = MissionContent(era);
                if (content?.HasAdventureMissions != true) continue;
                var encounters = content.AdventureIds.SelectMany(id => _eras.FindAdventure(id).Encounters);
                var progress = AdventureMissionProgress(era, encounters);
                if (!progress.WonBoss) continue;
                if (era == _rules.EraId)
                {
                    _missions.RecordAdventureProgress(progress);
                    UpdateRoadmap();
                }
                else
                {
                    // Earlier eras retain their earned scrolls and claimed levels in the roadmap.
                    var newMissions = new ClassicMissions();
                    newMissions.RecordAdventureProgress(progress);
                    _roadmaps.TryGetValue(era, out var roadmap);
                    _roadmaps[era] = roadmap.Add(newMissions.EarnedScrolls(content));
                }
                MigratedAdventureProgress = true;
            }
        }

        private void MigrateAdventureRewards()
        {
            // Version 2 already recorded wins and awarded the original Anub'Rekhan reward.
            var rewards = _adventureWins.GroupBy(win => win.AdventureId, StringComparer.Ordinal)
                .SelectMany(group => _eras.FindAdventure(group.Key).Encounters
                    .Where(encounter => group.Any(win => win.ScenarioId == encounter.ScenarioId))
                    .SelectMany(encounter => encounter.Rewards))
                .Where(reward => reward.Retroactive).ToArray();
            if (rewards.Any(reward => !_rules.CanOwn(reward.CardId)))
                throw new InvalidDataException("An earned adventure reward is unavailable in the selected era.");
            GrantAdventureRewards(rewards);
            MigratedAdventureRewardCopies = rewards.Sum(reward => reward.Copies);
        }

        private bool IsCurrentOrEarlierEra(string eraId) => _rules.EraId == eraId ||
            _eras.Eras.SkipWhile(era => era.Id != eraId).Any(era => era.Id == _rules.EraId);

        private (string EraId, string AdventureId, int ScenarioId) AdventureKey(CampaignEncounter encounter) =>
            (_rules.EraId, encounter.AdventureId, encounter.ScenarioId);

        private static int Count(IReadOnlyDictionary<string, int> counts, string id) =>
            counts.TryGetValue(id, out int count) ? count : 0;

        private readonly struct SealedPack
        {
            internal string EraId { get; }
            internal string RulesId { get; }
            internal string RulesHash { get; }
            internal string OfferId { get; }
            internal string ClientBooster { get; }
            internal string[] Cards { get; }

            internal SealedPack(CampaignRules origin, CampaignRules.PackOffer offer, string[] cards)
            {
                EraId = origin.EraId;
                RulesId = origin.RulesId;
                RulesHash = origin.Hash;
                OfferId = offer.Id;
                ClientBooster = offer.ClientBooster;
                Cards = cards;
            }
        }
    }

    public readonly struct CampaignMatchReward
    {
        private readonly IReadOnlyList<CampaignCardReward> _cards;
        private readonly IReadOnlyList<CampaignMissionProgress> _missions;

        public int Gold { get; }
        public int Dust { get; }
        public IReadOnlyList<CampaignCardReward> Cards => _cards ?? Array.Empty<CampaignCardReward>();
        public IReadOnlyList<CampaignMissionProgress> Missions => _missions ?? Array.Empty<CampaignMissionProgress>();
        public string CardId => Cards.FirstOrDefault().CardId;
        public int Copies => Cards.FirstOrDefault().Copies;
        public int TotalCopies => Cards.Sum(card => card.Copies);
        public int CardBackId { get; }

        internal CampaignMatchReward(int gold, int dust, IReadOnlyList<CampaignCardReward> cards,
            CampaignMissionProgress[] missions = null, int cardBackId = 0)
        {
            Gold = gold;
            Dust = dust;
            CardBackId = cardBackId;
            _cards = cards;
            _missions = missions == null ? null : Array.AsReadOnly(missions);
        }
    }
}
