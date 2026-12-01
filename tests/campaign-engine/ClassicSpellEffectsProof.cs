using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class ClassicRulesProof
{
    private const string SpellDefinitions = """
        [
          {"id":"CS2_053","tags":[[202,5],[199,8]],"effect":"draw-and-enchant","entourage":["CS2_053e"]},
          {"id":"CS2_053e","tags":[[202,6],[199,8],[2,3]],"effect":"drawn-card-discount"},
          {"id":"DS1_184","tags":[[202,5],[199,3],[2,3]],"effect":"draw-one-of-top-discard-rest"},
          {"id":"EX1_349","tags":[[202,5],[199,5]],"effect":"draw-to-match-opponent-hand"},
          {"id":"EX1_365","tags":[[202,5],[199,5]],"effect":"draw-and-damage-target-by-cost","reqs":[[11,0]]},
          {"id":"EX1_558","tags":[[202,4],[199,12],[218,1]],"effect":"destroy-enemy-weapon-and-draw-durability"},
          {"id":"NEW1_036","tags":[[202,5],[199,10]],"effect":"apply-controller-enchantment-and-draw","entourage":["NEW1_036e2"]},
          {"id":"NEW1_036e2","tags":[[202,6],[199,10],[338,1]],"effect":"friendly-minion-health-floor-aura","entourage":["NEW1_036e"]},
          {"id":"NEW1_036e","tags":[[202,6],[199,10],[338,1],[2,1]],"effect":"minion-health-floor"},
          {"id":"EX1_126","tags":[[202,5],[199,7]],"effect":"damage-minions-adjacent-to-target","reqs":[[1,0],[3,0],[11,0]]},
          {"id":"EX1_350","tags":[[202,4],[199,6]],"effect":"double-spell-and-hero-power-amounts"},
          {"id":"EX1_584","tags":[[202,4],[199,12],[218,1]],"effect":"apply-adjacent-minions-enchantment","entourage":["EX1_584e"]},
          {"id":"EX1_584e","tags":[[202,6],[199,12],[2,1]],"effect":"spell-damage-enchantment"},
          {"id":"EX1_596","tags":[[202,5],[199,9],[2,2],[3,15]],"effect":"enchant-friendly-race-or-damage-target","reqs":[[1,0],[11,0]],"entourage":["EX1_596e"]},
          {"id":"EX1_596e","tags":[[202,6],[199,9],[2,2],[3,2]],"effect":"stat-enchantment"},
          {"id":"EX1_620","tags":[[202,4],[199,12]],"effect":"discount-per-missing-hero-health"},
          {"id":"EX1_625","tags":[[202,5],[199,6]],"effect":"replace-or-upgrade-hero-power","entourage":["EX1_625t","EX1_625t2"]},
          {"id":"EX1_625t","tags":[[202,10],[199,6],[2,2]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"EX1_625t2","tags":[[202,10],[199,6],[2,3]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"EX1_137","tags":[[202,5],[199,7],[220,1],[2,2]],"effect":"damage-enemy-hero-combo-return-next-turn"},
          {"id":"EX1_613","tags":[[202,4],[199,7],[220,1],[2,2]],"effect":"combo-buff-per-card-played","entourage":["EX1_613e"]},
          {"id":"EX1_613e","tags":[[202,6],[199,7]],"effect":"add-stats-from-script"},
          {"id":"CS2_233","tags":[[202,5],[199,7]],"effect":"destroy-weapon-and-damage-enemies","reqs":[[13,0]]},
          {"id":"EX1_303","tags":[[202,5],[199,9]],"effect":"destroy-friendly-minion-and-damage-enemy-minions","reqs":[[1,0],[2,0],[11,0]]},
          {"id":"EX1_304","tags":[[202,4],[199,9],[218,1],[200,15]],"effect":"destroy-adjacent-minions-and-gain-stats","entourage":["EX1_304e"]},
          {"id":"EX1_304e","tags":[[202,6],[199,9]],"effect":"add-stats-from-script"},
          {"id":"NEW1_017","tags":[[202,4],[199,12],[218,1],[200,20]],"effect":"destroy-optional-minion-and-buff-self","reqs":[[10,14],[22,0]],"entourage":["NEW1_017e"]},
          {"id":"NEW1_017e","tags":[[202,6],[199,12],[2,2],[3,2]],"effect":"stat-enchantment"}
        ]
        """;

    private static void VerifySpellEffects(CampaignCardCatalog catalog)
    {
        var sight = Start(catalog, CardClass.SHAMAN);
        var drawn = sight.Player1.DeckZone.TopCard;
        Cast(sight, catalog, "CS2_053");
        Check(drawn.Zone == sight.Player1.HandZone && drawn.Cost == 1, "Far Sight discounts the actual drawn card by three");
        Check(sight.Process(PlayCardTask.Minion(sight.Player1, drawn)) && sight.Player1.UsedMana == 4,
            "Far Sight spends the discounted cost on play");

        VerifyTracking(catalog);

        var favor = Start(catalog, CardClass.PALADIN);
        Add(favor.Player2, catalog, "CS2_182");
        int hand = favor.Player2.HandZone.Count;
        Cast(favor, catalog, "EX1_349");
        Check(favor.Player1.HandZone.Count == hand && favor.Player2.HandZone.Count == hand,
            "Divine Favor counts the hand after the spell is played");
        int deck = favor.Player1.DeckZone.Count;
        Cast(favor, catalog, "EX1_349");
        Check(favor.Player1.DeckZone.Count == deck, "Divine Favor does not draw from equal hands");

        var wrath = Start(catalog, CardClass.PALADIN);
        var giant = Entity.FromCard(wrath.Player1, catalog.FromId("EX1_620"), zone: wrath.Player1.DeckZone);
        Summon(wrath.Player1, catalog, "EX1_012");
        wrath.Player1.Hero.Damage = 13;
        Cast(wrath, catalog, "EX1_365", wrath.Player2.Hero);
        Check(giant.Zone == wrath.Player1.HandZone && giant.Cost == 7 && wrath.Player2.Hero.Damage == 21,
            "Holy Wrath uses the card's deck cost plus Spell Damage before the in-hand discount");
        wrath.Player1.Hero.Armor = 5;
        wrath.AuraUpdate();
        Check(giant.Cost == 7, "Molten Giant discounts by missing health without counting Armor");
        wrath.Player1.Hero.Damage = 22;
        wrath.AuraUpdate();
        Check(giant.Cost == 0, "Molten Giant clamps its cost at zero");
        Cast(wrath, catalog, "CS2_007", wrath.Player1.Hero);
        Check(giant.Cost == 6, "healing updates Molten Giant's cost");

        var harrison = Start(catalog, CardClass.PALADIN);
        Check(harrison.Process(EndTurnTask.Any(harrison.Player1)), "pass to the opposing weapon player");
        harrison.Player2.BaseMana = 10;
        var enemyWeapon = (Weapon)Add(harrison.Player2, catalog, "CS2_080");
        Check(harrison.Process(PlayCardTask.Any(harrison.Player2, enemyWeapon)), "equip an opposing weapon");
        enemyWeapon.Damage = 1;
        Check(harrison.Process(EndTurnTask.Any(harrison.Player2)), "pass to Harrison Jones");
        deck = harrison.Player1.DeckZone.Count;
        Check(harrison.Process(PlayCardTask.Minion(harrison.Player1, Add(harrison.Player1, catalog, "EX1_558"))) &&
            enemyWeapon.Zone.Type == Zone.GRAVEYARD && harrison.Player1.DeckZone.Count == deck - 3,
            "Harrison Jones destroys the opposing weapon and draws equal to current Durability");
        deck = harrison.Player1.DeckZone.Count;
        Check(harrison.Process(PlayCardTask.Minion(harrison.Player1, Add(harrison.Player1, catalog, "EX1_558"))) &&
            harrison.Player1.DeckZone.Count == deck, "Harrison Jones draws nothing without an opposing weapon");

        var command = Start(catalog, CardClass.WARRIOR);
        var veteran = Summon(command.Player1, catalog, "CS2_182");
        veteran.Damage = 4;
        var foe = Summon(command.Player2, catalog, "CS2_118");
        deck = command.Player1.DeckZone.Count;
        Cast(command, catalog, "NEW1_036");
        var recruit = (Minion)Add(command.Player1, catalog, "CS2_118");
        Check(command.Process(PlayCardTask.Minion(command.Player1, recruit)), "summon a minion after Commanding Shout");
        Cast(command, catalog, "EX1_400");
        Check(veteran.Health == 1 && recruit.Health == 1 && foe.Zone.Type == Zone.GRAVEYARD && command.Player1.DeckZone.Count == deck - 1,
            "Commanding Shout draws one and protects both current and newly summoned friendly minions");
        NextTurn(command);
        Cast(command, catalog, "EX1_400");
        Check(veteran.Zone.Type == Zone.GRAVEYARD && recruit.Zone.Type == Zone.GRAVEYARD, "Commanding Shout expires at the end of the turn");

        VerifyClassicSpellDamage(catalog);
        VerifyClassicSpellCombo(catalog);
        VerifyClassicMinionSacrifices(catalog);
    }

    private static void VerifyTracking(CampaignCardCatalog catalog)
    {
        var tracking = Start(catalog, CardClass.HUNTER);
        var player = tracking.Player1;
        var bottom = Entity.FromCard(player, catalog.FromId("CS2_118"), zone: player.DeckZone);
        var middle = Entity.FromCard(player, catalog.FromId("EX1_365"), zone: player.DeckZone);
        var top = Entity.FromCard(player, catalog.FromId("CS2_053"), zone: player.DeckZone);
        int deck = player.DeckZone.Count;
        int draws = player.NumCardsDrawnThisTurn;
        Cast(tracking, catalog, "DS1_184");
        Check(player.DeckZone.Count == deck - 3 &&
            player.Choice?.Choices.Select(id => tracking.IdEntityDic[id].Card.Id).SequenceEqual(new[] { top.Card.Id, middle.Card.Id, bottom.Card.Id }) == true,
            "Tracking sets aside the top three cards in deck order");
        var restored = Game.LoadSnapshot(tracking.SaveSnapshot(), new GameConfig { CampaignCards = catalog, Logging = false });
        var chooser = restored.Player1;
        Check(restored.Process(ChooseTask.Pick(chooser, chooser.Choice.Choices[1])) &&
            restored.IdEntityDic[middle.Id].Zone == chooser.HandZone && chooser.DeckZone.Count == deck - 3 &&
            restored.IdEntityDic[top.Id].Zone == chooser.SetasideZone && restored.IdEntityDic[bottom.Id].Zone == chooser.SetasideZone &&
            chooser.NumCardsDrawnThisTurn == draws, "Tracking resumes after snapshot and moves only the chosen original to hand from set-aside");

        Check(tracking.Process(ChooseTask.Pick(player, player.Choice.Choices[0])), "resolve the original Tracking choice");
        while (player.DeckZone.Count > 1)
            player.SetasideZone.Add(player.DeckZone.Remove(0));
        var last = player.DeckZone.TopCard;
        Cast(tracking, catalog, "DS1_184");
        Check(player.Choice?.Choices.Count == 1 && tracking.Process(ChooseTask.Pick(player, player.Choice.Choices[0])) &&
            last.Zone == player.HandZone, "Tracking presents a single choice when one card remains");
        Cast(tracking, catalog, "DS1_184");
        Check(player.Choice == null && player.Hero.Fatigue == 0, "Tracking does nothing with an empty deck");
    }

    private static void VerifyClassicSpellDamage(CampaignCardCatalog catalog)
    {
        var betrayal = Start(catalog, CardClass.ROGUE);
        var left = Summon(betrayal.Player2, catalog, "CS2_182");
        var attacker = Summon(betrayal.Player2, catalog, "CS2_182");
        var right = Summon(betrayal.Player2, catalog, "CS2_182");
        var far = Summon(betrayal.Player2, catalog, "CS2_182");
        var friendly = Summon(betrayal.Player1, catalog, "EX1_012");
        var spell = Add(betrayal.Player1, catalog, "EX1_126");
        Check(!betrayal.Process(PlayCardTask.SpellTarget(betrayal.Player1, spell, friendly)) &&
            betrayal.Process(PlayCardTask.SpellTarget(betrayal.Player1, spell, attacker)) &&
            left.Damage == 4 && right.Damage == 4 && attacker.Damage == 0 && far.Damage == 0 && friendly.Damage == 0,
            "Betrayal uses only the target's Attack and does not trigger reciprocal combat");

        var velen = Start(catalog, CardClass.PRIEST);
        var prophet = Summon(velen.Player1, catalog, "EX1_350");
        Summon(velen.Player1, catalog, "EX1_012");
        velen.Player1.Hero.Damage = 10;
        Cast(velen, catalog, "CS1_112");
        UsePower(velen, "CS1h_001", velen.Player1.Hero);
        Check(velen.Player1.Hero.Damage == 2 && velen.Player2.Hero.Damage == 6,
            "Prophet Velen doubles heals from spells and Hero Powers and spell damage after Spell Damage");
        NextTurn(velen);
        Cast(velen, catalog, "EX1_625");
        UsePower(velen, "EX1_625t", velen.Player2.Hero);
        Check(velen.Player2.Hero.Damage == 10, "Shadowform gives a two-damage Hero Power that Velen doubles");
        Cast(velen, catalog, "EX1_625");
        NextTurn(velen);
        UsePower(velen, "EX1_625t2", velen.Player2.Hero);
        Check(velen.Player2.Hero.Damage == 16, "a second Shadowform upgrades the Hero Power to three damage");
        Cast(velen, catalog, "EX1_332", prophet);
        NextTurn(velen);
        UsePower(velen, "EX1_625t2", velen.Player2.Hero);
        Check(velen.Player2.Hero.Damage == 19, "silencing Prophet Velen removes his damage multiplier");

        var mage = Start(catalog, CardClass.MAGE);
        var outer = Summon(mage.Player1, catalog, "CS2_182");
        left = Summon(mage.Player1, catalog, "CS2_182");
        right = Summon(mage.Player1, catalog, "CS2_182");
        var ancient = Add(mage.Player1, catalog, "EX1_584");
        Check(mage.Process(PlayCardTask.Any(mage.Player1, ancient, zonePosition: 2)) &&
            left.SpellPower == 1 && right.SpellPower == 1 && outer.SpellPower == 0 && ((Minion)ancient).SpellPower == 0,
            "Ancient Mage grants Spell Damage to both adjacent minions");
        Cast(mage, catalog, "CS2_029", mage.Player2.Hero);
        Check(mage.Player2.Hero.Damage == 8, "the two grants stack for subsequent spells");

        var fire = Start(catalog, CardClass.WARLOCK);
        var demon = Summon(fire.Player1, catalog, "EX1_304");
        var enemyDemon = Summon(fire.Player2, catalog, "EX1_304");
        var other = Summon(fire.Player1, catalog, "CS2_182");
        Summon(fire.Player1, catalog, "EX1_012");
        Cast(fire, catalog, "EX1_596", demon);
        Cast(fire, catalog, "EX1_596", enemyDemon);
        Cast(fire, catalog, "EX1_596", other);
        Check(demon.AttackDamage == 5 && demon.Health == 5 && enemyDemon.Zone.Type == Zone.GRAVEYARD && other.Damage == 3,
            "Demonfire buffs a friendly Demon and deals spell-scaled damage to other minions");

        var flurry = Start(catalog, CardClass.ROGUE);
        var area = Add(flurry.Player1, catalog, "CS2_233");
        Check(!flurry.Process(PlayCardTask.Spell(flurry.Player1, area)), "Blade Flurry requires a weapon");
        var weapon = (Weapon)Add(flurry.Player1, catalog, "CS2_106");
        Check(flurry.Process(PlayCardTask.Any(flurry.Player1, weapon)), "equip a weapon for Blade Flurry");
        friendly = Summon(flurry.Player1, catalog, "EX1_012");
        var enemy = Summon(flurry.Player2, catalog, "CS2_182");
        Check(flurry.Process(PlayCardTask.Spell(flurry.Player1, area)) && weapon.Zone.Type == Zone.GRAVEYARD &&
            enemy.Damage == 4 && flurry.Player2.Hero.Damage == 4 && friendly.Damage == 0,
            "June Blade Flurry destroys the weapon and deals its Attack plus Spell Damage to all enemies, including the hero");
    }

    private static void VerifyClassicSpellCombo(CampaignCardCatalog catalog)
    {
        var plain = Start(catalog, CardClass.ROGUE);
        var headcrack = Add(plain.Player1, catalog, "EX1_137");
        Check(plain.Process(PlayCardTask.Spell(plain.Player1, headcrack)) && plain.Player2.Hero.Damage == 2, "Headcrack always damages the opposing hero");
        NextTurn(plain);
        Check(headcrack.Zone.Type == Zone.GRAVEYARD, "Headcrack without Combo stays in the graveyard");

        var combo = Start(catalog, CardClass.ROGUE);
        var player = combo.Player1;
        Cast(combo, catalog, "GAME_005");
        headcrack = Add(player, catalog, "EX1_137");
        Check(combo.Process(PlayCardTask.Spell(player, headcrack)) && headcrack.Zone.Type == Zone.GRAVEYARD,
            "Headcrack with Combo waits in the graveyard");
        var edwin = (Minion)Add(player, catalog, "EX1_613");
        Check(combo.Process(PlayCardTask.Minion(player, edwin)) && edwin.AttackDamage == 6 && edwin.Health == 6,
            "Edwin VanCleef gains +2/+2 for each earlier card, including the Coin");
        combo = Game.LoadSnapshot(combo.SaveSnapshot(), new GameConfig { CampaignCards = catalog, Logging = false });
        player = combo.Player1;
        headcrack = combo.IdEntityDic[headcrack.Id];
        Check(combo.Process(EndTurnTask.Any(player)) && headcrack.Zone == player.HandZone && combo.CurrentPlayer == combo.Player2,
            "Headcrack returns as the original entity before the opponent's turn, including after snapshot restore");

        var noCombo = Start(catalog, CardClass.ROGUE);
        edwin = (Minion)Add(noCombo.Player1, catalog, "EX1_613");
        Check(noCombo.Process(PlayCardTask.Minion(noCombo.Player1, edwin)) && edwin.AttackDamage == 2 && edwin.Health == 2,
            "Edwin VanCleef stays 2/2 without Combo");
    }

    private static void VerifyClassicMinionSacrifices(CampaignCardCatalog catalog)
    {
        var flame = Start(catalog, CardClass.WARLOCK);
        var fuel = Summon(flame.Player1, catalog, "CS2_182");
        Summon(flame.Player1, catalog, "EX1_012");
        var foe = Summon(flame.Player2, catalog, "CS2_182");
        var spell = Add(flame.Player1, catalog, "EX1_303");
        Check(!flame.Process(PlayCardTask.SpellTarget(flame.Player1, spell, foe)) &&
            flame.Process(PlayCardTask.SpellTarget(flame.Player1, spell, fuel)) &&
            fuel.Zone.Type == Zone.GRAVEYARD && foe.Zone.Type == Zone.GRAVEYARD && flame.Player2.Hero.Damage == 0,
            "Shadowflame destroys only a selected friendly minion and damages opposing minions with Spell Damage");

        var terror = Start(catalog, CardClass.WARLOCK);
        var outer = Summon(terror.Player1, catalog, "CS2_182");
        var left = Summon(terror.Player1, catalog, "CS2_182");
        left.Damage = 2;
        var right = Summon(terror.Player1, catalog, "CS2_182");
        right.Damage = 1;
        var devourer = (Minion)Add(terror.Player1, catalog, "EX1_304");
        Check(terror.Process(PlayCardTask.Any(terror.Player1, devourer, zonePosition: 2)) &&
            outer.Zone.Type == Zone.PLAY && left.Zone.Type == Zone.GRAVEYARD && right.Zone.Type == Zone.GRAVEYARD &&
            devourer.AttackDamage == 11 && devourer.Health == 10, "Void Terror takes the current Attack and Health of both immediate neighbors");

        var eat = Start(catalog, CardClass.HUNTER);
        var crab = (Minion)Add(eat.Player1, catalog, "NEW1_017");
        Check(eat.Process(PlayCardTask.Minion(eat.Player1, crab)) && crab.AttackDamage == 1 && crab.Health == 2,
            "Hungry Crab remains playable without a Murloc and receives no buff");
        var murloc = Summon(eat.Player2, catalog, "EX1_506a");
        var nonMurloc = Summon(eat.Player2, catalog, "CS2_182");
        crab = (Minion)Add(eat.Player1, catalog, "NEW1_017");
        Check(!eat.Process(PlayCardTask.MinionTarget(eat.Player1, crab, nonMurloc)) &&
            eat.Process(PlayCardTask.MinionTarget(eat.Player1, crab, murloc)) &&
            murloc.Zone.Type == Zone.GRAVEYARD && crab.AttackDamage == 3 && crab.Health == 4,
            "Hungry Crab destroys a Murloc and gains +2/+2");
    }
}
