using System.Text;
using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CampaignProgressProof
{
    private const string Hero = "fixture_trail_hero";
    private const string Reward = "fixture_trail_reward";

    internal static void Run()
    {
        CheckPackCapabilities();
        CheckAdventureModes();
        using var eraData = Xml($"""
            <CampaignEras schemaVersion="1">
              <Era id="classic-2014" title="First" month="2014-06">
                <Content rules="fixture-rules-early" cards="fixture-trail-early" collection="starter"
                  economy="economy" heroes="heroes" opponents="opponents"/>
              </Era>
              <Era id="curse-of-naxxramas" title="Second" month="2014-07">
                <Content rules="fixture-rules-later" cards="fixture-trail-later" collection="starter"
                  economy="economy" heroes="heroes" opponents="opponents"><Adventure id="fixture-adventure"/></Content>
                <Adventure id="fixture-adventure" title="The Crag">
                  <Encounter scenario="42" version="1" board="1" hero="fixture_trail_boss" power="fixture_trail_power">
                    <Card id="fixture_trail_amber" count="2"/><Card id="fixture_trail_birch" count="2"/>
                    <Card id="fixture_trail_clay" count="1"/><Reward id="{Reward}" count="2"/>
                  </Encounter>
                </Adventure>
              </Era>
              <Era id="goblins-vs-gnomes" title="Third" month="2014-12">
                <Content rules="fixture-rules-later" cards="fixture-trail-later" collection="starter"
                  economy="economy" heroes="heroes" opponents="opponents"/>
              </Era>
            </CampaignEras>
            """);
        var catalog = CampaignEraCatalog.Read(eraData);
        var classic = Rules(catalog.Eras[0], later: false);
        var naxx = Rules(catalog.Eras[1], later: true);
        var future = Rules(catalog.Eras[2], later: true);
        CheckCosmeticPurchases(Rules(catalog.Eras[0], later: false, startingGold: 2500));
        var encounter = naxx.Encounters.Single();
        var run = new CampaignRun(classic, 569, catalog);
        var deck = run.DefaultDeck(Hero).Cards;
        run.BuyPack();
        run.Craft("fixture_trail_amber");

        var legacy = Save(run);
        legacy.SetAttributeValue("schemaVersion", "1");
        legacy.Element("Ladder")!.Remove();
        legacy.Element("LegendEras")!.Remove();
        legacy.Element("AdventureWins")!.Remove();
        legacy.Element("PackOdds")!.Remove();
        legacy.Element("Missions")!.Remove();
        legacy.Element("Roadmaps")!.Remove();
        legacy.Element("NewCards")!.Remove();
        legacy.Element("Packs")!.Elements().Single().RemoveAttributes();
        run = Reload(classic, catalog, legacy);
        Check(run.RankLabel == "Bronze 10" && run.UnopenedPacks == 1 && run.Gold == 900 && run.Dust == 60 &&
            run.Collection["fixture_trail_amber"] == 3, "schema 1 loads with a new ladder and intact resources");
        Check(!run.CanAdvanceTo(naxx), "Legend is required to unlock the immediate next era");
        Reject<InvalidOperationException>(() => run.AdvanceTo(naxx), "transition before Legend");
        Reject<InvalidOperationException>(() => run.StartAdventure(Hero, deck, encounter, 89), "encounter in a different era");
        CheckMatchCurrency(classic, catalog, deck);

        var match = run.StartMatch(Hero, deck, "fixture-opponent", 200);
        match.Turn = 19;
        Finish(match, won: true);
        var beforeRankedCommit = run.RankLabel;
        Reject<IOException>(() => run.SettleMatch(_ => throw new IOException()), "ranked save failure");
        Check(run.Gold == 900 && run.Dust == 60 && run.RankLabel == beforeRankedCommit,
            "failed ranked commit restores both currencies and ladder");
        var paid = run.SettleMatchWithReward();
        Check(paid.Gold == 150 && paid.Dust == 100 && run.Gold == 1050 && run.Dust == 160 && run.RankLabel != beforeRankedCommit,
            "retry settles both currencies and the ranked result once");
        for (int i = 0; i < 80 && run.RankLabel != "Legend"; i++)
        {
            Finish(run.StartMatch(Hero, deck, "fixture-opponent", 201 + i), won: true);
            run.SettleMatch();
        }
        Check(run.RankLabel == "Legend", "ordinary ranked results can climb to Legend");
        match = run.StartMatch(Hero, deck, "fixture-opponent", 300);
        Check(!run.CanAdvanceTo(naxx), "a running ranked match pins the current rules");
        Finish(match, won: false);
        Check(run.SettleMatch() == 0 && run.RankLabel == "Legend", "Legend survives a loss");
        run.BuyCosmetic(CampaignCosmeticKind.CardBack, 2);

        var beforeAdvance = Save(run);
        run = Reload(classic, catalog, beforeAdvance);
        Check(run.CanAdvanceTo(naxx) && !run.CanAdvanceTo(future), "restart keeps the unlock for the immediate next era");
        Reject<IOException>(() => run.AdvanceTo(naxx, _ => throw new IOException()), "era transition save failure");
        Check(run.CanAdvanceTo(naxx) && XNode.DeepEquals(beforeAdvance, Save(run)), "failed transition retains the old era and ladder");

        XElement persisted = null;
        run.AdvanceTo(naxx, next => persisted = Save(next));
        Reject<InvalidDataException>(() => Reload(classic, catalog, persisted), "new save opened with Classic rules");
        Reject<InvalidDataException>(() => Reload(naxx, catalog, persisted), "missing historical pack rules");
        run = Reload(naxx, catalog, persisted, classic);
        Check(run.RankLabel == "Bronze 10" && run.Rules == naxx && !run.CanAdvanceTo(future), "reload opens the new era with a fresh ladder");
        Check(run.OwnsCosmetic(CampaignCosmeticKind.CardBack, 2), "purchased cosmetics survive era advancement and reload");
        Check(persisted.Element("LegendEras")!.Elements().Single().Attribute("id")!.Value == classic.EraId,
            "the previous Legend milestone survives activation");
        foreach (string attribute in new[] { "seed", "gold", "dust", "packSequence" })
            Check((string)beforeAdvance.Attribute(attribute) == (string)persisted.Attribute(attribute),
                "era transition preserves " + attribute);
        Check(XNode.DeepEquals(beforeAdvance.Element("Collection"), persisted.Element("Collection")) &&
            XNode.DeepEquals(beforeAdvance.Element("Packs"), persisted.Element("Packs")), "era transition preserves collection and sealed draws");
        foreach (Action<XElement> corrupt in new Action<XElement>[]
        {
            pack => pack.Elements().Last().Remove(),
            pack => pack.Elements().First().SetAttributeValue("id", Reward),
            pack => pack.SetAttributeValue("rulesHash", "changed"),
            pack => pack.SetAttributeValue("era", future.EraId)
        })
        {
            var invalid = new XElement(persisted);
            corrupt(invalid.Element("Packs")!.Elements().Single());
            Reject<InvalidDataException>(() => Reload(naxx, catalog, invalid, classic), "tampered sealed pack");
        }
        run.ValidateDeck(Hero, deck);
        Check(run.OpenPack().SequenceEqual(Enumerable.Repeat("fixture_trail_amber", 5)), "old pack retains its original contents and size");
        run.BuyPack();
        Check((string)Save(run).Attribute("packSequence") == "2" &&
            run.OpenPack().SequenceEqual(Enumerable.Repeat("fixture_trail_birch", 3)), "next pack uses the new rules and continues the purchase sequence");
        Reject<InvalidOperationException>(() => run.AdvanceTo(naxx), "second activation of the same era");
        Reject<InvalidOperationException>(() => run.AdvanceTo(classic), "return to a completed era");

        var beforeAdventure = Save(run);
        match = run.StartAdventure(Hero, deck, encounter, 320);
        Check(match.CampaignCards == naxx.Cards && match.Player2.Hero.Card.Id == "fixture_trail_boss" &&
            match.Player2.Hero.HeroPower.Card.Id == "fixture_trail_power", "adventure pins the active era and starts with its authored boss");
        Finish(match, won: false);
        var reward = run.SettleMatchWithReward();
        Check(reward.Gold == 0 && reward.CardId == null && !run.HasWonAdventure(encounter) &&
            XNode.DeepEquals(beforeAdventure, Save(run)), "adventure loss grants nothing and leaves the ladder unchanged");

        Finish(run.StartAdventure(Hero, deck, encounter, 321), won: true);
        Reject<IOException>(() => run.SettleMatchWithReward(_ => throw new IOException()), "adventure save failure");
        Check(!run.HasWonAdventure(encounter) && !run.Collection.ContainsKey(Reward), "failed adventure commit rolls back both reward and victory");
        reward = run.SettleMatchWithReward(next => persisted = Save(next));
        Check(reward.Gold == 0 && reward.CardId == Reward && reward.Copies == 2, "first victory grants both copies exactly once");
        Reject<InvalidOperationException>(() => run.SettleMatchWithReward(), "processed adventure result");
        run = Reload(naxx, catalog, persisted);
        Check(run.HasWonAdventure(encounter) && run.Collection[Reward] == 2 &&
            XNode.DeepEquals(beforeAdventure.Element("Ladder"), persisted.Element("Ladder")), "first victory and copies survive reload without moving the ladder");
        Finish(run.StartAdventure(Hero, deck, encounter, 322), won: true);
        reward = run.SettleMatchWithReward();
        Check(reward.CardId == null && reward.Copies == 0 && XNode.DeepEquals(persisted, Save(run)), "replaying a victory gives no duplicate reward");
    }

    private static void CheckAdventureModes()
    {
        string Encounter(int id, string mode = "normal", string reward = "")
        {
            string hero = mode == "class" ? $"playerHero='{Hero}'" : "";
            string provided = mode == "class" ? $"<PlayerCard id='{Reward}' count='5'/>" : "";
            return $"<Encounter scenario='{id}' version='1' board='1' hero='fixture_trail_boss' power='fixture_trail_power' mode='{mode}' {hero}>" +
                $"<Card id='fixture_trail_amber' count='5'/>{provided}{reward}</Encounter>";
        }
        using var eraData = Xml($"""
            <CampaignEras schemaVersion="1"><Era id="classic-2014" title="Fixture" month="2014-06">
              <Content rules="modes" cards="modes" heroes="heroes" collection="starter" economy="economy" opponents="opponents">
                <Adventure id="trail"/></Content>
              <Adventure id="trail" title="Trail" heroicCardBack="21" goldenRewards="true">
                <Wing title="First" gold="700">{Encounter(10)}{Encounter(11)}{Encounter(13,"heroic")}{Encounter(14,"heroic")}
                  {Encounter(15,"class",$"<Reward id='{Reward}' count='2'/>")}</Wing>
                <Wing title="Second" gold="700">{Encounter(20)}{Encounter(23,"heroic")}</Wing>
              </Adventure></Era></CampaignEras>
            """);
        var catalog = CampaignEraCatalog.Read(eraData);
        var rules = Rules(catalog.Eras[0], true, startingGold: 1400);
        var run = new CampaignRun(rules, 150, catalog);
        var encounters = rules.Encounters.ToDictionary(e => e.ScenarioId);
        var deck = run.DefaultDeck(Hero).Cards;
        CampaignMatchReward Win(int id)
        {
            Finish(run.StartAdventure(Hero, deck, encounters[id], id), true);
            return run.SettleMatchWithReward();
        }
        bool Open(int id) => run.IsAdventureUnlocked(encounters[id]);

        Check(!Open(10) && !run.CanBuyWing(encounters[20]), "buy the first wing before the second");
        Reject<IOException>(() => run.BuyWing(encounters[10], _ => throw new IOException()), "rollback failed wing purchase");
        Check(run.Gold == 1400 && !Open(10), "purchase restores gold and locks together");
        run.BuyWing(encounters[10]);
        Reject<InvalidOperationException>(() => run.BuyWing(encounters[10]), "no duplicate charge");
        Check(run.CanBuyWing(encounters[20]), "purchase order is independent of boss wins");
        run.BuyWing(encounters[20]);
        run = Reload(rules, catalog, Save(run));
        Check(run.Gold == 0 && Open(10) && Open(20) && !Open(11) && !Open(13) && !Open(15), "bought wings persist");
        Win(10);
        Check(Open(11) && !Open(15), "early win only unlocks the next normal boss");
        Win(11);
        Check(Open(13) && Open(14) && Open(15) && !Open(23), "all side modes open together in their wing");
        var challenge = run.StartAdventure(null, null, encounters[15], 42);
        Check(challenge.Player1.Hero.Card.Id == Hero && challenge.Player1.HandZone.Concat(challenge.Player1.DeckZone)
            .Count(e => e.Card.Id == Reward) == 5 && !run.Collection.ContainsKey(Reward), "fixed class deck is loaned");
        Finish(challenge, true);
        Check(run.SettleMatchWithReward().Copies == 2 && !run.TryGetCraftCost(Reward, out _) &&
            run.TryGetCraftCost(Reward, out int cost, true) && cost == 400, "normal award unlocks gold crafting");
        Win(20);
        Win(23);
        Win(14);
        run = Reload(rules, catalog, Save(run));
        Check(!run.OwnsCosmetic(CampaignCosmeticKind.CardBack, 21), "out-of-order heroic wins persist independently");
        Reject<InvalidOperationException>(() => run.BuyCosmetic(CampaignCosmeticKind.CardBack, 21), "heroic reward is exclusive");
        Finish(run.StartAdventure(Hero, deck, encounters[13], 13), true);
        Reject<IOException>(() => run.SettleMatchWithReward(_ => throw new IOException()), "rollback heroic reward");
        Check(!run.HasWonAdventure(encounters[13]) && !run.OwnsCosmetic(CampaignCosmeticKind.CardBack, 21), "rollback includes the card back");
        Check(run.SettleMatchWithReward().CardBackId == 21 && Win(13).CardBackId == 0, "last heroic grants the card back once");
        var invalid = Save(run);
        invalid.Element("AdventureWings")!.Elements().First().Remove();
        Reject<InvalidDataException>(() => Reload(rules, catalog, invalid), "purchased wings cannot skip a prerequisite");
        Console.WriteLine("Adventure wings, independent modes, loaned decks, golden rewards and heroic card back passed.");
    }

    private static void CheckCosmeticPurchases(CampaignRules rules)
    {
        string folder = Path.Combine(Path.GetTempPath(), "hs-campaign-cosmetics-" + Guid.NewGuid().ToString("N"));
        try
        {
            string id;
            using (var profile = NativeCampaignProfile.Create(folder, rules, "Cosmetics fixture", 569))
            {
                id = profile.Id;
                profile.BuyCosmetic(CampaignCosmeticKind.CardBack, 2);
                Check(profile.Gold == 2000 && profile.OwnsCosmetic(CampaignCosmeticKind.CardBack, 2) &&
                    !profile.OwnsCosmetic(CampaignCosmeticKind.Coin, 2), "a card back costs 500 gold and leaves the coin with that ID locked");
                profile.BuyCosmetic(CampaignCosmeticKind.Coin, 2);
                Check(profile.Gold == 1000 && profile.OwnsCosmetic(CampaignCosmeticKind.Coin, 2), "a coin costs 1000 gold");
                Reject<InvalidOperationException>(() => profile.BuyCosmetic(CampaignCosmeticKind.Coin, 2), "duplicate coin with enough gold");
                Check(profile.Gold == 1000, "a repeat purchase leaves the balance intact");
                profile.BuyCosmetic(CampaignCosmeticKind.CardBack, 3);
                Reject<InvalidOperationException>(() => profile.BuyCosmetic(CampaignCosmeticKind.Coin, 3), "unaffordable coin");
            }
            using var reopened = NativeCampaignProfile.Open(folder, rules, id);
            Check(reopened.Gold == 500 &&
                reopened.OwnedCosmetics(CampaignCosmeticKind.CardBack).OrderBy(back => back).SequenceEqual(new[] { 2, 3 }) &&
                reopened.OwnedCosmetics(CampaignCosmeticKind.Coin).SequenceEqual(new[] { 2 }),
                "reloading the profile preserves paid ownership and the balance after refused purchases");
            Console.WriteLine("PASS campaign cosmetic purchases and profile reload");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    private enum ClientBooster { FIRST = 12, SECOND = 42 }

    private static void CheckPackCapabilities()
    {
        const string content = """
            <Content rules="fixture-market" cards="fixture-market-cards" collection="starter" economy="economy"
                     heroes="heroes" opponents="opponents" classicMissions="true">
              <Pack offer="first" clientBooster="FIRST" />
              <Pack offer="second" clientBooster="SECOND" reward="true" />
              <MetaDeck id="fixture-opponent" />
            </Content>
            """;
        const string later = """
            <Content rules="fixture-later" cards="fixture-later-cards" collection="starter" economy="economy"
                     heroes="heroes" opponents="opponents">
              <Pack offer="first" clientBooster="SECOND" />
              <Pack offer="second" clientBooster="FIRST" reward="true" />
            </Content>
            """;
        CampaignEraCatalog Catalog(string first)
        {
            using var xml = Xml($"""
                <CampaignEras schemaVersion="1">
                  <Era id="classic-2014" title="Market" month="2014-06">{first}</Era>
                  <Era id="fixture-next" title="Next market" month="2014-07">{later}</Era>
                </CampaignEras>
                """);
            return CampaignEraCatalog.Read(xml);
        }
        var catalog = Catalog(content);
        var rules = Rules(catalog.Eras[0], false, twoOffers: true);
        var next = Rules(catalog.Eras[1], true, twoOffers: true);
        var run = new CampaignRun(rules, 140, catalog);
        Check(run.HasMissions && run.Missions.Any(p => p.Mission.Key == "SecondDeck") &&
            run.Missions.All(p => p.Mission.Group != CampaignMissionGroup.Arena) && rules.MetaDecks.Single().Id == "fixture-opponent",
            "content enables missions and one shop deck, without enabling Arena");
        var deck = run.DefaultDeck();
        for (int seed = 0; seed < 80 && !run.CanAdvanceTo(next); seed++)
        {
            Finish(run.StartMatch(deck.HeroId, deck.Cards, "fixture-opponent", seed), won: true);
            run.SettleMatch();
        }
        run.BuyPack("first");
        run.ClaimRoadmapReward(rules, 0);
        Check(rules.RewardPack == rules.PackOffers[1] && run.SealedPacks[1].OfferId == "second" &&
            NativeCampaignKey.Resolve<ClientBooster>(rules.RewardPack.ClientBooster) == ClientBooster.SECOND,
            "the reward and the second shop offer share a native booster");
        run.AdvanceTo(next);
        run = Reload(next, catalog, Save(run), rules);
        Check(!run.HasMissions && run.SealedBoosters.SequenceEqual(new[] { "FIRST", "SECOND" }) &&
            next.RewardPack.ClientBooster == "FIRST", "pack skins come from the originating offer after advance and restart");
        Check(run.OpenBooster("SECOND").Single() == "fixture_trail_birch" &&
            run.SealedPacks.Single().OfferId == "first", "the tray opens the chosen reward stack");

        string folder = Path.Combine(Path.GetTempPath(), "campaign-mass-packs-" + Guid.NewGuid().ToString("N"));
        try
        {
            string id;
            int owned;
            using (var profile = NativeCampaignProfile.Create(folder, rules, "Mass pack fixture", 140))
            {
                id = profile.Id;
                profile.BuyPack("second", 2);
                profile.BuyPack("first");
                profile.BuyPack("second", 3);
                owned = profile.Collection["fixture_trail_birch"];
                Reject<InvalidOperationException>(() => profile.OpenBoosters("SECOND", 6), "a batch cannot spend packs from another stack");
                Check(profile.UnopenedPacks == 6 && profile.Collection["fixture_trail_birch"] == owned,
                    "a rejected batch spends no packs and grants no cards");
                Check(profile.OpenBoosters("SECOND", 5).SequenceEqual(Enumerable.Repeat("fixture_trail_birch", 5)) &&
                    profile.SealedBoosters.SequenceEqual(new[] { "FIRST" }), "the batch grants every card from the selected stack");
            }
            using var reopened = NativeCampaignProfile.Open(folder, rules, id);
            Check(reopened.Collection["fixture_trail_birch"] == owned + 5 && reopened.SealedBoosters.SequenceEqual(new[] { "FIRST" }),
                "the whole batch and the untouched stack survive profile reload");
            Check(reopened.OpenBoosters("FIRST", 1).Single() == "fixture_trail_amber", "a single pack can still be opened after a batch");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }

        Reject<InvalidOperationException>(() => NativeCampaignKey.Resolve<ClientBooster>("missing"), "unknown booster skin");
        Reject<InvalidDataException>(() => Rules(Catalog(content.Replace("offer=\"second\"", "offer=\"missing\"")).Eras[0],
            false, twoOffers: true), "reward references a missing offer");
        Reject<InvalidDataException>(() => Rules(Catalog(content.Replace("id=\"fixture-opponent\"", "id=\"missing\"")).Eras[0],
            false, twoOffers: true), "shop recipe references a missing opponent");
    }

    private static CampaignRules Rules(CampaignEra era, bool later, int startingGold = 1000, bool twoOffers = false)
    {
        using var cardsData = Xml($$"""
            {"schemaVersion":1,"meta":"{{era.Content.CardPoolId}}","coin":"fixture_trail_coin","cards":[
              {"id":"{{Hero}}","dbf":95001,"name":"Scout","tags":[[202,3],[199,4],[45,30],[380,95002]]},
              {"id":"fixture_trail_power","dbf":95002,"name":"Watch","tags":[[202,10],[199,4],[48,2],[2,1]],"effect":"temporary-mana"},
              {"id":"fixture_trail_coin","dbf":95003,"name":"Voucher","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
              {"id":"fixture_trail_amber","dbf":95004,"name":"Amber","tags":[[202,4],[199,12],[321,1],[48,1],[47,2],[45,2],[183,1]]},
              {"id":"fixture_trail_birch","dbf":95005,"name":"Birch","tags":[[202,4],[199,12],[321,1],[48,2],[47,2],[45,2],[183,1]]},
              {"id":"fixture_trail_clay","dbf":95006,"name":"Clay","tags":[[202,4],[199,12],[321,1],[48,3],[47,2],[45,2],[183,1]]},
              {"id":"fixture_trail_boss","dbf":95007,"name":"Warden","tags":[[202,3],[199,4],[45,30],[380,95002]]},
              {"id":"{{Reward}}","dbf":95008,"name":"Thistle","tags":[[202,4],[199,12],[321,1],[48,2],[47,2],[45,2],[183,1],[203,1]]}
            ]}
            """);
        var cards = CampaignCardCatalog.Read(era.Content.CardPoolId, cardsData);
        const string deck = """
            <Card id="fixture_trail_amber" count="2"/><Card id="fixture_trail_birch" count="2"/>
            <Card id="fixture_trail_clay" count="1"/>
            """;
        string packs = twoOffers
            ? """
              <Pack id="first" name="First" gold="50" size="1"><Card id="fixture_trail_amber"/></Pack>
              <Pack id="second" name="Second" gold="100" size="1"><Card id="fixture_trail_birch"/></Pack>
              """
            : $"""<Pack gold="100" size="{(later ? 3 : 5)}"><Card id="{(later ? "fixture_trail_birch" : "fixture_trail_amber")}"/></Pack>""";
        using var rulesData = Xml($"""
            <CampaignRules schemaVersion="1" id="{era.Content.RulesId}" deckSize="5">
              <Heroes id="heroes"><Hero id="{Hero}"/></Heroes>
              <Collection id="starter">{deck}</Collection>
              <Economy id="economy" startingGold="{startingGold}" startingDust="100" winGold="10">
                {packs}
                <Craft id="fixture_trail_amber" dust="40" refund="5"/>
              </Economy>
              <Opponents id="opponents"><Opponent id="fixture-opponent" name="Scout" hero="{Hero}">{deck}</Opponent></Opponents>
            </CampaignRules>
            """);
        return CampaignRules.Read(era, cards, rulesData);
    }

    private static MemoryStream Xml(string contents) => new(Encoding.UTF8.GetBytes(contents));

    private static XElement Save(CampaignRun run)
    {
        using var stream = new MemoryStream();
        run.Write(stream);
        stream.Position = 0;
        return XElement.Load(stream);
    }

    private static CampaignRun Reload(CampaignRules rules, CampaignEraCatalog catalog, XElement save, CampaignRules previous = null)
    {
        using var stream = Xml(save.ToString(SaveOptions.DisableFormatting));
        return CampaignRun.Read(rules, stream, catalog, era => era == previous?.EraId ? previous : null);
    }

    private static void CheckMatchCurrency(CampaignRules rules, CampaignEraCatalog catalog, IReadOnlyDictionary<string, int> deck)
    {
        var run = new CampaignRun(rules, 569, catalog);
        foreach (var (turn, gold, dust) in new[] { (1, 42, 28), (7, 78, 52), (8, 78, 52), (20, 150, 100),
            (21, 159, 106), (40, 240, 160), (41, 246, 164), (59, 300, 200), (72, 300, 200) })
        {
            var game = run.StartMatch(Hero, deck, "fixture-opponent", 190);
            game.Turn = turn;
            if (turn == 7) game.Player2.Hero.Fatigue = 5;
            Finish(game, won: true);
            var reward = run.SettleMatchWithReward();
            Check(reward.Gold == gold && reward.Dust == dust && reward.Cards.Count == 0, "currency curve at turn " + turn);
        }

        foreach (var outcome in new[] { PlayState.LOST, PlayState.TIED, PlayState.CONCEDED })
        {
            var game = run.StartMatch(Hero, deck, "fixture-opponent", 191);
            if (game.CurrentPlayer != game.Player1)
                Check(game.Process(EndTurnTask.Any(game.Player2)), "opponent passes in the currency fixture");
            for (int i = 0; i < 2; i++)
            {
                game.Player1.BaseMana = 2;
                Check(game.Process(HeroPowerTask.Any(game.Player1)), "an active turn counts toward the reward");
                if (i == 0)
                    Check(game.Process(EndTurnTask.Any(game.Player1)) && game.Process(EndTurnTask.Any(game.Player2)),
                        "advance to another active turn");
            }
            game.Turn = 21;
            if (outcome == PlayState.CONCEDED) Finish(game, won: false);
            else
            {
                game.Player1.PlayState = outcome == PlayState.LOST ? PlayState.LOSING : PlayState.TIED;
                game.NextStep = Step.FINAL_WRAPUP;
                Check(game.State == State.COMPLETE && game.Player1.PlayState == outcome, "played match is terminal");
            }
            var reward = run.SettleMatchWithReward();
            Check(outcome == PlayState.CONCEDED ? reward.Gold == 0 && reward.Dust == 0 : reward.Gold == 80 && reward.Dust == 53,
                "completed loss or draw pays half and surrender pays zero");
        }
        var interrupted = run.StartMatch(Hero, deck, "fixture-opponent", 192);
        int beforeGold = run.Gold, beforeDust = run.Dust;
        run.CancelMatch(interrupted);
        Check(run.Gold == beforeGold && run.Dust == beforeDust, "interruption pays no currencies");
    }

    private static void Finish(Game game, bool won) => Check(game.Process(ConcedeTask.Any(won ? game.Player2 : game.Player1)) &&
        game.State == State.COMPLETE && game.Player1.PlayState == (won ? PlayState.WON : PlayState.LOST), "game reaches the requested outcome");

    private static void Reject<T>(Action attempt, string name) where T : Exception
    {
        try { attempt(); }
        catch (T) { return; }
        throw new InvalidOperationException("Accepted " + name);
    }

    private static void Check(bool condition, string name)
    {
        if (!condition) throw new InvalidOperationException(name);
    }
}
