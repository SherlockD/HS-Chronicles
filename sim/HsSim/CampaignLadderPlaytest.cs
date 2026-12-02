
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
        bool starters = args.Length == 2 && args[1] == "--starter";
        if (args.Length is < 1 or > 2 || args.Length == 2 && !ranks && !starters ||
            !int.TryParse(args[0], out int repetitions) || repetitions < 1)
            throw new ArgumentException("campaign-ladder <seed-count> [--ranks|--starter]");

        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int ClientId(string id, CardType _) => ids.TryGetValue(id, out int value) ? value : ids[id] = ids.Count + 1;
        var era = CampaignEraCatalog.Installed.Find(CampaignEraCatalog.FirstEraId);
        var rules = CampaignRules.Load(era, ClientId);
        var ladder = rules.LadderOpponents;
        if (starters) return RunStarters(rules, ladder, repetitions);
        string[] referenceIds =
        {
            "classic-basic-8", "classic-basic-2", "classic-basic-4",
            "classic-budget-3", "classic-budget-5", "classic-budget-1",
            "classic-neo-ramp", "classic-zoo", "classic-control-priest"
        };
        var reference = referenceIds.Select(id => ladder.Decks.Single(deck => deck.Id == id)).ToArray();
        Console.WriteLine("id,points,games,win_rate");
        int[] ranksByStars = { 0, 15, 45, 75, 105, 135, 150 };
        int count = ranks ? ranksByStars.Length : ladder.Decks.Count;
        var totals = new int[count];
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount) }, index =>
        {
            int stars = ranks ? ranksByStars[index] : 0;
            int points = 0;
            for (int repetition = 0; repetition < repetitions; repetition++)
            {
                for (int fixture = 0; fixture < reference.Length; fixture++)
                {
                    int seed = unchecked((repetition + (ranks ? 4127 : 37)) * 104729 + fixture * 499);
                    var deck = ranks ? ladder.Pick(stars, seed) : ladder.Decks[index];
                    points += Play(rules, deck, reference[fixture], seed, 1);
                    points += Play(rules, deck, reference[fixture], seed, 2);
                }
            }
            totals[index] = points;
        });

        int games = 2 * repetitions * reference.Length;
        for (int i = 0; i < count; i++)
            Console.WriteLine($"{(ranks ? LadderRules.RankName(ranksByStars[i]) : ladder.Decks[i].Id)},{totals[i] / 2.0},{games},{totals[i] / (2.0 * games):F4}");
        return 0;
    }

    private static int RunStarters(CampaignRules rules, CampaignLadder ladder, int repetitions)
    {
        var basicOpponents = ladder.Decks.Where(deck => deck.Group == 0).ToArray();
        var heroes = basicOpponents.Select(deck => (Basic: deck, Deck: rules.FindDeck(rules.Starter, deck.Hero.Id))).ToArray();
        var totals = new int[heroes.Length];
        var games = new int[heroes.Length];
        Parallel.For(0, heroes.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(8, Environment.ProcessorCount) }, index =>
        {
            var (basic, startingDeck) = heroes[index];
            if (startingDeck.HeroId == null) return;
            var cards = rules.ResolveDeck(startingDeck.HeroId, startingDeck.Cards);
            var pilot = new CampaignLadderDeck("starter-" + basic.Hero.Class, basic.Hero.Class.ToString(), basic.Hero,
                cards, basic.Plan, strategy: null, group: 0, firstStar: 0, strength: 0, weight: 1);
            for (int repetition = 0; repetition < repetitions; repetition++)
            {
                for (int fixture = 0; fixture < basicOpponents.Length; fixture++)
                {
                    int seed = unchecked((repetition + 719) * 104729 + fixture * 499);
                    var opponent = ladder.Pick(0, seed);
                    totals[index] += Play(rules, pilot, opponent, seed, 1);
                    totals[index] += Play(rules, pilot, opponent, seed, 2);
                    games[index] += 2;
                }
            }
        });
        Console.WriteLine("id,points,games,win_rate");
        for (int i = 0; i < heroes.Length; i++)
        {
            if (games[i] == 0) continue;
            Console.WriteLine($"starter-{heroes[i].Basic.Hero.Class},{totals[i] / 2.0},{games[i]},{totals[i] / (2.0 * games[i]):F4}");
        }
        return 0;
    }

    private static int Play(CampaignRules rules, CampaignLadderDeck one, CampaignLadderDeck two, int seed, int first)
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
        var seats = new[] { (game.Player1, one), (game.Player2, two) };
        foreach (var (player, deck) in seats.Reverse())
        {
            if (!game.Process(ChooseTask.Mulligan(player, CampaignPilot.Mulligan(deck, player))))
                throw new InvalidDataException("Classic ladder mulligan was rejected.");
        }
        game.MainBegin();
        for (int action = 0; game.State == State.RUNNING && action < 1600; action++)
        {
            var (player, deck) = game.CurrentPlayer == game.Player1 ? seats[0] : seats[1];
            var selected = CampaignPilot.Choose(deck, player, player.Options());
            if (selected == null || !game.Process(selected))
                throw new InvalidDataException($"Classic ladder action failed ({one.Id} vs {two.Id}, seed {seed}, turn {game.Turn}, {selected?.FullPrint() ?? game.Step.ToString()}).");
        }
        if (game.State == State.RUNNING)
            throw new InvalidDataException($"Classic ladder did not finish ({one.Id} vs {two.Id}, seed {seed}).");
        return game.Player1.PlayState == PlayState.WON ? 2 : game.Player1.PlayState == PlayState.TIED ? 1 : 0;
    }
}
#endif
