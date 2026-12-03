using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CampaignEconomyBalanceProof
{
    internal static void Run(CampaignRules classic)
    {
        Climb(classic, 37, "classic-backspace", "classic-control-warrior");
        Climb(classic, 103, "classic-zoo", "classic-beast-hunter");
    }

    private static void Climb(CampaignRules rules, int seed, string firstId, string secondId)
    {
        var run = new CampaignRun(rules, seed);
        var targets = new[] { firstId, secondId }.Select(id => rules.MetaDecks.Single(d => d.Id == id)).ToArray();
        var starter = run.DefaultDeck("HERO_08");
        var second = starter.Cards.ToDictionary();
        // A second build in the same class. Replace five starter copies with owned neutral cards.
        var outgoing = second.SelectMany(row => Enumerable.Repeat(row.Key, row.Value)).Take(5).ToArray();
        var incoming = rules.Starter.Where(row => !second.ContainsKey(row.Key) && rules.Cards.FromId(row.Key).Class == CardClass.NEUTRAL)
            .SelectMany(row => Enumerable.Repeat(row.Key, row.Value)).Take(5).ToArray();
        foreach (string id in outgoing)
            if (--second[id] == 0) second.Remove(id);
        foreach (string id in incoming) second[id] = second.GetValueOrDefault(id) + 1;

        int choices = 0, games = 0;
        while (run.Ladder.StarIndex < 60)
        {
            Win(starter.HeroId, games == 0 ? starter.Cards : second);
            OpenRewards();
        }
        Check(games == 7 && choices == 2, "two earned choices on the fast climb to Gold 10");
        foreach (var target in targets)
        {
            foreach (var card in target.Cards)
            {
                int missing = card.Value - run.Collection.GetValueOrDefault(card.Key);
                for (int copy = 0; copy < missing; copy++) run.Craft(card.Key);
            }
        }
        foreach (var target in targets)
            run.CancelMatch(run.StartRankedMatch(target.HeroId, target.Cards, seed));

        while (!run.Ladder.LegendReached && games < 100)
        {
            var target = targets[games % 2];
            Win(target.HeroId, target.Cards);
            OpenRewards();
        }
        Check(run.Ladder.LegendReached, "ladder reached Legend");
        foreach (var card in run.Collection)
        {
            if (!rules.TryGetDisenchantValue(card.Key, out int refund) || refund == 0) continue;
            int cap = rules.Cards.FromId(card.Key).Rarity == Rarity.LEGENDARY ? 1 : 2;
            for (int copy = cap; copy < card.Value && run.Dust < 3200; copy++) run.Disenchant(card.Key);
        }
        int before = run.Dust;
        run.Craft("EX1_016", golden: true);
        Check(run.Dust == before - 3200 && run.GoldenCollection["EX1_016"] == 1, "golden legendary affordable at Legend");

        void Win(string hero, IReadOnlyDictionary<string, int> deck)
        {
            var game = run.StartRankedMatch(hero, deck, seed + ++games);
            game.Turn = 13; // Both sides have reached round seven for the modeled payout.
            Check(game.Process(ConcedeTask.Any(game.Player2)), "complete the modeled win");
            run.SettleMatchWithReward();
        }

        void OpenRewards()
        {
            var rewards = run.Roadmap(rules.EraId).Rewards;
            for (int level = 0; level < rewards.Count; level++)
            {
                var reward = rewards[level];
                if (!reward.Unlocked || reward.Claimed) continue;
                string theme = reward.ChooseTheme ? targets[choices++].Id : null;
                run.ClaimRoadmapReward(rules, level, theme);
            }
            int affordable = run.Gold / rules.PackPrice;
            if (affordable > 0) run.BuyPack(null, affordable);
            while (run.UnopenedPacks > 0) run.OpenPack();
        }
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Campaign economy: " + message);
    }
}
