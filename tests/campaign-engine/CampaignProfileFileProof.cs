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

        var assetIds = new Dictionary<string, int>();
        int ResolveAsset(string id, SabberStoneCore.Enums.CardType _)
        {
            if (!assetIds.TryGetValue(id, out int asset)) assetIds.Add(id, asset = assetIds.Count + 1);
            return asset;
        }
        var classic = CampaignRules.Load(first, ResolveAsset);
        var naxx = CampaignRules.Load(second, ResolveAsset);
        CheckGoldenCrafting(classic);
        CheckLadder(classic, naxx);
        ClassicDeckStrategyProof.Run(classic);
        CampaignTacticsProof.Run(classic, naxx.Cards);
        CheckPacks(classic);
        CheckAdventurePackPool(naxx);
        CampaignEconomyBalanceProof.Run(classic);
        CampaignEconomyBalanceProof.RunNaxxramas(naxx);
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
                var journalKeys = profile.JournalMissions.Select(progress => progress.Mission.Key).ToArray();
                Check(journalKeys.Take(4).SequenceEqual(new[] { "FirstMatch", "Upgrade", "SettledDeck", "SecondDeck" }) &&
                    journalKeys.Length == profile.Missions.Count && journalKeys.ToHashSet().SetEquals(profile.Missions.Select(p => p.Mission.Key)),
                    "the full quest list leads with the chapter goals and includes every quest beyond the journal widget slots");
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
                var journal = profile.JournalMissions.ToArray();
                Check(journal.TakeWhile(p => !p.Completed).Count() == profile.ActiveMissions.Count &&
                    journal.Skip(profile.ActiveMissions.Count).Any(p => p.Completed && p.Mission.Key == "FirstMatch"),
                    "unfinished quests remain first and completed quest details stay available");
                profile.BuyPack();
                profile.ClaimRoadmapReward(classic.EraId, 0);
                var stock = profile.UnopenedPacks;
                var choices = profile.Roadmap(classic.EraId).Rewards;
                Check(choices.Where(step => step.ChooseTheme).Select(step => (step.Scrolls, step.Packs))
                    .SequenceEqual(new[] { (80, 5), (150, 5) }), "both early chapters offer five themed packs");
                RejectClaim(() => profile.ClaimRoadmapReward(classic.EraId, 2));
                RejectClaim(() => profile.ClaimRoadmapReward(classic.EraId, 2, "not-a-theme"));
                RejectClaim(() => profile.ClaimRoadmapReward(classic.EraId, 1, "classic-freeze"));
                Check(profile.UnopenedPacks == stock && !profile.Roadmap(classic.EraId).Rewards[2].Claimed,
                    "a missing or invalid choice preserves the claim and inventory");
                profile.ClaimRoadmapReward(classic.EraId, 2, "classic-freeze");
                RejectClaim(() => profile.ClaimRoadmapReward(classic.EraId, 2, "classic-zoo"));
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
            Check((int)before.Element("CampaignRun").Element("PackOdds").Element("Offer").Attribute("packs") == 2,
                "themed packs do not consume the regular booster's rarity guarantees");
            var oldRun = new XElement(before.Element("CampaignRun"));
            oldRun.Element("Roadmaps").Element("Era").Attribute("firstTheme").Remove();
            using (var stream = new MemoryStream())
            {
                oldRun.Save(stream);
                stream.Position = 0;
                var previous = CampaignRun.Read(classic, stream);
                var rewards = previous.Roadmap(classic.EraId).Rewards;
                Check(rewards[2].Claimed && rewards[2].Packs == 2 && !rewards[2].ChooseTheme &&
                    !rewards[3].Claimed && rewards[3].ChooseTheme,
                    "an earlier paid chapter keeps its original pack award while an unclaimed chapter offers a theme");
                RejectClaim(() => previous.ClaimRoadmapReward(classic, 2, "classic-freeze"));
            }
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
                Check(savedPacks.Length == 7 && advanced.Missions.Any(quest => quest.Mission.Key == "SecondDeck") &&
                    advanced.Missions.All(quest => quest.Mission.Group != CampaignMissionGroup.Arena) && advanced.UnopenedPacks == savedPacks.Length &&
                    advanced.Roadmap(naxx.EraId).Scrolls == 0 && advanced.Roadmap(classic.EraId).Rewards[0].Claimed,
                    "Naxxramas has fresh tasks and keeps Classic stock, track, and claims");
                RejectClaim(() => advanced.ClaimRoadmapReward(classic.EraId, 3, "deathrattle-hunter"));
                advanced.ClaimRoadmapReward(classic.EraId, 3, "classic-freeze-group");
                Check(advanced.UnopenedPacks == savedPacks.Length + 5 && advanced.SealedPacks.All(pack => pack.EraId == classic.EraId),
                    "picking a different deck from the previous era grants sealed packs from that era");
            }
            using (var advanced = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                RejectClaim(() => advanced.ClaimRoadmapReward(classic.EraId, 3, "classic-zoo"));
                Check(advanced.Roadmap(classic.EraId).Rewards.Where(reward => reward.ChooseTheme)
                    .Select(reward => reward.ClaimedTheme).SequenceEqual(new[] { "classic-freeze", "classic-freeze-group" }),
                    "the journal remembers both deck choices across eras and reloads");
                var opened = advanced.OpenBoosters(classic.RewardPack.ClientBooster, advanced.UnopenedPacks);
                Check(opened.Count == 60 && advanced.UnopenedPacks == 0 &&
                    opened.Take(savedPacks.Sum(pack => pack.Length)).SequenceEqual(savedPacks.SelectMany(pack => pack)),
                    "mass opening after reload preserves original sealed cards and award order");
                var afterFirst = before.Element("CampaignRun").Element("Collection").Elements("Card")
                    .ToDictionary(card => (string)card.Attribute("id"), card => (int)card.Attribute("count"));
                foreach (var card in savedPacks.SelectMany(pack => pack))
                    afterFirst[card] = afterFirst.GetValueOrDefault(card) + 1;
                foreach (var card in opened.Skip(savedPacks.Sum(pack => pack.Length)))
                {
                    afterFirst[card] = afterFirst.GetValueOrDefault(card) + 1;
                    Check(afterFirst[card] <= CampaignRules.DeckCopyLimit(classic.Cards.FromId(card)),
                        "the second chapter counts every purchased, earned and themed sealed copy");
                }
                Check(new[] { "classic-freeze", "classic-freeze-group" }.Select(id => classic.MetaDecks.Single(theme => theme.Id == id))
                    .All(theme => theme.OwnedCopies(advanced.Collection).Values.Sum() == classic.DeckSize),
                    "both overlapping Classic lists remain playable after opening together in Naxxramas");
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
            int priorWingDust = (int)savedRun.Attribute("dust");
            legacy.Save(path);

            using (var migrated = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                Check(migrated.Collection["FP1_002"] == 2 && migrated.Collection["FP1_017"] == 3 &&
                    migrated.Collection["FP1_007"] == 2 && migrated.Collection["FP1_010"] == 1,
                    "opening an older profile grants only newly added rewards alongside an existing copy");
                Check(migrated.Dust == priorWingDust + 500 && migrated.Roadmap(naxx.EraId).Scrolls == 80 &&
                    migrated.Missions.Count(row => row.Mission.Group == CampaignMissionGroup.Adventure && row.Completed) == 2,
                    "recorded wing receives dust and new quest credit with its migration");
                Check(migrated.IsAdventureUnlocked(naxx.Encounters[3]) && !migrated.IsAdventureUnlocked(naxx.Encounters[4]) &&
                    !migrated.Collection.ContainsKey("FP1_027"), "migration preserves progress and grants only earned rewards");
            }

            Check((string)XDocument.Load(path).Root.Element("CampaignRun").Attribute("schemaVersion") == "7",
                "migration is saved when opening the profile");
            var boss = naxx.Encounters[3];
            CampaignMatchReward firstWin;
            using (var reopened = NativeCampaignProfile.Open(folder, ResolveRules, id))
            {
                Check(reopened.Collection["FP1_002"] == 2 && reopened.Collection["FP1_017"] == 3 &&
                    reopened.Collection["FP1_007"] == 2 && reopened.Collection["FP1_010"] == 1,
                    "migration occurs once even without starting a match");
                Check(reopened.Dust == priorWingDust + 500 && reopened.Roadmap(naxx.EraId).Scrolls == 80,
                    "reopening the migrated slot cannot duplicate dust or scrolls");
                var game = reopened.StartAdventure(boss, 321, reopened.ResolveAdventureDeck(0));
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
                var game = reopened.StartAdventure(boss, 322, reopened.ResolveAdventureDeck(0));
                Check(game.Process(ConcedeTask.Any(game.Player2)), "repeated boss victory reaches settlement");
                Check(reopened.CompleteMatch(game).Cards.Count == 0 &&
                    XNode.DeepEquals(savedVictory.Root.Element("Collection"), XDocument.Load(path).Root.Element("Collection")),
                    "repeating a saved victory after restart grants no extra cards");
                CheckAdventureDeckSelection(reopened, boss);
            }
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        Console.WriteLine("Campaign profile file checks passed.");
    }

    private static void CheckAdventureDeckSelection(NativeCampaignProfile profile, CampaignEncounter boss)
    {
        const string mage = "HERO_08", common = "EX1_010";
        var incomplete = profile.CreateDeck("Incomplete", mage);
        var active = profile.ResolveAdventureDeck(incomplete.Id);
        Check(active.Hero == profile.HeroId && active.Cards.SequenceEqual(profile.Deck) &&
            active.GoldenCards.SequenceEqual(profile.GoldenDeck), "an incomplete choice keeps the original adventure deck");

        profile.Craft(common, golden: true);
        var cards = profile.StarterDeck(mage).ToDictionary(row => row.Key, row => row.Value);
        if (!cards.ContainsKey(common))
        {
            string replaced = cards.Keys.First();
            if (--cards[replaced] == 0) cards.Remove(replaced);
            cards.Add(common, 1);
        }
        var personal = profile.CreateDeck("Boss deck", mage);
        profile.SaveDeck(personal.Id, personal.Name, mage, cards, new Dictionary<string, int> { [common] = 1 });
        var choices = profile.AdventureDeckChoices();
        Check(choices.All(d => d.Id > 0) && choices.Select(d => d.Id).Distinct().Count() == choices.Count &&
            choices.All(d => d.Id != incomplete.Id) && choices.Any(d => d.Id == personal.Id && d.GoldenCards[common] == 1) &&
            choices.Any(d => profile.SavedDecks.All(saved => saved.Id != d.Id) && d.Hero == profile.HeroId &&
                d.Cards.SequenceEqual(profile.Deck) && d.GoldenCards.SequenceEqual(profile.GoldenDeck)),
            "BRM picker publishes the active deck and every complete saved choice with its own id and golden cards");
        var selected = profile.ResolveAdventureDeck(personal.Id);
        Check(selected.Id == personal.Id && selected.GoldenCards[common] == 1, "the native selection keeps its golden copy");
        var game = profile.StartAdventure(boss, 323, selected);
        var originals = game.IdEntityDic.Values.Where(card => game.HistoryFacts.Query.StartedInDeck(card.Id, game.Player1.Id))
            .GroupBy(card => card.Card.Id).ToDictionary(group => group.Key, group => group.Count());
        Check(game.Player1.Hero.Card.Id == mage && cards.Count == originals.Count &&
            cards.All(row => originals.GetValueOrDefault(row.Key) == row.Value), "the boss faces the selected hero and exact deck");
        profile.CancelMatch();

        profile.ChangeDeck(profile.Deck.Keys.First(), -1);
        var fallback = profile.ResolveAdventureDeck(incomplete.Id);
        Check(profile.AdventureDeckChoices().All(choice => profile.SavedDecks.Contains(choice)),
            "BRM picker excludes an incomplete active deck");
        Check(profile.HasCompleteAdventureDeck && fallback == profile.SavedDecks.First(deck => deck.Cards.Values.Sum() == profile.Rules.DeckSize),
            "an incomplete active deck falls back to the first complete saved deck");
        foreach (var deck in profile.SavedDecks.ToArray()) profile.DeleteDeck(deck.Id);
        Check(!profile.HasCompleteAdventureDeck && profile.ResolveAdventureDeck(personal.Id) == null && profile.AdventureDeckChoices().Count == 0,
            "a stale selection with no complete deck keeps the boss unavailable");
    }

    private static void RejectClaim(Action claim)
    {
        try { claim(); }
        catch (InvalidOperationException) { return; }
        throw new Exception("Unavailable roadmap reward was claimed.");
    }

    private static void CheckAdventurePackPool(CampaignRules naxx)
    {
        var theme = naxx.MetaDecks.Single(deck => deck.Id == "deathrattle-hunter");
        var pool = naxx.RewardPack.Pool;
        var picks = new CampaignPackTheme(naxx, theme, naxx.Starter, Array.Empty<string>());
        var random = new SabberStoneCore.Model.Util.DeepCloneableRandom(782);
        var received = new List<string>();
        for (int i = 0; i < 5; i++)
        {
            var cards = Enumerable.Range(0, 5).Select(_ => pool[random.Next(pool.Count)]).ToArray();
            picks.Apply(cards, random);
            received.AddRange(cards);
        }
        Check(theme.Cards.Keys.Except(pool).Any(id => !naxx.Starter.ContainsKey(id)) && received.All(pool.Contains),
            "Naxxramas themes award only pack-eligible cards and preserve adventure unlocks");
        foreach (var card in theme.Cards.Where(row => pool.Contains(row.Key)))
            Check(naxx.Starter.GetValueOrDefault(card.Key) + received.Count(id => id == card.Key) >= card.Value,
                "a Naxxramas theme supplies its eligible pieces before filling with era cards");

        var full = pool.ToDictionary(id => id, id => CampaignRules.DeckCopyLimit(naxx.Cards.FromId(id)));
        picks = new CampaignPackTheme(naxx, theme, full, received);
        var ordinary = pool.Take(5).ToArray();
        var saturated = ordinary.ToArray();
        picks.Apply(saturated, random);
        Check(saturated.SequenceEqual(ordinary), "a complete collection receives the ordinary rolled cards");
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

    private static void CheckGoldenCrafting(CampaignRules rules)
    {
        const string common = "EX1_010", legendary = "EX1_298";
        foreach (var (rarity, expected) in new[] { (Rarity.COMMON, 400), (Rarity.RARE, 800), (Rarity.EPIC, 1600), (Rarity.LEGENDARY, 3200) })
        {
            string id = rules.Cards.All.First(card => card.Rarity == rarity && rules.TryGetCraftCost(card.Id, out _)).Id;
            Check(rules.TryGetCraftCost(id, out int cost, golden: true) && cost == expected &&
                rules.TryGetDisenchantValue(id, out int refund, golden: true) && refund == expected / 2,
                "golden crafting and disenchant prices for " + rarity);
        }
        string folder = Path.Combine(Path.GetTempPath(), "hs-golden-profile-" + Guid.NewGuid().ToString("N"));
        try
        {
            string slot;
            using (var fresh = NativeCampaignProfile.Create(folder, rules, "Golden", 26))
            {
                slot = fresh.Id;
                Refuse(() => fresh.Craft(legendary, golden: true));
                Check(fresh.Dust == rules.StartingDust && fresh.GoldenCollection.Count == 0, "unaffordable golden craft is atomic");
            }
            string path = Path.Combine(folder, slot + ".xml");
            var old = XDocument.Load(path);
            old.Root!.Element("CampaignRun")!.SetAttributeValue("dust", 6600);
            old.Save(path);
            using (var profile = NativeCampaignProfile.Open(folder, rules, slot))
            {
                Check(profile.GoldenCollection.Count == 0 && profile.GoldenDeck.Count == 0,
                    "existing collection and active deck are entirely normal");
                profile.Craft(legendary, golden: true);
                Check(profile.Dust == 3400 && profile.GoldenCollection[legendary] == 1 && profile.Collection[legendary] == 1,
                    "Bronze profile buys an independent golden legendary at its full price");
                Refuse(() => profile.Disenchant(legendary));
                Refuse(() => profile.ChangeCollection(common, normalCount: 1, goldenCount: 10, disenchant: false));
                Check(profile.Dust == 3400 && !profile.Collection.ContainsKey(common), "unaffordable mixed batch spends no dust");
                profile.ChangeCollection(common, normalCount: 1, goldenCount: 1, disenchant: false);
                var totals = new Dictionary<string, int> { [common] = 2, [legendary] = 1 };
                var golden = new Dictionary<string, int> { [common] = 1, [legendary] = 1 };
                var draft = profile.CreateDeck("Mixed", profile.HeroId);
                profile.SaveDeck(draft.Id, draft.Name, draft.Hero, totals, golden);
                Refuse(() => profile.SaveDeck(draft.Id, draft.Name, draft.Hero, totals));
                golden[common] = 2;
                Refuse(() => profile.SaveDeck(draft.Id, draft.Name, draft.Hero, totals, golden));
                golden[common] = 1;
                profile.Craft(legendary);
                profile.Craft(common);
                totals[legendary] = 2;
                Refuse(() => profile.SaveDeck(draft.Id, draft.Name, draft.Hero, totals, golden));
                totals[legendary] = 1;
                totals[common] = 3;
                Refuse(() => profile.SaveDeck(draft.Id, draft.Name, draft.Hero, totals, golden));
                profile.Disenchant(legendary);
                profile.Disenchant(common);
                Refuse(() => profile.Disenchant(common, golden: true));
                Refuse(() => profile.Disenchant(common));
                Check(profile.Dust == 2140 && profile.Collection[common] == 2, "failed sales preserve selected copies and dust");
                profile.ChangeDeck(profile.Deck.Keys.First(), -1);
                profile.ChangeDeck(legendary, 1, golden: true);
            }
            using (var profile = NativeCampaignProfile.Open(folder, rules, slot))
            {
                var saved = profile.SavedDecks.Single();
                Check(profile.Dust == 2140 && saved.GoldenCards[common] == 1 && saved.Cards[common] == 2 &&
                    saved.GoldenCards[legendary] == 1 && profile.GoldenDeck[legendary] == 1,
                    "mixed collection and both deck selections survive restart");
                profile.DeleteDeck(saved.Id);
                Refuse(() => profile.Disenchant(legendary, golden: true));
                profile.ChangeDeck(legendary, -1, golden: true);
                profile.Disenchant(legendary, golden: true);
                profile.Disenchant(common, golden: true);
                Check(profile.Dust == 3940 && profile.GoldenCollection.Count == 0 && profile.Collection[common] == 1,
                    "selling golden copies refunds the golden value and preserves the normal copy");
            }
            var corrupt = XDocument.Load(path);
            corrupt.Root!.Element("CampaignRun")!.Element("Collection")!.Elements("Card").Single(row => (string)row.Attribute("id") == common)
                .SetAttributeValue("golden", 2);
            corrupt.Save(path);
            try { using var invalid = NativeCampaignProfile.Open(folder, rules, slot); throw new Exception("Invalid golden subset loaded."); }
            catch (InvalidDataException) { }
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }

        static void Refuse(Action action)
        {
            try { action(); }
            catch (InvalidOperationException) { return; }
            throw new Exception("Expected campaign crafting or deck edit to be refused.");
        }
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
        Check(ladder != null && naxx.LadderOpponents != null, "both packaged eras have their own ranked catalog");
        var naxxLadder = naxx.LadderOpponents;
        Check(naxxLadder.Decks.Count == 28 && naxx.MetaDecks.Count == 10 &&
            naxxLadder.Decks.Where(deck => deck.Group == 2).Select(deck => deck.Plan).Distinct().Count() == 10 &&
            naxxLadder.Decks.All(deck => deck.Cards.Count == 30), "Naxxramas has complete training, budget and shop decks");
        foreach (string id in new[] { "deathrattle-hunter", "secret-mage" })
        {
            var offer = naxx.MetaDecks.Single(deck => deck.Id == id);
            var npc = naxx.OpponentById(id);
            Check(offer.HeroId == npc.Hero.Id && offer.Cards.All(row => npc.Deck.Count(card => card.Id == row.Key) == row.Value),
                "existing recipes and themed pack choices keep their published lists");
        }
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
            var naxxSample = Enumerable.Range(0, 2000).Select(seed => naxxLadder.Pick(star, seed)).ToArray();
            Check(naxxSample.Select(deck => deck.Id).Distinct().Count() >= 9 &&
                Math.Abs(naxxSample.Count(deck => deck.Group == 2) / 2000.0 - metaShares[i]) < .04 &&
                naxxSample[123] == naxxLadder.Pick(star, 123), "Naxxramas uses a reproducible matchup pool for the active rank");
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
