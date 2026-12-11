using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CampaignTacticsProof
{
    internal static void Run(CampaignRules classicRules, CampaignCardCatalog naxx)
    {
        var classic = classicRules.Cards;
        CheckPaladinOpening(classic);
        CheckTargetedEffects(classicRules);
        CheckVisibleLethalDefense(classic);
        CheckBoardClears(naxx);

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

    private static void CheckTargetedEffects(CampaignRules rules)
    {
        var decks = rules.LadderOpponents.Decks.Where(deck => deck.Cards.Any(card => card.Id == "EX1_166"));
        foreach (var deck in decks)
        {
            var game = Start(rules.Cards, CardClass.DRUID, 4, 30, seat: 2);
            var bot = game.CurrentPlayer;
            AddHand(bot, "EX1_166");
            var action = CampaignPilot.Choose(deck, bot, bot.Options());
            Check(action?.Source?.Card.Id == "EX1_166" && action.Target == bot.Opponent.Hero &&
                game.Process(action) && bot.Hero.Health == 30 && bot.Opponent.Hero.Health == 28,
                deck.Id + " points the chosen damage effect at the opposing hero");
        }

        foreach (var (id, mana, damage) in new[] { ("CS2_141", 3, 1), ("CS2_150", 5, 2) })
        {
            var game = Start(rules.Cards, CardClass.PALADIN, mana, 30, seat: 2);
            var bot = game.CurrentPlayer;
            AddHand(bot, id);
            var action = Choose(game, CampaignDeckPlan.Tempo);
            Check(action?.Source?.Card.Id == id && action.Target == bot.Opponent.Hero &&
                game.Process(action) && bot.Hero.Health == 30 && bot.Opponent.Hero.Health == 30 - damage,
                id + " points its battlecry at the opposing hero in the Arena policy");
        }

        foreach (string secretId in new[] { "EX1_287", "EX1_289" })
        {
            var game = Start(rules.Cards, CardClass.PALADIN, 3, 30, seat: 2);
            var bot = game.CurrentPlayer;
            var enemy = bot.Opponent;
            Check(game.Process(EndTurnTask.Any(bot)), "the opponent gets a turn to play a secret");
            enemy.BaseMana = 3;
            AddHand(enemy, secretId);
            Check(game.Process(enemy.Options().First(task => task.Source?.Card.Id == secretId)) &&
                game.Process(EndTurnTask.Any(enemy)), "the opponent plays the secret and passes");
            bot.BaseMana = 3;
            AddHand(bot, "CS2_141");
            var action = Choose(game, CampaignDeckPlan.Tempo);
            Check(action?.Source?.Card.Id == "CS2_141" && action.Target == enemy.Hero &&
                enemy.SecretZone.Single().Card.Id == secretId && bot.Hero.Health == 30 && enemy.Hero.Health == 30,
                "target selection leaves the real heroes and hidden secret untouched");
        }

        var healing = Start(rules.Cards, CardClass.PRIEST, 2, 30);
        healing.CurrentPlayer.Hero.Damage = 2;
        var heal = Choose(healing, CampaignDeckPlan.Tempo);
        Check(heal?.PlayerTaskType == PlayerTaskType.HERO_POWER && heal.Target == healing.CurrentPlayer.Hero &&
            healing.Process(heal) && healing.CurrentPlayer.Hero.Health == 30, "the bot can still heal its hero");

        var tapGame = Start(rules.Cards, CardClass.WARLOCK, 2, 30);
        var tap = Choose(tapGame, CampaignDeckPlan.Handlock);
        Check(tap?.PlayerTaskType == PlayerTaskType.HERO_POWER && tapGame.Process(tap) &&
            tapGame.CurrentPlayer.Hero.Health == 28 && tapGame.CurrentPlayer.HandZone.Count == 1,
            "the untargeted hero power can spend health to draw");
    }

    private static void CheckVisibleLethalDefense(CampaignCardCatalog classic)
    {
        var game = Start(classic, CardClass.PALADIN, 4, 30, seat: 2);
        var bot = game.CurrentPlayer;
        AddHand(bot, "CS2_182");
        Check(game.Process(bot.Options().First(task => task.Source?.Card.Id == "CS2_182")), "the defender is played");
        PassRound(game);
        bot.BaseMana = 0;
        bot.Hero.Damage = 26;
        bot.BoardZone.Single().Damage = 1;
        AddMinion(bot.Opponent, "CS2_182");
        bot.Opponent.BoardZone.Single().Damage = 1;
        AddMinion(bot.Opponent, "CS2_189");

        var trade = Choose(game, CampaignDeckPlan.Tempo);
        Check(trade?.PlayerTaskType == PlayerTaskType.MINION_ATTACK && trade.Target?.Card.Id == "CS2_182" &&
            game.Process(trade), "trading into the larger attacker prevents visible lethal");
        Check(game.Process(EndTurnTask.Any(bot)), "the bot ends the turn");
        var swing = bot.Opponent.Options().Single(task => task.PlayerTaskType == PlayerTaskType.MINION_ATTACK &&
            task.Target == bot.Hero);
        Check(game.Process(swing) && bot.Hero.Health == 3, "the bot survives the remaining attack");

        foreach (var smallAttackers in new[] { new[] { "CS2_120" }, Enumerable.Repeat("CS2_231", 5).ToArray() })
        {
            var mage = Start(classic, CardClass.MAGE, 2, 30);
            mage.CurrentPlayer.Hero.Damage = 18;
            AddHand(mage.CurrentPlayer, "CS2_024");
            AddMinion(mage.CurrentPlayer.Opponent, "CS2_200");
            mage.CurrentPlayer.Opponent.BoardZone.Single().HasWindfury = true;
            foreach (string id in smallAttackers)
                AddMinion(mage.CurrentPlayer.Opponent, id);
            var freeze = Choose(mage, CampaignDeckPlan.Tempo);
            Check(freeze?.Source?.Card.Id == "CS2_024" && freeze.Target?.Card.Id == "CS2_200" &&
                mage.Process(freeze) && freeze.Target.IsFrozen,
                "freezing the Windfury attacker is better than killing a smaller one");
        }

        var guarded = Start(classic, CardClass.PALADIN, 2, 30, seat: 2);
        var defender = guarded.CurrentPlayer;
        defender.Hero.Damage = 26;
        AddHand(defender, "EX1_058");
        AddMinion(defender, "CS2_231");
        AddMinion(defender, "CS2_200");
        foreach (var minion in defender.BoardZone)
            minion.IsExhausted = true;
        AddMinion(defender.Opponent, "CS2_189");
        AddMinion(defender.Opponent, "CS2_182");
        var taunt = Choose(guarded, CampaignDeckPlan.Tempo);
        Check(taunt?.Source?.Card.Id == "EX1_058" && guarded.Process(taunt) &&
            defender.BoardZone.Single(minion => minion.Card.Id == "CS2_200").HasTaunt,
            "the placement gives Taunt to the minion that can survive the opposing attacks");
    }

    private static void CheckBoardClears(CampaignCardCatalog cards)
    {
        var game = Start(cards, CardClass.PRIEST, 0, 20, seat: 2);
        var priest = game.CurrentPlayer;
        foreach (var id in new[] { "NEW1_020", "NEW1_020", "FP1_001", "CS2_235", "FP1_002" })
            AddMinion(priest, id);
        priest.BoardZone.Single(card => card.Card.Id == "FP1_001").Damage = 1;
        foreach (var minion in priest.BoardZone) minion.IsExhausted = true;
        AddHand(priest, "EX1_621");
        Check(Choose(game, CampaignDeckPlan.Priest).PlayerTaskType == PlayerTaskType.END_TURN,
            "keep Circle when both Pyromancers would damage only the priest's board");

        // The same spell and triggers can be a good clear against a wide opposing board.
        for (int i = 0; i < 6; i++) AddMinion(priest.Opponent, "CS2_172");
        var clear = Choose(game, CampaignDeckPlan.Priest);
        Check(clear.Source?.Card.Id == "EX1_621" && game.Process(clear) && priest.Opponent.BoardZone.IsEmpty,
            "cast Circle when the two Pyromancer triggers win the board");

        game = Start(cards, CardClass.PRIEST, 6, 15, seat: 2);
        priest = game.CurrentPlayer;
        foreach (var id in new[] { "FP1_012", "FP1_002t", "FP1_002t", "FP1_001" }) AddMinion(priest, id);
        PassRound(game);
        priest.BaseMana = 6;
        foreach (var card in priest.HandZone.ToArray()) priest.HandZone.Remove(card);
        priest.BoardZone.Single(card => card.Card.Id == "FP1_001").Damage = 2;
        Entity.FromCard(priest.Opponent, cards.FromId("EX1_295"), zone: priest.Opponent.SecretZone);
        AddMinion(priest.Opponent, "NEW1_021");
        AddHand(priest, "CS2_181", "CS2_117", "CS2_004");
        var doom = priest.Opponent.BoardZone.Single();
        for (int i = 0; i < 4; i++)
        {
            var attack = Choose(game, CampaignDeckPlan.Priest);
            Check(attack.PlayerTaskType == PlayerTaskType.MINION_ATTACK && attack.Target == doom && game.Process(attack),
                $"attack Doomsayer with seven ready damage, action {i + 1} was {attack.PlayerTaskType} {attack.Source?.Card.Id} -> {attack.Target?.Card.Id}");
        }
        Check(doom.Zone == priest.Opponent.GraveyardZone && priest.BoardZone.Count == 4,
            "the priest saves its board");

        game = Start(cards, CardClass.PRIEST, 6, 30, seat: 2);
        priest = game.CurrentPlayer;
        AddMinion(priest.Opponent, "NEW1_021");
        AddHand(priest, "CS2_181", "CS2_117");
        Check(Choose(game, CampaignDeckPlan.Priest).PlayerTaskType == PlayerTaskType.END_TURN,
            "keep both minions in hand when Doomsayer will clear them");
        priest.Opponent.BoardZone.Single().Silence();
        Check(Choose(game, CampaignDeckPlan.Priest).PlayerTaskType == PlayerTaskType.PLAY_CARD,
            "develop normally against a silenced Doomsayer");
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

    internal static void CheckGvgDecisions(CampaignRules rules)
    {
        PlayerTask Next(Game game, string deckId)
        {
            var deck = rules.LadderOpponents.Decks.Single(candidate => candidate.Id == deckId);
            return CampaignPilot.Choose(deck, game.CurrentPlayer, game.CurrentPlayer.Options());
        }

        foreach (string buff in new[] { "GVG_010", "PART_001", "PART_007" })
        {
            var game = Start(rules.Cards, CardClass.PRIEST, rules.Cards.FromId(buff).Cost, 30);
            var bot = game.CurrentPlayer;
            AddHand(bot, buff);
            AddMinion(bot.Opponent, "CS2_182");
            AddMinion(bot, "CS2_172");
            var ally = bot.BoardZone.Single();
            ally.IsExhausted = true;
            var action = Next(game, "gvg-budget-9");
            Check(action.Source?.Card.Id == buff && action.Target == ally && game.Process(action),
                buff + " uses spare mana to buff a friendly minion");
        }

        var paladin = Start(rules.Cards, CardClass.PALADIN, 7, 30);
        AddHand(paladin.CurrentPlayer, "GVG_060");
        var recruit = Next(paladin, "gvg-recruit-paladin");
        Check(recruit.PlayerTaskType == PlayerTaskType.HERO_POWER && paladin.Process(recruit),
            "summon the recruit before Quartermaster");
        var quartermaster = Next(paladin, "gvg-recruit-paladin");
        Check(quartermaster.Source?.Card.Id == "GVG_060" && paladin.Process(quartermaster) &&
            paladin.CurrentPlayer.BoardZone.Single(card => card.Card.Id == "CS2_101t").AttackDamage == 3,
            "the recruit receives the battlecry");

        var rogue = Start(rules.Cards, CardClass.ROGUE, 4, 30);
        var player = rogue.CurrentPlayer;
        AddHand(player, "GVG_023");
        var dagger = Next(rogue, "gvg-oil-rogue");
        Check(dagger.PlayerTaskType == PlayerTaskType.HERO_POWER && rogue.Process(dagger),
            "equip a dagger before Auto-Barber when both fit");
        var barber = Next(rogue, "gvg-oil-rogue");
        Check(barber.Source?.Card.Id == "GVG_023" && rogue.Process(barber) && player.Hero.Weapon.AttackDamage == 2,
            "Auto-Barber buffs the equipped dagger");
        var lastSwing = Start(rules.Cards, CardClass.ROGUE, 6, 30);
        var attacker = lastSwing.CurrentPlayer;
        Check(lastSwing.Process(HeroPowerTask.Any(attacker)), "equip the test dagger");
        attacker.Hero.Weapon.Durability = 1;
        AddHand(attacker, "GVG_022");
        var oil = Next(lastSwing, "gvg-oil-rogue");
        Check(oil.Source?.Card.Id == "GVG_022" && lastSwing.Process(oil) && attacker.Hero.Weapon.AttackDamage == 4,
            "Oil buffs the weapon before its final swing");

        foreach (var (spell, deckId, hero) in new[] { ("GVG_015", "gvg-budget-7", CardClass.WARLOCK),
            ("GVG_038", "gvg-budget-2", CardClass.SHAMAN), ("GVG_045", "gvg-demon-zoo", CardClass.WARLOCK),
            ("GVG_073", "gvg-face-hunter", CardClass.HUNTER) })
        {
            var game = Start(rules.Cards, hero, rules.Cards.FromId(spell).Cost, 30);
            AddHand(game.CurrentPlayer, spell);
            AddMinion(game.CurrentPlayer.Opponent, "CS2_172");
            var victim = game.CurrentPlayer.Opponent.BoardZone.Single();
            var removal = Next(game, deckId);
            Check(removal.Source?.Card.Id == spell && removal.Target == victim && game.Process(removal) &&
                victim.Zone == game.CurrentPlayer.Opponent.GraveyardZone, spell + " removes a two-health attacker");
        }

        var opening = Start(rules.Cards, CardClass.WARLOCK, 2, 30);
        AddHand(opening.CurrentPlayer, "EX1_162", "FP1_007", "EX1_162", "FP1_022", "GVG_015");
        AddMinion(opening.CurrentPlayer.Opponent, "CS2_189");
        var development = Next(opening, "gvg-demon-zoo");
        Check(development.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
            development.Source.Card.Type == CardType.MINION && opening.Process(development),
            "Zoo develops its empty board and saves Darkbomb against a lone 1/1");

        var hunter = Start(rules.Cards, CardClass.HUNTER, 5, 30);
        AddHand(hunter.CurrentPlayer, "FP1_002", "EX1_538", "EX1_534", "GVG_073");
        AddMinion(hunter.CurrentPlayer, "DS1_175");
        hunter.CurrentPlayer.BoardZone.Single().IsExhausted = true;
        AddMinion(hunter.CurrentPlayer.Opponent, "CS2_182");
        var hunt = Next(hunter, "gvg-budget-5");
        Check(hunt.Source?.Card.Id == "FP1_002" && hunter.Process(hunt),
            "develop the board when Cobra Shot would leave the opposing Yeti alive");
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
