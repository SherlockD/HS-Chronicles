using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class ClassicMissionProof
{
    internal static void Run(CampaignRules classic)
    {
        var run = new CampaignRun(classic, 49);
        Check(run.Missions.Count == 38 && run.Missions.Sum(progress => progress.Mission.Scrolls) == 1640 &&
            run.Missions.Where(progress => progress.Mission.Group == CampaignMissionGroup.Rank)
                .Sum(progress => progress.Mission.Scrolls) == 530, "all agreed missions and rewards are present");
        Check(run.Roadmap(classic.EraId).Rewards.Select(reward => reward.Scrolls)
            .SequenceEqual(new[] { 20, 40, 80, 150, 250, 400, 600, 850, 1100, 1640 }),
            "reward thresholds use the new scroll units");
        Check(run.ActiveMissions(CardClass.HUNTER).Select(progress => progress.Mission.Key)
            .SequenceEqual(new[] { "FirstMatch", "FirstWin", "Opening" }) && run.NextMissionUnlock == 20,
            "a fresh era offers three starter quests and the first unlock threshold");

        var game = Start(run, "HERO_05", 1);
        Check(game.Process(ConcedeTask.Any(game.Player1)), "finish an immediate concession");
        Check(run.SettleMatchWithReward().Missions.Count == 0 && run.UnopenedPacks == 0,
            "an unqualified loss does not earn a mission");

        game = Start(run, "HERO_05", 2);
        Check(game.Process(HeroPowerTask.Any(game.Player1)), "use Steady Shot on a real ranked turn");
        Check(game.Process(ConcedeTask.Any(game.Player2)), "finish the first win");
        var ladder = run.Ladder;
        bool rejected = false;
        try { run.SettleMatchWithReward(_ => throw new IOException("test write error")); }
        catch (IOException) { rejected = true; }
        Check(rejected && run.Ladder.StarIndex == ladder.StarIndex && run.Gold == 0 && run.Roadmap(classic.EraId).Scrolls == 0 &&
            !run.Missions.Any(progress => progress.Value != 0), "a failed save rolls back mission rewards, progress and rank");

        var reward = run.SettleMatchWithReward();
        Check(reward.Missions.Count(progress => progress.Completed) == 2 && run.UnopenedPacks == 0 &&
            run.Roadmap(classic.EraId).Scrolls == 40 &&
            Progress(run, "Hunter").Value == 0 && Progress(run, "HeroPower").Value == 0 &&
            run.ActiveMissions(CardClass.HUNTER).Any(progress => progress.Mission.Key == "Upgrade") &&
            run.NextMissionUnlock == 80, "one win opens new quests without using actions from that match");
        run.ClaimRoadmapReward(classic, 1);
        Reject(() => run.ClaimRoadmapReward(classic, 1), "the same reward cannot be claimed again");
        Reject(() => run.ClaimRoadmapReward(classic, 2), "a locked reward cannot be claimed");
        var persisted = Save(run);
        Check((string)persisted.Attribute("schemaVersion") == "6" &&
            (int)persisted.Element("Roadmaps")!.Element("Era")!.Attribute("scrolls")! == 4,
            "the profile still stores scrolls in the original save units");
        persisted.Element("Missions")!.Add(new XElement("Progress", new XAttribute("id", "Hunter"), new XAttribute("value", 2)));
        using (var data = new MemoryStream())
        {
            persisted.Save(data);
            data.Position = 0;
            run = CampaignRun.Read(classic, data);
        }
        Check(run.UnopenedPacks == 1 && run.Roadmap(classic.EraId).Scrolls == 40 &&
            Progress(run, "FirstMatch").Completed && Progress(run, "Hunter").Value == 2 &&
            !run.ActiveMissions(CardClass.HUNTER).Any(progress => progress.Mission.Key == "Hunter") &&
            !run.Roadmap(classic.EraId).Rewards[0].Claimed && run.Roadmap(classic.EraId).Rewards[1].Claimed,
            "reload preserves completed missions, locked partial progress and specific roadmap claims");
        var cards = run.OpenPack();
        Check(run.NewCards.ToHashSet().SetEquals(cards), "pack contents are marked new");
        var marked = Save(run);
        using (var data = new MemoryStream())
        {
            marked.Save(data);
            data.Position = 0;
            run = CampaignRun.Read(classic, data);
        }
        Check(run.MarkCardsSeen(new[] { cards[0] }) && !run.NewCards.Contains(cards[0]) &&
            run.NewCards.Count == cards.Distinct().Count() - 1, "unseen flags survive reload and acknowledge an individual card");

        persisted.SetAttributeValue("schemaVersion", "5");
        persisted.Element("Roadmaps")!.Remove();
        persisted.Element("NewCards")!.Remove();
        using (var data = new MemoryStream())
        {
            persisted.Save(data);
            data.Position = 0;
            var migrated = CampaignRun.Read(classic, data);
            Check(migrated.UnopenedPacks == 1 && migrated.Roadmap(classic.EraId).Scrolls == 40 &&
                migrated.Roadmap(classic.EraId).Rewards.Take(2).All(level => level.Claimed),
                "original pack rewards survive and completed missions do not pay twice");
        }

        for (int seed = 3; !Progress(run, "Legend").Completed && seed < 100; seed++)
        {
            game = Start(run, "HERO_05", seed);
            Check(game.Process(ConcedeTask.Any(game.Player2)), "finish a ladder win");
            run.SettleMatchWithReward();
        }
        Check(run.Ladder.LegendReached && run.Missions.Where(progress => progress.Mission.Group == CampaignMissionGroup.Rank)
            .All(progress => progress.Completed), "every ladder threshold pays even when a win skips ranks");
        Check(run.UnopenedPacks == 0 && run.Roadmap(classic.EraId).Scrolls == 570 &&
            run.ActiveMissions(CardClass.HUNTER).Any(progress => progress.Mission.Key == "Hunter" && progress.Value == 2),
            "rank pays once and legacy class progress becomes active at its milestone");
        using (var data = new MemoryStream())
        {
            run.Write(data);
            data.Position = 0;
            var resumed = CampaignRun.Read(classic, data);
            var classes = resumed.ActiveMissions(CardClass.WARRIOR, CardClass.MAGE)
                .Where(progress => progress.Mission.Group == CampaignMissionGroup.Class).Select(progress => progress.Mission.Key);
            Check(classes.SequenceEqual(new[] { "Hunter", "Mage" }), "journal resumes the played class and shows the active Arena class");
        }

        CheckClass(classic, "HERO_01", "Warrior", 2, _ => null);
        CheckClass(classic, "HERO_02", "Shaman", 1, _ => null);
        CheckClass(classic, "HERO_04", "Paladin", 1, _ => null);
        CheckClass(classic, "HERO_07", "Warlock", 1, _ => null);
        CheckClass(classic, "HERO_08", "Mage", 1, game => AddMinion(game.Player2, "CS2_231"));
        CheckClass(classic, "HERO_09", "Priest", 2, game =>
        {
            var minion = AddMinion(game.Player1, "CS2_182");
            minion.Damage = 2;
            return minion;
        });
        CheckClass(classic, "HERO_03", "Rogue", 1, _ => null, game =>
            Check(game.Process(HeroAttackTask.Any(game.Player1, AddMinion(game.Player2, "CS2_231"))),
                "the hero attacks with its dagger"));
        CheckClass(classic, "HERO_06", "Druid", 1, _ => null, game =>
            Check(game.Process(HeroAttackTask.Any(game.Player1, AddMinion(game.Player2, "CS2_231"))),
                "the hero attacks after Shapeshift"));

        CheckTrade(classic);
        CheckUpgrade(classic);
        Console.WriteLine("PASS Classic mission inventory, saved progress, payout rollback, rank, combat and class evidence");
    }

    private static void Reject(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Classic missions: " + message);
    }

    private static void CheckClass(CampaignRules classic, string hero, string mission, int expected,
        Func<Game, Minion> target, Action<Game> followup = null)
    {
        var run = StartWithCompleted(classic, 510, "FirstMatch", "FirstWin", "Opening", "Upgrade", "HeroPower", "SettledDeck", "Trade");
        var game = Start(run, hero, 8);
        Check(game.Process(HeroPowerTask.Any(game.Player1, target(game))), "resolve " + mission + " hero power");
        followup?.Invoke(game);
        Check(game.Process(ConcedeTask.Any(game.Player2)), "finish " + mission + " fixture");
        run.SettleMatchWithReward();
        Check(Progress(run, mission).Value == expected, mission + " records the actual effect");
    }

    private static void CheckTrade(CampaignRules classic)
    {
        var run = StartWithCompleted(classic, 541, "FirstMatch", "FirstWin", "Opening", "Upgrade", "HeroPower");
        var game = Start(run, "HERO_08", 12);
        var attacker = AddMinion(game.Player1, "CS2_182");
        attacker.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(game.Player1, attacker, AddMinion(game.Player2, "CS2_231"))),
            "a minion wins a trade");
        attacker = AddMinion(game.Player1, "CS2_231");
        attacker.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(game.Player1, attacker, AddMinion(game.Player2, "CS2_231"))),
            "another trade kills both minions");
        Check(game.Process(ConcedeTask.Any(game.Player2)), "finish the trade fixture");
        run.SettleMatchWithReward();
        Check(Progress(run, "Trade").Value == 1, "only the trade with a surviving attacker earns progress");
    }

    private static void CheckUpgrade(CampaignRules classic)
    {
        const string hero = "HERO_08";
        const string upgrade = "EX1_008";
        var run = new CampaignRun(classic, 566);
        var starter = Start(run, hero, 52);
        Check(starter.Process(ConcedeTask.Any(starter.Player2)), "unlock the upgrade quest");
        run.SettleMatchWithReward();
        run.Craft(upgrade);
        var deck = run.DefaultDeck(hero).Cards.ToDictionary(pair => pair.Key, pair => pair.Value);
        if (!deck.ContainsKey(upgrade))
        {
            string replaced = deck.Keys.First();
            if (deck[replaced] == 1) deck.Remove(replaced);
            else deck[replaced]--;
            deck.Add(upgrade, 1);
        }
        for (int seed = 1; seed <= 60; seed++)
        {
            var game = run.StartRankedMatch(hero, deck, seed);
            if (game.CurrentPlayer == game.Player2) Check(game.Process(EndTurnTask.Any(game.Player2)), "reach the first turn");
            var player = game.Player1;
            var card = player.HandZone.FirstOrDefault(card => card.Card.Id == upgrade);
            if (card == null) { run.CancelMatch(game); continue; }
            Check(game.Process(PlayCardTask.Minion(player, card)) && game.Process(ConcedeTask.Any(game.Player2)),
                "play a crafted card drawn from the ranked deck");
            run.SettleMatchWithReward();
            Check(Progress(run, "Upgrade").Completed && Progress(run, "Opening").Value == 1,
                "a crafted card counts for acquisition and paid early mana");
            return;
        }
        throw new Exception("Could not test an upgrade drawn into the opening hand.");
    }

    private static Game Start(CampaignRun run, string hero, int seed)
    {
        var game = run.StartRankedMatch(hero, run.DefaultDeck(hero).Cards, seed);
        if (game.CurrentPlayer == game.Player2) Check(game.Process(EndTurnTask.Any(game.Player2)), "hand the turn to the player");
        game.Player1.BaseMana = 10;
        return game;
    }

    private static Minion AddMinion(Controller controller, string id) =>
        (Minion)Entity.FromCard(controller, controller.Game.CampaignCards.FromId(id), zone: controller.BoardZone);

    private static CampaignMissionProgress Progress(CampaignRun run, string id) =>
        run.Missions.Single(progress => progress.Mission.Key == id);

    private static CampaignRun StartWithCompleted(CampaignRules rules, int seed, params string[] keys)
    {
        var run = new CampaignRun(rules, seed);
        var save = Save(run);
        var missions = keys.Select(key => Progress(run, key).Mission).ToArray();
        save.Element("Missions")!.Add(missions.Select(mission =>
            new XElement("Progress", new XAttribute("id", mission.Key), new XAttribute("value", mission.Target))));
        save.Element("Roadmaps")!.Add(new XElement("Era", new XAttribute("id", rules.EraId),
            new XAttribute("scrolls", missions.Sum(mission => mission.Scrolls) / 10), new XAttribute("claimed", 0)));
        using var data = new MemoryStream();
        save.Save(data);
        data.Position = 0;
        return CampaignRun.Read(rules, data);
    }

    private static XElement Save(CampaignRun run)
    {
        using var data = new MemoryStream();
        run.Write(data);
        data.Position = 0;
        return XElement.Load(data);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Classic missions: " + message);
    }
}
