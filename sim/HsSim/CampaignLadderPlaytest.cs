
#if SOURCE_ENGINE
using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

namespace HsSim;

internal static class CampaignLadderPlaytest
{
    internal static int Run(string[] args)
    {
        bool ranks = args.Length == 2 && args[1] == "--ranks";
        if (args.Length is < 1 or > 2 || args.Length == 2 && !ranks ||
            !int.TryParse(args[0], out int repetitions) || repetitions < 1)
            throw new ArgumentException("campaign-ladder <seed-count> [--ranks]");

        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int ClientId(string id, CardType _) => ids.TryGetValue(id, out int value) ? value : ids[id] = ids.Count + 1;
        var era = CampaignEraCatalog.Installed.Find(CampaignEraCatalog.FirstEraId);
        var rules = CampaignRules.Load(era, ClientId);
        var ladder = rules.LadderOpponents;
        string[] referenceIds =
        {
            "classic-basic-8", "classic-basic-2", "classic-basic-4",
            "classic-budget-3", "classic-budget-5", "classic-budget-1",
            "classic-neo-ramp", "classic-zoo", "classic-control-priest"
        };
        var reference = referenceIds.Select(id => ladder.Decks.Single(deck => deck.Id == id)).ToArray();
        Console.WriteLine("id,points,games,win_rate");
        int[] ranksByStars = { 15, 45, 75, 105, 135, 150 };
        int count = ranks ? ranksByStars.Length : ladder.Decks.Count;
        var totals = new int[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount) }, index =>
        {
            int stars = ranks ? ranksByStars[index] : 75;
            int points = 0;
            for (int repetition = 0; repetition < repetitions; repetition++)
            {
                for (int fixture = 0; fixture < reference.Length; fixture++)
                {
                    int seed = unchecked((repetition + (ranks ? 4127 : 37)) * 104729 + fixture * 499);
                    var deck = ranks ? ladder.Pick(stars, seed) : ladder.Decks[index];
                    points += Play(rules, deck, reference[fixture], seed, 1, stars, 75);
                    points += Play(rules, deck, reference[fixture], seed, 2, stars, 75);
                }
            }
            totals[index] = points;
        });

        int games = 2 * repetitions * reference.Length;
        for (int i = 0; i < count; i++)
            Console.WriteLine($"{(ranks ? LadderRules.RankName(ranksByStars[i]) : ladder.Decks[i].Id)},{totals[i] / 2.0},{games},{totals[i] / (2.0 * games):F4}");
        return 0;
    }

    private static int Play(CampaignRules rules, CampaignLadderDeck one, CampaignLadderDeck two, int seed,
        int first, int stars, int referenceStars)
    {
        var game = new Game(new GameConfig
        {
            CampaignCards = rules.Cards,
            Player1HeroClass = one.Hero.Class,
            Player1HeroCard = one.Hero,
            Player1Deck = one.Cards.ToList(),
            Player2HeroClass = two.Hero.Class,
            Player2HeroCard = two.Hero,
            Player2Deck = two.Cards.ToList(),
            RandomSeed = seed,
            StartPlayer = first,
            SkipMulligan = false,
            Logging = false
        });
        game.StartGame();
        var seats = new[] { (game.Player1, one.Plan, stars), (game.Player2, two.Plan, referenceStars) };
        foreach (var (player, plan, rank) in seats.Reverse())
        {
            if (!game.Process(ChooseTask.Mulligan(player, CampaignPilot.Mulligan(plan, player, rank))))
                throw new InvalidDataException("Classic ladder mulligan was rejected.");
        }
        game.MainBegin();
        for (int action = 0; game.State == State.RUNNING && action < 1600; action++)
        {
            var (player, plan, rank) = game.CurrentPlayer == game.Player1 ? seats[0] : seats[1];
            var selected = CampaignPilot.Choose(plan, player, player.Options(), rank);
            if (selected == null || !game.Process(selected))
                throw new InvalidDataException($"Classic ladder action failed ({one.Id} vs {two.Id}, seed {seed}, turn {game.Turn}, {selected?.FullPrint() ?? game.Step.ToString()}).");
        }
        if (game.State == State.RUNNING)
            throw new InvalidDataException($"Classic ladder did not finish ({one.Id} vs {two.Id}, seed {seed}).");
        return game.Player1.PlayState == PlayState.WON ? 2 : game.Player1.PlayState == PlayState.TIED ? 1 : 0;
    }
}
#endif
