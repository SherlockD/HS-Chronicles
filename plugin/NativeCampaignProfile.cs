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

internal sealed class NativeCampaignProfile : IDisposable
{
    private readonly string path;
    private readonly FileStream lease;
    private readonly Func<string, CampaignRules> resolveRules;
    private readonly Dictionary<string, CampaignRules> previousRules = new Dictionary<string, CampaignRules>(StringComparer.Ordinal);
    private CampaignRun run;
    private EngineGame activeMatch;

    internal string Name { get; private set; }
    internal string HeroId { get; private set; }
    internal IReadOnlyDictionary<string, int> Deck { get; private set; }
    internal CampaignRules Rules => run.Rules;
    internal int Gold => run.Gold;
    internal int Dust => run.Dust;
    internal int UnopenedPacks => run.UnopenedPacks;
    internal int MigratedAdventureRewardCopies => run.MigratedAdventureRewardCopies;
    internal string RankLabel => run.RankLabel;
    internal bool HasCompleteDeck => Deck.Values.Sum() == Rules.DeckSize;
    internal IReadOnlyDictionary<string, int> Collection => run.Collection;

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
            root.ChildNodes.OfType<XmlElement>().Count() != 2 || root["Deck"] == null || root["CampaignRun"] == null)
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
        var deckElement = root["Deck"];
        string hero = deckElement.GetAttribute("hero");
        var cards = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var row in deckElement.ChildNodes.OfType<XmlElement>())
        {
            string id = row.GetAttribute("id");
            if (row.Name != "Card" || row.HasChildNodes || id.Length == 0 || cards.ContainsKey(id) ||
                !int.TryParse(row.GetAttribute("count"), out int count)) throw new InvalidDataException("Invalid campaign deck.");
            cards.Add(id, count);
        }
        next.ValidateDeck(hero, cards);
        Name = ProfileCatalog.ValidateName(root.GetAttribute("name"));
        if (next.MigratedAdventureRewardCopies > 0) Commit(next, hero, cards);
        else Adopt(next, hero, Freeze(cards));
        activeMatch = null;
    }

    internal void UseStarterDeck(string hero)
    {
        RequireIdle();
        var deck = run.DefaultDeck(hero);
        if (deck.Cards == null) throw new InvalidOperationException("This class has no complete deck in the collection.");
        Commit(run, deck.HeroId, deck.Cards);
    }

    internal void ChangeDeck(string id, int delta)
    {
        RequireIdle();
        var cards = Deck.ToDictionary(row => row.Key, row => row.Value, StringComparer.Ordinal);
        cards.TryGetValue(id, out int current);
        int next = current + delta;
        if (next == 0) cards.Remove(id); else cards[id] = next;
        run.ValidateDeck(HeroId, cards);
        Commit(run, HeroId, cards);
    }

    internal void BuyPack(string offerId = null) => Mutate(next => { next.BuyPack(offerId); return true; });
    internal IReadOnlyList<string> OpenPack() => Mutate(next => next.OpenPack());
    internal void Craft(string id) => Mutate(next => { next.Craft(id); return true; });
    internal void Disenchant(string id) => Mutate(next =>
    {
        next.Disenchant(id);
        next.ValidateDeck(HeroId, Deck);
        return true;
    });

    internal bool CanAdvanceTo(CampaignRules rules) => run.CanAdvanceTo(rules);

    internal void AdvanceTo(CampaignRules rules)
    {
        RequireIdle();
        var current = Rules;
        previousRules[current.EraId] = current;
        run.AdvanceTo(rules, next =>
        {
            next.ValidateDeck(HeroId, Deck);
            Commit(next, HeroId, Deck);
        });
    }

    internal bool HasWonAdventure(CampaignEncounter encounter) => run.HasWonAdventure(encounter);
    internal bool IsAdventureUnlocked(CampaignEncounter encounter) => run.IsAdventureUnlocked(encounter);

    private T Mutate<T>(Func<CampaignRun, T> operation)
    {
        RequireIdle();
        var next = ReadRun(Rules, ReadRoot(path)["CampaignRun"]);
        T value = operation(next);
        Commit(next, HeroId, Deck);
        return value;
    }

    internal EngineGame StartMatch(string opponent, int seed)
    {
        RequireIdle();
        activeMatch = run.StartMatch(HeroId, Deck, opponent, seed, openingMulligan: true);
        return activeMatch;
    }

    internal EngineGame StartAdventure(CampaignEncounter encounter, int seed, string opponentName = null)
    {
        RequireIdle();
        activeMatch = run.StartAdventure(HeroId, Deck, encounter, seed, openingMulligan: true, opponentName: opponentName);
        return activeMatch;
    }

    internal CampaignMatchReward CompleteMatch(EngineGame game)
    {
        if (game == null || !ReferenceEquals(game, activeMatch)) throw new InvalidOperationException("Unknown campaign match.");
        var reward = run.SettleMatchWithReward(next => Commit(next, HeroId, Deck));
        activeMatch = null;
        return reward;
    }

    internal void CancelMatch()
    {
        if (activeMatch == null) return;
        run.CancelMatch(activeMatch);
        activeMatch = null;
    }

    private void RequireIdle()
    {
        if (activeMatch != null) throw new InvalidOperationException("Finish the current campaign match first.");
    }

    private void Commit(CampaignRun next, string heroId, IReadOnlyDictionary<string, int> cards)
    {
        SaveHold.Require("saving a campaign profile");
        var savedDeck = Freeze(cards);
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
                    writer.WriteNode(runReader, true);
                    writer.WriteStartElement("Deck");
                    writer.WriteAttributeString("hero", heroId);
                    foreach (var card in savedDeck)
                    {
                        writer.WriteStartElement("Card");
                        writer.WriteAttributeString("id", card.Key);
                        writer.WriteAttributeString("count", XmlConvert.ToString(card.Value));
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
        Adopt(next, heroId, savedDeck);
    }

    private void Adopt(CampaignRun next, string heroId, IReadOnlyDictionary<string, int> cards)
    {
        run = next;
        HeroId = heroId;
        Deck = cards;
    }

    private static IReadOnlyDictionary<string, int> Freeze(IReadOnlyDictionary<string, int> cards) =>
        new ReadOnlyDictionary<string, int>(cards.ToDictionary(row => row.Key, row => row.Value, StringComparer.Ordinal));

    public void Dispose() => lease.Dispose();
}
#endif
