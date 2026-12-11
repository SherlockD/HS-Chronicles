using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class BlackrockEncounterProof
{
    internal static void Run()
    {
        int asset = 0;
        var cards = CampaignCardCatalog.Load("blackrock-mountain", (_, _) => ++asset);
        foreach (bool heroic in new[] { false, true })
        {
            string suffix = heroic ? "H" : "";
            Game Start(int bossNumber, int armor = 0)
            {
                string id = $"BRMA{bossNumber:00}_" + (bossNumber == 17 ? "2" : "1") + suffix;
                var deck = Enumerable.Repeat(cards.FromId("CS2_182"), 24).ToList();
                var opponent = deck.ToList();
                if (bossNumber == 8 && heroic) opponent.Add(cards.FromId("CS2_077"));
                var game = new Game(new GameConfig { CampaignCards = cards, Player1HeroCard = cards.FromId("HERO_01"),
                    Player2HeroCard = cards.FromId(id), Player1Deck = deck, Player2Deck = opponent,
                    StartPlayer = 1, RandomSeed = 17, SkipMulligan = true, Logging = false });
                game.Player2.Hero.Armor = armor;
                CampaignBlackrockEncounter.Setup(game);
                var power = game.Player2.Hero.HeroPower;
                if (power.IsPassiveHeroPower) power.Power.Trigger?.Activate(power);
                game.StartGame();
                return game;
            }
            Game AtBossTurn(int number)
            {
                var game = Start(number);
                Pass(game);
                game.Player2.BaseMana = 10;
                return game;
            }
            CheckOptionalSummon(AtBossTurn(9), "BRMA09_5" + suffix);
            if (!heroic) CheckOptionalSummon(AtBossTurn(14), "BRMA14_10");

            var g = AtBossTurn(1);
            int remaining = g.Player2.DeckZone.Count;
            UsePower(g);
            Check(g.Player2.BoardZone.Count == (heroic ? 2 : 1) && g.Player1.BoardZone.Count == 1
                && g.Player2.DeckZone.Count == remaining - g.Player2.BoardZone.Count, "Pile On recruits from each deck");
            var bouncer = Summon(g.Player1, "BRMA01_3");
            Play(g, "EX1_407");
            Check(g.Player2.BoardZone.IsEmpty && g.Player1.BoardZone.Single() == bouncer, "Brawl winner");

            g.Player2.BaseMana = 10;
            g.Player2.UsedMana = 0;
            Play(g, "BRMA01_4");
            Check(g.Player2.BoardZone.Count == 4 && g.Player2.BoardZone.All(m => m.HasTaunt && m.Card.Id == "BRMA01_4t"), "four Guzzlers");

            g = Start(2);
            Pass(g);
            Check(g.Player2.BaseMana == (heroic ? 4 : 1), "Grimstone starting mana");
            UsePower(g);
            Check(g.Player2.BoardZone.Single().HasTaunt, "Spectator");

            g = AtBossTurn(3);
            var moira = Summon(g.Player2, "BRMA03_3" + suffix);
            var other = Summon(g.Player1, "CS2_182");
            moira.IsExhausted = false;
            g.DeathProcessingAndAuraUpdate();
            Check(!g.Player2.Hero.HeroPower.IsPlayable && !moira.ValidAttackTargets.Contains(other), "Moira protects the player");
            new SabberStoneCore.Tasks.SimpleTasks.ControlTask(SabberStoneCore.Tasks.SimpleTasks.EntityType.TARGET)
                .Process(g, g.Player1, g.Player1.Hero, moira);
            g.DeathProcessingAndAuraUpdate();
            Check(!g.Player2.Hero.HeroPower.IsPlayable && !g.Player1.HeroPowerDisabled, "stolen Moira still forbids only the Firelord power");
            moira.Destroy();
            g.DeathProcessingAndAuraUpdate();
            UsePower(g, g.Player1.Hero);
            Check(g.Player1.PlayState == PlayState.LOST, "Power of the Firelord kills the player");

            g = AtBossTurn(4);
            var first = Summon(g.Player2, "BRMA04_3" + suffix);
            var second = Summon(g.Player2, "BRMA04_3" + suffix);
            first.Damage = first.BaseHealth - 1;
            second.Damage = second.BaseHealth - 1;
            UsePower(g);
            Check(g.Player1.Hero.Damage == (heroic ? 12 : 4), "two Firesworn dying in one pulse");
            Play(g, "BRMA04_4" + suffix);
            Check(g.Player2.BoardZone.Count == 3 && g.Player2.OverloadOwed == 2, "Rock Out and Overload");

            g = AtBossTurn(5);
            UsePower(g);
            Check(g.Player1.Hero.Damage == (heroic ? 10 : 5), "unspent mana");
            var bomb = Summon(g.Player1, "CS2_182");
            Play(g, "BRMA05_3" + suffix, bomb);
            Pass(g);
            int before = g.Player1.Hero.Health;
            Pass(g);
            Check(g.Player1.Hero.Health == before - (heroic ? 10 : 5), "Living Bomb detonates on Geddon's turn");

            g = AtBossTurn(6);
            UsePower(g);
            Check(g.Player2.BoardZone.Single().Card.Id == "BRMA06_4" + suffix, "acolyte");
            g.Player2.Hero.TakeDamage(g.Player1.Hero, 50);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.Hero.Card.Id == "BRMA06_3" + suffix && g.Player2.Hero.Health == (heroic ? 30 : 8)
                && g.Player2.Hero.Armor == (heroic ? 30 : 8) && g.Player2.PlayState == PlayState.PLAYING, "Ragnaros phase");

            g.Player2.Hero.HeroPower.IsExhausted = false;
            UsePower(g);
            Check(g.Player1.Hero.Damage == (heroic ? 16 : 8), "Ragnaros phase power hits once or twice");

            g = AtBossTurn(7);
            other = Summon(g.Player1, "CS2_182");
            if (!heroic)
            {
                Check(!g.Player2.Hero.HeroPower.IsPlayable, "Omokk needs a damaged target");
                other.Damage = 1;
            }
            UsePower(g);
            Check(other.IsDead, "Omokk destroys an eligible minion");

            Play(g, "BRMA07_3");
            Check(g.Player2.Hero.Armor == 5 && g.Player1.Hero.Damage == 5, "Omokk damages a random enemy and gains armor");

            g = Start(8);
            Check(g.Player1.BaseMana == 1 && g.Player1.HandZone.All(p => p.Cost == 1), "Intense Gaze");
            int total = g.Player2.HandZone.Count + g.Player2.DeckZone.Count;
            Pass(g);
            Check(g.Player2.BaseMana == (heroic ? 2 : 1) && g.Player2.HandZone.Count + g.Player2.DeckZone.Count == total
                && (!heroic || g.IdEntityDic[g.Player2.LastCardDrawn].Card.Id == "CS2_077"), "crystal cap and scripted Sprint");

            other = Summon(g.Player1, "CS2_182");
            Play(g, "BRMA08_3", other);
            Check(other.IsDead && g.Player2.Hero.Armor == 10, "Drakkisath's Command");
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(g.CardById("CS2_034"))
                .Process(g, g.Player2, g.Player2.Hero, null);
            g.AuraUpdate();
            Check(g.Player1.HandZone.All(e => e.Cost == e.Card.Cost) && g.Player1[GameTag.MAXRESOURCES] == 10, "replacing Intense Gaze restores costs and mana cap");

            g = AtBossTurn(9);
            UsePower(g);
            Check(g.Player2.BoardZone.Count == 3 && g.Player2.BoardZone.All(p => p.Card.Id == "BRMA09_2" + suffix + "t")
                && g.Player2.Hero.HeroPower.Card.Id != "BRMA09_2" + suffix && g.Player2.Hero.HeroPower.IsExhausted, "Rend changes power");

            foreach (int number in new[] { 3, 4, 5 })
            {
                foreach (var m in g.Player2.BoardZone.ToArray()) m.Destroy();
                g.DeathProcessingAndAuraUpdate();
                string powerId = "BRMA09_" + number + suffix;
                new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(g.CardById(powerId)).Process(g, g.Player2, g.Player2.Hero, null);
                g.Player2.UsedMana = 0;
                UsePower(g);
                Check(g.Player2.BoardZone.Count == (number == 3 ? 2 : 1) && g.Player2.BoardZone.All(m => m.Card.Id == powerId + "t"), powerId);
            }
            var legend = Summon(g.Player1, "EX1_298");
            Play(g, "BRMA09_6", legend);
            Check(legend.IsDead, "The True Warchief destroys a legendary minion");

            g = AtBossTurn(10);
            var egg = Summon(g.Player2, "BRMA10_4" + suffix);
            egg.BaseHealth = heroic ? 4 : 3;
            UsePower(g);
            Check(g.Player2.BoardZone.Count == 2 && g.Player2.BoardZone[0].Card.Id == "BRMA10_5" + suffix
                && g.Player2.BoardZone[1].Card.Id == "BRMA10_4" + suffix, "Rookery hatches the older egg");

            g.Player2.AddHeroAndPower(g.CardById("BRM_027h"));
            g.Player2.BoardZone[1].BaseHealth = heroic ? 5 : 4;
            g.AuraUpdate();
            Check(g.Player2.BoardZone.All(m => m.Card.Id == "BRMA10_5" + suffix), "eggs hatch after boss hero replacement");

            g = AtBossTurn(11);
            g.Player2.BaseMana = 3;
            int playerDeck = g.Player1.DeckZone.Count, bossDeck = g.Player2.DeckZone.Count;
            UsePower(g);
            Check(playerDeck - g.Player1.DeckZone.Count == (heroic ? 3 : 2) && bossDeck - g.Player2.DeckZone.Count == (heroic ? 3 : 2)
                && g.Player2.BaseMana == (heroic ? 4 : 3), "Essence of the Red");

            Play(g, "BRMA11_3");
            Check(g.Player1.Hero.Damage == 2, "Burning Adrenaline");

            g = Start(12);
            g.Player2.Hero.Damage = 9;
            foreach (string affliction in new[] { "4", "3", "5", "7", "6" })
            {
                Pass(g);
                Pass(g);
                Check(g.Player1.HandZone.Any(c => c.Card.Id == "BRMA12_" + affliction + suffix), "Brood Affliction " + affliction);
                if (affliction == "4") Check(g.Player2.Hero.Damage == (heroic ? 3 : 7), "green heals on player turn");
                foreach (var filler in g.Player1.HandZone.Where(e => e.Card.Id == "CS2_182").ToArray()) g.Player1.HandZone.Remove(filler);
            }
            var discounted = g.Player2.HandZone.First(p => p.Card.Id == "CS2_182");
            Check(discounted.Cost == discounted.Card.Cost - (heroic ? 3 : 1), "bronze discounts enemy minions");
            g.Player1.BaseMana = 10;
            var bronze = g.Player1.HandZone.First(c => c.Card.Id == "BRMA12_7" + suffix);
            Check(g.Process(PlayCardTask.Any(g.Player1, bronze)) && discounted.Cost == discounted.Card.Cost, "casting bronze removes its discount");

            // Free hand slots make the duplicate draw observable.
            foreach (var filler in g.Player2.HandZone.ToArray()) g.Player2.HandZone.Remove(filler);
            Pass(g);
            Check(g.Player2.HandZone.Count == 2 && g.Player2.HandZone[0].Card == g.Player2.HandZone[1].Card, "black copies boss draw");
            int spellCost = g.CardById("BRMA_01").Cost;
            var flame = Entity.FromCard(g.Player2, g.CardById("BRMA_01"), zone: g.Player2.HandZone);
            g.AuraUpdate();
            Check(flame.Cost == Math.Max(0, spellCost - (heroic ? 3 : 1)), "blue discounts spells");
            g.Player2.BaseMana = 10;
            Check(g.Process(PlayCardTask.Any(g.Player2, flame)) && g.Player2.Hero.Armor == 4 && g.Player2.HandZone.Count == 6,
                "Flameheart draw and armor with black affliction");

            var dragonkin = Summon(g.Player2, "BRMA12_8t");
            int attack = dragonkin.AttackDamage;
            Pass(g);
            Play(g, "BRMA11_3");
            Check(dragonkin.AttackDamage == attack + 2 && dragonkin.Health == dragonkin.Card.Health + 2, "Chromatic Dragonkin grows from enemy spell");

            g = AtBossTurn(13);
            bossDeck = g.Player2.DeckZone.Count;
            UsePower(g);
            Check(g.Player2.Hero.Card.Id == "BRMA13_3" + suffix && g.Player2.RemainingMana == 10 && g.Player2.Hero.Armor == (heroic ? 50 : 30)
                && bossDeck - g.Player2.DeckZone.Count == 2, "True Form");
            for (int i = 0; i < 3; i++) Pass(g);
            int Gifts() => g.Player1.HandZone.Count(p => p.Card.Id.StartsWith("BRMA13_"));
            Check(Gifts() == 1, "first gift on turn three"); Pass(g); Pass(g);
            Check(Gifts() == (heroic ? 1 : 2), "Ragnaros gift frequency");
            other = Summon(g.Player2, "CS2_182");
            Play(g, "BRMA13_5", other);
            Check(other.IsDead, "Son of the Flame deals six");
            before = g.Player2.Hero.Armor;
            Play(g, "BRMA13_8");
            Check(g.Player2.Hero.Armor == before - 8, "DIE, INSECT! hits a random enemy");
            Pass(g);
            foreach (var held in g.Player2.HandZone.ToArray()) g.Player2.HandZone.Remove(held);
            UsePower(g);
            Check(g.Player2.HandZone.Single().Card.Class == CardClass.WARRIOR, "Wild Magic grants a spell of opponent class");

            g = AtBossTurn(14);
            foreach (var step in new[] { "2", "4", "6", "8" })
            {
                Check(g.Player2.Hero.HeroPower.Card.Id == "BRMA14_" + step + suffix, "Omnotron activation " + step);
                g.Player2.Hero.HeroPower.IsExhausted = false;
                g.Player2.UsedMana = 0;
                UsePower(g);
            }
            Check(g.Player2.Hero.HeroPower.Card.Id == "BRMA14_10" + suffix && g.Player2.BoardZone.Count == 4
                && g.Player2.CurrentSpellPower == 2 && g.Player1.CurrentSpellPower == 2, "four Trons and shared spell damage");

            var magmatron = g.Player2.BoardZone.Last();
            g.Player2.UsedMana = 0;
            g.Player2.Hero.HeroPower.IsExhausted = false;
            UsePower(g);
            Check(g.Player2.BoardZone.Count == 5, "final Omnotron power summons a random Tron");
            Play(g, "BRMA14_11");
            Check(g.Player2.RemainingMana == g.Player2.BaseMana, "Recharge refills empty crystals");
            Check(magmatron.Card.Id == "BRMA14_9" + suffix, "Magmatron after Electron");
            Pass(g);
            g.Player1.BaseMana = 10;
            Play(g, "CS2_182");
            Check(g.Player1.Hero.Damage == 2 * g.Player2.BoardZone.Count(m => m.Card.Id == "BRMA14_9" + suffix), "Magmatron burns card player");

            g = AtBossTurn(15);
            var minion = Play(g, "CS2_182") as Minion;
            Check(minion.AttackDamage == 5 + (heroic ? 2 : 0) && minion.Health == 4 + (heroic ? 2 : 0), "Maloriak swaps summoned minion");
            Play(g, "BRMA15_3");
            Check(g.Player2.BoardZone.Count(m => m.Card.Id == "BRMA15_4" && m.HasCharge) == 3, "three charging aberrations");
            Pass(g);
            g.Player1.BaseMana = 10;
            minion = Play(g, "CS2_182") as Minion;
            Check(minion.AttackDamage == 5 && minion.Health == 4, "opposing player gets only swap");

            g = Start(16);
            Check(g.Player1.HandZone.Count(p => p.Card.Id == "BRMA16_4") == (heroic ? 0 : 3), "starting gongs");
            Pass(g); UsePower(g);
            g.Player2.BaseMana = 10;
            other = Summon(g.Player1, "CS2_182");
            Play(g, "BRMA16_3", other);
            Check(other.Damage == 3 && g.Player2.Hero.Weapon.AttackDamage == 3, "Sonic Breath damages a minion and charges weapon");
            Pass(g);
            g.Player1.BaseMana = 10;
            Play(g, "CS2_182");
            Check(g.Player2.Hero.Weapon.AttackDamage == 4, "Dragonteeth hears played card");
            Play(g, "BRMA16_4");
            Check(g.Player2.Hero.Weapon == null, "gong breaks weapon");

            g = Start(17, 10);
            Pass(g);
            g.Player2.BaseMana = 10;
            UsePower(g);
            Check(g.Player2.BoardZone.Count == 2 && g.Player2.BoardZone.All(m => m.Card.Id == "BRMA17_6" + suffix), "Bone Constructs");
            other = Summon(g.Player1, "CS2_182");
            Play(g, "BRMA17_4");
            Check(other.Damage == 2 && g.Player2.BoardZone.IsEmpty, "LAVA! hits both boards");
            g = Start(17, 10);
            var playerMinion = Summon(g.Player1, "CS2_182");
            g.Player2.Hero.TakeDamage(playerMinion, 14);
            Check(g.Player2.Hero.Card.Id == "BRMA17_3" + suffix && g.Player2.Hero.Weapon.Card.Id == "BRMA17_9", "Onyxia phase");
            Pass(g);
            foreach (int damage in new[] { 1, 2, 1, 3, 1, 4, 0, 20 })
            {
                g.Player1.Hero.Damage = 0;
                g.Player2.Hero.HeroPower.IsExhausted = false;
                UsePower(g);
                Check(g.Player1.Hero.Damage == damage, "Nefarian breath " + damage);
            }
            g.Player2.Hero.TakeDamage(playerMinion, 50);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.Hero.Card.Id == "BRMA17_2" + suffix && g.Player2.Hero.Health == 26 && playerMinion.IsDead
                && g.Player2.Hero.Weapon == null, "Nefarian returns with retained health and clears player minions");
            g = Start(17, 10);
            g.Player2.Hero.TakeDamage(g.Player1.Hero, 40);
            g.DeathProcessingAndAuraUpdate();
            Check(g.Player2.PlayState is (PlayState.LOSING or PlayState.LOST) && g.Player2.Hero.Card.Id == "BRMA17_2" + suffix,
                "lethal hit through armor skips Onyxia " + g.Player2.PlayState + " " + g.Player2.Hero.Card.Id);
        }
        Console.WriteLine("Blackrock encounter effects passed for 17 Normal and 17 Heroic bosses.");
    }

    private static void CheckOptionalSummon(Game game, string powerId)
    {
        var boss = game.Player2;
        var encounter = CampaignEraCatalog.Installed.FindAdventure("blackrock-mountain").Encounters
            .Single(e => e.HeroId == boss.Hero.Card.Id && e.PlayerHeroId == null);
        new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(game.CardById(powerId)).Process(game, boss, boss.Hero, null);
        foreach (var card in boss.HandZone.ToArray()) boss.HandZone.Remove(card);
        boss.BaseMana = boss.Hero.HeroPower.Cost;
        PlayerTask Decide() => encounter.ChooseAction(boss, boss.Options());

        var fireball = Entity.FromCard(boss, game.CardById("CS2_029"), zone: boss.HandZone);
        game.Player1.Hero.Damage = game.Player1.Hero.BaseHealth - 6;
        var lethal = Decide();
        Check(lethal.Source == fireball && lethal.ActionTarget == game.Player1.Hero, "keep lethal before " + powerId);
        boss.HandZone.Remove(fireball);

        boss.UsedMana = 1;
        Check(Decide().PlayerTaskType == PlayerTaskType.END_TURN, "cannot afford " + powerId);
        boss.UsedMana = 0;
        Check(Decide().PlayerTaskType == PlayerTaskType.HERO_POWER, "use spare mana for " + powerId);
        while (!boss.BoardZone.IsFull) Summon(boss, "CS2_182");
        Check(Decide().PlayerTaskType != PlayerTaskType.HERO_POWER, "no room for " + powerId);
    }

    private static void Pass(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "end turn");
    private static void UsePower(Game g, ICharacter target = null) =>
        Check(g.Process(HeroPowerTask.Any(g.CurrentPlayer, target)), "use " + g.CurrentPlayer.Hero.HeroPower.Card.Id);
    private static Minion Summon(Controller c, string id) => (Minion)Entity.FromCard(c, c.Game.CardById(id), zone: c.BoardZone);
    private static IPlayable Play(Game g, string id, ICharacter target = null)
    {
        var c = g.CurrentPlayer;
        var actor = Entity.FromCard(c, g.CardById(id), zone: c.HandZone);
        Check(g.Process(PlayCardTask.Any(c, actor, target)), "play " + id);
        return actor;
    }
    private static void Check(bool value, string text)
    {
        if (!value) throw new InvalidOperationException("Blackrock encounter proof: " + text);
    }
}
