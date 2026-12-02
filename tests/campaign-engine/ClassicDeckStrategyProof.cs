using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class ClassicDeckStrategyProof
{
    internal static void Run(CampaignRules classic)
    {
        var decks = classic.LadderOpponents.Decks;
        foreach (var deck in decks)
        {
            CheckOpening(classic.Cards, deck);
            CheckSequence(classic.Cards, deck);
            CheckSequenceWindow(classic.Cards, deck);
            CheckLethalOverridesSequence(classic.Cards, deck);
        }
        CheckConditionalOpening(classic.Cards, decks);
        CheckRemovalTarget(classic.Cards, decks.Single(deck => deck.Id == "classic-miracle-realz"));
        foreach (var deck in decks.Where(deck => deck.Group == 0)) CheckStarter(classic, deck);
        Console.WriteLine($"Classic deck strategy checks passed for all {decks.Count} lists (opening, sequence, timing, and lethal override).");
    }

    private static void CheckOpening(CampaignCardCatalog cards, CampaignLadderDeck deck)
    {
        var keep = deck.Cards.First(card => deck.Strategy.Keeps(card.Id) && card.Id is not ("CS2_087" or "CS2_062"));
        var game = Start(cards, deck, opening: keep);
        var offered = game.Player1.Choice.Choices;
        var selection = CampaignPilot.Mulligan(deck, game.Player1);
        Check(deck, offered.Any(id => game.IdEntityDic[id].Card.Id == keep.Id) &&
            selection.Any(id => game.IdEntityDic[id].Card.Id == keep.Id),
            "opening keeps its priority card " + keep.Id);
    }

    private static void CheckConditionalOpening(CampaignCardCatalog cards, IReadOnlyList<CampaignLadderDeck> decks)
    {
        var paladin = decks.Single(deck => deck.Id == "classic-shockadin");
        var unsupportedBuffs = Start(cards, paladin, cards.FromId("CS2_087"));
        Check(paladin, CampaignPilot.Mulligan(paladin, unsupportedBuffs.Player1).Count == 0,
            "opening sends back buffs when it has no early minion");

        var handlock = decks.Single(deck => deck.Id == "classic-handlock");
        var clear = cards.FromId("CS2_062");
        var slower = Start(cards, handlock, clear);
        var faster = Start(cards, handlock, clear, opposingClass: CardClass.HUNTER);
        Check(handlock, CampaignPilot.Mulligan(handlock, slower.Player1).Count == 0 &&
            CampaignPilot.Mulligan(handlock, faster.Player1).Count == 1, "keeps one sweep only against a fast class");
    }

    private static void CheckStarter(CampaignRules rules, CampaignLadderDeck deck)
    {
        var starting = new CampaignRun(rules, seed: 17).DefaultDeck(deck.Hero.Id);
        var template = deck.Cards.GroupBy(card => card.Id).ToDictionary(group => group.Key, group => group.Count());
        Check(deck, starting.HeroId == deck.Hero.Id && starting.Cards.Count == template.Count &&
            template.All(row => starting.Cards.TryGetValue(row.Key, out int copies) && copies == row.Value),
            "the initial collection offers the curated basic list");

        var reduced = rules.Starter.ToDictionary(row => row.Key, row => row.Value);
        string missing = deck.Cards[0].Id;
        reduced.Remove(missing);
        var replacement = rules.FindDeck(reduced, deck.Hero.Id);
        Check(deck, replacement.Cards.Values.Sum() == rules.DeckSize && !replacement.Cards.ContainsKey(missing) &&
            replacement.Cards.All(row => reduced.TryGetValue(row.Key, out int owned) && owned >= row.Value),
            "the suggested list fills a missing template slot from owned cards");
    }

    private static void CheckSequence(CampaignCardCatalog cards, CampaignLadderDeck deck)
    {
        var game = Position(cards, deck);
        var own = game.CurrentPlayer;
        var strategy = deck.Strategy;
        int drawsBefore = own.NumCardsDrawnThisTurn;
        if (strategy.SequenceWindow == CampaignDeckStrategy.Window.Ramp)
            own.BaseMana = cards.FromId(strategy.FollowUp).Cost - 1;
        if (strategy.SequenceWindow == CampaignDeckStrategy.Window.Guard)
            own.BoardZone.Remove(own.BoardZone.Single());
        foreach (string expected in new[] { strategy.Setup, strategy.FollowUp })
        {
            var chosen = CampaignPilot.Choose(deck, own, own.Options());
            Check(deck, chosen?.Source?.Card.Id == expected,
                "expected " + expected + " but selected " + (chosen?.Source?.Card.Id ?? chosen?.PlayerTaskType.ToString()));
            Check(deck, game.Process(chosen), "the selected card resolves in the engine");
        }
        Check(deck, own.CardsPlayedThisTurn.Any(card => card.Id == strategy.FollowUp), "the follow-up was played");
        if (strategy.SequenceWindow == CampaignDeckStrategy.Window.Heal)
            Check(deck, own.NumCardsDrawnThisTurn > drawsBefore, "healing a wounded minion activates the draw engine");
        if (strategy.SequenceWindow == CampaignDeckStrategy.Window.Guard)
            Check(deck, own.BoardZone.Any(minion => minion.Card.Id == strategy.Setup && minion.HasTaunt),
                "the follow-up gives the newly developed minion Taunt");
    }

    private static void CheckRemovalTarget(CampaignCardCatalog cards, CampaignLadderDeck deck)
    {
        var game = Position(cards, deck);
        var own = game.CurrentPlayer;
        var large = own.Opponent.BoardZone.First();
        own.Opponent.BoardZone.Remove(own.Opponent.BoardZone.Last());
        var small = Entity.FromCard(own.Opponent, cards.FromId("CS2_121"), zone: own.Opponent.BoardZone);
        var setup = CampaignPilot.Choose(deck, own, own.Options());
        Check(deck, setup?.Source?.Card.Id == deck.Strategy.Setup && game.Process(setup), "starts its draw engine");
        var removal = CampaignPilot.Choose(deck, own, own.Options());
        Check(deck, removal?.Target == small && game.Process(removal) && own.Opponent.BoardZone.Single() == large,
            "removal finishes a minion instead of chipping a larger undamaged target");
    }

    private static void CheckLethalOverridesSequence(CampaignCardCatalog cards, CampaignLadderDeck deck)
    {
        var game = Position(cards, deck);
        var own = game.CurrentPlayer;
        own.Opponent.Hero.Damage = 29;
        var chosen = CampaignPilot.Choose(deck, own, own.Options());
        Check(deck, chosen?.PlayerTaskType == PlayerTaskType.MINION_ATTACK && chosen.Target == own.Opponent.Hero &&
            game.Process(chosen) && own.PlayState == PlayState.WON,
            "the available finish takes priority over the deck sequence");
    }

    private static void CheckSequenceWindow(CampaignCardCatalog cards, CampaignLadderDeck deck)
    {
        var own = Position(cards, deck).CurrentPlayer;
        switch (deck.Strategy.SequenceWindow)
        {
            case CampaignDeckStrategy.Window.Board:
                foreach (var minion in own.BoardZone.ToArray()) own.BoardZone.Remove(minion);
                break;
            case CampaignDeckStrategy.Window.Pressure:
                own.Opponent.Hero.Damage = 0;
                break;
            case CampaignDeckStrategy.Window.Removal:
                foreach (var minion in own.Opponent.BoardZone.ToArray()) own.Opponent.BoardZone.Remove(minion);
                break;
            case CampaignDeckStrategy.Window.Heal:
                own.BoardZone.Single().Damage = 0;
                break;
            case CampaignDeckStrategy.Window.Guard:
                foreach (var card in own.HandZone.ToArray().Skip(2)) own.HandZone.Remove(card);
                break;
            case CampaignDeckStrategy.Window.Weapon:
                own.Hero.NumAttacksThisTurn = 2;
                own.Hero.IsExhausted = true;
                break;
            case CampaignDeckStrategy.Window.Finish:
                Entity.FromCard(own.Opponent, cards.FromId("CS1_042"), zone: own.Opponent.BoardZone);
                break;
            // The fixture already allows the payoff without spending temporary mana.
            case CampaignDeckStrategy.Window.Ramp:
                break;
        }
        Check(deck, deck.Strategy.ChooseSequence(own, own.Options(), danger: false) == null,
            "the strategy does not commit its sequence before it is useful");
    }

    private static Game Position(CampaignCardCatalog cards, CampaignLadderDeck deck)
    {
        var game = Start(cards, deck);
        var own = game.CurrentPlayer;
        foreach (var card in own.HandZone.ToArray()) own.HandZone.Remove(card);
        own.BaseMana = 10;
        own.Opponent.Hero.Damage = deck.Strategy.SequenceWindow == CampaignDeckStrategy.Window.Finish ? 13 : 10;
        Add(own, deck.Strategy.Setup);
        Add(own, deck.Strategy.FollowUp);
        bool mustHeal = deck.Strategy.SequenceWindow == CampaignDeckStrategy.Window.Heal;
        var attacker = (Minion)Entity.FromCard(own, cards.FromId(mustHeal ? "CS2_172" : "CS2_189"), zone: own.BoardZone);
        attacker.IsExhausted = false;
        if (mustHeal) attacker.Damage = 1;
        if (deck.Strategy.SequenceWindow == CampaignDeckStrategy.Window.Guard)
            for (int i = 0; i < 3; i++) Add(own, "CS2_200");
        Entity.FromCard(own.Opponent, cards.FromId("CS2_182"), zone: own.Opponent.BoardZone);
        Entity.FromCard(own.Opponent, cards.FromId("CS2_182"), zone: own.Opponent.BoardZone);
        if (deck.Strategy.Setup == "CS2_074")
        {
            Check(deck, game.Process(HeroPowerTask.Any(own)), "the rogue readies a weapon");
            own.UsedMana = 0;
        }
        return game;
    }

    private static Game Start(CampaignCardCatalog cards, CampaignLadderDeck deck, Card opening = null,
        CardClass opposingClass = CardClass.WARRIOR)
    {
        var game = new Game(new GameConfig
        {
            CampaignCards = cards,
            Player1HeroCard = deck.Hero, Player1HeroClass = deck.Hero.Class, Player2HeroClass = opposingClass,
            Player1Deck = opening == null ? deck.Cards.ToList() : Enumerable.Repeat(opening, 15).ToList(),
            Player2Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 15).ToList(),
            StartPlayer = 1, RandomSeed = 17, Shuffle = false, SkipMulligan = opening == null, Logging = false
        });
        game.StartGame();
        return game;
    }

    private static void Add(Controller player, string id) =>
        Entity.FromCard(player, player.Game.CampaignCards.FromId(id), zone: player.HandZone);

    private static void Check(CampaignLadderDeck deck, bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(deck.Id + ": " + message);
    }
}
