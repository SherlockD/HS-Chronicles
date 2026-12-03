#if SOURCE_ENGINE
using System.Text.Json;
using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace HsSim;

internal static class CampaignPlaytest
{
    internal static int Run(string[] args)
    {
        if (args.Length is not (5 or 6))
            throw new ArgumentException("campaign <era-id> <eras.xml> <cards.json> <rules.xml> <save.xml> [client-ids.json]");

        Func<string, CardType, int> resolveClientId = null;
        if (args.Length == 6)
        {
            using var idsFile = File.OpenRead(args[5]);
            using var ids = JsonDocument.Parse(idsFile);
            var nativeIds = ids.RootElement.EnumerateObject()
                .ToDictionary(row => row.Name, row => row.Value.GetInt32(), StringComparer.Ordinal);
            resolveClientId = (id, _) => nativeIds.GetValueOrDefault(id);
        }

        using var eraFile = File.OpenRead(args[1]);
        var catalog = CampaignEraCatalog.Read(eraFile);
        var era = catalog.Find(args[0]);
        if (era?.Content == null) throw new InvalidDataException("This era has no declared campaign content.");
        using var rulesFile = File.OpenRead(args[3]);
        var rulesId = (string)XElement.Load(rulesFile).Attribute("id");
        var content = era.Revisions.SingleOrDefault(revision => revision.RulesId == rulesId)
            ?? throw new InvalidDataException("This era does not declare the supplied rules revision.");
        using var cardsFile = File.OpenRead(args[2]);
        var cards = CampaignCardCatalog.Read(content.CardPoolId, cardsFile, resolveClientId);
        rulesFile.Position = 0;
        var installed = new Dictionary<string, CampaignRules>(StringComparer.Ordinal);
        CampaignRules InstalledRules(string eraId)
        {
            var historical = catalog.Find(eraId);
            if (!CampaignRules.IsInstalled(historical)) return null;
            if (!installed.TryGetValue(eraId, out var packaged))
                installed.Add(eraId, packaged = CampaignRules.Load(historical, resolveClientId));
            return packaged;
        }
        var rules = CampaignRules.Read(era, cards, rulesFile, id => InstalledRules(era.Id)?.FindRevision(id));

        string save = Path.GetFullPath(args[4]);
        Directory.CreateDirectory(Path.GetDirectoryName(save));
        using var saveLock = new FileStream(save + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        CampaignRun run;
        if (File.Exists(save))
        {
            using var saveFile = File.OpenRead(save);
            run = CampaignRun.Read(rules, saveFile, catalog, InstalledRules);
        }
        else
        {
            run = new CampaignRun(rules, Random.Shared.Next(), catalog);
            Save(run, save);
        }

        Console.WriteLine(era.Title);
        Console.WriteLine("Commands: balance, collection, buy [pack-id], open, craft <id>, disenchant <id>, duel, quit");
        if (rules.PackOffers.Any(offer => offer.Id != null))
            Console.WriteLine("Pack offers: " + string.Join(", ", rules.PackOffers.Select(offer => $"{offer.Id} ({offer.Gold} gold)")));
        Console.WriteLine("Custom deck: duel <hero-id> <opponent-id> <card-id>... (one ID per copy)");
        Console.WriteLine("Heroes: " + string.Join(", ", rules.HeroIds) + " | Opponents: " + string.Join(", ", rules.OpponentIds));

        while (Console.ReadLine() is string line)
        {
            var words = Tokens(line);
            try
            {
                switch (words)
                {
                    case ["quit"]: return 0;
                    case []: break;
                    case ["balance"]:
                        Console.WriteLine($"Gold {run.Gold}, dust {run.Dust}, unopened packs {run.UnopenedPacks}");
                        break;
                    case ["collection"]:
                        foreach (var row in run.Collection.OrderBy(row => row.Key, StringComparer.Ordinal))
                            Console.WriteLine($"{row.Key}  {CardLabel(cards.FromId(row.Key))}  ×{row.Value}");
                        break;
                    case ["buy"] or ["buy", _]:
                        run.BuyPack(words.Length == 2 ? words[1] : null);
                        Save(run, save);
                        Console.WriteLine("Pack bought.");
                        break;
                    case ["open"]:
                        var pack = run.OpenPack();
                        Save(run, save);
                        Console.WriteLine(string.Join(", ", pack.Select(id => CardLabel(cards.FromId(id)))));
                        break;
                    case ["craft", var id]:
                        run.Craft(id);
                        Save(run, save);
                        Console.WriteLine("Crafted " + id);
                        break;
                    case ["disenchant", var id]:
                        run.Disenchant(id);
                        Save(run, save);
                        Console.WriteLine("Disenchanted " + id);
                        break;
                    case ["duel"]:
                        var defaultDeck = run.DefaultDeck();
                        if (!Play(run, defaultDeck.HeroId, null, defaultDeck.Cards, save)) return 0;
                        break;
                    case ["duel", var hero, var opponent, .. var deck] when deck.Length > 0:
                        var counts = deck.GroupBy(id => id, StringComparer.Ordinal)
                            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
                        if (!Play(run, hero, opponent, counts, save)) return 0;
                        break;
                    default:
                        Console.Error.WriteLine("Unknown or incomplete campaign command.");
                        break;
                }
            }
            catch (InvalidOperationException error)
            {
                Console.Error.WriteLine(error.Message);
            }
        }

        return 0;
    }

    private static bool Play(CampaignRun run, string hero, string opponent, IReadOnlyDictionary<string, int> deck, string save)
    {
        int seed = Random.Shared.Next();
        Game game = opponent == null ? run.StartRankedMatch(hero, deck, seed) : run.StartMatch(hero, deck, opponent, seed);
        Console.WriteLine("Opponent: " + game.Player2.Name);
        while (game.State == State.RUNNING)
        {
            if (game.CurrentPlayer == game.Player2)
            {
                if (!run.StepOpponent()) throw new InvalidDataException("The opponent could not take a legal action.");
                continue;
            }

            Console.WriteLine($"Turn {game.Turn}  |  mana {game.Player1.RemainingMana}  |  health {game.Player1.Hero.Health}–{game.Player2.Hero.Health}");
            Console.WriteLine("Hand: " + string.Join(", ", game.Player1.HandZone.Select(card => $"{CardLabel(card.Card)} ({card.Cost})")));
            Console.WriteLine("Your board: " + DescribeBoard(game.Player1.BoardZone));
            Console.WriteLine("Opponent board: " + DescribeBoard(game.Player2.BoardZone));
            var moves = game.Player1.Options();
            for (int index = 0; index < moves.Count; index++)
            {
                var move = moves[index];
                string ids = game.CampaignCards.UsesClientIdentity
                    ? $" [{move.Source?.Card.Id ?? "-"} → {move.ActionTarget?.Card.Id ?? "-"}]" : "";
                Console.WriteLine($"{index + 1}. {move.FullPrint()}{ids}");
            }

            string line = Console.ReadLine();
            if (line == null || line == "quit") return false;
            if (!int.TryParse(line, out int choice) || choice < 1 || choice > moves.Count)
            {
                Console.Error.WriteLine("Enter a listed move number or quit.");
                continue;
            }
            if (!game.Process(moves[choice - 1])) throw new InvalidDataException("The engine refused a listed move.");
        }

        var award = run.SettleMatchWithReward();
        Save(run, save);
        Console.WriteLine($"{game.Player1.PlayState}. Gold earned: {award.Gold}. Dust earned: {award.Dust}.");
        return true;
    }

    private static string DescribeBoard(IEnumerable<SabberStoneCore.Model.Entities.Minion> board) =>
        string.Join(", ", board.Select(minion => $"{CardLabel(minion.Card)} {minion.AttackDamage}/{minion.Health}"));

    private static string CardLabel(Card card) => string.IsNullOrEmpty(card.Name) ? card.Id : card.Name;

    private static string[] Tokens(string line) => line.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static void Save(CampaignRun run, string path)
    {
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                run.Write(stream);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
#endif
