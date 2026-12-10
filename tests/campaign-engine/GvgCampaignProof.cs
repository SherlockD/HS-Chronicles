using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class GvgCampaignProof
{
    internal static void Run()
    {
        CampaignCardContextProof.VerifyInstalledClientTables();
        var eras = CampaignEraCatalog.Installed;
        var gvgEra = eras.Find("goblins-vs-gnomes");

        var assetIds = new Dictionary<string, int>(StringComparer.Ordinal);
        int Resolve(string id, CardType _)
        {
            if (!assetIds.TryGetValue(id, out int assetId)) assetIds.Add(id, assetId = assetIds.Count + 1);
            return assetId;
        }

        var naxx = CampaignRules.Load(eras.Find("curse-of-naxxramas"), Resolve);
        var gvg = CampaignRules.Load(gvgEra, Resolve);
        CampaignTacticsProof.CheckGvgDecisions(gvg);
        VerifyLadderAndRecipes(gvg);
        CampaignEconomyBalanceProof.RunGvg(gvg);
        var collectible = gvg.Cards.All.Where(card => card.Set == CardSet.GVG && card.Collectible).ToArray();
        Check(collectible.Select(card => card.Id).OrderBy(id => id, StringComparer.Ordinal)
            .SequenceEqual(Enumerable.Range(1, 123).Select(index => $"GVG_{index:D3}")), "all 123 collectible cards load");
        Check(collectible.All(card => card.Implemented && gvg.TryGetCraftCost(card.Id, out _)), "all GvG cards can be crafted");
        Check(gvg.Cards.FromId("EX1_095").Cost == 6 && gvg.Cards.FromId("EX1_308").Cost == 1 && gvg.Cards.FromId("EX1_544").Cost == 2,
            "the three balance changes in patch 7234 apply to earlier cards");
        Check(gvg.Cards.FromId("EX1_556").IsRace(Race.MECHANICAL) && !naxx.Cards.FromId("EX1_556").IsRace(Race.MECHANICAL),
            "converted Classic Mechs are scoped to this era");
        VerifyPlayableCards(gvg.Cards, collectible);
        VerifyEraEffects(gvg.Cards);
        Check(gvg.PackOffers.Select(offer => offer.Id).SequenceEqual(new[] { "classic", "gvg" }), "the shop exposes both pack offers");

        var run = new CampaignRun(naxx, 7234, eras);
        var deck = run.DefaultDeck();
        Check(!run.CanAdvanceTo(gvg), "the next era requires Legend in Naxxramas");
        for (int seed = 0; seed < 80 && !run.CanAdvanceTo(gvg); seed++)
        {
            var game = run.StartMatch(deck.HeroId, deck.Cards, naxx.OpponentIds[0], seed);
            Check(game.Process(ConcedeTask.Any(game.Player2)), "win a ranked game");
            run.SettleMatch();
        }
        Check(run.CanAdvanceTo(gvg), "Legend in Naxxramas opens GvG");
        run.BuyPack();
        int gold = run.Gold;
        run.AdvanceTo(gvg);
        run.ValidateDeck(deck.HeroId, deck.Cards);
        Check(run.Gold == gold && run.UnopenedPacks == 1 && run.RankLabel == "Bronze 10", "transition preserves packs and gold and resets rank");

        run.BuyPack("classic");
        run.BuyPack("gvg");
        Check(run.Gold == gold - 200 && run.UnopenedPacks == 3, "both offers charge and enqueue exactly once");
        using var ledger = new MemoryStream();
        run.Write(ledger);
        ledger.Position = 0;
        var save = XElement.Load(ledger);
        var packs = save.Element("Packs").Elements().ToArray();
        Check(packs.Select(pack => (string)pack.Attribute("offer")).SequenceEqual(new[] { null, "classic", "gvg" }), "each offer persists alongside the unnamed legacy pack");

        using var validSave = new MemoryStream();
        save.Save(validSave);
        validSave.Position = 0;
        run = CampaignRun.Read(gvg, validSave, eras, id => id == naxx.EraId ? naxx : null);
        foreach (var pack in packs)
        {
            var sealedCards = pack.Elements().Select(row => (string)row.Attribute("id")).ToArray();
            var opened = run.OpenPack();
            bool gvgPack = (string)pack.Attribute("offer") == "gvg";
            Check(opened.SequenceEqual(sealedCards) && opened.Count == 5 && opened.All(id => (gvg.Cards.FromId(id).Set == CardSet.GVG) == gvgPack),
                "sealed packs retain their original draws and stay in their designated pool");
        }
        VerifyLegacyNaxxramasRewards(save, eras, naxx, gvg);
        packs[2].SetAttributeValue("offer", "classic");
        using var invalidSave = new MemoryStream();
        save.Save(invalidSave);
        invalidSave.Position = 0;
        try
        {
            CampaignRun.Read(gvg, invalidSave, eras, id => id == naxx.EraId ? naxx : null);
            throw new InvalidOperationException("Accepted a GvG pack tagged as a Classic pack.");
        }
        catch (InvalidDataException) { }

        int matchSeed = Enumerable.Range(0, 1000).First(seed => gvg.LadderOpponents.Pick(0, seed).Cards.Any(card => card.Set == CardSet.GVG));
        var match = run.StartRankedMatch(deck.HeroId, deck.Cards, matchSeed);
        Check(match.CampaignCards == gvg.Cards && run.RankedOpponent == gvg.LadderOpponents.Pick(0, matchSeed) &&
            match.Player2.DeckZone.Concat(match.Player2.HandZone).Any(card => card.Card.Set == CardSet.GVG),
            "the ranked match selects and runs the era deck from the player’s rank");
        run.CancelMatch(match);
        Console.WriteLine("Goblins vs Gnomes catalog, transition and pack offers passed.");
    }

    private static void VerifyLadderAndRecipes(CampaignRules gvg)
    {
        var ladder = gvg.LadderOpponents;
        Check(ladder != null && ladder.Decks.Count == 28 && ladder.Decks.All(deck => deck.Cards.Count == 30),
            "every GvG ladder deck is complete and validated against its era");
        Check(new[] { 0, 1 }.All(group => ladder.Decks.Where(deck => deck.Group == group)
            .Select(deck => deck.Hero.Class).Distinct().Count() == 9), "all classes appear in both early groups");
        var meta = ladder.Decks.Where(deck => deck.Group == 2).ToDictionary(deck => deck.Id, StringComparer.Ordinal);
        Check(meta.Count == 10 && meta.Values.Select(deck => deck.Plan).Distinct().Count() == 10 &&
            gvg.MetaDecks.Select(recipe => recipe.Id).ToHashSet().SetEquals(meta.Keys), "the ten meta decks are also the shop recipes");
        foreach (var recipe in gvg.MetaDecks)
        {
            var deck = meta[recipe.Id];
            Check(deck.Hero.Id == recipe.HeroId && recipe.Cards.All(row => deck.Cards.Count(card => card.Id == row.Key) == row.Value),
                "the player and bot use the same recipe " + recipe.Id);
        }
        foreach (string id in new[] { "gvg-mech-mage", "gvg-recruit-paladin" })
        {
            var offer = gvg.MetaDecks.Single(recipe => recipe.Id == id);
            var previous = gvg.OpponentById(id);
            Check(previous.Hero.Id == offer.HeroId && offer.Cards.All(row => previous.Deck.Count(card => card.Id == row.Key) == row.Value),
                "an existing GvG recipe keeps its published cards " + id);
        }
        foreach (var (stars, share) in new[] { (0, 0.0), (60, .20), (150, .95) })
        {
            var sample = Enumerable.Range(0, 2000).Select(seed => ladder.Pick(stars, seed)).ToArray();
            Check(sample.All(deck => deck.FirstStar <= stars) && sample.Select(deck => deck.Id).Distinct().Count() >= 9 &&
                Math.Abs(sample.Count(deck => deck.Group == 2) / 2000.0 - share) < .04 && sample[123] == ladder.Pick(stars, 123),
                "GvG follows the rank curve with a varied and reproducible pool");
        }
    }

    private static void VerifyLegacyNaxxramasRewards(XElement saved, CampaignEraCatalog eras, CampaignRules naxx, CampaignRules gvg)
    {
        var legacy = new XElement(saved);
        legacy.SetAttributeValue("schemaVersion", "6");
        var wins = legacy.Element("AdventureWins");
        foreach (var encounter in naxx.Encounters)
            wins.Add(new XElement("Encounter", new XAttribute("era", naxx.EraId),
                new XAttribute("adventure", encounter.AdventureId), new XAttribute("scenario", encounter.ScenarioId)));
        var roadmap = legacy.Element("Roadmaps").Elements().Single(row => (string)row.Attribute("id") == naxx.EraId);
        roadmap.SetAttributeValue("scrolls", 123);
        roadmap.SetAttributeValue("claimed", 1 << 9);
        int beforeDust = (int)legacy.Attribute("dust");
        var oldPacks = new XElement(legacy.Element("Packs"));

        CampaignRules Resolve(string id) => id == naxx.EraId ? naxx : null;
        using var input = new MemoryStream();
        legacy.Save(input);
        input.Position = 0;
        var migrated = CampaignRun.Read(gvg, input, eras, Resolve);
        var track = migrated.Roadmap(naxx.EraId);
        Check(migrated.Dust == beforeDust + 2900 && track.Scrolls == 1390 && track.Rewards[9].Claimed &&
            !track.Rewards[10].Claimed && track.Rewards[10].Unlocked && migrated.Roadmap(gvg.EraId).Scrolls == 0,
            "a v6 profile beyond Naxxramas keeps its claimed reward and receives the missing dust and scrolls");
        using var output = new MemoryStream();
        migrated.Write(output);
        output.Position = 0;
        Check(XNode.DeepEquals(oldPacks, XElement.Load(output).Element("Packs")), "migration preserves sealed draws from both eras");
        output.Position = 0;
        var reopened = CampaignRun.Read(gvg, output, eras, Resolve);
        Check(!reopened.MigratedAdventureProgress && reopened.Dust == migrated.Dust && reopened.Roadmap(naxx.EraId).Scrolls == 1390,
            "reopening the v7 save does not duplicate earlier-era rewards");
    }

    private static void VerifyPlayableCards(CampaignCardCatalog cards, IEnumerable<Card> collectible)
    {
        foreach (var card in collectible)
        {
            int choices = card.ChooseOne ? card.Entourage.Length : 1;
            for (int choice = 1; choice <= choices; choice++)
            {
                var game = Start(cards);
                var player = game.Player1;
                AddToBoard(player, "GVG_079");
                AddToBoard(player, "CS2_125");
                AddToBoard(player.Opponent, "CS2_182");
                AddToBoard(player.Opponent, "CS2_125");
                Play(game, "CS2_106");
                player.BaseMana = 10;
                player.UsedMana = 0;
                var source = Entity.FromCard(player, card, zone: player.HandZone);
                var option = player.Options().OfType<PlayCardTask>().FirstOrDefault(task =>
                    task.Source == source && (!card.ChooseOne || task.ChooseOne == choice));
                Check(option != null && game.Process(option), card.Id + " has a legal play for each choice");
            }
        }
        Console.WriteLine("Goblins vs Gnomes legal play checks passed for all 123 cards.");
    }

    private static void VerifyEraEffects(CampaignCardCatalog cards)
    {
        var game = Start(cards);
        var player = game.Player1;
        Play(game, "GVG_004");
        Check(player.Opponent.Hero.Damage == 0, "Goblin Blastmage requires a friendly Mech");

        game = Start(cards);
        player = game.Player1;
        AddToBoard(player, "GVG_044");
        AddToBoard(player, "EX1_284");
        var blastmage = Play(game, "GVG_004");
        var hits = game.HistoryFacts.Query.Damage().Where(hit => hit.SourceId == blastmage.Id).ToArray();
        Check(player.Opponent.Hero.Damage == 4 && hits.Length == 4 && hits.All(hit => hit.Amount == 1),
            "all four Blastmage hits can select the same enemy, without Spell Damage");

        game = Start(cards);
        player = game.Player1;
        var beast = AddToBoard(player, "CS2_125");
        var king = (Minion)Play(game, "GVG_046");
        Check(king.AttackDamage == king.Card.ATK + 1 && beast != king, "King of Beasts counts the other friendly Beast");

        game = Start(cards);
        player = game.Player1;
        var malorne = (Minion)Play(game, "GVG_035");
        Check(!player.DeckZone.Any(entity => entity.Card == malorne.Card), "Malorne is not shuffled on play");
        malorne.Destroy();
        game.DeathProcessingAndAuraUpdate();
        Check(player.DeckZone.Count(entity => entity.Card == malorne.Card) == 1, "Malorne shuffles into the deck on death");

        game = Start(cards);
        player = game.Player1;
        var yeti = AddToBoard(player, "GVG_078");
        yeti.Destroy();
        game.DeathProcessingAndAuraUpdate();
        foreach (var owner in new[] { player, player.Opponent })
        {
            var part = owner.HandZone.Single(entity => entity.Card.Id.StartsWith("PART_", StringComparison.Ordinal));
            Check(ReferenceEquals(cards.FromId(part.Card.Id), part.Card), "generated Parts use the historical match catalog");
        }

        game = Start(cards, CardClass.HUNTER);
        player = game.Player1;
        var victim = AddToBoard(player.Opponent, "CS2_182");
        var power = player.Hero.HeroPower;
        Check(!power.IsValidPlayTarget(victim) && power.IsValidPlayTarget(null), "ordinary Steady Shot has no target");
        Play(game, "GVG_087");
        Check(power.IsValidPlayTarget(victim) && !power.IsValidPlayTarget(player.Hero) && !power.IsValidPlayTarget(null),
            "the Sniper enables targeting minions but not the Hunter's own hero");
        Check(game.Process(HeroPowerTask.Any(player, victim)) && victim.Damage == 2, "targeted Steady Shot deals its historical damage");

        bool redirected = false;
        for (int seed = 0; seed < 30 && !redirected; seed++)
        {
            game = Start(cards, seed: seed);
            player = game.Player1;
            var ogre = AddToBoard(player, "GVG_065");
            ogre.IsExhausted = false;
            var taunt = AddToBoard(player.Opponent, "CS2_121");
            Check(game.Process(MinionAttackTask.Any(player, ogre, taunt)), "Ogre Brute can attack the proposed defender");
            redirected = player.Opponent.Hero.Damage == ogre.Card.ATK;
        }
        Check(redirected, "Ogre Brute can hit the opposing hero through Taunt");

        bool bothSecrets = false;
        for (int seed = 0; seed < 30 && !bothSecrets; seed++)
        {
            game = Start(cards, seed: seed);
            player = game.Player1;
            var enemy = player.Opponent;
            Check(game.Process(EndTurnTask.Any(player)), "pass to the defender");
            enemy.BaseMana = 10;
            var explosive = Play(game, "EX1_610");
            var snake = Play(game, "EX1_554");
            Check(game.Process(EndTurnTask.Any(enemy)), "return to the attacker");
            var ogre = AddToBoard(player, "GVG_065");
            ogre.IsExhausted = false;
            var yetiTarget = AddToBoard(enemy, "CS2_182");
            Check(game.Process(MinionAttackTask.Any(player, ogre, enemy.Hero)), "declare the attack against the hero");
            if (yetiTarget.Damage != ogre.Card.ATK) continue;
            Check(explosive.Zone != enemy.SecretZone && snake.Zone != enemy.SecretZone,
                "the declared hero attack and redirected minion attack both activate their secrets");
            bothSecrets = true;
        }
        Check(bothSecrets, "a redirected hero attack exercises both types of secret");

        game = Start(cards);
        var shredder = AddToBoard(game.Player1, "GVG_114");
        var pool = Cards.RandomPool(game, PoolDestination.Summon, shredder);
        Check(pool.WithoutSource(pool.All, shredder).Contains(shredder.Card), "the historical Legendary pool can roll the source itself");
    }

    private static Game Start(CampaignCardCatalog cards, CardClass hero = CardClass.MAGE, int seed = 17)
    {
        var filler = Enumerable.Repeat(cards.FromId("CS2_182"), 14).ToList();
        var game = new Game(new GameConfig
        {
            CampaignCards = cards, Player1HeroClass = hero, Player2HeroClass = CardClass.MAGE,
            Player1Deck = filler, Player2Deck = filler.ToList(), StartPlayer = 1, RandomSeed = seed,
            Shuffle = false, SkipMulligan = true, History = true
        });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    private static Minion AddToBoard(Controller owner, string id) =>
        (Minion)Entity.FromCard(owner, owner.Game.CardById(id), zone: owner.BoardZone);

    private static IPlayable Play(Game game, string id)
    {
        var owner = game.CurrentPlayer;
        var source = Entity.FromCard(owner, game.CardById(id), zone: owner.HandZone);
        Check(game.Process(PlayCardTask.Any(owner, source)), id + " can be played");
        return source;
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Goblins vs Gnomes: " + message);
    }
}
