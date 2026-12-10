using HsSim;
using System.Text.Json;
using SabberStoneCore.Campaigns;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.src.Loader;

internal static class WildSetsProof
{
    private static readonly List<string> Failures = new();
    private static readonly HashSet<string> ProvenIds = new(StringComparer.Ordinal);
    private static readonly HashSet<string> RegisteredIds = new(StringComparer.Ordinal);
    private static CampaignCardCatalog campaign;
    private static HashSet<string> selectedIds;
    private static bool inventoryOnly;

    internal static bool RunsLegacyChecks => !inventoryOnly && campaign == null;
    internal static bool UsesBlackrockLaunchRules => campaign?.Id == "blackrock-mountain";
    internal static bool UsesGvgLaunchRules => campaign?.Id == "goblins-vs-gnomes" || UsesBlackrockLaunchRules;

    internal static bool Includes(string id) => !inventoryOnly && (selectedIds == null || selectedIds.Contains(id));

    internal static Card CardById(string id) => campaign == null ? Cards.FromId(id)
        : campaign.FromId(id) ?? throw new InvalidOperationException("Required card absent from " + campaign.Id + ": " + id);

    internal static IEnumerable<Card> AllCards => campaign == null ? Cards.All : campaign.All;

    internal static void CheckHiddenCampaignHand(Game game, IPlayable card, string description)
    {
        var owner = game.HistoryFacts.ProjectForFairView(game, card.Controller.PlayerId);
        var opponent = game.HistoryFacts.ProjectForFairView(game, card.Controller.Opponent.PlayerId);
        Core2026Proof.Check(owner.Query.Events<HandEnteredFact>().Any(fact => fact.EntityId == card.Id) &&
            !opponent.Query.Events<HandEnteredFact>().Any(fact => fact.EntityId == card.Id), description + ": hidden hand identity");
    }

    internal static IEnumerable<Card> FormatCards(FormatType format) =>
        campaign == null ? Cards.FormatTypeCards(format) : campaign.All.Where(IsDeckCard);

    internal static IEnumerable<Card> ClassCards(FormatType format, CardClass cardClass) =>
        campaign == null ? Cards.FormatTypeClassCards(format)[cardClass] : FormatCards(format).Where(card => card.Class == cardClass);

    internal static bool IsFormatLegal(Card card, FormatType format) =>
        campaign == null ? Cards.IsFormatLegal(card, format) : IsDeckCard(card) && ReferenceEquals(campaign.FromId(card.Id), card);

    internal static IEnumerable<Card> BasicTotems => campaign == null ? Cards.BasicTotems
        : LegacyGenerationV1.Ids("BasicTotems").Select(campaign.FromId).OfType<Card>();

    private static bool IsDeckCard(Card card) => card?.Collectible == true
        && card.Type is CardType.MINION or CardType.SPELL or CardType.WEAPON;

    internal static Game NewGame(GameConfig config)
    {
        config.CampaignCards = campaign;
        return new Game(config);
    }

    internal static void Case(string id, Action<Game, Controller, string> scenario)
    {
        Core2026Proof.Check(RegisteredIds.Add(id), "one Wild proof per card: " + id);
        if (!Includes(id)) return;
        try
        {
            var card = CardById(id);
            Core2026Proof.Check(card.Implemented && IsFormatLegal(card, FormatType.FT_WILD),
                "implemented, collectible test definition " + id);
            if (campaign == null) CheckLegacyDefinition(card);
            for (int seed = 1; seed <= 3; seed++)
            {
                var game = CreateGame(seed, GenerationFormat.Wild);
                scenario(game, game.Player1, id);
                Core2026Proof.Check(Canonical.State(game) == Canonical.State(game.CloneExact(history: true)), "exact clone after scenario");
                Core2026Proof.Check(Canonical.State(game) == Canonical.State(Game.LoadSnapshotWithPools(game.SaveSnapshot(), game.OfflinePools)), "snapshot after scenario");
            }
            Core2026Proof.Check(ProvenIds.Add(id), "one Wild proof per card");
            Console.WriteLine("PASS Wild sets " + id + "; seeds=3; clone/snapshot");
        }
        catch (Exception error) { Failures.Add(id + ": " + error); }
    }

    private static void CheckLegacyDefinition(Card card)
    {
        Core2026Proof.Check(CardDefs.Instance.Get.ContainsKey(card.Id)
            && !EffectModules.ByDbfId.ContainsKey(card.AssetId), "scripted legacy definition " + card.Id);
        var policy = OfflinePoolPolicy.Load();
        var active = policy.Metas.Single(meta => meta.Id == policy.ActiveMetaId);
        Core2026Proof.Check(!active.SetIds.Values.Contains((int)card.Set) && !active.ExtraCards.Contains(card.Id),
            "outside active Standard meta " + active.Id);
        var reprints = Reprints.ByDbfId.Where(pair => pair.Value == card.AssetId)
            .Select(pair => Cards.FromAssetId(pair.Key))
            .Where(reprint => active.SetIds.Values.Contains((int)reprint.Set) || active.ExtraCards.Contains(reprint.Id))
            .Select(reprint => reprint.Id).OrderBy(value => value, StringComparer.Ordinal).ToArray();
        Console.WriteLine(card.Id + " shares-behaviour: " + (reprints.Length == 0 ? "none" : string.Join(", ", reprints)));
    }

    /// <summary>A proof of a card held back from the manifest because Standard uses it (hold rule, #87/#141): never registered, run only
    /// with WILD_HELD=1, prints PASS or FAIL and never throws. The card's script is at base, so a scenario that states the 37.0
    /// behaviour FAILS until the card is released with a Standard golden audit.</summary>
    internal static void Held(string id, string reason, Action<Game, Controller, string> scenario) { Held(id, scenario, reason); }

    internal static void Held(string id, Action<Game, Controller, string> scenario, string reason = null)
    {
        if (inventoryOnly || campaign != null || Environment.GetEnvironmentVariable("WILD_HELD") != "1") return;
        try
        {
            for (int seed = 1; seed <= 3; seed++)
            {
                var game = CreateGame(seed, GenerationFormat.Wild);
                scenario(game, game.Player1, id);
            }
            Console.WriteLine("HELD " + id + " PASS (not registered)" + (reason == null ? "" : "; " + reason));
        }
        catch (Exception error) { Console.WriteLine("HELD " + id + " FAIL (not registered" + (reason == null ? ", script at base" : "; " + reason) + "): " + error.Message); }
    }

    internal static Game CreateGame(int seed, GenerationFormat poolFormat)
    {
        var filler = campaign == null ? Cards.FromId("CS2_182") : campaign.FromId("CS2_182")
            ?? campaign.All.FirstOrDefault(card => card.Collectible && card.Type == CardType.MINION && card.Class == CardClass.NEUTRAL)
            ?? throw new InvalidOperationException("Wild proofs require a neutral collectible minion to fill the test decks.");
        var game = NewGame(new GameConfig { RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = HeroClass(CardClass.ROGUE), Player2HeroClass = HeroClass(CardClass.MAGE), History = true, Logging = false,
            Player1Deck = Enumerable.Repeat(filler, 30).ToList(),
            Player2Deck = Enumerable.Repeat(filler, 30).ToList(), FormatType = FormatType.FT_WILD,
            PoolFormat = poolFormat });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var opening in owner.HandZone.ToArray()) { owner.HandZone.Remove(opening); owner.SetasideZone.Add(opening); }
            owner.BaseMana = 10;
        }
        return game;
    }

    private static CardClass HeroClass(CardClass preferred) => campaign == null || campaign.DefaultHero(preferred) != null
        ? preferred : campaign.All.First(card => card.Type == CardType.HERO).Class;

    internal static string[] ManifestIds() => Directory.GetFiles("tests/progression/batches/wild", "*.txt")
        .OrderBy(path => path, StringComparer.Ordinal)
        .SelectMany(path => File.ReadAllText(path).TrimEnd('\r', '\n').Split('\n')).Select(line => line.TrimEnd('\r')).ToArray();

    internal static void CheckCoverage(IReadOnlyCollection<string> proven, IReadOnlyCollection<string> listed)
    {
        Core2026Proof.Check(listed.Count == listed.Distinct(StringComparer.Ordinal).Count(), "duplicate Wild manifest ID");
        var missing = listed.Except(proven, StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        var unlisted = proven.Except(listed, StringComparer.Ordinal).OrderBy(id => id, StringComparer.Ordinal).ToArray();
        Core2026Proof.Check(missing.Length == 0 && unlisted.Length == 0, "Wild proofs run differ from the manifests: missing "
            + (missing.Length == 0 ? "none" : string.Join(",", missing)) + "; unlisted " + (unlisted.Length == 0 ? "none" : string.Join(",", unlisted)));
    }

    // Negative controls for CheckCoverage: a listed card whose Case never ran, and a proven card no manifest lists.
    internal static void CoverageRefuses()
    {
        bool Refused(string[] proven, string[] listed)
        {
            try { CheckCoverage(proven, listed); return false; }
            catch (Exception error) { return error.Message.Contains("differ from the manifests"); }
        }
        Core2026Proof.Check(Refused(new[] { "CS2_028" }, new[] { "CS2_028", "CS2_031" }), "coverage refuses a listed card never proven");
        Core2026Proof.Check(Refused(new[] { "CS2_028", "CS2_031" }, new[] { "CS2_028" }), "coverage refuses an unlisted proven card");
        CheckCoverage(new[] { "CS2_031", "CS2_028" }, new[] { "CS2_028", "CS2_031" });
    }

    internal static void Run(Action selectedProof = null) => RunProofs(selectedProof);

    internal static void RunCampaign(string[] args)
    {
        if (args.Length < 2) throw new ArgumentException("--wild-campaign <catalog-id> <catalog.json> [--client-ids <client-ids.json>] [card-id...]");
        Func<string, CardType, int> resolveClientId = null;
        int firstCardArgument = 2;
        if (args.Length > 2 && args[2] == "--client-ids")
        {
            if (args.Length < 4) throw new ArgumentException("--client-ids requires a JSON lookup file.");
            using var idStream = File.OpenRead(args[3]);
            var clientIds = JsonSerializer.Deserialize<Dictionary<string, int>>(idStream);
            resolveClientId = (id, _) => clientIds.GetValueOrDefault(id);
            firstCardArgument = 4;
        }
        using var stream = File.OpenRead(args[1]);
        var catalog = CampaignCardCatalog.Read(args[0], stream, resolveClientId);
        var manifest = ManifestIds();
        var ids = args.Length == firstCardArgument ? manifest.Where(id => catalog.FromId(id) != null).ToArray()
            : args.Skip(firstCardArgument).ToArray();
        if (ids.Length == 0) throw new ArgumentException("The catalog contains none of the Wild scenario cards.");
        foreach (string id in ids)
        {
            if (!manifest.Contains(id, StringComparer.Ordinal)) throw new ArgumentException("Unknown Wild scenario: " + id);
            if (catalog.FromId(id) == null) throw new ArgumentException("Scenario card absent from " + catalog.Id + ": " + id);
        }
        Console.WriteLine($"wild-campaign: catalog={catalog.Id}; selected={ids.Length}; total={manifest.Length}");
        RunProofs(catalog: catalog, ids: ids);
    }

    internal static void VerifyInventory() => RunProofs(inventory: true);

    internal static void RunProofs(Action selectedProof = null, CampaignCardCatalog catalog = null, string[] ids = null, bool inventory = false)
    {
        Failures.Clear();
        ProvenIds.Clear();
        RegisteredIds.Clear();
        campaign = catalog;
        selectedIds = ids?.ToHashSet(StringComparer.Ordinal);
        inventoryOnly = inventory;
        try
        {
            if (selectedProof == null) GroupProofs.Run(ProofKind.WildCards);
            else selectedProof();
            if (selectedProof == null)
            {
                CoverageRefuses();
                CheckCoverage(RegisteredIds, ManifestIds());
            }
            if (inventory)
            {
                Console.WriteLine($"wild-sets: registered {RegisteredIds.Count} scenarios");
                return;
            }
            Core2026Proof.Check(Failures.Count == 0, string.Join("\n", Failures));
            Core2026Proof.Check(ProvenIds.Count > 0, "nonempty Wild card proofs");
            if (ids != null) CheckCoverage(ProvenIds, ids);
            else if (selectedProof == null) CheckCoverage(ProvenIds, ManifestIds());
            Console.WriteLine($"wild-sets: cards={ProvenIds.Count}; seeds=3; PASS");
        }
        finally
        {
            campaign = null;
            selectedIds = null;
            inventoryOnly = false;
        }
    }
}
