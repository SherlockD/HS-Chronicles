using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class NaxxBossDeckCardsProof
{
    internal static void Run(CampaignCardCatalog cards)
    {
        VerifyArachnidCards(cards);
        VerifyPlagueCards(cards);
        VerifyMilitaryCards(cards);
        VerifyConstructCards(cards);
        VerifyFrostwyrmCards(cards);
        Console.WriteLine("Naxxramas boss deck cards passed.");
    }

    private static void VerifyArachnidCards(CampaignCardCatalog cards)
    {
        var game = Start(cards);
        var owner = game.Player1;
        var enemy = game.Player2;
        var charger = Play(game, "FP1_006") as Minion;
        Check(charger.CanAttack, "Deathcharger has Charge");
        Kill(charger);
        Check(owner.Hero.Damage == 3 && enemy.Hero.Damage == 0, "Deathcharger damages its owner");

        var opposing = Summon(enemy, "CS2_182");
        var friendly = Summon(owner, "CS2_182");
        Play(game, "NAX1_05");
        Check(opposing.Health == 2 && friendly.Health == 5 && owner.Hero.Damage == 0 && enemy.Hero.Damage == 0, "Locust Swarm");
        Pass(game);
        Pass(game);
        var worshipper = Play(game, "NAX2_05") as Minion;
        Check(owner.Hero.AttackDamage == 1, "Worshipper grants attack on its controller's turn");
        Pass(game);
        Check(owner.Hero.AttackDamage == 0, "Worshipper bonus ends on the opposing turn");
        Pass(game);
        Check(owner.Hero.AttackDamage == 1, "Worshipper grants attack again");
        Kill(worshipper);
        Check(owner.Hero.AttackDamage == 0, "Worshipper stops granting attack when destroyed");

        Play(game, "NAX3_03", opposing);
        Check(opposing.IsDead && friendly.Health == 5, "Necrotic Poison destroys its target");
    }

    private static void VerifyPlagueCards(CampaignCardCatalog cards)
    {
        var game = Start(cards);
        var owner = game.Player1;
        var enemy = game.Player2;
        var skeletons = new[] { Summon(owner, "NAX4_03"), Summon(enemy, "NAX4_03") };
        var other = Summon(enemy, "CS2_182");
        Play(game, "NAX4_05");
        Check(skeletons.All(card => card.Zone.Type == Zone.PLAY) && other.IsDead, "Plague spares Skeletons");

        owner.BaseMana = 8;
        enemy.BaseMana = 3;
        var beforeDecks = (owner.DeckZone.Count, enemy.DeckZone.Count);
        Play(game, "NAX5_03");
        Check(owner.BaseMana == 9 && enemy.BaseMana == 4 && owner.DeckZone.Count == beforeDecks.Item1 - 2 &&
            enemy.DeckZone.Count == beforeDecks.Item2 - 2, "Mindpocalypse grants both players mana and cards");

        game = Start(cards);
        owner = game.Player1;
        enemy = game.Player2;
        var target = Summon(enemy, "CS2_182");
        Play(game, "NAX6_04");
        Check(target.Health == 4 && owner.BoardZone.Single().Card.Id == "NAX6_03t", "Sporeburst");
        var spore = owner.BoardZone.Single();
        Play(game, "NAX6_03", target);
        Check(target.IsDead && owner.BoardZone.Count(minion => minion.Card.Id == "NAX6_03t") == 2, "Deathbloom");
        var recipient = Summon(enemy, "CS2_182");
        Kill(spore);
        Check(recipient.AttackDamage == 12, "Spore grants 8 attack to opposing minions");
    }

    private static void VerifyMilitaryCards(CampaignCardCatalog cards)
    {
        var game = Start(cards);
        var owner = game.Player1;
        var enemy = game.Player2;
        Play(game, "NAX7_04");
        Check(owner.Hero.AttackDamage == 5 && game.Process(HeroAttackTask.Any(owner, enemy.Hero)) &&
            enemy.Hero.Damage == 10 && owner.Hero.Weapon.Durability == 1, "Massive Runeblade doubles damage to heroes");
        Pass(game);
        Pass(game);
        var yeti = Summon(enemy, "CS2_182");
        yeti.BaseHealth = 20;
        Check(game.Process(HeroAttackTask.Any(owner, yeti)) && yeti.Damage == 5 && owner.Hero.Weapon == null,
            "Massive Runeblade deals ordinary damage to minions");

        game = Start(cards);
        owner = game.Player1;
        enemy = game.Player2;
        foreach (string id in new[] { "NAX8_03", "NAX8_04", "NAX8_05" })
        {
            Kill(Summon(owner, id));
            Check(enemy.BoardZone.Last().Card.Id == id + "t" && enemy.BoardZone.Last().AttackDamage == 0,
                "Unrelenting minion spawns a Spectral minion opposite it");
        }
        Pass(game);
        Check(enemy.Hero.Damage == 3 && owner.Hero.Damage == 0, "Spectral minions damage their controller each turn");

        game = Start(cards);
        owner = game.Player1;
        var guard = Summon(owner, "EX1_008");
        Play(game, "NAX9_05");
        Check(owner.Hero.Weapon.AttackDamage == 1, "Runeblade is unbuffed while a guard remains");
        Play(game, "NAX9_07");
        Check(guard.AttackDamage == 2 && guard.Health == 2 && owner.Hero.Weapon.AttackDamage == 2 &&
            owner.Hero.Weapon.Durability == 4, "Mark buffs minions and the weapon");
        var weaponChanges = game.PowerHistory.Last.OfType<PowerHistoryTagChange>()
            .Where(change => change.EntityId == owner.Hero.Weapon.Id).ToArray();
        Check(weaponChanges.Any(change => change.Tag == GameTag.DURABILITY && change.Value == 4) &&
            weaponChanges.All(change => change.Tag != GameTag.HEALTH), "Mark reports weapon durability to the client");
        Kill(guard);
        Check(owner.Hero.Weapon.AttackDamage == 5, "Runeblade gains three attack after the last guard dies");
    }

    private static void VerifyConstructCards(CampaignCardCatalog cards)
    {
        var game = Start(cards);
        var owner = game.Player1;
        var enemy = game.Player2;
        var target = Summon(owner, "CS2_182");
        Play(game, "NAX11_04", target);
        Check(target.Health == 9 && target.AttackDamage == 8 && target.HasTaunt, "Mutating Injection");
        Play(game, "NAX12_03");
        Kill(Summon(owner, "FP1_001"));
        Kill(Summon(enemy, "FP1_001"));
        Check(owner.Hero.Weapon.AttackDamage == 5, "Jaws gains two attack from each side's Deathrattle minions");
        Pass(game);
        Pass(game);
        Play(game, "NAX12_04");
        Check(owner.Hero.AttackDamage == 11, "Enrage gives six hero attack");
        Pass(game);
        Pass(game);
        Check(owner.Hero.AttackDamage == 5, "Enrage expires at the end of the turn");
        Play(game, "NAX13_03");
        Check(target.Health == 11 && target.AttackDamage == 8, "Supercharge gives health");
    }

    private static void VerifyFrostwyrmCards(CampaignCardCatalog cards)
    {
        var game = Start(cards);
        var owner = game.Player1;
        var enemy = game.Player2;
        var left = Summon(owner, "CS2_182");
        var knight = Summon(owner, "NAXM_001");
        var right = Summon(owner, "CS2_182");
        var distant = Summon(owner, "CS2_182");
        Kill(knight);
        Check(left.IsDead && right.IsDead && !distant.IsDead, "Necroknight destroys its two neighbours");
        Pass(game);
        Play(game, "NAX10_02");
        Pass(game);
        Kill(Summon(owner, "NAXM_002"));
        Check(enemy.Hero.Weapon == null && enemy.HandZone.Any(card => card.Card.Id == "NAX10_02"), "Skeletal Smith destroys the opposing weapon");
        Play(game, "NAX14_04");
        Check(enemy.Hero.Damage == 8 && enemy.Hero.IsFrozen, "Pure Cold damages and freezes the opposing hero");
    }

    private static Game Start(CampaignCardCatalog cards)
    {
        var deck = Enumerable.Repeat(cards.FromId("CS2_182"), 15).ToList();
        var game = new Game(new GameConfig
        {
            CampaignCards = cards,
            Player1HeroCard = cards.FromId("HERO_01"),
            Player2HeroCard = cards.FromId("HERO_08"),
            Player1Deck = deck,
            Player2Deck = deck.ToList(),
            StartPlayer = 1,
            RandomSeed = 81,
            SkipMulligan = true,
            Logging = false
        });
        game.StartGame();
        game.CurrentPlayer.BaseMana = 10;
        return game;
    }

    private static IPlayable Play(Game game, string id, ICharacter target = null)
    {
        var actor = Entity.FromCard(game.CurrentPlayer, game.CampaignCards.FromId(id), zone: game.CurrentPlayer.HandZone);
        Check(game.Process(PlayCardTask.Any(game.CurrentPlayer, actor, target)), "play " + id);
        return actor;
    }

    private static Minion Summon(Controller owner, string id) =>
        (Minion)Entity.FromCard(owner, owner.Game.CampaignCards.FromId(id), zone: owner.BoardZone);

    private static void Kill(Minion minion)
    {
        minion.Destroy();
        minion.Game.DeathProcessingAndAuraUpdate();
    }

    private static void Pass(Game game)
    {
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "end turn");
        game.CurrentPlayer.BaseMana = 10;
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Naxxramas boss deck cards: " + message);
    }
}
