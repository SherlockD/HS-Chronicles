using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NaxxCampaignCardsProof
{
    private const string EraId = "curse-of-naxxramas";
    private const string Yeti = "CS2_182";
    private static CampaignCardCatalog _cards;

    internal static void Run()
    {
        if (!CampaignCardCatalog.IsInstalled(EraId)) return;
        var lookup = new Dictionary<string, int>(StringComparer.Ordinal);
        _cards = CampaignCardCatalog.Load(EraId, (id, _) =>
        {
            if (!lookup.TryGetValue(id, out int value)) lookup.Add(id, value = lookup.Count + 1);
            return value;
        });

        Check(_cards.All.Where(card => card.Set == CardSet.NAXX && card.Collectible).Select(card => card.Id)
            .OrderBy(id => id).SequenceEqual(Enumerable.Range(1, 31).Where(number => number != 6)
                .Select(number => $"FP1_{number:D3}")), "all 30 collectible IDs and no adventure-only cards");
        Check(_cards.All.All(card => card.Implemented), "every card and dependency has an implemented definition");
        Check(_cards.FromId("EX1_116").Cost == 5 && _cards.FromId("CS2_237") is { Cost: 5, ATK: 3, Health: 2 },
            "6485 Leeroy Jenkins and Starving Buzzard");
        VerifySimpleDeathrattles();
        VerifyZoneAndGenerationDeathrattles();
        VerifyPersistentMinions();
        VerifyTriggeredPowers();
        VerifySecrets();
        VerifySpellsWeaponsAndBoss();
        Console.WriteLine("Naxxramas campaign card checks passed.");
    }

    private static void VerifySimpleDeathrattles()
    {
        var game = Start();
        var owner = game.Player1;
        var enemy = game.Player2;
        enemy.Hero.Damage = 8;
        Kill(Summon(owner, "FP1_001"));
        Check(enemy.Hero.Damage == 3 && owner.Hero.Damage == 0, "FP1_001 heals only the opposing hero");

        Kill(Summon(owner, "FP1_002"));
        Check(owner.BoardZone.Count == 2 && owner.BoardZone.All(minion =>
            minion.Card == _cards.FromId("FP1_002t") && minion.AttackDamage == 1 && minion.Health == 1 && !minion.IsRace(Race.BEAST)),
            "FP1_002 summons two 2014 Spectral Spiders, with no minion type");
        Kill(Summon(owner, "FP1_007"));
        Check(owner.BoardZone.Any(minion => minion.Card.Id == "FP1_007t" && minion.AttackDamage == 4 && minion.Health == 4),
            "FP1_007 summons its 4/4 Nerubian");
        Kill(Summon(owner, "FP1_012"));
        Check(owner.BoardZone.Any(minion => minion.Card.Id == "FP1_012t" && minion.HasTaunt && minion.Health == 2),
            "FP1_012 summons a 1/2 Taunt Slime");

        game = Start();
        owner = game.Player1;
        enemy = game.Player2;
        var ally = Summon(owner, Yeti);
        Kill(Summon(owner, "FP1_023"));
        Check(ally.AttackDamage == 4 && ally.Health == 8, "FP1_023 buffs another friendly minion by 3 Health");
        Kill(Summon(owner, "FP1_026"));
        Check(owner.HandZone.Contains(ally) && owner.BoardZone.IsEmpty, "FP1_026 returns a friendly minion to its hand");
        ally = Summon(owner, Yeti);
        var opposing = Summon(enemy, Yeti);
        Kill(Summon(owner, "FP1_024"));
        Check(ally.Health == 4 && opposing.Health == 4 && enemy.Hero.Damage == 0, "FP1_024 damages both sides' minions only");
        int enemyHand = enemy.HandZone.Count;
        Kill(Summon(owner, "FP1_029"));
        Check(enemy.HandZone.Count == enemyHand + 1, "FP1_029 draws for the opposing hero");
    }

    private static void VerifyZoneAndGenerationDeathrattles()
    {
        var game = Start(mage: true);
        var owner = game.Player1;
        var enemy = game.Player2;
        var secret = Entity.FromCard(owner, _cards.FromId("FP1_018"), zone: owner.DeckZone);
        Kill(Summon(owner, "FP1_004"));
        Check(owner.SecretZone.Contains(secret) && !owner.DeckZone.Contains(secret), "FP1_004 moves the secret from deck to secret zone");
        var duplicate = Entity.FromCard(owner, _cards.FromId("FP1_018"), zone: owner.DeckZone);
        Kill(Summon(owner, "FP1_004"));
        Check(owner.SecretZone.Count == 1 && owner.DeckZone.Contains(duplicate), "FP1_004 skips an armed duplicate");

        int deckCount = enemy.DeckZone.Count;
        Kill(Summon(owner, "FP1_009"));
        Check(enemy.DeckZone.Count == deckCount - 1 && enemy.BoardZone.Single().Card.Id == Yeti, "FP1_009 summons rather than copies a deck minion");
        for (int i = enemy.BoardZone.Count; i < Game.MAX_MINIONS_ON_BOARD; i++) Summon(enemy, Yeti);
        deckCount = enemy.DeckZone.Count;
        Kill(Summon(owner, "FP1_009"));
        Check(enemy.DeckZone.Count == deckCount, "FP1_009 retains the card in a deck when its board is full");

        var beasts = Cards.RandomPool(game, PoolDestination.Hand).All.Where(card => card.IsRace(Race.BEAST)).ToHashSet();
        var hand = owner.HandZone.ToHashSet();
        Kill(Summon(owner, "FP1_011"));
        var generated = owner.HandZone.Single(card => !hand.Contains(card));
        Check(generated.Card.Collectible && beasts.Contains(generated.Card) && generated.Card == _cards.FromId(generated.Card.Id),
            "FP1_011 generates a collectible Beast from this campaign catalog");

        game = Start();
        owner = game.Player1;
        var demon = Add(owner, "CS2_065");
        Kill(Summon(owner, "FP1_022"));
        Check(owner.BoardZone.Contains(demon) && !owner.HandZone.Contains(demon), "FP1_022 summons the hand entity");
    }

    private static void VerifyPersistentMinions()
    {
        var game = Start();
        var owner = game.Player1;
        var enemy = game.Player2;
        var shade = Summon(owner, "FP1_005");
        var gargoyle = Summon(owner, "FP1_027");
        var undertaker = Summon(owner, "FP1_028");
        var egg = Summon(owner, "FP1_007");
        gargoyle.TakeDamage(enemy.Hero, 2);
        game.DeathProcessingAndAuraUpdate();
        Check(undertaker.AttackDamage == 2 && undertaker.Health == 3, "FP1_028 gains the original +1/+1 on a friendly Deathrattle summon");
        Pass(game);
        Check(shade.AttackDamage == 2 && gargoyle.Health == 2, "FP1_005 and FP1_027 do not trigger on enemy turn start");
        Pass(game);
        Check(shade.HasStealth && shade.AttackDamage == 3 && shade.Health == 3 && gargoyle.Health == 4,
            "FP1_005 gains +1/+1 and FP1_027 heals to full on own turn start");
        var opposing = Summon(enemy, "FP1_012");
        Play(game, "FP1_016");
        Check(shade.IsSilenced && !egg.HasDeathrattle && !opposing.IsSilenced, "FP1_016 silences only other friendly minions");

        game = Start(mage: true);
        var protectedMinion = Summon(game.Player2, "FP1_008");
        var frostbolt = Add(game.Player1, "CS2_024");
        Check(!game.Player1.Options().Any(option => (option.Source == frostbolt || option is HeroPowerTask) &&
            option.ActionTarget == protectedMinion), "FP1_008 cannot be targeted by spells or hero powers");
        var maexxna = Summon(game.Player1, "FP1_010");
        maexxna.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(game.Player1, maexxna, protectedMinion)) && protectedMinion.Zone.Type == Zone.GRAVEYARD,
            "FP1_010 destroys a minion it damages in combat");
    }

    private static void VerifyTriggeredPowers()
    {
        var game = Start(mage: true);
        var owner = game.Player1;
        var enemy = game.Player2;
        var ooze = (Minion)Play(game, "FP1_003");
        Play(game, "CS2_092", ooze);
        Pass(game);
        Check(owner.BoardZone.Count(minion => minion.Card.Id == "FP1_003" && minion.AttackDamage == 5 && minion.Health == 6) == 2,
            "FP1_003 copies current stats at the end of the turn");
        Pass(game);
        Pass(game);
        Check(owner.BoardZone.Count(minion => minion.Card.Id == "FP1_003") == 2, "FP1_003 only copies once");

        game = Start(mage: true);
        owner = game.Player1;
        enemy = game.Player2;
        var battlecry = Add(owner, "FP1_016");
        var opposingBattlecry = Add(enemy, "FP1_030");
        var noBattlecry = Add(enemy, "FP1_008");
        Play(game, "FP1_017");
        Check(battlecry.Cost == 6 && opposingBattlecry.Cost == 7 && noBattlecry.Cost == 5,
            "FP1_017 raises Battlecry minion cost on both sides only");
        Kill(owner.BoardZone.Single());
        Check(battlecry.Cost == 4 && opposingBattlecry.Cost == 5, "FP1_017 cost aura leaves with the minion");

        game = Start();
        owner = game.Player1;
        enemy = game.Player2;
        Summon(owner, "FP1_013");
        var dead = Summon(owner, Yeti);
        Kill(dead);
        Pass(game);
        Check(owner.BoardZone.Any(minion => minion.Card == dead.Card && minion.Id != dead.Id), "FP1_013 resurrects a friendly death this turn");
        Kill(owner.BoardZone.Single(minion => minion.Card == dead.Card));
        Pass(game);
        Check(owner.BoardZone.Any(minion => minion.Card == dead.Card), "FP1_013 also resurrects on the opposing turn");

        game = Start();
        owner = game.Player1;
        enemy = game.Player2;
        Kill(Summon(owner, "FP1_014"));
        Check(owner.BoardZone.IsEmpty, "FP1_014 does not summon Thaddius before a Feugen dies");
        Kill(Summon(enemy, "FP1_015"));
        Check(enemy.BoardZone.Single().Card.Id == "FP1_014t", "FP1_015 sees FP1_014 in the opposing graveyard");
        Kill(Summon(owner, "FP1_014"));
        Check(owner.BoardZone.Single().Card.Id == "FP1_014t", "FP1_014 sees FP1_015 in the opposing graveyard");

        game = Start(mage: true);
        owner = game.Player1;
        enemy = game.Player2;
        Summon(owner, "FP1_031");
        Kill(Summon(owner, "FP1_002"));
        Check(owner.BoardZone.Count(minion => minion.Card.Id == "FP1_002t") == 4, "FP1_031 doubles friendly minion deathrattles");
        var spell = Add(enemy, "CS2_024");
        var allySpell = Add(owner, "CS2_024");
        Play(game, "FP1_030");
        Check(allySpell.Cost == 2, "FP1_030 excludes its owner's spells");
        Pass(game);
        Check(spell.Cost == 7, "FP1_030 raises enemy spell cost by 5");
        Pass(game);
        Check(spell.Cost == 2, "FP1_030 expires after the next turn");
    }

    private static void VerifySecrets()
    {
        var game = Start(mage: true);
        var owner = game.Player1;
        Cast(game, "FP1_018");
        var friendly = Summon(owner, Yeti);
        Kill(friendly);
        Check(owner.SecretZone.Count == 1, "FP1_018 waits for the opponent's turn");
        Pass(game);
        friendly = Summon(owner, Yeti);
        int copies = owner.HandZone.Count(card => card.Card == friendly.Card);
        Kill(friendly);
        Check(owner.SecretZone.Count == 0 && owner.HandZone.Count(card => card.Card == friendly.Card) == copies + 2,
            "FP1_018 reveals for a friendly death and copies it twice");

        game = Start();
        owner = game.Player1;
        Cast(game, "FP1_020");
        Pass(game);
        Kill(Summon(owner, Yeti));
        Check(owner.SecretZone.Count == 1, "FP1_020 remains armed without a surviving ally");
        var recipient = Summon(owner, Yeti);
        Kill(Summon(owner, Yeti));
        Check(recipient.AttackDamage == 7 && recipient.Health == 7 && owner.SecretZone.Count == 0,
            "FP1_020 buffs a surviving friendly minion by +3/+2");
    }

    private static void VerifySpellsWeaponsAndBoss()
    {
        var game = Start();
        var owner = game.Player1;
        var enemy = game.Player2;
        Summon(owner, "FP1_007");
        Summon(enemy, Yeti);
        Summon(enemy, Yeti);
        Cast(game, "FP1_019");
        Check(owner.BoardZone.Select(minion => minion.Card.Id).SequenceEqual(new[] { "FP1_007t", "FP1_019t" }) &&
            enemy.BoardZone.Count == 2 && enemy.BoardZone.All(minion => minion.Card.Id == "FP1_019t"),
            "FP1_019 resolves Deathrattles before summoning original-count Treants for each side");
        var foe = Summon(enemy, "FP1_007");
        foe.TakeDamage(owner.Hero, 1);
        owner.UsedMana = 0;
        Cast(game, "FP1_025", foe);
        Check(enemy.BoardZone.Any(minion => minion.Card == foe.Card && minion.Id != foe.Id && minion.Health == 2) &&
            enemy.BoardZone.Any(minion => minion.Card.Id == "FP1_007t"), "FP1_025 returns an enemy minion to its side after its Deathrattle");

        game = Start();
        owner = game.Player1;
        enemy = game.Player2;
        var ally = Summon(owner, Yeti);
        var opposing = Summon(enemy, Yeti);
        Play(game, "FP1_021");
        Play(game, "EX1_536");
        Check(ally.Health == 4 && opposing.Health == 4 && enemy.Hero.Damage == 0, "FP1_021 weapon replacement fires its minion-only Deathrattle");

        game = Start(mage: true);
        owner = game.Player1;
        enemy = game.Player2;
        Play(game, "EX1_536");
        Check(owner.Hero.Weapon.Durability == 2, "EX1_536 starts on 2 durability");
        Pass(game);
        Cast(game, "EX1_289");
        Pass(game);
        Check(game.Process(HeroAttackTask.Any(owner, enemy.Hero)) && owner.Hero.Weapon.Durability == 1,
            "6485 EX1_536 does not gain durability from an opposing secret");
        Cast(game, "EX1_289");
        Pass(game);
        var attacker = Summon(enemy, Yeti);
        attacker.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(enemy, attacker, owner.Hero)) && owner.Hero.Weapon.Durability == 2,
            "6485 EX1_536 gains durability from a friendly secret");

        game = Start(boss: true);
        Pass(game);
        Check(game.Player2.Hero.Card.Id == "NAX1_01" && game.Player2.Hero.Health == 30 &&
            game.Player2.Hero.HeroPower.Card.Id == "NAX1_04" && game.Process(HeroPowerTask.Any(game.Player2)) &&
            game.Player2.BoardZone.Single() is { AttackDamage: 3, Health: 1 } summoned && summoned.Card.Id == "NAX1_03",
            "the boss hero uses the catalog power to summon its historical token");
    }

    private static Game Start(bool mage = false, bool boss = false)
    {
        var game = new Game(new GameConfig
        {
            CampaignCards = _cards, Player1HeroClass = mage ? CardClass.MAGE : CardClass.HUNTER,
            Player2HeroClass = CardClass.MAGE, Player2HeroCard = boss ? _cards.FromId("NAX1_01") : null,
            Player1Deck = Enumerable.Repeat(_cards.FromId(Yeti), 14).ToList(),
            Player2Deck = Enumerable.Repeat(_cards.FromId(Yeti), 14).ToList(),
            StartPlayer = 1, RandomSeed = 17, Shuffle = false, SkipMulligan = true, History = true
        });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    private static IPlayable Play(Game game, string id, ICharacter target = null)
    {
        var player = game.CurrentPlayer;
        var card = Add(player, id);
        Check(game.Process(PlayCardTask.Any(player, card, target)), id + " can be played");
        return card;
    }

    private static void Cast(Game game, string id, ICharacter target = null) => Play(game, id, target);

    private static void Pass(Game game)
    {
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn");
        game.CurrentPlayer.BaseMana = 10;
    }

    private static void Kill(Minion minion)
    {
        minion.Destroy();
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static IPlayable Add(Controller player, string id) => Entity.FromCard(player, _cards.FromId(id), zone: player.HandZone);
    private static Minion Summon(Controller player, string id) => (Minion)Entity.FromCard(player, _cards.FromId(id), zone: player.BoardZone);

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Naxxramas: " + message);
    }
}
