using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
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
        ClassicDeckStrategyProof.Run(classic);
        CampaignTacticsProof.Run(classic.Cards, naxx.Cards);
        CheckPacks(classic);
        ClassicMissionProof.Run(classic);
        CampaignArenaProof.Run(classic, naxx);
        ClassicHandGlowProof.Run(classic.Cards);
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
                var ranked = profile.StartRankedMatch(49, profile.SavedDecks.Single(), "Toastomancer");
                var selected = profile.RankedOpponent;
                Check(selected != null && ranked.Player2.Name == "Toastomancer" &&
                    ranked.Player2.DeckZone.Concat(ranked.Player2.HandZone).Count(card => card.Card.Id != "GAME_005") == 30,
                    "a saved deck queues into the selected Classic ladder opponent");
                var kept = CampaignPilot.Mulligan(selected, ranked.Player2);
                Check(kept.Count == kept.Distinct().Count() && kept.All(ranked.Player2.Choice.Choices.Contains),
                    "campaign pilot retains only offered opening cards");
                profile.CancelMatch();
                Check(profile.RankedOpponent == null, "cancel clears the current opponent plan");
                CheckCrafting(profile);
                for (int seed = 0; seed < 80 && !profile.CanAdvanceTo(naxx); seed++)
                {
                    var game = profile.StartMatch(classic.OpponentIds[0], seed);
                    Check(game.Process(ConcedeTask.Any(game.Player2)), "ranked win reaches settlement");
                    profile.CompleteMatch(game);
                }
                Check(profile.CanAdvanceTo(naxx), "Legend opens Naxxramas");
                profile.BuyPack();
                profile.ClaimRoadmapReward(classic.EraId, 0);
                int gold = profile.Gold;
                var beforePurchase = profile.Collection;
                var recipe = classic.MetaDecks.First(offer => offer.OwnedCopies(beforePurchase).Values.Sum() < 30);
                var expected = recipe.OwnedCopies(beforePurchase);
                var purchased = profile.BuyMetaDeck(recipe.Id);
                Check(purchased.Cards.Values.Sum() < 30 && purchased.Cards.SequenceEqual(expected) &&
                    profile.Gold == gold - 100 && profile.Collection.SequenceEqual(beforePurchase),
                    "a meta recipe charges 100 gold, excludes missing copies, and grants no cards");
                try { profile.BuyMetaDeck(recipe.Id); throw new Exception("A saved recipe should not charge again."); }
                catch (InvalidOperationException) { }
            }
            string path = Directory.GetFiles(folder, "*.xml").Single();
            string id = Path.GetFileNameWithoutExtension(path);
            var before = XDocument.Load(path).Root;
            using (var profile = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                var recipe = profile.SavedDecks.Single(deck => deck.Recipe != null);
                Check(profile.OwnsRecipe(recipe.Recipe.Split('/').Last()), "a purchased recipe stays owned after reload");
                profile.DeleteDeck(recipe.Id);
                profile.AdvanceTo(naxx);
            }
            var after = XDocument.Load(path).Root;
            Check(XNode.DeepEquals(before.Element("Deck"), after.Element("Deck")), "the same slot keeps its saved hero and deck");
            // Recorded from 888ab2b with the resolver above, resolving Classic before Naxxramas.
            Check((string)after.Element("CampaignRun").Attribute("catalog") ==
                "feffc44aff5565720aa579291e594a243eb462245f72cf456af9f3d77c604f2d",
                "encounter definitions preserve the prior profile's catalog fingerprint");
            var savedPacks = before.Element("CampaignRun").Element("Packs").Elements("Pack")
                .Select(pack => pack.Elements("Card").Select(card => (string)card.Attribute("id")).ToArray()).ToArray();
            using (var advanced = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                Check(advanced.Rules == naxx && advanced.HeroId == "HERO_01" && advanced.RankLabel == "Bronze 10",
                    "the same slot reopens with Naxxramas rules and a fresh rank");
                var personal = advanced.SavedDecks.Single();
                Check(personal.Name == "Ranked" && personal.Cards.Values.Sum() == naxx.DeckSize,
                    "a named personal deck survives reopening and changing era");
                Check(savedPacks.Length > 1 && advanced.Missions.Count == 30 && advanced.UnopenedPacks == savedPacks.Length &&
                    advanced.Roadmap(naxx.EraId).Scrolls == 0 && advanced.Roadmap(classic.EraId).Rewards[0].Claimed,
                    "Naxxramas has fresh tasks and keeps Classic stock, track, and claims");
                foreach (var pack in savedPacks)
                    Check(advanced.OpenPack().SequenceEqual(pack), "purchased and earned Classic packs open in order in Naxxramas");
                advanced.ClaimRoadmapReward(classic.EraId, 1);
                Check(advanced.SealedPacks.Single().EraId == classic.EraId, "previous track still grants packs from its own era");
            }

            var legacy = XDocument.Load(path);
            var savedRun = legacy.Root.Element("CampaignRun");
            savedRun.SetAttributeValue("schemaVersion", "2");
            savedRun.Element("PackOdds")!.Remove();
            savedRun.Element("Missions")!.Remove();
            savedRun.Element("Roadmaps")!.Remove();
            savedRun.Element("NewCards")!.Remove();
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

            Check((string)XDocument.Load(path).Root.Element("CampaignRun").Attribute("schemaVersion") == "6",
                "migration is saved when opening the profile");
            var boss = naxx.Encounters[3];
            CampaignMatchReward firstWin;
            using (var reopened = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                Check(reopened.Collection["FP1_002"] == 2 && reopened.Collection["FP1_017"] == 3 &&
                    reopened.Collection["FP1_007"] == 2 && reopened.Collection["FP1_010"] == 1,
                    "migration occurs once even without starting a match");
                var game = reopened.StartAdventure(boss, 321);
                Check(game.Process(ConcedeTask.Any(game.Player2)), "boss victory reaches settlement");
                firstWin = reopened.CompleteMatch(game);
                Check(firstWin.Cards.Count > 0, "boss victory returns the saved reward to the UI");
                try { reopened.CompleteMatch(game); throw new Exception("Repeated settlement should fail."); }
                catch (InvalidOperationException) { }
            }
            var savedVictory = XDocument.Load(path);
            using (var reopened = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                Check(reopened.HasWonAdventure(boss) && firstWin.Cards.All(card => reopened.Collection[card.CardId] >= card.Copies),
                    "boss victory and reward survive closing before the reveal");
                var game = reopened.StartAdventure(boss, 322);
                Check(game.Process(ConcedeTask.Any(game.Player2)), "repeated boss victory reaches settlement");
                Check(reopened.CompleteMatch(game).Cards.Count == 0 &&
                    XNode.DeepEquals(savedVictory.Root.Element("Collection"), XDocument.Load(path).Root.Element("Collection")),
                    "repeating a saved victory after restart grants no extra cards");
            }
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        Console.WriteLine("Campaign profile file checks passed.");
    }

    private static void CheckCrafting(NativeCampaignProfile profile)
    {
        string id = profile.Rules.Cards.All.First(card => profile.Rules.TryGetCraftCost(card.Id, out int cost)
            && cost == 40 && !profile.Collection.ContainsKey(card.Id)).Id;
        int dust = profile.Dust;
        try { profile.ChangeCollection(id, 2, disenchant: false); throw new Exception("Two crafts should fail."); }
        catch (InvalidOperationException) { }
        Check(profile.Dust == dust && !profile.Collection.ContainsKey(id), "an unaffordable craft batch commits nothing");
        profile.Craft(id);
        Check(profile.Dust == dust - 40 && profile.Collection[id] == 1, "crafting spends dust and adds the copy");
        profile.Disenchant(id);
        Check(profile.Rules.TryGetDisenchantValue(id, out int refund) && profile.Dust == dust - 40 + refund
            && !profile.Collection.ContainsKey(id), "disenchanting removes the copy and credits the configured dust");
    }

    private static void CheckPacks(CampaignRules rules)
    {
        const int packCount = 2000;
        using var started = new MemoryStream();
        new CampaignRun(rules, 48).Write(started);
        started.Position = 0;
        var saved = XDocument.Load(started);
        saved.Root!.SetAttributeValue("gold", packCount * rules.PackPrice);
        using var credited = new MemoryStream();
        saved.Save(credited);
        credited.Position = 0;
        var run = CampaignRun.Read(rules, credited);
        run.BuyPack(null, 9);
        using var reopened = new MemoryStream();
        run.Write(reopened);
        reopened.Position = 0;
        run = CampaignRun.Read(rules, reopened);
        run.BuyPack(null, 1);
        while (run.UnopenedPacks < packCount)
            run.BuyPack(null, Math.Min(packCount - run.UnopenedPacks, CampaignRun.MaxPackPurchase));
        Check(run.Gold == 0 && run.UnopenedPacks == packCount, "bulk purchases charge exactly once per pack");
        try { run.BuyPack(null, 2); throw new Exception("Unaffordable packs should fail."); }
        catch (InvalidOperationException) { }
        Check(run.Gold == 0 && run.UnopenedPacks == packCount, "a rejected purchase does not add partial packs");

        int legendary = 0, epic = 0, sinceLegendary = 0, sinceEpic = 0;
        for (int i = 0; i < packCount; i++)
        {
            var cards = run.OpenPack().Select(id => rules.Cards.FromId(id).Rarity).ToArray();
            Check(cards.Length == 5 && cards.Any(rarity => rarity >= Rarity.RARE), "each Classic pack contains five cards and a rare or better");
            if (cards.Contains(Rarity.LEGENDARY)) { legendary++; sinceLegendary = 0; }
            else sinceLegendary++;
            if (cards.Contains(Rarity.EPIC)) { epic++; sinceEpic = 0; }
            else sinceEpic++;
            Check((i < 9 || legendary > 0) && sinceLegendary < 40 && sinceEpic < 10, "rarity guarantees survive saving and bulk purchases");
        }
        Check(legendary >= 75 && legendary <= 155 && epic >= 365 && epic <= 505, "Classic rarity rates match the calibrated distribution");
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
