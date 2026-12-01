using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CampaignProfileFileProof
{
    internal static void Run()
    {
        var catalog = CampaignEraCatalog.Installed;
        var first = catalog.Find(CampaignEraCatalog.FirstEraId);
        var second = catalog.Next(first.Id);
        if (!CampaignRules.IsInstalled(first) || !CampaignRules.IsInstalled(second)) return;

        var assetIds = new Dictionary<string, int>();
        int ResolveAsset(string id, SabberStoneCore.Enums.CardType _)
        {
            if (!assetIds.TryGetValue(id, out int asset)) assetIds.Add(id, asset = assetIds.Count + 1);
            return asset;
        }
        var classic = CampaignRules.Load(first, ResolveAsset);
        var naxx = CampaignRules.Load(second, ResolveAsset);
        CheckLadder(classic, naxx);
        CampaignRules ResolveRules(string id) => id == classic.EraId ? classic : id == naxx.EraId ? naxx : null;

        string folder = Path.Combine(Path.GetTempPath(), "hs-campaign-profile-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var profile = NativeCampaignProfile.Create(folder, classic, "Fixture", 48))
            {
                profile.UseStarterDeck("HERO_01");
                Check(profile.SavedDecks.Count == 0, "a new profile starts without personal decks");
                var removed = profile.CreateDeck("Removed", profile.HeroId);
                profile.DeleteDeck(removed.Id);
                var personal = profile.CreateDeck("Personal", profile.HeroId);
                Check(personal.Id > removed.Id, "a deleted deck ID is not reused");
                profile.SaveDeck(personal.Id, "Ranked", profile.HeroId, profile.Deck);
                var gameWithPersonalDeck = profile.StartSavedMatch(classic.OpponentIds[0], 49, profile.SavedDecks.Single());
                Check(gameWithPersonalDeck != null, "a complete personal deck starts its own match");
                profile.CancelMatch();
                var ranked = profile.StartRankedMatch(49, profile.SavedDecks.Single());
                var selected = profile.RankedOpponent;
                Check(selected != null && ranked.Player2.Name == selected.Name &&
                    ranked.Player2.DeckZone.Concat(ranked.Player2.HandZone).Count(card => card.Card.Id != "GAME_005") == 30,
                    "a saved deck queues into the selected Classic ladder opponent");
                var kept = CampaignPilot.Mulligan(selected.Plan, ranked.Player2, profile.Ladder.StarIndex);
                Check(kept.Count == kept.Distinct().Count() && kept.All(ranked.Player2.Choice.Choices.Contains),
                    "campaign pilot retains only offered opening cards");
                profile.CancelMatch();
                Check(profile.RankedOpponent == null, "cancel clears the current opponent plan");
                for (int seed = 0; seed < 80 && !profile.CanAdvanceTo(naxx); seed++)
                {
                    var game = profile.StartMatch(classic.OpponentIds[0], seed);
                    Check(game.Process(ConcedeTask.Any(game.Player2)), "ranked win reaches settlement");
                    profile.CompleteMatch(game);
                }
                Check(profile.CanAdvanceTo(naxx), "Legend opens Naxxramas");
                profile.BuyPack();
            }
            string path = Directory.GetFiles(folder, "*.xml").Single();
            string id = Path.GetFileNameWithoutExtension(path);
            var before = XDocument.Load(path).Root;
            using (var profile = NativeCampaignProfile.Open(folder, ResolveRules, id)) profile.AdvanceTo(naxx);
            var after = XDocument.Load(path).Root;
            Check(XNode.DeepEquals(before.Element("Deck"), after.Element("Deck")), "the same slot keeps its saved hero and deck");
            // Recorded from 888ab2b with the resolver above, resolving Classic before Naxxramas.
            Check((string)after.Element("CampaignRun").Attribute("catalog") ==
                "feffc44aff5565720aa579291e594a243eb462245f72cf456af9f3d77c604f2d",
                "encounter definitions preserve the prior profile's catalog fingerprint");
            string[] boughtCards = before.Element("CampaignRun").Element("Packs").Descendants("Card")
                .Select(card => (string)card.Attribute("id")).ToArray();
            using (var advanced = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                Check(advanced.Rules == naxx && advanced.HeroId == "HERO_01" && advanced.RankLabel == "Bronze 10",
                    "the same slot reopens with Naxxramas rules and a fresh rank");
                var personal = advanced.SavedDecks.Single();
                Check(personal.Name == "Ranked" && personal.Cards.Values.Sum() == naxx.DeckSize,
                    "a named personal deck survives reopening and changing era");
                Check(advanced.OpenPack().SequenceEqual(boughtCards), "purchased Classic pack opens from the Naxxramas profile");
            }

            var legacy = XDocument.Load(path);
            var savedRun = legacy.Root.Element("CampaignRun");
            savedRun.SetAttributeValue("schemaVersion", "2");
            foreach (var encounter in naxx.Encounters.Take(3))
                savedRun.Element("AdventureWins").Add(new XElement("Encounter", new XAttribute("era", naxx.EraId),
                    new XAttribute("adventure", encounter.AdventureId), new XAttribute("scenario", encounter.ScenarioId)));
            savedRun.Element("Collection").Add(
                new XElement("Card", new XAttribute("id", "FP1_002"), new XAttribute("count", 2)),
                new XElement("Card", new XAttribute("id", "FP1_017"), new XAttribute("count", 1)));
            legacy.Save(path);

            using (var migrated = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                Check(migrated.Collection["FP1_002"] == 2 && migrated.Collection["FP1_017"] == 3 &&
                    migrated.Collection["FP1_007"] == 2 && migrated.Collection["FP1_010"] == 1,
                    "opening an older profile grants only newly added rewards alongside an existing copy");
                Check(migrated.IsAdventureUnlocked(naxx.Encounters[3]) && !migrated.IsAdventureUnlocked(naxx.Encounters[4]) &&
                    !migrated.Collection.ContainsKey("FP1_027"), "migration preserves progress and grants only earned rewards");
            }

            Check((string)XDocument.Load(path).Root.Element("CampaignRun").Attribute("schemaVersion") == "3",
                "migration is saved when opening the profile");
            using var reopened = NativeCampaignProfile.Open(folder, ResolveRules, id);
            Check(reopened.Collection["FP1_002"] == 2 && reopened.Collection["FP1_017"] == 3 &&
                reopened.Collection["FP1_007"] == 2 && reopened.Collection["FP1_010"] == 1,
                "migration occurs once even without starting a match");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        Console.WriteLine("Campaign profile file checks passed.");
    }

    private static void CheckLadder(CampaignRules classic, CampaignRules naxx)
    {
        var ladder = classic.LadderOpponents;
        Check(ladder != null && naxx.LadderOpponents == null, "the ranked catalog is scoped to Classic");
        Check(ladder.Decks.Count == 38 && ladder.Decks.Count(deck => deck.Group == 2) == 20 &&
            ladder.Decks.Where(deck => deck.Group == 2).Select(deck => deck.Plan).Distinct().Count() == 15,
            "the catalog includes twenty historical builds of fifteen archetypes");
        Check(ladder.Decks.Where(deck => deck.Group == 2).Select(deck => deck.Hero.Class).Distinct().Count() == 9 &&
            ladder.Decks.All(deck => deck.Cards.Count == 30 && deck.Strength is > 0 and < 1),
            "all nine classes have complete, measured historical lists");
        int[] checkpoints = { 15, 45, 60, 75, 87, 105, 135, 150 };
        double[] metaShares = { 0, 0, .20, .40, .55, .75, .90, .95 };
        for (int i = 0; i < checkpoints.Length; i++)
        {
            int star = checkpoints[i];
            double[] weights = CampaignLadder.Distribution(star);
            Check(Math.Abs(weights.Sum() - 1) < 1e-9 && Math.Abs(weights[2] + weights[3] - metaShares[i]) < 1e-9,
                "the configured rank curve sums to one and reaches its historical-deck target");
            var sample = Enumerable.Range(0, 2000).Select(seed => ladder.Pick(star, seed)).ToArray();
            Check(sample.All(deck => deck.FirstStar <= star && (star >= 60 || deck.Group != 2)),
                "all seeded choices respect the rank boundary");
            Check(Math.Abs(sample.Count(deck => deck.Group == 2) / 2000.0 - metaShares[i]) < .04,
                "seeded matching follows the schedule");
            Check(sample[123] == ladder.Pick(star, 123), "rank and seed reproduce the selected deck");
        }
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}

// Profile persistence is exercised with a temporary local folder and no client startup gate.
internal static class SaveHold { internal static void Require(string _) { } }
internal static class OfflineGuard { internal static void RejectReparsePoints(string _) { } }
internal static class ProfileCatalog
{
    internal const int MaximumSlots = 20;
    internal static string ValidateName(string name) => name;
}
