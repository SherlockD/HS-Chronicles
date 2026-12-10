using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NaxxAdventureProof
{
    internal static void Run()
    {
        var catalog = CampaignEraCatalog.Installed;
        var era = catalog.Find("curse-of-naxxramas");
        int nextAsset = 0;
        var rules = CampaignRules.Load(era, (_, _) => ++nextAsset);
        VerifyCombatMissions(rules);
        var run = new CampaignRun(rules, 34);
        var (hero, deck) = run.DefaultDeck();
        var encounters = rules.Encounters;
        int[] scenarios = [273, 274, 278, 275, 276, 277, 279, 280, 281, 282, 283, 284, 285, 287, 286];
        string[][] rewardIds =
        [
            ["FP1_002"], ["FP1_017"], ["FP1_007", "FP1_010"],
            ["FP1_027"], ["FP1_024"], ["FP1_012", "FP1_030"],
            ["FP1_029"], ["FP1_008"], ["FP1_009", "FP1_031"],
            ["FP1_028"], ["FP1_004"], ["FP1_001"], ["FP1_016", "FP1_015", "FP1_014"],
            ["FP1_003"], ["FP1_005", "FP1_013"]
        ];
        int startingCopies = run.Collection.Values.Sum();
        int[] dustRewards = [0, 0, 500, 0, 0, 600, 0, 0, 500, 0, 0, 0, 600, 0, 700];
        int[] costs = [2, 2, 3, 0, 1, 2, 2, 2, 5, 4, 2, 2, 0, 0, 0];
        Check(encounters.Select(encounter => encounter.ScenarioId).SequenceEqual(scenarios), "scenario order");
        var startingDecks = new List<string>();
        Check(encounters.GroupBy(encounter => encounter.WingTitle).Select(wing => wing.Count()).SequenceEqual([3, 3, 3, 4, 2]),
            "wing order");
        Check(encounters.Skip(1).All(encounter => !run.IsAdventureUnlocked(encounter)), "only the first boss starts unlocked");
        Reject<InvalidOperationException>(() => run.StartAdventure(hero, deck, encounters[1], 111), "locked boss starts");

        var first = encounters[0];
        var game = run.StartAdventure(hero, deck, first, 112);
        Lethal(game, game.Player1);
        Check(game.Player1.PlayState == PlayState.LOST && run.SettleMatchWithReward().Copies == 0 &&
            !run.IsAdventureUnlocked(encounters[1]), "lethal loss does not advance");
        game = run.StartAdventure(hero, deck, first, 113);
        Check(game.Process(ConcedeTask.Any(game.Player1)) && run.SettleMatchWithReward().Copies == 0 &&
            !run.IsAdventureUnlocked(encounters[1]), "concession does not advance");
        run.CancelMatch(run.StartAdventure(hero, deck, first, 114));
        Check(!run.IsAdventureUnlocked(encounters[1]), "interrupted match does not advance");

        for (int i = 0; i < encounters.Count; i++)
        {
            var encounter = encounters[i];
            Check(run.IsAdventureUnlocked(encounter), "unlocked " + encounter.ScenarioId);
            Check(encounters.Skip(i + 1).All(next => !run.IsAdventureUnlocked(next)), "no jumps from " + encounter.ScenarioId);
            game = run.StartAdventure(hero, deck, encounter, 1100 + i);
            startingDecks.Add(encounter.ScenarioId + " " + string.Join(",",
                game.Player2.HandZone.Concat(game.Player2.DeckZone).Where(card => card.Card != game.CampaignCards.FromId("GAME_005"))
                    .GroupBy(card => card.Card.Id).OrderBy(row => row.Key, StringComparer.Ordinal)
                    .Select(row => row.Key + "=" + row.Count())));
            var boss = game.Player2.Hero;
            Check(game.CampaignCards == rules.Cards && boss.Card.Id == encounter.HeroId && boss.HeroPower.Card.Id == encounter.HeroPowerId &&
                boss.Health == (encounter.BossHealth ?? boss.Card.Health) && boss.Armor == encounter.BossArmor &&
                boss.Weapon?.Card.Id == encounter.BossWeaponId && boss.HeroPower.Cost == costs[i] &&
                game.Player2.BoardZone.Select(minion => minion.Card.Id).SequenceEqual(encounter.BossBoard) &&
                game.Player1.BoardZone.Select(minion => minion.Card.Id).SequenceEqual(encounter.PlayerBoard),
                "start state " + encounter.ScenarioId);
            VerifyPower(game, encounter.ScenarioId);
            if (encounter.SkipBossDraw) VerifyPatchwerk(game);
            Lethal(game, game.Player2);
            Check(game.Player1.PlayState == PlayState.WON, "lethal victory " + encounter.ScenarioId);
            var expected = rewardIds[i];
            int dustBefore = run.Dust;
            int scrollsBefore = run.Roadmap(rules.EraId).Scrolls;
            if (i == 0 || encounter.ScenarioId == 285)
            {
                Reject<IOException>(() => run.SettleMatchWithReward(_ => throw new IOException()), "failed victory write");
                Check(!run.HasWonAdventure(encounter) && !run.IsAdventureUnlocked(encounters[i + 1]) &&
                    run.Dust == dustBefore && run.Roadmap(rules.EraId).Scrolls == scrollsBefore &&
                    expected.All(id => !run.Collection.ContainsKey(id)), "victory, quests and earned rewards roll back together");
            }
            var reward = run.SettleMatchWithReward();
            Check(reward.Gold == 0 && reward.Dust == dustRewards[i] && run.Dust == dustBefore + dustRewards[i] && reward.TotalCopies == expected.Length + 1 &&
                reward.Cards.Select(card => card.CardId).SequenceEqual(expected) &&
                reward.CardId == expected[0] && reward.Copies == 2, "reward " + encounter.ScenarioId);
            using var save = new MemoryStream();
            run.Write(save);
            save.Position = 0;
            run = CampaignRun.Read(rules, save);
            Check(run.HasWonAdventure(encounter) && run.Collection[expected[0]] == 2 &&
                expected.Skip(1).All(id => run.Collection[id] == 1), "persisted rewards " + encounter.ScenarioId);
        }
        Check(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", startingDecks)))) ==
            "3932F3E2337C08B90933540EA8CF60C6A7831D7E3B2AA060A6D8694E8D76FA59",
            "all starting deck IDs and counts match the reconciled Normal lists");

        Check(rewardIds.SelectMany(ids => ids).Distinct().Count(id => run.Collection.ContainsKey(id)) == 21 &&
            run.Collection.Values.Sum() == startingCopies + 36, "all normal victories grant 36 copies across 21 cards");

        Check(run.Missions.Where(row => row.Mission.Group == CampaignMissionGroup.Adventure).All(row => row.Completed) &&
            run.Roadmap(rules.EraId).Rewards.TakeLast(2).Select(reward => reward.Scrolls).SequenceEqual([1230, 1390]),
            "all adventure quests are complete and the old final tier stays in place");
        var awarded = run.Collection;
        run.Disenchant("FP1_015");
        foreach (var encounter in new[] { first, encounters.Single(item => item.ScenarioId == 285) })
        {
            game = run.StartAdventure(hero, deck, encounter, 1200);
            Lethal(game, game.Player2);
            var reward = run.SettleMatchWithReward();
            Check(reward.Copies == 0 && reward.Dust == 0, "repeat fight does not grant rewards " + encounter.ScenarioId);
        }
        var remaining = run.Collection;
        Check(remaining.Count == awarded.Count - 1 && !remaining.ContainsKey("FP1_015") &&
            remaining.All(card => awarded[card.Key] == card.Value) && run.RankLabel == "Bronze 10",
            "replay preserves the remaining collection, disenchant and ladder");

        using var persisted = new MemoryStream();
        run.Write(persisted);
        persisted.Position = 0;
        var tampered = XDocument.Load(persisted);
        VerifyLegacyScrollCap(rules, run, tampered.Root);
        tampered.Root.Element("AdventureWins").Elements().Single(row => (int)row.Attribute("scenario") == 287).Remove();
        using var invalid = new MemoryStream();
        tampered.Save(invalid);
        invalid.Position = 0;
        Reject<InvalidDataException>(() => CampaignRun.Read(rules, invalid), "profile skips Sapphiron");
        VerifyBossDecisions(run);
        NaxxBossDeckCardsProof.Run(rules.Cards);
        Console.WriteLine("Naxxramas: 15/15 encounter starts and powers, five wings, loss, concede, rewards and restart passed.");
    }

    private static void VerifyBossDecisions(CampaignRun run)
    {
        var (hero, deck) = run.DefaultDeck();
        Game StartBoss(int scenario, int mana)
        {
            var encounter = run.Rules.Encounters.Single(row => row.ScenarioId == scenario);
            var game = run.StartAdventure(hero, deck, encounter, 62000);
            if (game.CurrentPlayer == game.Player1) game.Process(EndTurnTask.Any(game.Player1));
            var boss = game.Player2;
            boss.BaseMana = mana;
            foreach (var card in boss.HandZone.ToArray()) boss.HandZone.Remove(card);
            return game;
        }

        var game = StartBoss(273, 2);
        var boss = game.Player2;
        Entity.FromCard(boss, game.CampaignCards.FromId("CS2_024"), zone: boss.HandZone);
        game.Player1.Hero.Damage = game.Player1.Hero.BaseHealth - 3;
        Check(run.StepOpponent() && boss.PlayState == PlayState.WON, "Anub'Rekhan aims lethal Frostbolt at the player");
        run.CancelMatch(game);

        game = StartBoss(280, 2);
        boss = game.Player2;
        var gothik = run.Rules.Encounters.Single(row => row.ScenarioId == 280);
        PlayerTask Select() => gothik.ChooseAction(boss, boss.Options());
        Check(Select() is HeroPowerTask, "Gothik draws into an empty hand");
        while (!boss.HandZone.IsFull)
            Entity.FromCard(boss, game.CampaignCards.FromId("CS2_182"), zone: boss.HandZone);
        Check(Select() is not HeroPowerTask, "Gothik does not burn the draw with a full hand");
        foreach (var card in boss.HandZone.ToArray()) boss.HandZone.Remove(card);
        foreach (var card in boss.DeckZone.ToArray()) boss.DeckZone.Remove(card);
        Check(Select() is not HeroPowerTask, "Gothik declines a fatigue-only draw");
        run.CancelMatch(game);

        game = StartBoss(283, 3);
        boss = game.Player2;
        var injection = Entity.FromCard(boss, game.CampaignCards.FromId("NAX11_04"), zone: boss.HandZone);
        var ally = boss.BoardZone.Single();
        Check(run.StepOpponent() && injection.Zone.Type == Zone.GRAVEYARD && ally.HasTaunt,
            "Grobbulus buffs his own minion while an enemy is also targetable");
        run.CancelMatch(game);

        game = StartBoss(282, 4);
        boss = game.Player2;
        int health = boss.Hero.Health, durability = boss.Hero.Weapon.Durability;
        Check(run.StepOpponent() && game.Player1.BoardZone.IsEmpty && boss.Hero.Health == health &&
            boss.Hero.Weapon.Durability == durability, "Patchwerk removes a taunt while keeping his weapon attack");
        run.CancelMatch(game);

        game = StartBoss(277, 1);
        boss = game.Player2;
        var sporeburst = Entity.FromCard(boss, game.CampaignCards.FromId("NAX6_04"), zone: boss.HandZone);
        Check(run.StepOpponent() && sporeburst.Zone.Type == Zone.HAND && game.CurrentPlayer == game.Player1,
            "Loatheb keeps Sporeburst when the only opposing minion is a healthy Nerubian Egg");
        run.CancelMatch(game);

        game = StartBoss(286, 6);
        boss = game.Player2;
        var threat = AddMinion(game.Player1, "CS2_182");
        Entity.FromCard(boss, game.CampaignCards.FromId("EX1_283"), zone: boss.HandZone);
        Check(run.StepOpponent() && game.Player1.Hero.IsFrozen, "Kel'Thuzad uses Frost Blast first");
        for (int action = 0; action < 4 && game.CurrentPlayer == boss && !threat.IsFrozen; action++)
            Check(run.StepOpponent(), "Kel'Thuzad's follow-up resolves");
        Check(threat.IsFrozen && !boss.Hero.IsFrozen, "Frost Elemental freezes the opposing attacker");
        run.CancelMatch(game);
    }

    private static void VerifyLegacyScrollCap(CampaignRules rules, CampaignRun run, XElement saved)
    {
        var legacy = new XElement(saved);
        legacy.SetAttributeValue("schemaVersion", "6");
        legacy.SetAttributeValue("dust", run.Dust - 2900);
        legacy.Element("Missions").ReplaceWith(new XElement("Missions", new XAttribute("rankedWins", 3),
            new XAttribute("retiredRewards", 1), run.Missions.Where(row => row.Mission.Group != CampaignMissionGroup.Adventure)
                .Select(row => new XElement("Progress", new XAttribute("id", row.Mission.Key), new XAttribute("value", row.Mission.Target)))));
        var roadmap = legacy.Element("Roadmaps").Elements().Single();
        roadmap.SetAttributeValue("scrolls", 123);
        roadmap.SetAttributeValue("claimed", 1 << 9);
        using var input = new MemoryStream();
        legacy.Save(input);
        input.Position = 0;
        var migrated = CampaignRun.Read(rules, input);
        var track = migrated.Roadmap(rules.EraId);
        Check(migrated.Dust == run.Dust && track.Scrolls == 1390 && track.Rewards[9].Claimed && track.Rewards[10].Unlocked &&
            migrated.Collection.SequenceEqual(run.Collection), "a capped v6 track preserves earlier payouts and adds only adventure credit");
    }

    private static void VerifyCombatMissions(CampaignRules rules)
    {
        var run = new CampaignRun(rules, 50);
        var deck = run.DefaultDeck("HERO_05");
        var first = rules.Encounters[0];
        var game = run.StartAdventure(deck.HeroId, deck.Cards, first, 51);
        if (game.CurrentPlayer == game.Player2)
            Check(game.Process(EndTurnTask.Any(game.Player2)), "pass the turn to the hunter");
        game.Player1.BaseMana = 10;
        Check(game.Process(HeroPowerTask.Any(game.Player1)), "hero power in an adventure");
        Check(game.Process(ConcedeTask.Any(game.Player2)), "finish the adventure win");
        var reward = run.SettleMatchWithReward();
        Check(reward.Missions.Any(row => row.Mission.Key == "HeroPower" && row.Value == 1) &&
            reward.Missions.Any(row => row.Mission.Key == "AdventureFirstWin" && row.Completed) &&
            run.Missions.Where(row => row.Mission.Key is "FirstMatch" or "FirstWin").All(row => row.Value == 0) &&
            run.Ladder.StarIndex == 0 && reward.Gold == 0,
            "an adventure win counts combat and boss quests without granting ranked progress");
    }

    private static void VerifyPatchwerk(Game game)
    {
        var boss = game.Player2;
        var hook = boss.Hero.Weapon;
        Check(boss.HandZone.IsEmpty && boss.DeckZone.IsEmpty && boss.Hero.Fatigue == 0 &&
            hook.Card.Id == "NAX10_02" && hook.AttackDamage == 5 && hook.Durability == 8,
            "Patchwerk receives only the opening Hook");
        Generic.Draw(boss);
        Check(boss.Hero.Fatigue == 1 && boss.Hero.Damage == 1, "forced draw causes fatigue");
        hook.Destroy();
        game.DeathProcessingAndAuraUpdate();
        var returned = boss.HandZone.Single();
        Check(returned.Card == hook.Card && returned.Id != hook.Id && boss.Hero.Weapon == null, "destroyed Hook returns to hand");
        Check(game.Process(EndTurnTask.Any(boss)) && game.Process(EndTurnTask.Any(game.Player1)) &&
            boss.Hero.Fatigue == 1 && boss.HandZone.Single().Id == returned.Id, "Patchwerk skips the next normal draw");
        Generic.Draw(boss);
        Check(boss.Hero.Fatigue == 2 && boss.Hero.Damage == 3, "second forced draw advances fatigue");
    }

    private static void VerifyPower(Game game, int scenario)
    {
        var human = game.Player1;
        var boss = game.Player2;
        if (game.CurrentPlayer == human) Check(game.Process(EndTurnTask.Any(human)), "start boss turn");
        boss.BaseMana = 10;

        switch (scenario)
        {
            case 273:
                Power(game);
                Check(boss.BoardZone.Single() is { AttackDamage: 3, Health: 1 } nerubian && nerubian.Card.Id == "NAX1_03", "Skitter");
                break;
            case 274:
                int handSize = human.HandZone.Count;
                Power(game);
                Check(human.Hero.Damage == handSize, "Rain of Fire");
                break;
            case 278:
                var trapped = human.BoardZone.Single();
                Power(game);
                Check(human.BoardZone.IsEmpty && human.HandZone.Any(card => card.Card == trapped.Card), "Web Wrap");
                break;
            case 275:
                Check(boss.Hero.HeroPower.IsPassiveHeroPower && boss.Options().All(task => task.PlayerTaskType != PlayerTaskType.HERO_POWER),
                    "Raise Dead is passive");
                Kill(AddMinion(human, "CS2_182"));
                Check(boss.BoardZone.Last() is { AttackDamage: 1, Health: 1 } skeleton && skeleton.Card.Id == "NAX4_03", "Raise Dead enemy death");
                int skeletons = boss.BoardZone.Count(minion => minion.Card.Id == "NAX4_03");
                Kill(AddMinion(boss, "CS2_182"));
                Check(boss.BoardZone.Count(minion => minion.Card.Id == "NAX4_03") == skeletons, "Raise Dead ignores friendly deaths");
                break;
            case 276:
                var left = human.BoardZone.First();
                var right = AddMinion(human, "CS2_182");
                Power(game);
                Check(left.Damage == 2 && right.Damage == 0, "Eruption");
                break;
            case 277:
                Power(game);
                Check(human.Hero.Damage == 3, "Necrotic Aura");
                break;
            case 279:
                Power(game, human.Hero);
                Check(human.Hero.Damage == 3, "Unbalancing Strike");
                break;
            case 280:
            case 281:
                int previousDeck = boss.DeckZone.Count;
                Power(game);
                Check(previousDeck - boss.DeckZone.Count == (scenario == 280 ? 1 : 2), "Harvest or Unholy Shadow");
                break;
            case 282:
                var marked = human.BoardZone.Single();
                Power(game, marked);
                Check(marked.Zone.Type == Zone.GRAVEYARD, "Hateful Strike");
                break;
            case 283:
                var opening = boss.BoardZone.Single();
                var friendly = AddMinion(boss, "CS2_231");
                var hostile = AddMinion(human, "CS2_231");
                Power(game);
                Check(opening.IsDead && friendly.IsDead && hostile.IsDead &&
                    boss.BoardZone.Count(minion => minion.Card.Id == "NAX11_03") == 3, "Poison Cloud");
                break;
            case 284:
                var damaged = AddMinion(human, "CS2_182");
                damaged.Damage = 2;
                Power(game);
                Check(human.BoardZone.Concat(boss.BoardZone).All(minion => minion.Health == 1), "Decimate");
                break;
            case 285:
                var yeti = AddMinion(human, "CS2_182");
                Power(game);
                Check(yeti.AttackDamage == 5 && yeti.Health == 4, "Polarity Shift");
                break;
            case 287:
                var frozen = AddMinion(human, "CS2_182");
                frozen.IsFrozen = true;
                var unfrozen = AddMinion(human, "CS2_182");
                Power(game);
                Check(frozen.Zone.Type == Zone.PLAY && unfrozen.Zone.Type == Zone.GRAVEYARD, "Frost Breath");
                break;
            case 286:
                boss.Hero.Damage = 14;
                Power(game);
                Check(human.Hero.Damage == 2 && human.Hero.IsFrozen &&
                    boss.Hero.HeroPower.Card.Id == "NAX15_04" && boss.Hero.HeroPower.Cost == 8 && boss.Hero.HeroPower.IsExhausted, "Frost Blast and phase change");
                Check(game.Process(EndTurnTask.Any(boss)) && game.Process(EndTurnTask.Any(human)), "start Chains turn");
                boss.BaseMana = 10;
                Power(game);
                Check(boss.BoardZone.Any(minion => minion.Card.Id == "FP1_002") && human.BoardZone.IsEmpty, "Chains borrows a minion");
                Check(game.Process(EndTurnTask.Any(boss)) && human.BoardZone.Single().Card.Id == "FP1_002", "Chains returns it at turn end");
                break;
        }
    }

    private static Minion AddMinion(Controller controller, string id) =>
        (Minion)Entity.FromCard(controller, controller.Game.CampaignCards.FromId(id), zone: controller.BoardZone);

    private static void Power(Game game, ICharacter target = null)
    {
        var power = game.Player2.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER && task.ActionTarget == target);
        Check(power != null && game.Process(power), game.Player2.Hero.HeroPower.Card.Id + " is playable");
    }

    private static void Kill(Minion minion)
    {
        minion.Destroy();
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static void Lethal(Game game, Controller loser)
    {
        loser.Hero.TakeDamage(loser.Opponent.Hero, loser.Hero.Health + loser.Hero.Armor);
        game.DeathProcessingAndAuraUpdate();
        Check(game.State == State.COMPLETE, "lethal damage ends the game");
    }

    private static void Reject<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Naxxramas adventure: " + message);
    }
}
