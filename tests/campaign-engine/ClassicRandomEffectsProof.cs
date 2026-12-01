using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static partial class ClassicRulesProof
{
    private const string RandomDefinitions = """
        [
          {"id":"EX1_083","tags":[[202,4],[199,12],[218,1],[114,1]],"effect":"transform-random-other-minion","entourage":["EX1_tk28","EX1_tk29"]},
          {"id":"EX1_tk28","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"EX1_tk29","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"EX1_085","tags":[[202,4],[199,12],[218,1],[2,4]],"effect":"control-random-minion-if-enough-enemies"},
          {"id":"EX1_564","tags":[[202,4],[199,12],[218,1],[114,1]],"effect":"transform-into-target-copy","reqs":[[1,0],[22,0],[9,0]]},
          {"id":"EX1_320","tags":[[202,5],[199,9],[2,2]],"effect":"spell-damage-and-summon-random-on-kill","reqs":[[11,0]],"entourage":["EX1_306","CS2_065","EX1_319","EX1_301","CS2_059","CS2_064"]},
          {"id":"CS2_065","tags":[[202,4],[199,9],[190,1],[200,15]],"effect":"none"},
          {"id":"NEW1_019","tags":[[202,4],[199,12],[2,1]],"effect":"trigger:friendly-minion-summoned:damage-random-enemy"},
          {"id":"EX1_112","tags":[[202,4],[199,12],[218,1],[114,1]],"effect":"summon-random-entourage","entourage":["Mekka1","Mekka2","Mekka3","Mekka4"]},
          {"id":"Mekka1","tags":[[202,4],[199,12],[2,3]],"effect":"turn-start-destroy-self-and-draw"},
          {"id":"Mekka2","tags":[[202,4],[199,12],[2,6]],"effect":"turn-end-heal-random-damaged-character"},
          {"id":"Mekka3","tags":[[202,4],[199,12]],"effect":"turn-end-buff-random-minion","entourage":["Mekka3e"]},
          {"id":"Mekka3e","tags":[[202,6],[199,12],[2,1],[3,1]],"effect":"stat-enchantment"},
          {"id":"Mekka4","tags":[[202,4],[199,12]],"effect":"turn-start-transform-random-minion","entourage":["Mekka4t"]},
          {"id":"Mekka4t","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"CS2_173","tags":[[202,4],[199,12],[200,14],[197,1]],"effect":"none"}
        ]
        """;

    private const string PromoDefinitions = """
        [
          {"id":"PRO_001","tags":[[202,4],[199,12],[218,1],[114,1]],"effect":"give-both-random-spells","entourage":["PRO_001a","PRO_001b","PRO_001c"]},
          {"id":"PRO_001a","tags":[[202,5],[199,12],[2,3],[3,5]],"effect":"summon-random-count","reqs":[[12,1]],"entourage":["PRO_001at"]},
          {"id":"PRO_001at","tags":[[202,4],[199,12],[200,14]],"effect":"none"},
          {"id":"PRO_001b","tags":[[202,5],[199,12],[2,4],[3,1]],"effect":"spell-damage-target-and-draw","reqs":[[11,0]]},
          {"id":"PRO_001c","tags":[[202,5],[199,12]],"effect":"summon-random-entourage","reqs":[[12,1]],"entourage":["CS2_121","EX1_021","EX1_023","EX1_110","EX1_390","CS2_179"]},
          {"id":"CS2_121","tags":[[202,4],[199,12],[190,1]],"effect":"none"},
          {"id":"EX1_021","tags":[[202,4],[199,12],[189,1]],"effect":"none"},
          {"id":"EX1_023","tags":[[202,4],[199,12],[194,1]],"effect":"none"},
          {"id":"CS2_179","tags":[[202,4],[199,12],[190,1]],"effect":"none"}
        ]
        """;

    private static void VerifyRandomEffects(CampaignCardCatalog catalog)
    {
        var transformed = new HashSet<string>();
        for (int seed = 1; seed <= 30 && transformed.Count < 2; seed++)
        {
            var game = Start(catalog, CardClass.MAGE, seed);
            var target = Summon(game.Player2, catalog, "CS2_182");
            var source = Add(game.Player1, catalog, "EX1_083");
            Check(game.Process(PlayCardTask.Minion(game.Player1, source)) && game.Player1.BoardZone.Single() == source,
                "Tinkmaster leaves itself untouched");
            var form = game.Player2.BoardZone.Single();
            Check(target.Id == form.Id && (form.Card.Id == "EX1_tk28" && form.AttackDamage == 1 && form.Health == 1 ||
                form.Card.Id == "EX1_tk29" && form.AttackDamage == 5 && form.Health == 5), "Tinkmaster transforms the other minion into a historical token");
            transformed.Add(form.Card.Id);
        }
        Check(transformed.Count == 2, "Tinkmaster can roll both transformations");

        var control = Start(catalog, CardClass.MAGE);
        for (int i = 0; i < 3; i++) Summon(control.Player2, catalog, "CS2_182");
        Check(control.Process(PlayCardTask.Minion(control.Player1, Add(control.Player1, catalog, "EX1_085"))) &&
            control.Player2.BoardZone.Count == 3 && control.Player1.BoardZone.Count == 1,
            "Mind Control Tech has no effect against three minions");
        Summon(control.Player2, catalog, "CS2_182");
        Check(control.Process(PlayCardTask.Minion(control.Player1, Add(control.Player1, catalog, "EX1_085"))) &&
            control.Player2.BoardZone.Count == 3 && control.Player1.BoardZone.Count == 3 &&
            control.Player1.BoardZone.Count(body => body.Card.Id == "CS2_182") == 1,
            "Mind Control Tech takes exactly one opposing minion when there are four");

        var copy = Start(catalog, CardClass.MAGE);
        var copied = Summon(copy.Player2, catalog, "CS2_182");
        copied.Damage = 2;
        var manipulator = Add(copy.Player1, catalog, "EX1_564");
        Check(copy.Process(PlayCardTask.MinionTarget(copy.Player1, manipulator, copied)) &&
            copy.Player1.BoardZone.Single() is { } cloned && cloned.Id == manipulator.Id && cloned.Id != copied.Id &&
            cloned.Card == copied.Card && cloned.Health == 3 && cloned.AttackDamage == 4,
            "Faceless Manipulator copies the chosen minion and its damage into the original board slot");

        var enchantments = Start(catalog, CardClass.WARLOCK);
        var original = Summon(enchantments.Player1, catalog, "CS2_182");
        Cast(enchantments, catalog, "EX1_316", original);
        Check(enchantments.Process(PlayCardTask.MinionTarget(enchantments.Player1, Add(enchantments.Player1, catalog, "EX1_564"), original)) &&
            enchantments.Player1.BoardZone.All(minion => minion.AttackDamage == 8 && minion.Health == 9),
            "Faceless copies the applied stats from Power Overwhelming");
        NextTurn(enchantments);
        Check(enchantments.Player1.BoardZone.Count == 0, "both copies die at the end of the turn");

        var expiry = Start(catalog, CardClass.SHAMAN);
        original = Summon(expiry.Player1, catalog, "CS2_182");
        Cast(expiry, catalog, "CS2_046");
        Check(expiry.Process(PlayCardTask.MinionTarget(expiry.Player1, Add(expiry.Player1, catalog, "EX1_564"), original)) &&
            expiry.Player1.BoardZone.All(minion => minion.AttackDamage == 7), "Faceless copies the active Bloodlust buff");
        NextTurn(expiry);
        Check(expiry.Player1.BoardZone.All(minion => minion.AttackDamage == 4), "both Bloodlust buffs expire");

        var borrowedCopy = Start(catalog, CardClass.PRIEST);
        var borrowed = Summon(borrowedCopy.Player2, catalog, "CS2_173");
        Cast(borrowedCopy, catalog, "EX1_332", borrowed);
        Check(!borrowed.HasCharge, "Silence removes printed Charge before Shadow Madness");
        Cast(borrowedCopy, catalog, "EX1_334", borrowed);
        Check(borrowed.Controller == borrowedCopy.Player1 && borrowed.HasCharge, "Shadow Madness lends a minion and Charge");
        Check(borrowedCopy.Process(PlayCardTask.MinionTarget(borrowedCopy.Player1, Add(borrowedCopy.Player1, catalog, "EX1_564"), borrowed)),
            "Faceless can target a borrowed minion");
        var retained = borrowedCopy.Player1.BoardZone.Last();
        Check(!retained.HasCharge && retained[GameTag.CONTROLLER_CHANGED_THIS_TURN] == 0, "the copy does not inherit the loan or its Charge");
        NextTurn(borrowedCopy);
        Check(retained.Controller == borrowedCopy.Player1 && borrowed.Controller == borrowedCopy.Player2 && !borrowed.HasCharge,
            "only the original returns after the borrowed state expires");

        foreach (bool history in new[] { false, true })
        {
            var grantedCharge = Start(catalog, CardClass.PRIEST, history: history);
            grantedCharge.Player1.TemporaryMana = 3;
            var chargeTarget = Summon(grantedCharge.Player2, catalog, "CS2_172");
            Cast(grantedCharge, catalog, "EX1_334", chargeTarget);
            Cast(grantedCharge, catalog, "CS2_103", chargeTarget);
            Check(grantedCharge.Process(PlayCardTask.MinionTarget(grantedCharge.Player1,
                Add(grantedCharge.Player1, catalog, "EX1_564"), chargeTarget)) && grantedCharge.Player1.BoardZone.Last().HasCharge,
                "the copy retains Charge granted by a separate spell with or without history");
            NextTurn(grantedCharge);
            Check(chargeTarget.Controller == grantedCharge.Player2 && chargeTarget.HasCharge,
                "returning the loan preserves the original minion's independent Charge grant");
        }

        var attacks = Start(catalog, CardClass.MAGE);
        var attacker = Add(attacks.Player1, catalog, "EX1_116");
        Check(attacks.Process(PlayCardTask.Minion(attacks.Player1, attacker)), "a minion with Charge enters play");
        var active = attacks.Player1.BoardZone.Single();
        Cast(attacks, catalog, "CS2_039", active);
        NextTurn(attacks);
        Check(attacks.Process(MinionAttackTask.Any(attacks.Player1, active, attacks.Player2.Hero)), "the target spends one Windfury attack before copying");
        Check(attacks.Process(PlayCardTask.MinionTarget(attacks.Player1, Add(attacks.Player1, catalog, "EX1_564"), active)),
            "the Charge and Windfury minion can be copied after it attacks");
        var newAttacker = attacks.Player1.BoardZone.Last();
        Check(attacks.Process(MinionAttackTask.Any(attacks.Player1, newAttacker, attacks.Player2.Hero)) &&
            attacks.Process(MinionAttackTask.Any(attacks.Player1, newAttacker, attacks.Player2.Hero)) && !newAttacker.CanAttack,
            "the copy can use both of its own Windfury attacks");

        var bane = Start(catalog, CardClass.WARLOCK);
        Summon(bane.Player1, catalog, "EX1_012");
        var survivor = Summon(bane.Player2, catalog, "CS2_182");
        Cast(bane, catalog, "EX1_320", survivor);
        Check(survivor.Damage == 3 && bane.Player1.BoardZone.Count == 1, "Bane of Doom applies Spell Damage and summons nothing without a kill");
        var doomed = Summon(bane.Player2, catalog, "CS2_172");
        Cast(bane, catalog, "EX1_320", doomed);
        var demon = bane.Player1.BoardZone.Last();
        Check(doomed.Zone.Type == Zone.GRAVEYARD && bane.Player1.BoardZone.Count == 2 &&
            catalog.FromId("EX1_320").Entourage.Contains(demon.Card.Id) && ReferenceEquals(demon.Card, catalog.FromId(demon.Card.Id)),
            "Bane of Doom summons a Demon from the era's six-card pool after a kill");

        var knives = Start(catalog, CardClass.MAGE);
        Check(knives.Process(PlayCardTask.Minion(knives.Player1, Add(knives.Player1, catalog, "NEW1_019"))) &&
            knives.Player2.Hero.Damage == 0, "Knife Juggler ignores its own summon");
        Cast(knives, catalog, "CS2_027");
        Check(knives.Player2.Hero.Damage == 2, "Knife Juggler hits once per minion summoned by a spell");
        Check(knives.Process(PlayCardTask.Minion(knives.Player1, Add(knives.Player1, catalog, "CS2_172"))) &&
            knives.Player2.Hero.Damage == 3, "Knife Juggler also hits after playing another minion from hand");

        VerifyInventions(catalog);
    }

    private static void VerifyInventions(CampaignCardCatalog catalog)
    {
        var inventions = new HashSet<string>();
        for (int seed = 1; seed <= 40 && inventions.Count < 4; seed++)
        {
            var game = Start(catalog, CardClass.MAGE, seed);
            Check(game.Process(PlayCardTask.Minion(game.Player1, Add(game.Player1, catalog, "EX1_112"))) &&
                game.Player1.BoardZone.Count == 2, "Gelbin summons one invention");
            inventions.Add(game.Player1.BoardZone.Last().Card.Id);
        }
        Check(inventions.SetEquals(new[] { "Mekka1", "Mekka2", "Mekka3", "Mekka4" }), "all four historical inventions are reachable");

        var chicken = Start(catalog, CardClass.MAGE);
        var oneUse = Summon(chicken.Player1, catalog, "Mekka1");
        int deck = chicken.Player1.DeckZone.Count;
        NextTurn(chicken);
        Check(oneUse.Zone.Type == Zone.GRAVEYARD && chicken.Player1.DeckZone.Count == deck - 4,
            "Homing Chicken destroys itself and draws three cards in addition to the turn draw");

        var repair = Start(catalog, CardClass.MAGE);
        Summon(repair.Player1, catalog, "Mekka2");
        repair.Player2.Hero.Damage = 9;
        NextTurn(repair);
        Check(repair.Player2.Hero.Damage == 3, "Repair Bot can heal an opposing character by six");

        var embolden = Start(catalog, CardClass.MAGE);
        var machine = Summon(embolden.Player1, catalog, "Mekka3");
        NextTurn(embolden);
        Check(machine.AttackDamage == 1 && machine.Health == 5, "Emboldener can choose itself and grants +1/+1");

        var poultry = Start(catalog, CardClass.MAGE);
        Summon(poultry.Player1, catalog, "Mekka4");
        NextTurn(poultry);
        Check(poultry.Player1.BoardZone.Single() is { } bird && bird.Card.Id == "Mekka4t" && bird.AttackDamage == 1 && bird.Health == 1,
            "Poultryizer transforms a minion, including itself, into a 1/1 Chicken");
    }

    private static void VerifyPromoEffects(CampaignCardCatalog catalog)
    {
        var ownerOutcomes = new HashSet<string>();
        var opponentOutcomes = new HashSet<string>();
        var summonCounts = new HashSet<int>();
        bool independentPicks = false;
        for (int seed = 1; seed <= 40; seed++)
        {
            var game = Start(catalog, CardClass.MAGE, seed);
            Check(game.Process(PlayCardTask.Minion(game.Player1, Add(game.Player1, catalog, "PRO_001"))), "the promotion minion can be played");
            string first = game.Player1.HandZone.Single(card => catalog.FromId("PRO_001").Entourage.Contains(card.Card.Id)).Card.Id;
            string second = game.Player2.HandZone.Single(card => catalog.FromId("PRO_001").Entourage.Contains(card.Card.Id)).Card.Id;
            ownerOutcomes.Add(first);
            opponentOutcomes.Add(second);
            independentPicks |= first != second;

            var murlocs = Start(catalog, CardClass.MAGE, seed);
            Cast(murlocs, catalog, "PRO_001a");
            int count = murlocs.Player1.BoardZone.Count;
            Check(count is >= 3 and <= 5 && murlocs.Player1.BoardZone.All(token =>
                token.Card.Id == "PRO_001at" && token.AttackDamage == 1 && token.Health == 1), "I Am Murloc summons three to five 1/1 tokens");
            summonCounts.Add(count);
            if (ownerOutcomes.Count == 3 && opponentOutcomes.Count == 3 && independentPicks && summonCounts.Count == 3) break;
        }
        Check(ownerOutcomes.Count == 3 && opponentOutcomes.Count == 3 && independentPicks && summonCounts.Count == 3,
            "both players can independently receive any Power Chord and the Murloc effect reaches all three counts");

        var rogue = Start(catalog, CardClass.MAGE);
        int deck = rogue.Player1.DeckZone.Count;
        Cast(rogue, catalog, "PRO_001b", rogue.Player2.Hero);
        Check(rogue.Player2.Hero.Damage == 4 && rogue.Player1.DeckZone.Count == deck - 1, "Rogues Do It deals four and draws a card");

        var horde = Start(catalog, CardClass.MAGE);
        Cast(horde, catalog, "PRO_001c");
        Check(horde.Player1.BoardZone.Single() is { } warrior && catalog.FromId("PRO_001c").Entourage.Contains(warrior.Card.Id),
            "Power of the Horde summons a minion from the six historical options");
    }
}
