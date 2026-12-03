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
        Check(run.Missions.Count == 33 && run.Missions.Sum(progress => progress.Mission.Scrolls) == 1640 &&
            run.Missions.All(progress => progress.Mission.Group != CampaignMissionGroup.Class && progress.Mission.Key != "ArenaClasses"),
            "common quests replace hero and Arena class switching objectives");
        Check(run.Roadmap(classic.EraId).Rewards.Select(reward => reward.Scrolls)
            .SequenceEqual(new[] { 20, 40, 80, 150, 250, 400, 600, 850, 1100, 1640 }),
            "all original scroll thresholds remain available");
        Check(run.ActiveMissions(CardClass.HUNTER).Select(progress => progress.Mission.Key).SequenceEqual(
                run.ActiveMissions(CardClass.WARRIOR, CardClass.MAGE).Select(progress => progress.Mission.Key)) &&
            run.ActiveMissions(CardClass.HUNTER).Where(progress => progress.Mission.Group == CampaignMissionGroup.Play)
                .Take(4).Select(progress => progress.Mission.Key).SequenceEqual(new[] { "FirstMatch", "Upgrade", "SettledDeck", "SecondDeck" }),
            "every hero starts with the four common chapter quests");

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
            Progress(run, "HeroPower").Value == 1 && Progress(run, "SettledDeck").Value == 1 &&
            Progress(run, "RankedMaster").Value == 1, "the first qualified game advances all its objectives in parallel");
        run.ClaimRoadmapReward(classic, 1);
        Reject(() => run.ClaimRoadmapReward(classic, 1), "the same reward cannot be claimed again");
        Reject(() => run.ClaimRoadmapReward(classic, 2), "a locked reward cannot be claimed");
        var persisted = Save(run);
        Check((int)persisted.Element("Roadmaps")!.Element("Era")!.Attribute("scrolls")! == 4,
            "the profile stores scrolls in the original save units");
        // A v6 profile could earn class scrolls as well as accumulate partial credit toward other classes.
        persisted.Element("Missions")!.Elements("FirstDeckCard").Remove();
        persisted.Element("Missions")!.Add(new XElement("Progress", new XAttribute("id", "Hunter"), new XAttribute("value", 8)),
            new XElement("Progress", new XAttribute("id", "Warrior"), new XAttribute("value", 2)),
            new XElement("Progress", new XAttribute("id", "ArenaClasses"), new XAttribute("value", 2)),
            new XElement("ArenaClass", new XAttribute("id", "HUNTER")), new XElement("ArenaClass", new XAttribute("id", "MAGE")));
        persisted.Element("Roadmaps")!.Element("Era")!.SetAttributeValue("scrolls", 10);
        run = Reload(classic, persisted);
        Check(run.UnopenedPacks == 1 && run.Roadmap(classic.EraId).Scrolls == 100 &&
            Progress(run, "FirstMatch").Completed && Progress(run, "HeroPower").Value == 1 &&
            !run.Roadmap(classic.EraId).Rewards[0].Claimed && run.Roadmap(classic.EraId).Rewards[1].Claimed,
            "reload preserves completed quests, scrolls from retired quests and the exact claim mask");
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
        var migrated = Reload(classic, persisted);
        Check(migrated.UnopenedPacks == 1 && migrated.Roadmap(classic.EraId).Scrolls == 100 &&
            migrated.Roadmap(classic.EraId).Rewards.Where(level => level.Unlocked).All(level => level.Claimed),
            "old direct pack payouts and class rewards survive migration without paying twice");

        for (int seed = 3; !Progress(run, "Legend").Completed && seed < 100; seed++)
        {
            game = Start(run, "HERO_05", seed);
            Check(game.Process(ConcedeTask.Any(game.Player2)), "finish a ladder win");
            run.SettleMatchWithReward();
            if (seed == 4) Check(Progress(run, "SettledDeck").Completed && Progress(run, "RankedRegular").Value == 3,
                "three wins from the first match complete the five-game objective early");
        }
        Check(run.Ladder.LegendReached && run.Missions.Where(progress => progress.Mission.Group == CampaignMissionGroup.Rank)
            .All(progress => progress.Completed), "every ladder threshold pays even when a win skips ranks");
        var total = run.Missions.Where(p => p.Completed).Sum(p => p.Mission.Scrolls) + 60;
        Check(run.Roadmap(classic.EraId).Scrolls == total && Reload(classic, Save(run)).Roadmap(classic.EraId).Scrolls == total,
            "retired scrolls and earned rank milestones survive a second reload");

        CheckFinishedLegacyTrack(classic);
        CheckDeckChanges(classic);
        CheckTrade(classic);
        CheckUpgrade(classic);
        Console.WriteLine("PASS Classic mission inventory, saved progress, payout rollback, qualification, deck changes and parallel combat progress");
    }

    private static void Reject(Action action, string message)
    {
        try { action(); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Classic missions: " + message);
    }

    private static void CheckFinishedLegacyTrack(CampaignRules classic)
    {
        var run = new CampaignRun(classic, 478);
        var save = Save(run);
        var missions = save.Element("Missions")!;
        var replacements = new[] { "SecondDeck", "RankedRegular", "RankedVeteran", "RankedMaster", "ArenaCareer" };
        foreach (var mission in run.Missions.Select(p => p.Mission).Where(m => !replacements.Contains(m.Key)))
            missions.Add(new XElement("Progress", new XAttribute("id", mission.Key), new XAttribute("value", mission.Target)));
        foreach (var (id, value) in new[] { ("Druid", 2), ("Hunter", 8), ("Mage", 3), ("Paladin", 4), ("Priest", 8),
            ("Rogue", 3), ("Shaman", 4), ("Warlock", 4), ("Warrior", 8), ("ArenaClasses", 2) })
            missions.Add(new XElement("Progress", new XAttribute("id", id), new XAttribute("value", value)));
        missions.Add(new XElement("ArenaClass", new XAttribute("id", "HUNTER")), new XElement("ArenaClass", new XAttribute("id", "MAGE")));
        save.Element("Roadmaps")!.Add(new XElement("Era", new XAttribute("id", classic.EraId),
            new XAttribute("scrolls", 164), new XAttribute("claimed", 1023)));

        run = Reload(classic, save);
        foreach (string hero in new[] { "HERO_05", "HERO_08" })
        {
            var game = Start(run, hero, 12);
            Check(game.Process(ConcedeTask.Any(game.Player2)), "complete another ranked match on the old track");
            run.SettleMatchWithReward();
        }
        run = Reload(classic, Save(run));
        Check(Progress(run, "SecondDeck").Completed && run.Roadmap(classic.EraId).Scrolls == 1640 &&
            run.Roadmap(classic.EraId).Rewards.All(reward => reward.Claimed) && run.UnopenedPacks == 0,
            "a fully claimed legacy track retains its balance and cannot issue a second set of packs");
    }

    private static void CheckDeckChanges(CampaignRules classic)
    {
        const string hero = "HERO_05";
        var run = new CampaignRun(classic, 55);
        var original = run.DefaultDeck(hero).Cards;
        var available = run.Collection.Where(pair => !original.ContainsKey(pair.Key) &&
                classic.Cards.FromId(pair.Key).Class == CardClass.NEUTRAL)
            .SelectMany(pair => Enumerable.Repeat(pair.Key, Math.Min(pair.Value, 2))).Take(5).ToArray();
        var removed = original.SelectMany(pair => Enumerable.Repeat(pair.Key, pair.Value)).Take(5).ToArray();
        Check(available.Length == 5, "the starter collection supports a five-card edit");
        Dictionary<string, int> Edit(int count)
        {
            var deck = original.ToDictionary(pair => pair.Key, pair => pair.Value);
            for (int i = 0; i < count; i++)
            {
                if (--deck[removed[i]] == 0) deck.Remove(removed[i]);
                deck[available[i]] = deck.GetValueOrDefault(available[i]) + 1;
            }
            return deck;
        }

        // Real actions on two different turns qualify an ordinary loss for campaign currency and missions.
        void Lose(IReadOnlyDictionary<string, int> deck, int seed)
        {
            var game = run.StartRankedMatch(hero, deck, seed);
            if (game.CurrentPlayer == game.Player2) Check(game.Process(EndTurnTask.Any(game.Player2)), "reach the player's turn");
            for (int turn = 0; turn < 2; turn++)
            {
                game.Player1.BaseMana = 2;
                Check(game.Process(HeroPowerTask.Any(game.Player1)), "act in a qualifying turn");
                if (turn == 0)
                    Check(game.Process(EndTurnTask.Any(game.Player1)) && game.Process(EndTurnTask.Any(game.Player2)), "advance a round");
            }
            game.Player1.PlayState = PlayState.LOSING;
            game.NextStep = Step.FINAL_WRAPUP;
            Check(game.State == State.COMPLETE && run.SettleMatchWithReward().Gold > 0, "settle a qualifying loss");
        }

        var early = run.StartRankedMatch(hero, Edit(5), 1);
        Check(early.Process(ConcedeTask.Any(early.Player1)), "concede before a qualifying match");
        run.SettleMatchWithReward();
        Lose(original, 2);
        Check(Progress(run, "FirstMatch").Completed && !Progress(run, "SecondDeck").Completed &&
            run.Roadmap(classic.EraId).Scrolls == 20 && run.Roadmap(classic.EraId).Rewards[0].Unlocked,
            "the first qualifying loss establishes the comparison deck and earns the first pack");
        run = Reload(classic, Save(run));
        Lose(Edit(4), 3);
        Check(!Progress(run, "SecondDeck").Completed, "four replaced copies do not complete the second build");
        Lose(original.Reverse().ToDictionary(pair => pair.Key, pair => pair.Value), 4);
        Check(!Progress(run, "SecondDeck").Completed, "reordering the opening deck has no effect");
        Lose(Edit(5), 5);
        Check(Progress(run, "SecondDeck").Completed && Progress(run, "SettledDeck").Value == 4,
            "five replaced copies in the same class complete the second build after reload");
        int before = run.Roadmap(classic.EraId).Scrolls;
        run = Reload(classic, Save(run));
        Lose(Edit(5), 6);
        Check(Progress(run, "SettledDeck").Completed && !Progress(run, "FirstWin").Completed &&
            run.Roadmap(classic.EraId).Scrolls == before + Progress(run, "SettledDeck").Mission.Scrolls,
            "five qualifying losses complete the match objective and replaying the build pays once");
    }

    private static void CheckTrade(CampaignRules classic)
    {
        var run = new CampaignRun(classic, 541);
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

    private static CampaignRun Reload(CampaignRules rules, XElement save)
    {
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
