using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CampaignTacticsProof
{
    internal static void Run(CampaignCardCatalog classic, CampaignCardCatalog naxx)
    {
        CheckPaladinOpening(classic);

        var druid = Start(classic, CardClass.DRUID, 8, 14);
        AddHand(druid.Player1, "GAME_005", "EX1_571", "CS2_011");
        PlayToWin(druid, CampaignDeckPlan.Token);

        druid = Start(classic, CardClass.DRUID, 7, 24, seat: 2);
        AddHand(druid.CurrentPlayer, "CS2_172", "CS2_172");
        for (int i = 0; i < 2; i++)
            Check(druid.Process(druid.CurrentPlayer.Options().First(task => task.Source?.Card.Id == "CS2_172")),
                "second-seat druid develops a board");
        PassRound(druid);
        Check(druid.CurrentPlayer == druid.Player2 && druid.CurrentPlayer.RemainingMana == 8 &&
            druid.CurrentPlayer.Options().Count(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK) == 2,
            "second-seat druid has two ready attackers and eight mana");
        foreach (var card in druid.CurrentPlayer.HandZone.ToArray()) druid.CurrentPlayer.HandZone.Remove(card);
        AddHand(druid.CurrentPlayer, "GAME_005", "EX1_571", "CS2_011");
        PlayToWin(druid, CampaignDeckPlan.Token);

        var mage = Start(classic, CardClass.MAGE, 8, 17);
        AddHand(mage.Player1, "CS2_031", "CS2_029", "CS2_024", "CS2_031");
        PlayToWin(mage, CampaignDeckPlan.Freeze);

        mage = Start(classic, CardClass.MAGE, 10, 15);
        AddHand(mage.Player1, "CS2_029", "CS2_029", "CS2_024");
        PlayToWin(mage, CampaignDeckPlan.Freeze);

        // The mage needs the Frostbolt next turn. The visible board would otherwise kill it.
        mage = Start(classic, CardClass.MAGE, 7, 17);
        mage.Player1.Hero.Damage = 26;
        AddHand(mage.Player1, "CS2_024", "CS2_029", "CS2_031", "CS2_031", "CS2_026", "NEW1_021");
        AddMinion(mage.Player2, "CS2_182");
        AddMinion(mage.Player2, "CS2_182");
        var first = Choose(mage, CampaignDeckPlan.Freeze);
        Check(first.Source?.Card.Id is "CS2_026" or "NEW1_021", "Freeze keeps its burn and starts a defensive line");
        Check(mage.Process(first), "first defensive play resolves");
        var second = Choose(mage, CampaignDeckPlan.Freeze);
        Check(second.Source?.Card.Id is "CS2_026" or "NEW1_021" && second.Source.Card.Id != first.Source.Card.Id,
            "Freeze completes the defensive combination after " + first.Source.Card.Id +
            " but selected " + (second.Source?.Card.Id ?? second.PlayerTaskType.ToString()) +
            " with mana " + mage.Player1.RemainingMana);
        Check(mage.Process(second) && mage.Player1.HandZone.Any(card => card.Card.Id == "CS2_024"),
            "Freeze plays both defenses and keeps its Frostbolt");
        Check(mage.Process(EndTurnTask.Any(mage.Player1)) && mage.Player2.Options().All(task => task.Target != mage.Player1.Hero),
            "the frozen board cannot hit the mage");
        Check(mage.Process(EndTurnTask.Any(mage.Player2)) && mage.Player2.BoardZone.IsEmpty,
            "Doomsayer clears the enemy board before the mage's next action");
        PlayToWin(mage, CampaignDeckPlan.Freeze);

        mage = Start(classic, CardClass.MAGE, 7, 17);
        mage.Player1.Hero.Damage = 26;
        AddHand(mage.Player1, "CS2_024", "CS2_029", "CS2_031", "CS2_031", "EX1_295");
        AddMinion(mage.Player2, "CS2_182");
        var block = Choose(mage, CampaignDeckPlan.Freeze);
        Check(block.Source?.Card.Id == "EX1_295" && mage.Process(block), "Ice Block is an alternative way to keep the winning hand");
        Check(mage.Process(EndTurnTask.Any(mage.Player1)), "the mage passes behind Ice Block");
        var reply = mage.Player2.Options().First(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
            task.Target == mage.Player1.Hero);
        Check(mage.Process(reply) && mage.Player1.Hero.Health == 4 && mage.Player1.SecretZone.Count == 0,
            "Ice Block absorbs the actual public threat");
        Check(mage.Process(EndTurnTask.Any(mage.Player2)), "the mage gets another turn");
        PlayToWin(mage, CampaignDeckPlan.Freeze);

        mage = Start(classic, CardClass.MAGE, 7, 17);
        mage.Player2.BaseMana = 3;
        AddHand(mage.Player1, "CS2_024", "CS2_029", "CS2_031", "CS2_031", "EX1_295");
        Check(CampaignFreezePlan.PrepareFinish(mage.Player1, mage.Player1.Options(), 17) == null,
            "a known Warrior hero power invalidates the exact next-turn lethal");

        var hunter = Start(naxx, CardClass.HUNTER, 3, 2);
        AddHand(hunter.Player1, "FP1_028", "FP1_002");
        var undertaker = hunter.Player1.Options().First(task => task.Source?.Card.Id == "FP1_028");
        Check(hunter.Process(undertaker), "Undertaker's board trigger is armed");
        PassRound(hunter);
        hunter.Player1.BaseMana = 2;
        // Hunter's power has the same damage but is spent. The Naxxramas trigger supplies the missing attack.
        hunter.Player1.Hero.HeroPower.IsExhausted = true;
        PlayToWin(hunter, CampaignDeckPlan.Tempo, "FP1_002");

        CheckHiddenDeck(naxx, "CS2_182");
        CheckHiddenDeck(naxx, "CS2_179");
    }

    private static void CheckPaladinOpening(CampaignCardCatalog classic)
    {
        var game = Start(classic, CardClass.PALADIN, 1, 30, seat: 2);
        var paladin = game.CurrentPlayer;
        AddHand(paladin, "CS2_189", "EX1_371", "EX1_371");
        var archerPlay = Choose(game, CampaignDeckPlan.Tempo);
        Check(archerPlay.Source?.Card.Id == "CS2_189" && archerPlay.Target == paladin.Opponent.Hero &&
            game.Process(archerPlay) && paladin.Hero.Health == 30 && paladin.Opponent.Hero.Health == 29,
            "the opening Archer damages the opposing hero");
        PassRound(game);
        AddMinion(paladin.Opponent, "CS2_120");
        var archer = paladin.BoardZone.Single();
        var shield = Choose(game, CampaignDeckPlan.Tempo);
        Check(shield.Source?.Card.Id == "EX1_371" && shield.Target == archer &&
            game.Process(shield) && archer.HasDivineShield, "the first shield protects the Archer");
        var next = Choose(game, CampaignDeckPlan.Tempo);
        Check(next.Source?.Card.Id != "EX1_371" && paladin.HandZone.Count(card => card.Card.Id == "EX1_371") == 1,
            "the second shield stays in hand while the Archer is already shielded");
    }

    private static void CheckHiddenDeck(CampaignCardCatalog naxx, string hiddenCard)
    {
        var game = Start(naxx, CardClass.PRIEST, 5, 3, enemyDeck: hiddenCard);
        var own = game.CurrentPlayer;
        AddHand(own, "FP1_009", "CS2_172");
        Check(game.Process(own.Options().First(task => task.Source?.Card.Id == "FP1_009")), "Deathlord is played");
        var deathlord = own.BoardZone.Single();
        Check(game.Process(own.Options().First(task => task.Source?.Card.Id == "CS2_172")), "another attacker is played");
        PassRound(game);
        own.BaseMana = 0;
        deathlord.Damage = 7;
        AddMinion(own.Opponent, "CS1_042");
        Check(CampaignTactics.FindLethal(own, own.Options()) == null,
            "a hidden deck recruit cannot certify lethal against either hidden deck");
    }

    private static Game Start(CampaignCardCatalog cards, CardClass cardClass, int mana, int health, int seat = 1,
        string enemyDeck = "CS2_182")
    {
        var game = new Game(new GameConfig
        {
            CampaignCards = cards,
            Player1HeroClass = seat == 1 ? cardClass : CardClass.WARRIOR,
            Player2HeroClass = seat == 2 ? cardClass : CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(cards.FromId(seat == 1 ? "CS2_182" : enemyDeck), 15).ToList(),
            Player2Deck = Enumerable.Repeat(cards.FromId(seat == 2 ? "CS2_182" : enemyDeck), 15).ToList(),
            StartPlayer = seat, RandomSeed = 17, Shuffle = false, SkipMulligan = true, Logging = false
        });
        game.StartGame();
        var player = game.CurrentPlayer;
        foreach (var card in player.HandZone.ToArray()) player.HandZone.Remove(card);
        player.BaseMana = mana;
        player.Opponent.Hero.Damage = 30 - health;
        return game;
    }

    private static void AddHand(Controller player, params string[] ids)
    {
        foreach (string id in ids) Entity.FromCard(player, player.Game.CampaignCards.FromId(id), zone: player.HandZone);
    }

    private static void PassRound(Game game) =>
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)) && game.Process(EndTurnTask.Any(game.CurrentPlayer)),
            "both turns advance");

    private static void AddMinion(Controller player, string id)
    {
        var minion = (Minion)Entity.FromCard(player, player.Game.CampaignCards.FromId(id), zone: player.BoardZone);
        minion[GameTag.EXHAUSTED] = 0;
    }

    private static PlayerTask Choose(Game game, CampaignDeckPlan plan) =>
        CampaignPilot.Choose(plan, game.CurrentPlayer, game.CurrentPlayer.Options(), stars: 0);

    private static void PlayToWin(Game game, CampaignDeckPlan plan, string expectedOpening = null)
    {
        var player = game.CurrentPlayer;
        var trace = new List<string>();
        for (int action = 0; action < 12 && game.State == State.RUNNING; action++)
        {
            int mana = player.RemainingMana, health = player.Opponent.Hero.Health;
            var hand = player.HandZone.Select(card => card.Id).ToArray();
            var selected = Choose(game, plan);
            Check(mana == player.RemainingMana && health == player.Opponent.Hero.Health &&
                hand.SequenceEqual(player.HandZone.Select(card => card.Id)), "planning leaves the real match untouched");
            Check(selected != null && selected.PlayerTaskType != PlayerTaskType.END_TURN,
                plan + " misses a winning line after " + string.Join(", ", trace) + " at " + health + " health");
            trace.Add(selected.Source?.Card.Id ?? selected.PlayerTaskType.ToString());
            if (action == 0 && expectedOpening != null)
                Check(selected.Source?.Card.Id == expectedOpening, plan + " starts with " + expectedOpening +
                    " but selected " + selected.Source?.Card.Id);
            Check(game.Process(selected), plan + " selected a legal action");
        }
        Check(player.PlayState == PlayState.WON, plan + " completes the winning line");
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}
