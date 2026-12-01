using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class ClassicRulesProof
{
    private const string TriggerDefinitions = """
        [
          {"id":"CS2_038","tags":[[202,5],[199,8]],"effect":"classic-trigger:apply-target-attachment","reqs":[[1,0],[11,0]],"entourage":["CS2_038e"]},
          {"id":"CS2_038e","tags":[[202,6],[199,8]],"effect":"classic-trigger:resummon-enchanted-minion"},
          {"id":"CS2_063","tags":[[202,5],[199,9]],"effect":"classic-trigger:apply-target-attachment","reqs":[[1,0],[3,0],[11,0]],"entourage":["CS2_063e"]},
          {"id":"CS2_063e","tags":[[202,6],[199,9]],"effect":"classic-trigger:destroy-target-next-turn"},
          {"id":"CS2_097","tags":[[202,7],[199,5],[2,2]],"effect":"classic-trigger:heal-on-hero-attack"},
          {"id":"EX1_006","tags":[[202,4],[199,12]],"effect":"classic-trigger:swap-with-hand-minion"},
          {"id":"EX1_100","tags":[[202,4],[199,12]],"effect":"classic-trigger:copy-spell-to-other-player"},
          {"id":"EX1_341","tags":[[202,4],[199,6],[2,3]],"effect":"classic-trigger:heal-random-damaged-friend"},
          {"id":"EX1_363","tags":[[202,5],[199,5]],"effect":"classic-trigger:draw-for-caster-when-target-attacks","reqs":[[1,0],[11,0]],"entourage":["EX1_363e","EX1_363e2"]},
          {"id":"EX1_363e","tags":[[202,6],[199,5]],"effect":"classic-trigger:draw-on-enchanted-attack"},
          {"id":"EX1_363e2","tags":[[202,6],[199,5]],"effect":"classic-trigger:draw-on-enchanted-attack"},
          {"id":"EX1_366","tags":[[202,7],[199,5]],"effect":"classic-trigger:buff-summon-and-wear-weapon","entourage":["EX1_366e"]},
          {"id":"EX1_366e","tags":[[202,6],[199,5],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"EX1_536","tags":[[202,7],[199,3]],"effect":"classic-trigger:durability-on-any-secret","entourage":["EX1_536e"]},
          {"id":"EX1_536e","tags":[[202,6],[199,3],[2,1]],"effect":"classic-trigger:durability-enchantment"},
          {"id":"EX1_557","tags":[[202,4],[199,12]],"effect":"classic-trigger:turn-start-half-chance-draw"},
          {"id":"EX1_571","tags":[[202,5],[199,2],[2,3]],"effect":"summon","reqs":[[12,1]],"entourage":["EX1_tk9"]},
          {"id":"EX1_tk9","tags":[[202,4],[199,2],[197,1]],"effect":"classic-trigger:destroy-source-at-turn-end"},
          {"id":"EX1_572","tags":[[202,4],[199,12],[200,24]],"effect":"classic-trigger:generate-random-entourage-at-turn-end","entourage":["DREAM_01","DREAM_02","DREAM_03","DREAM_04","DREAM_05"]},
          {"id":"DREAM_01","tags":[[202,4],[199,11],[311,1],[332,1]],"effect":"none"},
          {"id":"DREAM_02","tags":[[202,5],[199,11],[2,5]],"effect":"classic-trigger:damage-characters-except-entourage","entourage":["EX1_572"]},
          {"id":"DREAM_03","tags":[[202,4],[199,11],[200,24]],"effect":"none"},
          {"id":"DREAM_04","tags":[[202,5],[199,11]],"effect":"return-target-to-hand","reqs":[[1,0],[11,0]]},
          {"id":"DREAM_05","tags":[[202,5],[199,11]],"effect":"apply-target-enchantment","reqs":[[1,0],[11,0]],"entourage":["DREAM_05e"]},
          {"id":"DREAM_05e","tags":[[202,6],[199,12],[2,5],[3,5]],"effect":"classic-trigger:buff-and-destroy-next-turn"},
          {"id":"EX1_334","tags":[[202,5],[199,6]],"effect":"classic-trigger:gain-control-until-turn-end","reqs":[[1,0],[3,0],[8,3],[11,0],[12,1]],"entourage":["EX1_334e"]},
          {"id":"EX1_334e","tags":[[202,6],[199,6]],"effect":"classic-trigger:return-control-at-turn-end"},
          {"id":"EX1_612","tags":[[202,4],[199,4],[218,1]],"effect":"classic-trigger:discount-own-next-secret","entourage":["EX1_612o"]},
          {"id":"EX1_612o","tags":[[202,6],[199,4],[338,1]],"effect":"classic-trigger:next-secret-free-this-turn"},
          {"id":"NEW1_029","tags":[[202,4],[199,12],[218,1]],"effect":"classic-trigger:make-enemy-spells-free-next-turn","entourage":["NEW1_029t"]},
          {"id":"NEW1_029t","tags":[[202,6],[199,12]],"effect":"classic-trigger:free-spells-next-turn"},
          {"id":"NEW1_020","tags":[[202,4],[199,12],[2,1]],"effect":"classic-trigger:after-spell-damage-all-minions"},
          {"id":"EX1_128","tags":[[202,5],[199,7]],"effect":"classic-trigger:conceal-friendly-minions","entourage":["EX1_128e"]},
          {"id":"EX1_128e","tags":[[202,6],[199,7]],"effect":"classic-trigger:stealth-until-next-turn"},
          {"id":"EX1_316","tags":[[202,5],[199,9]],"effect":"apply-target-enchantment","reqs":[[1,0],[2,0],[11,0]],"entourage":["EX1_316e"]},
          {"id":"EX1_316e","tags":[[202,6],[199,9],[2,4],[3,4]],"effect":"classic-trigger:buff-and-destroy-at-turn-end"},
          {"id":"NEW1_014","tags":[[202,4],[199,7],[218,1]],"effect":"classic-trigger:grant-permanent-stealth","reqs":[[1,0],[2,0],[9,0],[22,0]]},
          {"id":"EX1_158","tags":[[202,5],[199,2]],"effect":"classic-trigger:apply-friendly-minion-attachments","entourage":["EX1_158e"]},
          {"id":"EX1_158e","tags":[[202,6],[199,2]],"effect":"classic-trigger:grant-deathrattle-summon","entourage":["EX1_158t"]},
          {"id":"EX1_158t","tags":[[202,4],[199,2]],"effect":"none"},
          {"id":"EX1_076","tags":[[202,4],[199,12],[362,1],[2,1]],"effect":"classic-trigger:first-minion-discount"},
          {"id":"EX1_315","tags":[[202,4],[199,9],[362,1],[2,2]],"effect":"classic-trigger:minion-discount-to-one"},
          {"id":"CS2_231","tags":[[202,4],[199,12]],"effect":"none"}
        ]
        """;

    private static void VerifyTriggerEffects(CampaignCardCatalog catalog)
    {
        VerifyGrantedTriggers(catalog);
        VerifyWeaponTriggers(catalog);
        VerifyRandomTriggers(catalog);
        VerifyDreamCards(catalog);
        VerifyTemporaryEffects(catalog);
        VerifyDiscounts(catalog);
    }

    private static void VerifyGrantedTriggers(CampaignCardCatalog catalog)
    {
        var ancestral = Start(catalog, CardClass.SHAMAN);
        var revived = Summon(ancestral.Player2, catalog, "CS2_182");
        Cast(ancestral, catalog, "CS2_092", revived);
        Cast(ancestral, catalog, "CS2_038", revived);
        Cast(ancestral, catalog, "EX1_622", revived);
        var fresh = ancestral.Player2.BoardZone.Single();
        Check(revived.Zone.Type == Zone.GRAVEYARD && fresh != revived && fresh.Card == revived.Card &&
            fresh.Health == 5 && fresh.AttackDamage == 4 && !fresh.HasDeathrattle,
            "CS2_038 resummons the unbuffed minion for its controller without repeating its granted Deathrattle");

        var corrupt = Start(catalog, CardClass.WARLOCK);
        var doomed = Summon(corrupt.Player2, catalog, "CS2_182");
        var silenced = Summon(corrupt.Player2, catalog, "CS2_182");
        Cast(corrupt, catalog, "CS2_063", doomed);
        Cast(corrupt, catalog, "CS2_063", silenced);
        Cast(corrupt, catalog, "EX1_332", silenced);
        Check(corrupt.Process(EndTurnTask.Any(corrupt.Player1)) && doomed.Zone.Type == Zone.PLAY &&
            corrupt.Process(EndTurnTask.Any(corrupt.Player2)) && doomed.Zone.Type == Zone.GRAVEYARD &&
            silenced.Zone.Type == Zone.PLAY, "CS2_063 destroys at the caster's next turn start and Silence removes it");

        var wisdom = Start(catalog, CardClass.PALADIN);
        var ally = Summon(wisdom.Player1, catalog, "CS2_182");
        var enemy = Summon(wisdom.Player2, catalog, "CS2_182");
        Cast(wisdom, catalog, "EX1_363", ally);
        Cast(wisdom, catalog, "EX1_363", enemy);
        ally.IsExhausted = false;
        int hand = wisdom.Player1.HandZone.Count;
        Check(wisdom.Process(MinionAttackTask.Any(wisdom.Player1, ally, wisdom.Player2.Hero)) &&
            wisdom.Player1.HandZone.Count == hand + 1, "EX1_363 draws for its caster when the friendly target attacks");
        Check(wisdom.Process(EndTurnTask.Any(wisdom.Player1)), "the opponent takes a turn");
        Check(wisdom.Process(MinionAttackTask.Any(wisdom.Player2, enemy, wisdom.Player1.Hero)) &&
            wisdom.Player1.HandZone.Count == hand + 2, "EX1_363 still draws for its caster when the enemy target attacks");

        var forest = Start(catalog, CardClass.DRUID);
        Summon(forest.Player1, catalog, "CS2_101t");
        Summon(forest.Player1, catalog, "CS2_101t");
        Summon(forest.Player2, catalog, "CS2_101t");
        Cast(forest, catalog, "EX1_158");
        var later = Summon(forest.Player1, catalog, "CS2_101t");
        Cast(forest, catalog, "EX1_400");
        Check(forest.Player1.BoardZone.Count == 2 && forest.Player1.BoardZone.All(t =>
            t.Card.Id == "EX1_158t" && t.AttackDamage == 2 && t.Health == 2 && !t.HasCharge) &&
            later.Zone.Type == Zone.GRAVEYARD && forest.Player2.BoardZone.Count == 0,
            "EX1_158 grants the friendly minions present when cast a Deathrattle that summons a 2/2");
    }

    private static void VerifyWeaponTriggers(CampaignCardCatalog catalog)
    {
        var truesilver = Start(catalog, CardClass.PALADIN);
        var blade = (Weapon)Add(truesilver.Player1, catalog, "CS2_097");
        var defender = Summon(truesilver.Player2, catalog, "CS2_101t");
        truesilver.Player1.Hero.Damage = 29;
        Check(truesilver.Process(PlayCardTask.Any(truesilver.Player1, blade)) &&
            truesilver.Process(HeroAttackTask.Any(truesilver.Player1, defender)) &&
            truesilver.Player1.Hero.Health == 2 && blade.Durability == 1,
            "CS2_097 heals before retaliation damage on the hero's attack");

        var justice = Start(catalog, CardClass.PALADIN);
        var sword = (Weapon)Add(justice.Player1, catalog, "EX1_366");
        Check(justice.Process(PlayCardTask.Any(justice.Player1, sword)), "EX1_366 equips");
        UsePower(justice, "CS2_101");
        Check(justice.Player1.BoardZone.Single() is { AttackDamage: 2, Health: 2 } && sword.Durability == 4,
            "EX1_366 grants +1/+1 on a friendly summon and loses one Durability");
        Check(justice.Process(EndTurnTask.Any(justice.Player1)), "the opponent takes a turn");
        justice.Player2.BaseMana = 10;
        Check(justice.Process(PlayCardTask.Spell(justice.Player2, Add(justice.Player2, catalog, "CS2_027"))) &&
            justice.Player2.BoardZone.All(m => m.AttackDamage == 0 && m.Health == 2) && sword.Durability == 4,
            "EX1_366 ignores enemy summons");

        var secrets = Start(catalog, CardClass.HUNTER);
        var bow = (Weapon)Add(secrets.Player1, catalog, "EX1_536");
        var attacker = Summon(secrets.Player2, catalog, "CS2_101t");
        Check(secrets.Process(PlayCardTask.Any(secrets.Player1, bow)), "EX1_536 equips");
        Arm(secrets, catalog, "EX1_289");
        Check(bow.Durability == 2 && secrets.Process(MinionAttackTask.Any(secrets.Player2, attacker, secrets.Player1.Hero)) &&
            bow.Durability == 3, "EX1_536 gains Durability when the friendly Secret is revealed");
        Check(secrets.Process(PlayCardTask.Spell(secrets.Player2, Add(secrets.Player2, catalog, "EX1_289"))) &&
            secrets.Process(EndTurnTask.Any(secrets.Player2)), "the opposing Secret is armed");
        Check(secrets.Process(HeroAttackTask.Any(secrets.Player1, secrets.Player2.Hero)) && bow.Durability == 3,
            "EX1_536 also gains Durability for the opposing Secret before its attack spends one");
    }

    private static void VerifyRandomTriggers(CampaignCardCatalog catalog)
    {
        var alarm = Start(catalog, CardClass.MAGE);
        var first = Summon(alarm.Player1, catalog, "CS2_101t");
        var bot = Summon(alarm.Player1, catalog, "EX1_006");
        while (!alarm.Player1.BoardZone.IsFull) Summon(alarm.Player1, catalog, "CS2_101t");
        foreach (var card in alarm.Player1.HandZone.ToArray()) alarm.Player1.HandZone.Remove(card);
        var replacement = Add(alarm.Player1, catalog, "EX1_066");
        var spell = Add(alarm.Player1, catalog, "CS2_029");
        NextTurn(alarm);
        Check(alarm.Player1.BoardZone.IsFull && alarm.Player1.BoardZone[0] == first &&
            alarm.Player1.BoardZone[1] == replacement && alarm.Player1.HandZone.Contains(bot) &&
            alarm.Player1.HandZone.Contains(spell) && alarm.Player1.NumMinionsPlayedThisTurn == 0,
            "EX1_006 swaps a hand minion into its exact board slot even when the board was full");

        var cho = Start(catalog, CardClass.MAGE);
        Summon(cho.Player1, catalog, "EX1_100");
        Cast(cho, catalog, "CS2_029", cho.Player2.Hero);
        var copy = cho.Player2.HandZone.Single(c => c.Card.Id == "CS2_029");
        Check(copy.Card == catalog.FromId("CS2_029") && cho.Process(EndTurnTask.Any(cho.Player1)),
            "EX1_100 copies a friendly spell into the other player's hand using the catalog card");
        cho.Player2.BaseMana = 10;
        Check(cho.Process(PlayCardTask.SpellTarget(cho.Player2, copy, cho.Player1.Hero)) &&
            cho.Player1.HandZone.Count(c => c.Card.Id == "CS2_029") == 1,
            "EX1_100 also copies spells played by the opponent");

        var light = Start(catalog, CardClass.PRIEST);
        Summon(light.Player1, catalog, "EX1_341");
        var friendly = Summon(light.Player1, catalog, "CS2_182");
        var opposing = Summon(light.Player2, catalog, "CS2_182");
        light.Player1.Hero.Damage = friendly.Damage = opposing.Damage = 4;
        Check(light.Process(EndTurnTask.Any(light.Player1)) && light.Player1.Hero.Damage == 4 && friendly.Damage == 4 &&
            light.Process(EndTurnTask.Any(light.Player2)) && light.Player1.Hero.Damage + friendly.Damage == 5 &&
            opposing.Damage == 4, "EX1_341 restores three Health to one damaged friendly character at its own turn start");

        var drawCounts = new HashSet<int>();
        for (int seed = 1; seed <= 20 && drawCounts.Count < 2; seed++)
        {
            var fishing = Start(catalog, CardClass.MAGE, seed);
            Summon(fishing.Player1, catalog, "EX1_557");
            int before = fishing.Player1.HandZone.Count;
            Check(fishing.Process(EndTurnTask.Any(fishing.Player1)) && fishing.Player1.HandZone.Count == before &&
                fishing.Process(EndTurnTask.Any(fishing.Player2)), "EX1_557 only attempts to draw on its controller's next turn");
            drawCounts.Add(fishing.Player1.HandZone.Count - before);
        }
        Check(drawCounts.SetEquals(new[] { 1, 2 }), "EX1_557 can draw either zero or one extra card beside the normal draw");
    }

    private static void VerifyDreamCards(CampaignCardCatalog catalog)
    {
        string[] dreamIds = { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" };
        var generated = new HashSet<string>();
        for (int seed = 1; seed <= 32 && generated.Count < dreamIds.Length; seed++)
        {
            var dragon = Start(catalog, CardClass.MAGE, seed);
            Summon(dragon.Player1, catalog, "EX1_572");
            int deck = dragon.Player1.DeckZone.Count;
            int hand = dragon.Player1.HandZone.Count;
            Check(dragon.Process(EndTurnTask.Any(dragon.Player1)) && dragon.Player1.HandZone.Count == hand + 1 &&
                dragon.Player1.DeckZone.Count == deck, "EX1_572 generates a Dream card at its controller's end of turn");
            var dream = dragon.Player1.HandZone.Last();
            Check(dream.Card == catalog.FromId(dream.Card.Id), "EX1_572 generates the catalog version of each Dream card");
            generated.Add(dream.Card.Id);
            hand = dragon.Player1.HandZone.Count;
            Check(dragon.Process(EndTurnTask.Any(dragon.Player2)) && dragon.Player1.HandZone.Count == hand + 1,
                "EX1_572 grants no Dream card on the opponent's end of turn");
        }
        Check(generated.SetEquals(dreamIds), "EX1_572 can generate all five June 2014 Dream cards");

        var dreams = Start(catalog, CardClass.MAGE);
        var ysera = Summon(dreams.Player1, catalog, "EX1_572");
        var sister = Summon(dreams.Player2, catalog, "DREAM_01");
        var drake = Summon(dreams.Player2, catalog, "DREAM_03");
        var fireball = Add(dreams.Player1, catalog, "CS2_029");
        Check(sister.AttackDamage == 3 && sister.Health == 5 && !fireball.ValidPlayTargets.Contains(sister) &&
            !dreams.Player1.Hero.HeroPower.ValidPlayTargets.Contains(sister) &&
            drake.AttackDamage == 7 && drake.Health == 6, "DREAM_01 blocks spell and hero power targets and DREAM_03 is a 7/6");
        Cast(dreams, catalog, "DREAM_02");
        Check(ysera.Damage == 0 && dreams.Player1.Hero.Damage == 5 && dreams.Player2.Hero.Damage == 5 &&
            drake.Health == 1 && sister.Zone.Type == Zone.GRAVEYARD, "DREAM_02 hits all characters except EX1_572");
        Cast(dreams, catalog, "DREAM_04", drake);
        Check(dreams.Player2.HandZone.Contains(drake) && drake.Health == 6, "DREAM_04 returns the target to hand and resets its damage");

        var nightmare = Summon(dreams.Player2, catalog, "CS2_182");
        Cast(dreams, catalog, "DREAM_05", nightmare);
        Check(nightmare.AttackDamage == 9 && nightmare.Health == 10 &&
            dreams.Process(EndTurnTask.Any(dreams.Player1)) && nightmare.Zone.Type == Zone.PLAY &&
            dreams.Process(EndTurnTask.Any(dreams.Player2)) && nightmare.Zone.Type == Zone.GRAVEYARD,
            "DREAM_05 gives +5/+5 and destroys the target at the caster's next turn start");
    }

    private static void VerifyTemporaryEffects(CampaignCardCatalog catalog)
    {
        var force = Start(catalog, CardClass.DRUID);
        Cast(force, catalog, "EX1_571");
        Check(force.Player1.BoardZone.Count == 3 && force.Player1.BoardZone.All(t => t.Card.Id == "EX1_tk9" &&
            t.AttackDamage == 2 && t.Health == 2 && t.HasCharge && !t.IsExhausted) &&
            force.Process(EndTurnTask.Any(force.Player1)) && force.Player1.BoardZone.Count == 0,
            "EX1_571 summons three 2/2 Treants with Charge that die at the end of the turn");

        var capped = Start(catalog, CardClass.DRUID);
        for (int i = 0; i < 6; i++) Summon(capped.Player1, catalog, "CS2_182");
        Cast(capped, catalog, "EX1_571");
        Check(capped.Player1.BoardZone.Count == 7 && capped.Player1.BoardZone.Last().Card.Id == "EX1_tk9",
            "EX1_571 is playable with one free slot and summons up to the board limit");

        var madness = Start(catalog, CardClass.PRIEST);
        var raptor = Summon(madness.Player2, catalog, "CS2_172");
        var large = Summon(madness.Player2, catalog, "CS2_182");
        var steal = Add(madness.Player1, catalog, "EX1_334");
        Check(steal.ValidPlayTargets.SequenceEqual(new[] { raptor }) &&
            madness.Process(PlayCardTask.SpellTarget(madness.Player1, steal, raptor)) &&
            raptor.Controller == madness.Player1 && raptor.HasCharge &&
            madness.Process(MinionAttackTask.Any(madness.Player1, raptor, madness.Player2.Hero)) &&
            madness.Process(EndTurnTask.Any(madness.Player1)) && raptor.Controller == madness.Player2 &&
            !raptor.HasCharge && large.Controller == madness.Player2,
            "EX1_334 borrows only a minion with at most three Attack and returns it at the end of the turn");

        var bounce = Start(catalog, CardClass.PRIEST);
        var borrowed = Summon(bounce.Player2, catalog, "CS2_172");
        Cast(bounce, catalog, "EX1_334", borrowed);
        Cast(bounce, catalog, "DREAM_04", borrowed);
        Check(bounce.Process(EndTurnTask.Any(bounce.Player1)) && bounce.Player1.HandZone.Contains(borrowed) &&
            !borrowed.HasCharge, "DREAM_04 returns a temporarily controlled minion to its current controller's hand");

        var pyro = Start(catalog, CardClass.MAGE);
        var pyromancer = Summon(pyro.Player1, catalog, "NEW1_020");
        var enemy = Summon(pyro.Player2, catalog, "CS2_182");
        Cast(pyro, catalog, "CS2_027");
        Check(pyro.Player1.BoardZone.Count == 3 && pyro.Player1.BoardZone.All(m => m.Damage == 1) &&
            enemy.Damage == 1 && pyro.Process(EndTurnTask.Any(pyro.Player1)), "NEW1_020 damages minions created by the triggering spell");
        pyro.Player2.BaseMana = 10;
        Check(pyro.Process(PlayCardTask.Spell(pyro.Player2, Add(pyro.Player2, catalog, "CS2_023"))) && pyromancer.Damage == 1,
            "NEW1_020 ignores spells cast by the other player");

        var disguise = Start(catalog, CardClass.ROGUE);
        var permanent = Summon(disguise.Player1, catalog, "CS2_182");
        var temporary = Summon(disguise.Player1, catalog, "CS2_182");
        var foe = Summon(disguise.Player2, catalog, "CS2_182");
        Cast(disguise, catalog, "EX1_128");
        Check(permanent.HasStealth && temporary.HasStealth && !foe.HasStealth,
            "EX1_128 grants Stealth to all friendly minions");
        var master = Add(disguise.Player1, catalog, "NEW1_014");
        Check(disguise.Process(PlayCardTask.MinionTarget(disguise.Player1, master, permanent)) &&
            disguise.Process(EndTurnTask.Any(disguise.Player1)) && temporary.HasStealth &&
            disguise.Process(EndTurnTask.Any(disguise.Player2)) && !temporary.HasStealth && permanent.HasStealth,
            "NEW1_014 grants permanent Stealth and EX1_128 expires at the caster's next turn start");

        var power = Start(catalog, CardClass.WARLOCK);
        var buffed = Summon(power.Player1, catalog, "CS2_182");
        Cast(power, catalog, "EX1_316", buffed);
        Check(buffed.AttackDamage == 8 && buffed.Health == 9 &&
            power.Process(EndTurnTask.Any(power.Player1)) && buffed.Zone.Type == Zone.GRAVEYARD,
            "EX1_316 gives +4/+4 and destroys the minion at the end of the same turn");
    }

    private static void VerifyDiscounts(CampaignCardCatalog catalog)
    {
        var kirin = Start(catalog, CardClass.MAGE);
        var firstSecret = Add(kirin.Player1, catalog, "EX1_287");
        var nextSecret = Add(kirin.Player1, catalog, "EX1_289");
        var draw = Add(kirin.Player1, catalog, "CS2_023");
        Check(kirin.Process(PlayCardTask.Minion(kirin.Player1, Add(kirin.Player1, catalog, "EX1_612"))) &&
            firstSecret.Cost == 0 && nextSecret.Cost == 0 && draw.Cost == 3 &&
            kirin.Process(PlayCardTask.Spell(kirin.Player1, draw)) && firstSecret.Cost == 0 &&
            kirin.Process(PlayCardTask.Spell(kirin.Player1, firstSecret)) && nextSecret.Cost == 3,
            "EX1_612 charges zero for the next Secret and ordinary spells do not consume its discount");

        var expires = Start(catalog, CardClass.MAGE);
        var expired = Add(expires.Player1, catalog, "EX1_289");
        Check(expires.Process(PlayCardTask.Minion(expires.Player1, Add(expires.Player1, catalog, "EX1_612"))) &&
            expired.Cost == 0 && expires.Process(EndTurnTask.Any(expires.Player1)) && expired.Cost == 3,
            "EX1_612 loses its discount at the end of the turn if it remains unused");

        var millhouse = Start(catalog, CardClass.MAGE);
        var allySpell = Add(millhouse.Player1, catalog, "CS2_029");
        var enemySpell = Add(millhouse.Player2, catalog, "CS2_029");
        var enemyMinion = Add(millhouse.Player2, catalog, "CS2_182");
        Check(millhouse.Process(PlayCardTask.Minion(millhouse.Player1, Add(millhouse.Player1, catalog, "NEW1_029"))) &&
            allySpell.Cost == 4 && enemySpell.Cost == 4 && millhouse.Process(EndTurnTask.Any(millhouse.Player1)) &&
            enemySpell.Cost == 0 && enemyMinion.Cost == 4 && allySpell.Cost == 4,
            "NEW1_029 discounts all opposing spells only during the opponent's next turn");
        var lateSpell = Add(millhouse.Player2, catalog, "CS2_029");
        Check(millhouse.Process(PlayCardTask.SpellTarget(millhouse.Player2, enemySpell, millhouse.Player1.Hero)) &&
            lateSpell.Cost == 0 && millhouse.Process(EndTurnTask.Any(millhouse.Player2)) &&
            lateSpell.Cost == 4, "NEW1_029 discounts newly received and later spells, then expires");

        var ritual = Start(catalog, CardClass.MAGE);
        Summon(ritual.Player1, catalog, "EX1_076");
        var firstMinion = Add(ritual.Player1, catalog, "CS2_182");
        var secondMinion = Add(ritual.Player1, catalog, "CS2_182");
        Cast(ritual, catalog, "GAME_005");
        Check(firstMinion.Cost == 3 && ritual.Process(PlayCardTask.Minion(ritual.Player1, firstMinion)) &&
            secondMinion.Cost == 4, "EX1_076 discounts the first minion after a spell and removes the discount when it is played");
        Check(ritual.Process(EndTurnTask.Any(ritual.Player1)) && secondMinion.Cost == 4 &&
            ritual.Process(EndTurnTask.Any(ritual.Player2)) && secondMinion.Cost == 3,
            "EX1_076 restores its first-minion discount on the controller's next turn");

        var portal = Start(catalog, CardClass.WARLOCK);
        Summon(portal.Player1, catalog, "EX1_315");
        var expensive = Add(portal.Player1, catalog, "CS2_182");
        var cheap = Add(portal.Player1, catalog, "CS2_172");
        var free = Add(portal.Player1, catalog, "CS2_231");
        var portalSpell = Add(portal.Player1, catalog, "CS2_029");
        portal.AuraUpdate();
        Check(expensive.Cost == 2 && cheap.Cost == 1 && free.Cost == 0 && portalSpell.Cost == 4,
            "EX1_315 discounts only minions by up to two, with a minimum of one");
        var otherPortal = Summon(portal.Player1, catalog, "EX1_315");
        portal.AuraUpdate();
        Check(expensive.Cost == 1 && cheap.Cost == 1 && free.Cost == 0, "two EX1_315 discounts share the same floor");
        Cast(portal, catalog, "EX1_332", otherPortal);
        Check(expensive.Cost == 2 && cheap.Cost == 1, "the remaining EX1_315 still discounts the hand after Silence");
        Summon(portal.Player1, catalog, "EX1_076");
        portal.AuraUpdate();
        Check(expensive.Cost == 1 && cheap.Cost == 0, "another cost aura may discount below the EX1_315 floor");
    }
}
