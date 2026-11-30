using System.Text;
using SabberStoneCore.Actions;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

internal static class WildCampaignProof
{
    private const string Subject = "fixture-beacon";

    internal static void Run()
    {
        WildSetsProof.VerifyInventory();
        VerifyCatalog(Read("wild-fixture-early", 2), 2);
        VerifyCatalog(Read("wild-fixture-later", 5), 5);
    }

    private static void VerifyCatalog(CampaignCardCatalog catalog, int expectedCost)
    {
        WildSetsProof.RunProofs(() => WildSetsProof.Case(Subject, (game, player, id) =>
        {
            var definition = catalog.FromId(id);
            Core2026Proof.Check(ReferenceEquals(game.CampaignCards, catalog), "uses the requested catalog");
            Core2026Proof.Check(ReferenceEquals(WildSetsProof.CardById(id), definition), "lookup uses the requested catalog");
            Core2026Proof.Check(game.CardById(id).Cost == expectedCost, "uses the catalog's printed cost");
            Core2026Proof.Check(player.Hero.HeroPower.Card == catalog.FromId("fixture-signal"), "hero power is scoped");

            var beacon = Core2026Proof.Summon(player, id);
            Core2026Proof.Check(beacon.Card == definition && beacon.CantAttack, "uses the printed attack restriction");
            beacon.Silence();
            Core2026Proof.Check(!beacon.CantAttack && beacon.Card.CantAttack, "silence clears the entity's restriction");

            CostRules.AddNextHeroPowerRule(player, reduction: 1);
            Core2026Proof.Check(player.Hero.HeroPower.Cost == 1, "hero-power discount uses the current definition");
            Core2026Proof.Check(game.Process(HeroPowerTask.Any(player)), "discounted hero power resolves");
            Core2026Proof.Check(player.Hero.HeroPower.Cost == 2, "the discount is consumed once");

            var discover = new DiscoverTask(DiscoverType.BASIC_HEROPOWERS);
            Core2026Proof.Check(discover.Process(game, player, beacon, null) == TaskState.COMPLETE, "catalog hero power offer resolves");
            int offer = player.Choice.Choices.Single();
            Core2026Proof.Check(game.IdEntityDic[offer].Card == catalog.FromId("fixture-sweep"), "offers only the other catalog hero power");
            Core2026Proof.Check(game.Process(ChooseTask.Pick(player, offer)), "the offered power can be chosen");
        }), catalog, new[] { Subject });
    }

    private static CampaignCardCatalog Read(string id, int cost)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes($$"""
            {"schemaVersion":1,"meta":"{{id}}","coin":"fixture-voucher","cards":[
              {"id":"fixture-warden","dbf":99101,"name":"Station Warden","tags":[[202,3],[199,4],[45,30],[380,99102]]},
              {"id":"fixture-signal","dbf":99102,"name":"Raise Signal","tags":[[202,10],[199,4],[48,2],[2,1]],"effect":"temporary-mana"},
              {"id":"fixture-voucher","dbf":99103,"name":"Supply Voucher","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
              {"id":"fixture-scout","dbf":99105,"name":"Ridge Scout","tags":[[202,3],[199,10],[45,30],[380,99106]]},
              {"id":"fixture-sweep","dbf":99106,"name":"Survey Ridge","tags":[[202,10],[199,10],[48,2],[2,2]],"effect":"temporary-mana"},
              {"id":"fixture-beacon","dbf":99104,"name":"Station Beacon","tags":[[202,4],[199,12],[321,1],[48,{{cost}}],[47,2],[45,6],[227,1]]}
            ]}
            """));
        return CampaignCardCatalog.Read(id, stream);
    }
}
