using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class BlackrockProgressProof
{
    internal static void Run(CampaignRules gvg, CampaignRules brm)
    {
        var catalog = CampaignEraCatalog.Installed;
        var run = new CampaignRun(gvg, 8311, catalog);
        var deck = run.DefaultDeck();
        for (int seed = 0; seed < 160 && (!run.CanAdvanceTo(brm) || run.Gold < 3700); seed++)
        {
            var game = run.StartRankedMatch(deck.HeroId, deck.Cards, seed);
            Check(game.Process(ConcedeTask.Any(game.Player2)), "GvG opponent concedes");
            run.SettleMatch();
        }
        run.BuyPack("gvg");
        var balance = (run.Gold, run.Dust);
        var before = Save();
        run.AdvanceTo(brm);
        run.ValidateDeck(deck.HeroId, deck.Cards);
        var after = Save();
        Check(balance == (run.Gold, run.Dust) && run.RankLabel == "Bronze 10" &&
            XNode.DeepEquals(before.Element("Packs"), after.Element("Packs")) &&
            XNode.DeepEquals(before.Element("Collection"), after.Element("Collection")), "GvG transition");
        Reopen();
        Check(run.OpenPack().Count == 5, "old sealed GvG pack opens");
        var actualRewards = new Dictionary<string, int>();
        var wings = brm.Encounters.GroupBy(e => e.WingFirstScenario).ToArray();
        Check(wings.Length == 5 && brm.Encounters.Count == 43, "5 wings, 43 scenarios");
        foreach (var wing in wings)
        {
            var first = wing.First(e => e.Mode == CampaignEncounterMode.Normal);
            Check(!run.IsAdventureUnlocked(first) && first.WingGold == 700, "wing requires 700 gold");
            run.BuyWing(first);
            var loss = Start(first);
            Check(loss.Process(ConcedeTask.Any(loss.Player1)) && run.SettleMatchWithReward().Copies == 0 &&
                !run.HasWonAdventure(first), "loss does not advance");
            foreach (var encounter in wing.Where(e => e.Mode == CampaignEncounterMode.Normal))
                Win(encounter);
            foreach (var side in wing.Where(e => e.Mode != CampaignEncounterMode.Normal).Reverse())
            {
                Check(run.IsAdventureUnlocked(side), "side modes open together");
                Win(side);
            }
            Reopen();
        }
        Check(actualRewards.Count == 31 && actualRewards.Values.Sum() == 57 && actualRewards.All(card =>
            run.Collection[card.Key] == card.Value && run.TryGetCraftCost(card.Key, out _, true) &&
            !run.TryGetCraftCost(card.Key, out _)), "31 distinct rewards, 57 copies, golden crafting unlocked");
        Check(run.OwnsCosmetic(CampaignCosmeticKind.CardBack, 21), "Nefarian card back persists");
        var replay = Start(brm.Encounters.First(e => e.Mode == CampaignEncounterMode.Heroic));
        Check(replay.Process(ConcedeTask.Any(replay.Player2)) && run.SettleMatchWithReward().CardBackId == 0, "no repeat card back");
        Check(run.Gold == balance.Gold - 3500, "only wing purchases spent gold");
        Console.WriteLine("Blackrock: 43/43 scenario starts, fixed decks, GvG transition, 57 rewarded copies and heroic card back passed.");

        Game Start(CampaignEncounter e) => run.StartAdventure(deck.HeroId, deck.Cards, e, e.ScenarioId);

        void Win(CampaignEncounter e)
        {
            var game = Start(e);
            Check(game.Player2.Hero.Card.Id == e.HeroId && game.Player2.Hero.HeroPower.Card.Id == e.HeroPowerId,
                "starting hero and power for " + e.ScenarioId);
            if (e.Mode == CampaignEncounterMode.ClassChallenge)
            {
                var cards = game.Player1.HandZone.Concat(game.Player1.DeckZone).Select(c => c.Card.Id).ToArray();
                Check(game.Player1.Hero.Card.Id == e.PlayerHeroId && e.PlayerDeck.All(pair =>
                    cards.Count(id => id == pair.Key) == pair.Value), "fixed class deck for " + e.ScenarioId);
            }
            Check(game.Process(ConcedeTask.Any(game.Player2)), "settle " + e.ScenarioId);
            var reward = run.SettleMatchWithReward();
            Check(run.HasWonAdventure(e), "stored victory for " + e.ScenarioId);
            foreach (var row in reward.Cards) actualRewards.Add(row.CardId, row.Copies);
        }

        XElement Save()
        {
            using var stream = new MemoryStream();
            run.Write(stream);
            stream.Position = 0;
            return XElement.Load(stream);
        }

        void Reopen()
        {
            using var stream = new MemoryStream();
            run.Write(stream);
            stream.Position = 0;
            run = CampaignRun.Read(brm, stream, catalog, id => id == gvg.EraId ? gvg : null);
        }
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidDataException("Blackrock progression: " + message);
    }
}
