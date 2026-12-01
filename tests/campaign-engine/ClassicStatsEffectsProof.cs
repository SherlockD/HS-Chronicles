using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class ClassicRulesProof
{
    private const string StatsDefinitions = """
        [
          {"id":"CS1_129","tags":[[202,5],[199,6]],"effect":"set-target-attack-to-current-health","reqs":[[1,0],[11,0]],"entourage":["CS1_129e"]},
          {"id":"CS1_129e","tags":[[202,6],[199,6]],"effect":"set-attack-from-script"},
          {"id":"CS2_221","tags":[[202,4],[199,12]],"effect":"buff-weapon-while-damaged","entourage":["CS2_221e"]},
          {"id":"CS2_221e","tags":[[202,6],[199,12],[2,2]],"effect":"weapon-attack-enchantment"},
          {"id":"CS2_226","tags":[[202,4],[199,12],[218,1],[2,1]],"effect":"buff-per-other-friendly-minion","entourage":["CS2_226e"]},
          {"id":"CS2_226e","tags":[[202,6],[199,12]],"effect":"add-attack-health-from-script"},
          {"id":"CS2_236","tags":[[202,5],[199,6]],"effect":"double-target-health","reqs":[[1,0],[11,0]],"entourage":["CS2_236e"]},
          {"id":"CS2_236e","tags":[[202,6],[199,6]],"effect":"add-health-from-script"},
          {"id":"DS1_188","tags":[[202,7],[199,3]],"effect":"hero-immune-while-attacking"},
          {"id":"EX1_009","tags":[[202,4],[199,12],[200,20]],"effect":"buff-source-while-damaged","entourage":["EX1_009e"]},
          {"id":"EX1_009e","tags":[[202,6],[199,12],[2,5]],"effect":"stat-enchantment"},
          {"id":"EX1_043","tags":[[202,4],[199,12],[218,1],[200,24],[2,1]],"effect":"buff-health-per-hand-card","entourage":["EX1_043e"]},
          {"id":"EX1_043e","tags":[[202,6],[199,12]],"effect":"add-health-from-script"},
          {"id":"EX1_062","tags":[[202,4],[199,12],[197,1],[200,14],[114,1],[2,1]],"effect":"attack-per-other-murloc"},
          {"id":"EX1_105","tags":[[202,4],[199,12],[2,1]],"effect":"discount-per-other-hand-card"},
          {"id":"EX1_335","tags":[[202,4],[199,6]],"effect":"attack-equals-health"},
          {"id":"EX1_355","tags":[[202,5],[199,5]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["EX1_355e"]},
          {"id":"EX1_355e","tags":[[202,6],[199,5],[2,2]],"effect":"multiply-attack-enchantment"},
          {"id":"EX1_390","tags":[[202,4],[199,12],[190,1]],"effect":"buff-source-while-damaged","entourage":["EX1_390e"]},
          {"id":"EX1_390e","tags":[[202,6],[199,12],[2,3]],"effect":"stat-enchantment"},
          {"id":"EX1_393","tags":[[202,4],[199,12]],"effect":"buff-source-while-damaged","entourage":["EX1_393e"]},
          {"id":"EX1_393e","tags":[[202,6],[199,12],[2,3]],"effect":"stat-enchantment"},
          {"id":"EX1_411","tags":[[202,7],[199,10]],"effect":"spend-weapon-attack-on-minions","entourage":["EX1_411e"]},
          {"id":"EX1_411e","tags":[[202,6],[199,10]],"effect":"preserve-durability-for-attack","entourage":["EX1_411e2"]},
          {"id":"EX1_411e2","tags":[[202,6],[199,10],[2,1]],"effect":"lose-weapon-attack"},
          {"id":"EX1_412","tags":[[202,4],[199,12]],"effect":"buff-source-while-damaged","entourage":["EX1_412e"]},
          {"id":"EX1_412e","tags":[[202,6],[199,12],[2,1]],"effect":"attack-windfury-enchantment"},
          {"id":"EX1_414","tags":[[202,4],[199,10],[197,1],[114,1]],"effect":"buff-source-while-damaged","entourage":["EX1_414e"]},
          {"id":"EX1_414e","tags":[[202,6],[199,10],[2,6]],"effect":"stat-enchantment"},
          {"id":"EX1_560","tags":[[202,4],[199,12],[200,24],[114,1],[2,15]],"effect":"shorten-turn-clock"},
          {"id":"EX1_561","tags":[[202,4],[199,12],[218,1],[200,24],[114,1]],"effect":"apply-target-enchantment","reqs":[[17,0],[22,0]],"entourage":["EX1_561e"]},
          {"id":"EX1_561e","tags":[[202,6],[199,12],[2,15]],"effect":"set-max-health"},
          {"id":"EX1_586","tags":[[202,4],[199,12],[2,1]],"effect":"discount-per-board-minion"},
          {"id":"EX1_590","tags":[[202,4],[199,12],[218,1],[2,3]],"effect":"trade-divine-shields-for-stats","entourage":["EX1_590e"]},
          {"id":"EX1_590e","tags":[[202,6],[199,12]],"effect":"add-attack-health-from-script"},
          {"id":"NEW1_018","tags":[[202,4],[199,12],[218,1],[200,23]],"effect":"buff-by-weapon-attack","entourage":["NEW1_018e"]},
          {"id":"NEW1_018e","tags":[[202,6],[199,12]],"effect":"add-attack-from-script"},
          {"id":"NEW1_022","tags":[[202,4],[199,12],[190,1],[200,23]],"effect":"discount-by-weapon-attack"}
        ]
        """;

    private static void VerifyStatsEffects(CampaignCardCatalog catalog)
    {
        VerifyStatSpells(catalog);
        VerifyStatBattlecries(catalog);
        VerifyDamagedAuras(catalog);
        VerifyEnrageOrdering(catalog);
        VerifyScalingAuras(catalog);
        VerifyCombatWeapons(catalog);
        VerifyHealthAndClock(catalog);
    }

    private static void VerifyStatSpells(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.PRIEST);
        var friend = Summon(game.Player1, catalog, "CS2_182");
        friend.Damage = 2;
        Cast(game, catalog, "CS1_129", friend);
        Check(friend.AttackDamage == 3 && friend.Health == 3, "CS1_129 copies current, wounded Health to Attack");
        Cast(game, catalog, "CS2_236", friend);
        Check(friend.Health == 6 && friend.BaseHealth == 8 && friend.AttackDamage == 3,
            "CS2_236 doubles the wounded Health and CS1_129 keeps its captured Attack value");
        UsePower(game, "CS1h_001", friend);
        Check(friend.Health == 8 && friend.AttackDamage == 3, "healing fills the doubled minion's Health without changing its Attack");

        game = Start(catalog, CardClass.PALADIN);
        var enemy = Summon(game.Player2, catalog, "CS2_182");
        var leader = Summon(game.Player2, catalog, "CS2_122");
        game.AuraUpdate();
        Cast(game, catalog, "EX1_355", enemy);
        Check(enemy.AttackDamage == 9 && enemy.Health == 5, "EX1_355 doubles Attack before continuous aura bonuses");
        leader.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        Check(enemy.AttackDamage == 8, "the external aura leaves no permanent bonus after EX1_355");

        game = Start(catalog, CardClass.PALADIN);
        friend = Summon(game.Player1, catalog, "CS2_182");
        var sergeant = Add(game.Player1, catalog, "CS2_188");
        Check(game.Process(PlayCardTask.MinionTarget(game.Player1, sergeant, friend)) && friend.AttackDamage == 6,
            "CS2_188 grants its temporary Attack before EX1_355");
        Cast(game, catalog, "EX1_355", friend);
        Check(friend.AttackDamage == 12, "EX1_355 doubles a temporary Attack bonus");
        NextTurn(game);
        Check(friend.AttackDamage == 8, "the full doubled temporary bonus expires at the end of the turn");
    }

    private static void VerifyStatBattlecries(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.WARRIOR);
        Summon(game.Player1, catalog, "CS2_182");
        Summon(game.Player2, catalog, "CS2_182");
        var warlord = PlayStatsMinion(game, catalog, "CS2_226");
        var drake = (Minion)Add(game.Player1, catalog, "EX1_043");
        int remaining = game.Player1.HandZone.Count - 1;
        Check(game.Process(PlayCardTask.Minion(game.Player1, drake)) && drake.Health == 1 + remaining && drake.AttackDamage == 4,
            "EX1_043 counts cards left in hand after playing it");
        Check(warlord.AttackDamage == 5 && warlord.Health == 5, "CS2_226 counts only the other friendly minions at resolution");

        game = Start(catalog, CardClass.WARRIOR);
        var unarmedRaider = PlayStatsMinion(game, catalog, "NEW1_018");
        Check(unarmedRaider.AttackDamage == 2, "NEW1_018 receives no bonus while unarmed");
        PlayStatsWeapon(game, catalog, "CS2_106");
        var armedRaider = PlayStatsMinion(game, catalog, "NEW1_018");
        Check(armedRaider.AttackDamage == 5 && armedRaider.Health == 3 && unarmedRaider.AttackDamage == 2,
            "NEW1_018 snapshots the equipped weapon's Attack at resolution");

        game = Start(catalog, CardClass.PALADIN);
        var friendlyShield = Summon(game.Player1, catalog, "EX1_383");
        var enemyShield = Summon(game.Player2, catalog, "EX1_383");
        var ordinaryEnemy = Summon(game.Player2, catalog, "CS2_182");
        var knight = PlayStatsMinion(game, catalog, "EX1_590");
        Check(!friendlyShield.HasDivineShield && !enemyShield.HasDivineShield && !ordinaryEnemy.HasDivineShield &&
            knight.AttackDamage == 9 && knight.Health == 9, "EX1_590 removes and counts shields on both boards");
        var unbuffedKnight = PlayStatsMinion(game, catalog, "EX1_590");
        Check(unbuffedKnight.AttackDamage == 3 && unbuffedKnight.Health == 3, "EX1_590 receives no bonus from minions without shields");
    }

    private static void VerifyDamagedAuras(CampaignCardCatalog catalog)
    {
        foreach (var (id, bonus) in new[] { ("EX1_009", 5), ("EX1_390", 3), ("EX1_393", 3), ("EX1_412", 1), ("EX1_414", 6) })
        {
            var game = Start(catalog, CardClass.PRIEST);
            var source = Summon(game.Player1, catalog, id);
            if (id == "EX1_009") Cast(game, catalog, "CS2_004", source);
            int baseAttack = source.AttackDamage;
            source.TakeDamage(game.Player2.Hero, 1);
            game.AuraUpdate();
            Check(source.AttackDamage == baseAttack + bonus && source.HasWindfury == (id == "EX1_412"),
                id + " applies the historical Enrage stats while wounded");
            UsePower(game, "CS1h_001", source);
            Check(source.AttackDamage == baseAttack && !source.HasWindfury, id + " stops being Enraged when fully healed");
        }

        var frenzy = Start(catalog, CardClass.SHAMAN);
        var worgen = Summon(frenzy.Player1, catalog, "EX1_412");
        Cast(frenzy, catalog, "CS2_039", worgen);
        worgen.Damage = 1;
        frenzy.AuraUpdate();
        worgen.Damage = 0;
        frenzy.AuraUpdate();
        Check(worgen.HasWindfury && worgen.AttackDamage == 3, "EX1_412 keeps separately granted Windfury when healed");

        var smithy = Start(catalog, CardClass.WARRIOR);
        var smith = Summon(smithy.Player1, catalog, "CS2_221");
        smith.Damage = 1;
        var axe = PlayStatsWeapon(smithy, catalog, "CS2_106");
        Check(smith.AttackDamage == 4 && axe.AttackDamage == 5 && smithy.Player1.Hero.AttackDamage == 5,
            "CS2_221 buffs the current weapon, even if it is equipped after the wound");
        smith.Damage = 0;
        smithy.AuraUpdate();
        Check(axe.AttackDamage == 3, "CS2_221 removes the weapon bonus on full healing");
        smith.Damage = 1;
        NextTurn(smithy);
        var replacement = PlayStatsWeapon(smithy, catalog, "CS2_112");
        Check(replacement.AttackDamage == 7, "CS2_221 reapplies the bonus to a replacement weapon");
        smith.Silence();
        smithy.AuraUpdate();
        Check(replacement.AttackDamage == 5, "silencing CS2_221 removes the weapon bonus");
    }

    private static void VerifyEnrageOrdering(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.PRIEST);
        var beforeDamage = Summon(game.Player1, catalog, "EX1_393");
        Cast(game, catalog, "EX1_360", beforeDamage);
        beforeDamage.TakeDamage(game.Player2.Hero, 1);
        game.AuraUpdate();
        Check(beforeDamage.AttackDamage == 4 && beforeDamage.IsEnraged,
            "damage after setting Attack adds EX1_393's later Enrage bonus");

        var afterDamage = Summon(game.Player1, catalog, "EX1_393");
        afterDamage.TakeDamage(game.Player2.Hero, 1);
        game.AuraUpdate();
        Check(afterDamage.AttackDamage == 5, "EX1_393 is already Enraged when the Attack setter resolves");
        Cast(game, catalog, "EX1_360", afterDamage);
        Check(afterDamage.AttackDamage == 1 && afterDamage.IsEnraged,
            "setting Attack replaces an existing Enrage Attack bonus while the minion remains wounded");

        var snapshot = Game.LoadSnapshot(game.SaveSnapshot(), new GameConfig { CampaignCards = catalog, History = true, Logging = false });
        foreach (var restored in new[] { game, game.CloneExact(history: true), snapshot })
        {
            var active = (Minion)restored.IdEntityDic[beforeDamage.Id];
            Check(active.AttackDamage == 4, "the clone and snapshot preserve an active Enrage bonus");
            active.Damage = 0;
            restored.AuraUpdate();
            Check(active.AttackDamage == 1, "healing an active Enrage withdraws its saved contribution");
            var wound = (Minion)restored.IdEntityDic[afterDamage.Id];
            UsePower(restored, "CS1h_001", wound);
            Check(wound.AttackDamage == 1 && !wound.IsEnraged, "healing an overridden Enrage leaves its set Attack intact");
            wound.TakeDamage(restored.Player2.Hero, 1);
            restored.AuraUpdate();
            Check(wound.AttackDamage == 4 && wound.IsEnraged,
                "new damage after full healing adds Enrage again across live, cloned and restored games");
        }

        game = Start(catalog, CardClass.PALADIN);
        var enraged = Summon(game.Player1, catalog, "EX1_393");
        enraged.TakeDamage(game.Player2.Hero, 1);
        game.AuraUpdate();
        Cast(game, catalog, "EX1_355", enraged);
        Check(enraged.AttackDamage == 10, "doubling Attack includes an already-applied Enrage enchantment");
        enraged.Damage = 0;
        game.AuraUpdate();
        Check(enraged.AttackDamage == 4, "healing removes the multiplied Enrage contribution");

        game = Start(catalog, CardClass.PALADIN);
        var grommash = Summon(game.Player2, catalog, "EX1_414");
        grommash.TakeDamage(game.Player1.Hero, 1);
        game.AuraUpdate();
        Cast(game, catalog, "EX1_360", grommash);
        var copy = (Minion)Add(game.Player1, catalog, "EX1_564");
        Check(game.Process(PlayCardTask.MinionTarget(game.Player1, copy, grommash)) && copy.Card == grommash.Card &&
            copy.IsEnraged && copy.AttackDamage == 7 && grommash.AttackDamage == 1,
            "an EX1_564 copy applies a fresh Enrage based on the copied damage");
    }

    private static void VerifyScalingAuras(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.PRIEST);
        var murkEye = Summon(game.Player1, catalog, "EX1_062");
        Summon(game.Player1, catalog, "EX1_506a");
        var enemyMurloc = Summon(game.Player2, catalog, "EX1_506a");
        Summon(game.Player2, catalog, "CS2_182");
        game.AuraUpdate();
        Check(murkEye.HasCharge && murkEye.AttackDamage == 4, "EX1_062 counts other Murlocs on both sides");
        enemyMurloc.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        Check(murkEye.AttackDamage == 3, "EX1_062 updates when a Murloc leaves play");

        game = Start(catalog, CardClass.PRIEST);
        var lightspawn = Summon(game.Player1, catalog, "EX1_335");
        game.AuraUpdate();
        Check(lightspawn.AttackDamage == 5, "EX1_335 starts with Attack equal to its Health");
        Summon(game.Player1, catalog, "CS2_122");
        lightspawn.Damage = 2;
        game.AuraUpdate();
        Check(lightspawn.AttackDamage == 3, "EX1_335 tracks its remaining Health through an Attack aura");
        UsePower(game, "CS1h_001", lightspawn);
        Check(lightspawn.AttackDamage == 5, "EX1_335 tracks Health after healing");
        lightspawn.Silence();
        game.AuraUpdate();
        Check(lightspawn.AttackDamage == 1, "silenced EX1_335 reverts to printed Attack plus external buffs");

        game = Start(catalog, CardClass.WARRIOR);
        var mountain = Add(game.Player1, catalog, "EX1_105");
        int otherCards = game.Player1.HandZone.Count - 1;
        Check(mountain.Cost == 12 - otherCards, "EX1_105 counts only other hand cards");
        var sea = Add(game.Player1, catalog, "EX1_586");
        var corsair = Add(game.Player1, catalog, "NEW1_022");
        Summon(game.Player1, catalog, "CS2_182");
        var foe = Summon(game.Player2, catalog, "CS2_182");
        game.AuraUpdate();
        Check(mountain.Cost == 12 - otherCards - 2 && sea.Cost == 8 && corsair.Cost == 4 && corsair[GameTag.TAUNT] == 1,
            "EX1_105, EX1_586 and NEW1_022 track hand, board and weapon independently");
        PlayStatsWeapon(game, catalog, "CS2_112");
        Check(corsair.Cost == 0, "NEW1_022 uses the current weapon Attack and cannot cost less than zero");
        foe.ToBeDestroyed = true;
        game.Player1.Hero.RemoveWeapon();
        game.DeathProcessingAndAuraUpdate();
        Check(sea.Cost == 9 && corsair.Cost == 4, "EX1_586 and NEW1_022 lose obsolete discounts");
    }

    private static void VerifyCombatWeapons(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.HUNTER);
        var bow = PlayStatsWeapon(game, catalog, "DS1_188");
        var enemy = Summon(game.Player2, catalog, "CS2_182");
        var hero = game.Player1.Hero;
        Check(game.Process(HeroAttackTask.Any(game.Player1, enemy)) && enemy.Zone.Type == Zone.GRAVEYARD &&
            bow.Durability == 1 && hero.Health == 30 && !hero.IsImmune, "DS1_188 protects its hero only during the attack");
        hero.TakeDamage(game.Player2.Hero, 1);
        Check(hero.Health == 29, "DS1_188 allows ordinary damage outside the attack");

        game = Start(catalog, CardClass.WARRIOR);
        var gorehowl = PlayStatsWeapon(game, catalog, "EX1_411");
        var first = Summon(game.Player2, catalog, "CS2_182");
        Check(game.Process(HeroAttackTask.Any(game.Player1, first)) && first.Zone.Type == Zone.GRAVEYARD &&
            gorehowl.AttackDamage == 6 && gorehowl.Durability == 1 && !gorehowl.IsImmune,
            "EX1_411 spends Attack rather than Durability on a minion");
        NextTurn(game);
        var second = Summon(game.Player2, catalog, "CS2_182");
        Check(game.Process(HeroAttackTask.Any(game.Player1, second)) && gorehowl.AttackDamage == 5 && gorehowl.Durability == 1,
            "EX1_411 repeats the exchange on a later minion attack");
        NextTurn(game);
        Check(game.Process(HeroAttackTask.Any(game.Player1, game.Player2.Hero)) && game.Player2.Hero.Health == 25 &&
            game.Player1.Hero.Weapon == null, "EX1_411 spends the last Durability against a hero");

        game = Start(catalog, CardClass.WARRIOR);
        gorehowl = PlayStatsWeapon(game, catalog, "EX1_411");
        Check(game.Process(EndTurnTask.Any(game.Player1)), "the defender gets a turn to play a secret");
        game.Player2.BaseMana = 10;
        var secret = Add(game.Player2, catalog, "EX1_130");
        Check(game.Process(PlayCardTask.SpellTarget(game.Player2, secret, null)) && game.Process(EndTurnTask.Any(game.Player2)),
            "EX1_130 is active when the warrior attacks next");
        Check(game.Process(HeroAttackTask.Any(game.Player1, game.Player2.Hero)) && game.Player2.Hero.Health == 30 &&
            gorehowl.AttackDamage == 6 && gorehowl.Durability == 1,
            "EX1_411 spends Attack when a secret redirects the swing to a minion");
    }

    private static void VerifyHealthAndClock(CampaignCardCatalog catalog)
    {
        var game = Start(catalog, CardClass.PRIEST);
        var foe = game.Player2.Hero;
        foe.Armor = 7;
        var dragon = Add(game.Player1, catalog, "EX1_561");
        Check(game.Process(PlayCardTask.MinionTarget(game.Player1, dragon, foe)) && foe.Health == 15 && foe.BaseHealth == 30 && foe.Armor == 7,
            "EX1_561 sets the opposing hero's remaining Health independently of Armor and maximum Health");
        NextTurn(game);
        var friend = game.Player1.Hero;
        friend.Damage = 24;
        dragon = Add(game.Player1, catalog, "EX1_561");
        Check(game.Process(PlayCardTask.MinionTarget(game.Player1, dragon, friend)) && friend.Health == 15 && friend.BaseHealth == 30,
            "EX1_561 can also raise the friendly hero's remaining Health");

        game = Start(catalog, CardClass.MAGE);
        var nozdormu = PlayStatsMinion(game, catalog, "EX1_560");
        Check(game.Player1.TimeOut == 15 && game.Player2.TimeOut == 15, "EX1_560 gives both players 15-second turns");
        var secondNozdormu = Summon(game.Player2, catalog, "EX1_560");
        game.AuraUpdate();
        nozdormu.Silence();
        game.AuraUpdate();
        Check(game.Player1.TimeOut == 15 && game.Player2.TimeOut == 15, "the timeout stays at 15 seconds while another EX1_560 remains");
        secondNozdormu.ToBeDestroyed = true;
        game.DeathProcessingAndAuraUpdate();
        Check(game.Player1.TimeOut == 75 && game.Player2.TimeOut == 75, "removing the last EX1_560 restores the base turn length");
    }

    private static Minion PlayStatsMinion(Game game, CampaignCardCatalog catalog, string id)
    {
        var minion = (Minion)Add(game.Player1, catalog, id);
        Check(game.Process(PlayCardTask.Minion(game.Player1, minion)), id + " can be played from hand");
        return minion;
    }

    private static Weapon PlayStatsWeapon(Game game, CampaignCardCatalog catalog, string id)
    {
        var weapon = (Weapon)Add(game.Player1, catalog, id);
        Check(game.Process(PlayCardTask.Any(game.Player1, weapon)) && game.Player1.Hero.Weapon == weapon, id + " can be equipped from hand");
        return weapon;
    }
}
