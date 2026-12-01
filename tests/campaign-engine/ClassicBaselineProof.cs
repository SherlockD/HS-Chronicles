using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;

internal static partial class ClassicRulesProof
{
    // Definitions also exercised individually in Program.cs, loaded here in the shared catalog.
    private const string PreviouslyVerifiedDefinitions = """
        [
          {"id":"CS1_113","tags":[[202,5],[199,6]],"effect":"control-enemy-minion","reqs":[[1,0],[3,0],[11,0],[12,1]]},
          {"id":"CS2_022","tags":[[202,5],[199,4]],"effect":"transform-target","reqs":[[1,0],[11,0]],"entourage":["CS2_tk1"]},
          {"id":"CS2_tk1","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"EX1_059","tags":[[202,4],[199,12],[218,1]],"effect":"swap-target-attack-health","reqs":[[1,0],[22,0]],"entourage":["EX1_059e"]},
          {"id":"EX1_059e","tags":[[202,6],[199,12]],"effect":"set-stats-from-script"},
          {"id":"EX1_084","tags":[[202,4],[199,10],[2,3]],"effect":"grant-charge-on-friendly-summon","entourage":["EX1_084e"]},
          {"id":"EX1_084e","tags":[[202,6],[199,10]],"effect":"grant-charge"},
          {"id":"EX1_091","tags":[[202,4],[199,6],[218,1]],"effect":"control-enemy-minion","reqs":[[1,0],[3,0],[8,2],[19,2],[22,0]]},
          {"id":"EX1_131","tags":[[202,4],[199,7],[220,1]],"effect":"combo-summon","entourage":["EX1_131t"]},
          {"id":"EX1_131t","tags":[[202,4],[199,7]],"effect":"none"},
          {"id":"EX1_134","tags":[[202,4],[199,7],[220,1],[2,2]],"effect":"combo-damage-target","reqs":[[24,0]]},
          {"id":"EX1_145","tags":[[202,5],[199,7]],"effect":"apply-controller-enchantment","entourage":["EX1_145o"]},
          {"id":"EX1_145o","tags":[[202,6],[199,7],[2,3],[338,1]],"effect":"next-spell-discount"},
          {"id":"EX1_165","tags":[[202,4],[199,2],[443,1]],"effect":"choose-one-transform","entourage":["EX1_165a","EX1_165b"]},
          {"id":"EX1_165a","tags":[[202,5],[199,2]],"effect":"transform-choice-source","entourage":["EX1_165t1"]},
          {"id":"EX1_165b","tags":[[202,5],[199,2]],"effect":"transform-choice-source","entourage":["EX1_165t2"]},
          {"id":"EX1_165t1","tags":[[202,4],[199,2],[197,1]],"effect":"none"},
          {"id":"EX1_165t2","tags":[[202,4],[199,2],[190,1]],"effect":"none"},
          {"id":"EX1_169","tags":[[202,5],[199,2],[2,2]],"effect":"temporary-mana"},
          {"id":"EX1_246","tags":[[202,5],[199,8]],"effect":"transform-target","reqs":[[1,0],[11,0]],"entourage":["hexfrog"]},
          {"id":"hexfrog","tags":[[202,4],[199,12],[200,20],[190,1]],"effect":"none"},
          {"id":"EX1_538","tags":[[202,5],[199,3]],"effect":"summon-per-enemy-minion","reqs":[[23,0]],"entourage":["EX1_538t"]},
          {"id":"EX1_538t","tags":[[202,4],[199,3],[200,20],[197,1]],"effect":"none"},
          {"id":"NEW1_003","tags":[[202,5],[199,9],[2,5]],"effect":"destroy-target-heal-hero","reqs":[[10,15],[11,0]]},
          {"id":"NEW1_016","tags":[[202,4],[199,12],[200,20],[218,1],[2,1],[3,23]],"effect":"draw-from-deck-by-race"}
        ]
        """;

    private static void VerifyClassicTemporaryManaAndPack(CampaignCardCatalog catalog)
    {
        var druid = Start(catalog, CardClass.DRUID);
        druid.Player1.BaseMana = 3;
        Cast(druid, catalog, "EX1_169");
        Check(druid.Player1.BaseMana == 3 && druid.Player1.TemporaryMana == 2 && druid.Player1.RemainingMana == 5,
            "June Innervate grants two available mana without creating a permanent crystal");
        NextTurn(druid);
        Check(druid.Player1.BaseMana == 4 && druid.Player1.TemporaryMana == 0, "Innervate expires at turn end");

        var hunter = Start(catalog, CardClass.HUNTER);
        for (int i = 0; i < 2; i++) Summon(hunter.Player1, catalog, "CS2_182");
        for (int i = 0; i < 3; i++) Summon(hunter.Player2, catalog, "CS2_182");
        Cast(hunter, catalog, "EX1_538");
        Check(hunter.Player1.BoardZone.Count == 5 && hunter.Player1.BoardZone.Count(token => token.Card.Id == "EX1_538t" &&
            token.HasCharge && token.AttackDamage == 1 && token.Health == 1) == 3 && hunter.Player1.RemainingMana == 7,
            "June Unleash the Hounds costs three and counts only the opposing minions");
    }
}
