#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using SabberStoneCore.Campaigns;
using EngineGame = SabberStoneCore.Model.Game;

internal sealed partial class NativeCampaignProfile : IDisposable
{
    private readonly string path;
    private readonly FileStream lease;
    private readonly Func<string, CampaignRules> resolveRules;
    private readonly Dictionary<string, CampaignRules> previousRules = new Dictionary<string, CampaignRules>(StringComparer.Ordinal);
    private CampaignRun run;
    private EngineGame activeMatch;
    private IReadOnlyList<SavedDeck> savedDecks = Array.Empty<SavedDeck>();
    private long nextDeckId = 100000;
    private string deferredEra = "";
    internal string OverviewFromEra { get; private set; } = "";
    internal const int MaximumDecks = 27;
    private static readonly IReadOnlyDictionary<string, int> NoGolden = new ReadOnlyDictionary<string, int>(new Dictionary<string, int>());

    internal sealed class SavedDeck
    {
        internal readonly long Id;
        internal readonly string Name, Hero, Recipe;
        internal readonly IReadOnlyDictionary<string, int> Cards, GoldenCards;
        internal SavedDeck(long id, string name, string hero, IReadOnlyDictionary<string, int> cards, string recipe = null,
            IReadOnlyDictionary<string, int> golden = null)
        { Id = id; Name = name; Hero = hero; Cards = Freeze(cards); Recipe = recipe; GoldenCards = golden == null ? NoGolden : Freeze(golden); }
    }

    internal string Id => Path.GetFileNameWithoutExtension(path);
    internal string Name { get; private set; }
    internal string HeroId { get; private set; }
    internal IReadOnlyDictionary<string, int> Deck { get; private set; }
    internal IReadOnlyDictionary<string, int> GoldenDeck { get; private set; } = NoGolden;
    internal CampaignRules Rules => run.Rules;
    internal int Gold => run.Gold;
    internal int Dust => run.Dust;
    internal int UnopenedPacks => run.UnopenedPacks;
    internal int MigratedAdventureRewardCopies => run.MigratedAdventureRewardCopies;
    internal bool MigratedAdventureProgress => run.MigratedAdventureProgress;
    internal SabberStoneCore.Campaigns.LadderPosition Ladder => run.Ladder;
    internal string RankLabel => run.RankLabel;
    internal bool HasCompleteDeck => Deck.Values.Sum() == Rules.DeckSize;
    internal bool HasCompleteAdventureDeck => HasCompleteDeck || savedDecks.Any(IsComplete);
    internal IReadOnlyDictionary<string, int> Collection => run.Collection;
    internal IReadOnlyDictionary<string, int> GoldenCollection => run.GoldenCollection;
    internal IReadOnlyList<string> NewCards => run.NewCards;
    internal IReadOnlyList<SavedDeck> SavedDecks => savedDecks;
    internal IReadOnlyList<(string EraId, string OfferId)> SealedPacks => run.SealedPacks;
    internal IReadOnlyList<string> SealedBoosters => run.SealedBoosters;
    internal bool HasMissions => run.HasMissions;
    internal IReadOnlyList<CampaignMissionProgress> Missions => run.Missions;
    internal IReadOnlyList<CampaignMissionProgress> ActiveMissions => run.ActiveMissions();
    internal IEnumerable<CampaignMissionProgress> JournalMissions => Missions.OrderBy(progress => progress.Completed)
        .ThenByDescending(progress => progress.Mission.Group == CampaignMissionGroup.Play);

    internal sealed class Slot
    {
        internal string Id, Name, Error;
    }

    private NativeCampaignProfile(string path, Func<string, CampaignRules> resolveRules = null)
    {
        SaveHold.Require("opening a campaign profile");
        this.path = path;
        this.resolveRules = resolveRules;
        OfflineGuard.RejectReparsePoints(path);
        OfflineGuard.RejectReparsePoints(path + ".lock");
        lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    internal static string Folder(string rootProfile, CampaignRules rules) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(rootProfile)), "campaign-profiles", rules.EraId);

    internal static string SelectedId(string folder)
    {
        SaveHold.Require("reading the selected campaign profile");
        string selection = Path.Combine(folder, "selected-profile.txt");
        OfflineGuard.RejectReparsePoints(selection);
        var info = new FileInfo(selection);
        if (!info.Exists) return null;
        if (info.Length > 64) throw new InvalidDataException("Invalid campaign profile selection.");
        string id = File.ReadAllText(selection).Trim();
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("Invalid campaign profile selection.");
        return id;
    }

    internal static void Select(string folder, string id)
    {
        if (SelectedIdForWrite(folder) == id) return;
        string selection = Path.Combine(folder, "selected-profile.txt");
        string temporary = selection + ".tmp";
        OfflineGuard.RejectReparsePoints(temporary);
        using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            byte[] bytes = Encoding.ASCII.GetBytes(id);
            stream.Write(bytes, 0, bytes.Length);
            stream.Flush(true);
        }
        if (File.Exists(selection)) File.Replace(temporary, selection, null);
        else File.Move(temporary, selection);
    }

    private static string SelectedIdForWrite(string folder)
    {
        try { return SelectedId(folder); }
        catch (InvalidDataException) { return null; }
    }

    internal static IReadOnlyList<Slot> List(string folder)
    {
        SaveHold.Require("listing campaign profiles");
        OfflineGuard.RejectReparsePoints(folder);
        if (!Directory.Exists(folder)) return Array.Empty<Slot>();
        var slots = new List<Slot>();
        foreach (string file in Directory.EnumerateFiles(folder, "*.xml"))
        {
            string id = Path.GetFileNameWithoutExtension(file);
            if (!Guid.TryParseExact(id, "N", out _)) continue;
            var slot = new Slot { Id = id, Name = id };
            try { slot.Name = ProfileCatalog.ValidateName(ReadRoot(file).GetAttribute("name")); }
            catch (Exception error) when (error is IOException || error is InvalidDataException || error is XmlException ||
                error is InvalidOperationException || error is UnauthorizedAccessException)
            { slot.Error = error.Message; }
            slots.Add(slot);
        }
        return slots.OrderBy(slot => slot.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    internal static NativeCampaignProfile Create(string folder, CampaignRules rules, string name, int seed)
    {
        name = ProfileCatalog.ValidateName(name);
        SaveHold.Require("creating a campaign profile");
        OfflineGuard.RejectReparsePoints(folder);
        Directory.CreateDirectory(folder);
        string catalogLock = Path.Combine(folder, "catalog.lock");
        OfflineGuard.RejectReparsePoints(catalogLock);
        using var catalog = new FileStream(catalogLock, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var slots = List(folder);
        if (slots.Count >= ProfileCatalog.MaximumSlots) throw new InvalidOperationException("Maximum 20 profiles reached.");
        if (slots.Any(slot => string.Equals(slot.Name, name, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException("A profile with that name already exists.");
        var profile = new NativeCampaignProfile(Path.Combine(folder, Guid.NewGuid().ToString("N") + ".xml"));
        try
        {
            profile.Name = name;
            var run = new CampaignRun(rules, seed);
            var deck = run.DefaultDeck();
            profile.Commit(run, deck.HeroId, deck.Cards);
            return profile;
        }
        catch { profile.Dispose(); throw; }
    }

    internal static NativeCampaignProfile Open(string folder, CampaignRules rules, string id)
    {
        if (rules == null) throw new ArgumentNullException(nameof(rules));
        return Open(folder, era => era == rules.EraId ? rules : null, id);
    }

    internal static NativeCampaignProfile Open(string folder, Func<string, CampaignRules> resolveRules, string id)
    {
        if (resolveRules == null) throw new ArgumentNullException(nameof(resolveRules));
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidOperationException("Unknown campaign profile.");
        var profile = new NativeCampaignProfile(Path.Combine(folder, id + ".xml"), resolveRules);
        try { profile.Reload(); return profile; }
        catch { profile.Dispose(); throw; }
    }

    private static XmlElement ReadRoot(string path)
    {
        OfflineGuard.RejectReparsePoints(path);
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 8 * 1024 * 1024 });
        var document = new XmlDocument { XmlResolver = null };
        document.Load(reader);
        var root = document.DocumentElement;
        if (root?.Name != "LocalCampaignProfile" || root.GetAttribute("version") != "1" ||
            root["Deck"] == null || root["CampaignRun"] == null ||
            root.ChildNodes.OfType<XmlElement>().Count() != 2 + (root["CustomDecks"] == null ? 0 : 1) +
                (root["Arena"] == null ? 0 : 1))
            throw new InvalidDataException("Invalid campaign profile.");
        return root;
    }

    private CampaignRules ResolveRules(string era) => previousRules.TryGetValue(era, out var previous) ? previous : resolveRules?.Invoke(era);

    private CampaignRun ReadRun(CampaignRules rules, XmlElement element)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(element.OuterXml));
        return CampaignRun.Read(rules, stream, resolvePackRules: ResolveRules);
    }

    private void Reload()
    {
        var root = ReadRoot(path);
        var savedRun = root["CampaignRun"];
        string era = savedRun.GetAttribute("era");
        var rules = ResolveRules(era) ?? throw new InvalidDataException("Campaign rules are unavailable for " + era);
        var next = ReadRun(rules, savedRun);
        deferredEra = root.GetAttribute("deferredEra");
        OverviewFromEra = root.GetAttribute("overviewFromEra");
        arena = CampaignArenaState.Read(rules, root["Arena"]);
        var deckElement = root["Deck"];
        string hero = deckElement.GetAttribute("hero");
        var cards = ReadDeckCards(deckElement, out var goldenDeck);
        next.ValidateDeck(hero, cards, goldenDeck);
        Name = ProfileCatalog.ValidateName(root.GetAttribute("name"));
        var custom = root["CustomDecks"];
        if (custom != null)
        {
            var drafts = new List<SavedDeck>();
            foreach (var draft in custom.ChildNodes.OfType<XmlElement>())
            {
                if (draft.Name != "Deck" || !long.TryParse(draft.GetAttribute("id"), out long id) ||
                    id <= 0 || drafts.Any(deck => deck.Id == id) || drafts.Count >= MaximumDecks)
                    throw new InvalidDataException("Invalid campaign deck list.");
                var deck = new SavedDeck(id, ValidateDeckName(draft.GetAttribute("name")),
                    draft.GetAttribute("hero"), ReadDeckCards(draft, out var golden), draft.HasAttribute("recipe") ? draft.GetAttribute("recipe") : null, golden);
                next.ValidateDeck(deck.Hero, deck.Cards, deck.GoldenCards);
                drafts.Add(deck);
            }
            savedDecks = drafts.AsReadOnly();
            long firstUnused = drafts.Count == 0 ? 100000 : checked(drafts.Max(deck => deck.Id) + 1);
            if (!long.TryParse(custom.GetAttribute("nextId"), out nextDeckId) || nextDeckId < firstUnused)
                nextDeckId = firstUnused;
        }
        else
        {
            var starter = next.DefaultDeck(hero).Cards;
            if (starter == null || starter.Count != cards.Count ||
                cards.Any(row => !starter.TryGetValue(row.Key, out int count) || count != row.Value))
                savedDecks = Array.AsReadOnly(new[] { new SavedDeck(nextDeckId++, Name, hero, cards, golden: goldenDeck) });
        }
        if (next.MigratedAdventureRewardCopies > 0 || next.MigratedAdventureProgress || rules.RulesId != savedRun.GetAttribute("rules"))
            Commit(next, hero, cards, newGoldenDeck: goldenDeck);
        else Adopt(next, hero, Freeze(cards), Freeze(goldenDeck));
        activeMatch = null;
    }

    private static Dictionary<string, int> ReadDeckCards(XmlElement deckElement, out Dictionary<string, int> golden)
    {
        var cards = new Dictionary<string, int>(StringComparer.Ordinal);
        golden = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in deckElement.ChildNodes.OfType<XmlElement>())
        {
            string id = row.GetAttribute("id");
            if (row.Name != "Card" || row.HasChildNodes || id.Length == 0 || cards.ContainsKey(id) ||
                !int.TryParse(row.GetAttribute("count"), out int count)) throw new InvalidDataException("Invalid campaign deck.");
            cards.Add(id, count);
            if (row.HasAttribute("golden"))
            {
                if (!int.TryParse(row.GetAttribute("golden"), out int copies) || copies < 1 || copies > count)
                    throw new InvalidDataException("Invalid golden count in campaign deck.");
                golden.Add(id, copies);
            }
        }
        return cards;
    }

    internal SavedDeck CreateDeck(string name, string hero)
    {
        RequireIdle();
        if (savedDecks.Count >= MaximumDecks) throw new InvalidOperationException("Достигнут лимит колод.");
        long id = nextDeckId;
        var draft = new SavedDeck(id, ValidateDeckName(name), hero, new Dictionary<string, int>());
        run.ValidateDeck(hero, draft.Cards);
        Commit(run, HeroId, Deck, Array.AsReadOnly(savedDecks.Append(draft).ToArray()), checked(id + 1));
        return draft;
    }

    internal void SaveDeck(long id, string name, string hero, IReadOnlyDictionary<string, int> cards,
        IReadOnlyDictionary<string, int> golden = null)
    {
        RequireIdle();
        var previous = savedDecks.Single(deck => deck.Id == id);
        var deck = new SavedDeck(id, ValidateDeckName(name), hero, cards, previous.Recipe, golden);
        run.ValidateDeck(hero, deck.Cards, deck.GoldenCards);
        if (previous.Name == deck.Name && previous.Hero == hero && SameCounts(previous.Cards, deck.Cards) &&
            SameCounts(previous.GoldenCards, deck.GoldenCards))
            return;
        Commit(run, HeroId, Deck, Array.AsReadOnly(savedDecks.Select(old => old.Id == id ? deck : old).ToArray()));
    }

    private static bool SameCounts(IReadOnlyDictionary<string, int> first, IReadOnlyDictionary<string, int> second) =>
        first.Count == second.Count && first.All(row => second.TryGetValue(row.Key, out int count) && count == row.Value);

    internal void DeleteDeck(long id)
    {
        RequireIdle();
        var remaining = savedDecks.Where(deck => deck.Id != id).ToArray();
        if (remaining.Length != savedDecks.Count) Commit(run, HeroId, Deck, Array.AsReadOnly(remaining));
    }

    private static string ValidateDeckName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > 100 || name.Any(char.IsControl))
            throw new InvalidDataException("Недопустимое имя колоды.");
        return name;
    }

    internal void UseStarterDeck(string hero)
    {
        RequireIdle();
        var deck = run.DefaultDeck(hero);
        if (deck.Cards == null) throw new InvalidOperationException("This class has no complete deck in the collection.");
        Commit(run, deck.HeroId, deck.Cards, newGoldenDeck: PreferredGolden(deck.Cards));
    }

    private Dictionary<string, int> PreferredGolden(IReadOnlyDictionary<string, int> cards) =>
        GoldenCollection.Where(row => cards.ContainsKey(row.Key)).ToDictionary(row => row.Key, row => Math.Min(cards[row.Key], row.Value));

    internal void ChangeDeck(string id, int delta, bool golden = false)
    {
        RequireIdle();
        var cards = Deck.ToDictionary(row => row.Key, row => row.Value, StringComparer.Ordinal);
        cards.TryGetValue(id, out int current);
        int next = checked(current + delta);
        if (next == 0) cards.Remove(id); else cards[id] = next;
        var goldCards = GoldenDeck.ToDictionary(row => row.Key, row => row.Value, StringComparer.Ordinal);
        if (golden)
        {
            goldCards.TryGetValue(id, out int previous);
            int copies = checked(previous + delta);
            if (copies == 0) goldCards.Remove(id); else goldCards[id] = copies;
        }
        run.ValidateDeck(HeroId, cards, goldCards);
        Commit(run, HeroId, cards, newGoldenDeck: goldCards);
    }

    internal void BuyPack(string offerId = null, int quantity = 1) => Mutate(next => { next.BuyPack(offerId, quantity); return true; });
    internal IReadOnlyList<int> OwnedCosmetics(CampaignCosmeticKind kind) => run.OwnedCosmetics(kind);
    internal bool OwnsCosmetic(CampaignCosmeticKind kind, int id) => run.OwnsCosmetic(kind, id);
    internal bool IsAdventureCardBack(int id) => run.IsAdventureCardBack(id);
    internal bool TryGetCraftCost(string id, out int cost, bool golden = false) => run.TryGetCraftCost(id, out cost, golden);
    internal bool TryGetDisenchantValue(string id, out int refund, bool golden = false) => run.TryGetDisenchantValue(id, out refund, golden);
    internal void BuyCosmetic(CampaignCosmeticKind kind, int id) => Mutate(next => { next.BuyCosmetic(kind, id); return true; });
    internal IReadOnlyList<string> OpenPack(Func<string, string, bool> select = null) => Mutate(next => next.OpenPack(select));
    internal IReadOnlyList<string> OpenBoosters(string key, int count) => Mutate(next =>
    {
        if (count < 1) throw new ArgumentOutOfRangeException(nameof(count));
        if (next.SealedBoosters.Count(booster => booster == key) < count)
            throw new InvalidOperationException("Not enough unopened packs of the chosen type.");
        var cards = new List<string>();
        for (int i = 0; i < count; i++) cards.AddRange(next.OpenBooster(key));
        return cards.AsReadOnly();
    });
    internal (int Scrolls, IReadOnlyList<CampaignRoadmapReward> Rewards) Roadmap(string era) => run.Roadmap(era);
    private CampaignRules RoadmapRules(string era) => (era == Rules.EraId ? Rules : ResolveRules(era))
        ?? throw new InvalidOperationException("Reward rules unavailable for era " + era);
    internal CampaignRules.PackOffer RewardPack(string era) => RoadmapRules(era).RewardPack;
    internal IReadOnlyList<CampaignMetaDeck> RewardThemes(string era) => RoadmapRules(era).MetaDecks;
    internal void ClaimRoadmapReward(string era, int level, string themeId = null) => Mutate(next =>
    {
        next.ClaimRoadmapReward(RoadmapRules(era), level, themeId);
        return true;
    });

    internal void MarkCardsSeen(IReadOnlyList<string> ids)
    {
        if (ids.Count == 0) return;
        Mutate(next => next.MarkCardsSeen(ids));
    }

    internal bool OwnsRecipe(string id) => savedDecks.Any(deck => deck.Recipe == Rules.EraId + "/" + id);

    internal SavedDeck BuyMetaDeck(string id, string displayName = null)
    {
        RequireIdle();
        if (savedDecks.Count >= MaximumDecks || OwnsRecipe(id))
            throw new InvalidOperationException("This deck recipe cannot be purchased.");
        var offer = Rules.MetaDecks.SingleOrDefault(deck => deck.Id == id)
            ?? throw new InvalidOperationException("This deck recipe is unavailable.");
        var next = ReadRun(Rules, ReadRoot(path)["CampaignRun"]);
        var cards = next.BuyMetaDeck(offer);
        long deckId = nextDeckId;
        var draft = new SavedDeck(deckId, ValidateDeckName(displayName ?? offer.Name), offer.HeroId, cards, Rules.EraId + "/" + id, PreferredGolden(cards));
        Commit(next, HeroId, Deck, Array.AsReadOnly(savedDecks.Append(draft).ToArray()), checked(deckId + 1));
        return draft;
    }
    internal void Craft(string id, bool golden = false) => ChangeCollection(id, 1, disenchant: false, golden);
    internal void Disenchant(string id, bool golden = false) => ChangeCollection(id, 1, disenchant: true, golden);

    internal void ChangeCollection(string id, int count, bool disenchant, bool golden = false) =>
        ChangeCollection(id, golden ? 0 : count, golden ? count : 0, disenchant);

    internal void ChangeCollection(string id, int normalCount, int goldenCount, bool disenchant) => Mutate(next =>
    {
        if (normalCount < 0 || goldenCount < 0 || (normalCount == 0 && goldenCount == 0))
            throw new ArgumentOutOfRangeException(nameof(normalCount));
        for (int i = 0; i < normalCount; i++) ChangeCopy(false);
        for (int i = 0; i < goldenCount; i++) ChangeCopy(true);
        void ChangeCopy(bool golden)
        {
            if (disenchant) next.Disenchant(id, golden);
            else next.Craft(id, golden);
        }
        if (disenchant)
        {
            next.ValidateDeck(HeroId, Deck, GoldenDeck);
            foreach (var deck in savedDecks) next.ValidateDeck(deck.Hero, deck.Cards, deck.GoldenCards);
        }
        return true;
    });

    internal bool CanAdvanceTo(CampaignRules rules) => arena.Run == null && run.CanAdvanceTo(rules);

    internal bool ShouldOfferEra(CampaignRules rules) =>
        rules != null && rules.EraId != deferredEra && CanAdvanceTo(rules);

    internal void DeferEra(CampaignRules rules)
    {
        if (ShouldOfferEra(rules)) Commit(run, HeroId, Deck, newDeferredEra: rules.EraId);
    }

    internal void AcknowledgeEraOverview()
    {
        if (OverviewFromEra.Length != 0) Commit(run, HeroId, Deck, newOverviewFromEra: "");
    }

    internal void AdvanceTo(CampaignRules rules)
    {
        RequireIdle();
        if (arena.Run != null) throw new InvalidOperationException("Finish the Arena run before advancing.");
        var current = Rules;
        previousRules[current.EraId] = current;
        run.AdvanceTo(rules, next =>
        {
            next.ValidateDeck(HeroId, Deck, GoldenDeck);
            foreach (var deck in savedDecks) next.ValidateDeck(deck.Hero, deck.Cards, deck.GoldenCards);
            Commit(next, HeroId, Deck, newArena: CampaignArenaState.Empty,
                newDeferredEra: "", newOverviewFromEra: current.EraId);
        });
    }

    internal bool HasWonAdventure(CampaignEncounter encounter) => run.HasWonAdventure(encounter);
    internal bool IsAdventureUnlocked(CampaignEncounter encounter) => run.IsAdventureUnlocked(encounter);
    internal bool CanBuyWing(CampaignEncounter encounter) => run.CanBuyWing(encounter);
    internal void BuyWing(CampaignEncounter encounter) => Mutate(next => { next.BuyWing(encounter); return true; });

    private T Mutate<T>(Func<CampaignRun, T> operation)
    {
        RequireIdle();
        var next = ReadRun(Rules, ReadRoot(path)["CampaignRun"]);
        T value = operation(next);
        Commit(next, HeroId, Deck);
        return value;
    }

    internal bool HasStarterDeck(string hero) => StarterDeck(hero) != null;
    internal IReadOnlyDictionary<string, int> StarterDeck(string hero) => run.DefaultDeck(hero).Cards;

    internal EngineGame StartMatch(string opponent, int seed, string starterHero = null)
    {
        RequireIdle();
        var deck = starterHero == null ? (HeroId, Deck) : run.DefaultDeck(starterHero);
        if (deck.Item2 == null) throw new InvalidOperationException("This class has no complete deck in the collection.");
        activeMatch = run.StartMatch(deck.Item1, deck.Item2, opponent, seed, openingMulligan: true);
        return activeMatch;
    }

    internal EngineGame StartSavedMatch(string opponent, int seed, SavedDeck deck)
    {
        RequireIdle();
        if (!savedDecks.Contains(deck)) throw new InvalidOperationException("Выберите сохранённую колоду.");
        activeMatch = run.StartMatch(deck.Hero, deck.Cards, opponent, seed, openingMulligan: true);
        return activeMatch;
    }

    internal CampaignLadderDeck RankedOpponent => run.RankedOpponent;

    internal EngineGame StartRankedMatch(int seed, SavedDeck deck, string opponentName = null)
    {
        RequireIdle();
        if (!savedDecks.Contains(deck)) throw new InvalidOperationException("Выберите сохранённую колоду.");
        activeMatch = run.StartRankedMatch(deck.Hero, deck.Cards, seed, openingMulligan: true, opponentName: opponentName);
        return activeMatch;
    }

    private bool IsComplete(SavedDeck deck) => deck.Cards.Values.Sum() == Rules.DeckSize;

    internal IReadOnlyList<SavedDeck> AdventureDeckChoices()
    {
        var choices = savedDecks.Where(IsComplete).ToList();
        // The profile deck predates custom deck slots and is still playable on older saves.
        // nextDeckId is positive and cannot collide with a saved slot in this profile snapshot.
        if (HasCompleteDeck) choices.Insert(0, new SavedDeck(nextDeckId, Name, HeroId, Deck, golden: GoldenDeck));
        return choices;
    }

    internal SavedDeck ResolveAdventureDeck(long selectedId)
    {
        var selected = savedDecks.FirstOrDefault(deck => deck.Id == selectedId);
        if (selected != null && IsComplete(selected)) return selected;
        if (HasCompleteDeck) return new SavedDeck(0, Name, HeroId, Deck, golden: GoldenDeck);
        return savedDecks.FirstOrDefault(IsComplete);
    }

    internal EngineGame StartAdventure(CampaignEncounter encounter, int seed, SavedDeck deck, string opponentName = null)
    {
        RequireIdle();
        activeMatch = run.StartAdventure(deck?.Hero, deck?.Cards, encounter, seed, openingMulligan: true, opponentName: opponentName);
        return activeMatch;
    }

    internal CampaignMatchReward CompleteMatch(EngineGame game)
    {
        if (game == null || !ReferenceEquals(game, activeMatch)) throw new InvalidOperationException("Unknown campaign match.");
        if (arenaMatch) return CompleteArenaMatch(game);
        var reward = run.SettleMatchWithReward(next => Commit(next, HeroId, Deck));
        activeMatch = null;
        return reward;
    }

    internal void CancelMatch()
    {
        if (activeMatch == null) return;
        if (!arenaMatch) run.CancelMatch(activeMatch);
        activeMatch = null;
        arenaMatch = false;
    }

    private void RequireIdle()
    {
        if (activeMatch != null) throw new InvalidOperationException("Finish the current campaign match first.");
    }

    private void Commit(CampaignRun next, string heroId, IReadOnlyDictionary<string, int> cards,
        IReadOnlyList<SavedDeck> drafts = null, long? newNextId = null, CampaignArenaState newArena = null,
        IReadOnlyDictionary<string, int> newGoldenDeck = null, string newDeferredEra = null, string newOverviewFromEra = null)
    {
        SaveHold.Require("saving a campaign profile");
        var savedDeck = Freeze(cards);
        var savedGolden = newGoldenDeck == null ? GoldenDeck : Freeze(newGoldenDeck);
        drafts ??= savedDecks;
        newArena ??= arena;
        newDeferredEra ??= deferredEra;
        newOverviewFromEra ??= OverviewFromEra;
        using var data = new MemoryStream();
        next.Write(data);
        data.Position = 0;
        using var runReader = XmlReader.Create(data, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        runReader.MoveToContent();
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        OfflineGuard.RejectReparsePoints(path);
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Indent = true }))
                {
                    writer.WriteStartElement("LocalCampaignProfile");
                    writer.WriteAttributeString("version", "1");
                    writer.WriteAttributeString("name", Name);
                    if (newDeferredEra.Length != 0) writer.WriteAttributeString("deferredEra", newDeferredEra);
                    if (newOverviewFromEra.Length != 0) writer.WriteAttributeString("overviewFromEra", newOverviewFromEra);
                    writer.WriteNode(runReader, true);
                    newArena.Write(writer);
                    writer.WriteStartElement("Deck");
                    writer.WriteAttributeString("hero", heroId);
                    WriteDeckCards(writer, savedDeck, savedGolden);
                    writer.WriteEndElement();
                    writer.WriteStartElement("CustomDecks");
                    writer.WriteAttributeString("nextId", XmlConvert.ToString(newNextId ?? nextDeckId));
                    foreach (var deck in drafts)
                    {
                        writer.WriteStartElement("Deck");
                        writer.WriteAttributeString("id", XmlConvert.ToString(deck.Id));
                        writer.WriteAttributeString("name", deck.Name);
                        writer.WriteAttributeString("hero", deck.Hero);
                        if (deck.Recipe != null) writer.WriteAttributeString("recipe", deck.Recipe);
                        WriteDeckCards(writer, deck.Cards, deck.GoldenCards);
                        writer.WriteEndElement();
                    }
                    writer.WriteEndElement();
                    writer.WriteEndElement();
                }
                stream.Flush(true);
            }
            if (File.Exists(path)) File.Replace(temporary, path, null); else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        Adopt(next, heroId, savedDeck, savedGolden);
        savedDecks = drafts;
        arena = newArena;
        deferredEra = newDeferredEra;
        OverviewFromEra = newOverviewFromEra;
        nextDeckId = newNextId ?? nextDeckId;
    }

    private static void WriteDeckCards(XmlWriter writer, IReadOnlyDictionary<string, int> cards, IReadOnlyDictionary<string, int> golden)
    {
        foreach (var card in cards)
        {
            writer.WriteStartElement("Card");
            writer.WriteAttributeString("id", card.Key);
            writer.WriteAttributeString("count", XmlConvert.ToString(card.Value));
            if (golden.TryGetValue(card.Key, out int copies)) writer.WriteAttributeString("golden", XmlConvert.ToString(copies));
            writer.WriteEndElement();
        }
    }

    private void Adopt(CampaignRun next, string heroId, IReadOnlyDictionary<string, int> cards, IReadOnlyDictionary<string, int> golden)
    {
        run = next;
        HeroId = heroId;
        Deck = cards;
        GoldenDeck = golden;
    }

    private static IReadOnlyDictionary<string, int> Freeze(IReadOnlyDictionary<string, int> cards) =>
        new ReadOnlyDictionary<string, int>(cards.ToDictionary(row => row.Key, row => row.Value, StringComparer.Ordinal));

    public void Dispose() => lease.Dispose();
}
#endif
