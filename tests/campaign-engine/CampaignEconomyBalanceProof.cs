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

    internal static void RunNaxxramas(CampaignRules naxx)
    {
        Climb(naxx, 37, "deathrattle-hunter", "naxx-zoo");
        Climb(naxx, 103, "naxx-control-priest", "naxx-tempo-shaman");
    }

    internal static void RunGvg(CampaignRules gvg)
    {
        Climb(gvg, 37, "gvg-mech-mage", "gvg-recruit-paladin");
        Climb(gvg, 103, "gvg-recruit-paladin", "gvg-mech-mage");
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

        bool hasAdventure = rules.Encounters.Count != 0;
        if (hasAdventure)
        {
            var earlyWings = rules.Encounters.GroupBy(boss => (boss.AdventureId, boss.WingTitle)).Take(2).SelectMany(wing => wing);
            foreach (var boss in earlyWings)
            {
                var game = run.StartAdventure(starter.HeroId, starter.Cards, boss, seed);
                Check(game.Process(ConcedeTask.Any(game.Player2)), "complete an early adventure battle");
                run.SettleMatchWithReward();
            }
        }

        bool buyRecipes = hasAdventure || rules.PackOffers.Count > 1;
        int choices = 0, games = 0;
        while (run.Ladder.StarIndex < 60)
        {
            Win(starter.HeroId, games == 0 ? starter.Cards : second);
            if (buyRecipes && games == 2)
                foreach (var target in targets) run.BuyMetaDeck(target);
            OpenRewards(reserveRecipeGold: buyRecipes && games < 2);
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

        if (buyRecipes) return;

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

        void OpenRewards(bool reserveRecipeGold = false)
        {
            var rewards = run.Roadmap(rules.EraId).Rewards;
            for (int level = 0; level < rewards.Count; level++)
            {
                var reward = rewards[level];
                if (!reward.Unlocked || reward.Claimed) continue;
                string theme = reward.ChooseTheme ? targets[choices++].Id : null;
                run.ClaimRoadmapReward(rules, level, theme);
            }
            int affordable = reserveRecipeGold ? 0 : run.Gold / rules.PackPrice;
            if (affordable > 0) run.BuyPack(rules.RewardPack.Id, affordable);
            while (run.UnopenedPacks > 0) run.OpenPack();
        }
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Campaign economy: " + message);
    }
}
