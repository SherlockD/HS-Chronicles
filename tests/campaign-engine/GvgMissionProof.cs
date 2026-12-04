using System.Xml.Linq;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class GvgMissionProof
{
    internal static void Run()
    {
        var eras = CampaignEraCatalog.Installed;
        int nextAsset = 0;
        CampaignRules Load(string id) => CampaignRules.Load(eras.Find(id), (_, _) => ++nextAsset);
        var gvg = Load("goblins-vs-gnomes");
        var classic = Load("classic-2014");
        var naxx = Load("curse-of-naxxramas");
        foreach (var earlier in new[] { classic, naxx })
            Check(!new CampaignRun(earlier, 1, eras).Missions.Any(IsGvg), "objectives are scoped to GvG");

        var run = new CampaignRun(gvg, 7234, eras);
        Check(run.ActiveMissions().Where(IsGvg).Select(row => row.Mission.Target).SequenceEqual([6, 3, 1]),
            "the three GvG objectives appear among the active missions");
        Check(run.Roadmap(gvg.EraId).Rewards.Select(reward => reward.Scrolls)
            .SequenceEqual([20, 40, 80, 150, 250, 400, 600, 850, 1100, 1230, 1390]),
            "the old GvG thresholds precede the new reward");

        var legacy = Save(run);
        var missions = legacy.Element("Missions");
        missions.SetAttributeValue("retiredRewards", 3);
        missions.Add(run.Missions.Where(row => !IsGvg(row) && row.Mission.Key != "SecondDeck")
            .Select(row => new XElement("Progress", new XAttribute("id", row.Mission.Key), new XAttribute("value", row.Mission.Target))));
        legacy.Element("Roadmaps").Add(Track(classic.EraId, 4, 1), Track(naxx.EraId, 123, 1 << 9), Track(gvg.EraId, 123, 1023));
        CheckLegacyTrack(Reload(gvg, eras, legacy), gvg);
        legacy.SetAttributeValue("schemaVersion", "6");
        run = Reload(gvg, eras, legacy);
        CheckLegacyTrack(run, gvg);
        RejectClaim(run, gvg);

        var game = Start(run, 11);
        PlayCombo(game, "GVG_103");
        Check(game.Process(ConcedeTask.Any(game.Player1)), "the player concedes after performing the combo");
        Check(!run.SettleMatchWithReward().Missions.Any(IsGvg), "a conceded game awards no GvG progress");
        ExpectProgress(run, [0, 0, 0]);

        game = Start(run, 12);
        var player = game.Player1;
        PlayMinion(game, "EX1_556");
        var golem = player.BoardZone.Single();
        PlayMinion(game, "GVG_102");
        Check(game.Process(PlayCardTask.SpellTarget(player, CardInHand(game, "CS2_029"), golem)), "Fireball destroys the Mech");
        Check(game.HistoryFacts.Query.Summons().Any(summon => summon.ControllerId == player.Id && summon.FromPlayId == 0 &&
            summon.Races.Contains(Race.MECHANICAL)), "Harvest Golem summons a Mech through its deathrattle");
        EndTurn(game);
        PlayCombo(game, "GVG_103");
        EndTurn(game);
        PlaySparePart(game);
        player.PlayState = PlayState.LOSING;
        game.NextStep = Step.FINAL_WRAPUP;
        Check(game.State == State.COMPLETE && run.SettleMatchWithReward().Gold > 0, "two active turns qualify a ranked loss");
        ExpectProgress(run, [1, 1, 0]);
        Check(run.Roadmap(gvg.EraId).Scrolls == 1230, "the retired-mission excess stays capped at the old reward");

        run = Reload(gvg, eras, Save(run));
        ExpectProgress(run, [1, 1, 0]);
        game = Start(run, 13);
        PlayCombo(game, "GVG_103", "GVG_085");
        Win(run, game);
        ExpectProgress(run, [3, 2, 1]);
        Check(run.Roadmap(gvg.EraId).Scrolls == 1310, "the matching turn earns its objective scrolls once");
        RejectClaim(run, gvg);

        game = Start(run, 14);
        PlayCombo(game, "GVG_103", "GVG_085", "GVG_082");
        Win(run, game);
        ExpectProgress(run, [6, 3, 1]);
        var track = run.Roadmap(gvg.EraId);
        Check(track.Scrolls == 1390 && track.Rewards[10].Unlocked && track.Rewards[10].Packs == 3 &&
            !track.Rewards[10].Claimed, "completing the era objectives unlocks three GvG packs");
        run.ClaimRoadmapReward(gvg, 10);
        run = Reload(gvg, eras, Save(run));
        RejectClaim(run, gvg);
        Check(run.Roadmap(gvg.EraId).Rewards.All(reward => reward.Claimed) &&
            run.Roadmap(classic.EraId).Scrolls == 40 && run.Roadmap(classic.EraId).Rewards[0].Claimed &&
            run.Roadmap(naxx.EraId).Scrolls == 1230 && run.Roadmap(naxx.EraId).Rewards[9].Claimed,
            "all original claim bits and the new claim survive reopening alongside the earlier roads");
        Check(run.SealedPacks.SequenceEqual(Enumerable.Repeat((gvg.EraId, "gvg"), 3)), "only the new reward paid packs");
        while (run.UnopenedPacks > 0)
            Check(run.OpenPack().All(id => gvg.Cards.FromId(id).Set == CardSet.GVG), "reward cards use the GvG booster pool");
        Console.WriteLine("PASS GvG missions, ranked play evidence, old claim masks and reward packs");
    }

    private static void PlayCombo(Game game, params string[] mechs)
    {
        foreach (string mech in mechs) PlayMinion(game, mech);
        PlayMinion(game, "GVG_102");
        PlaySparePart(game);
    }

    private static void PlayMinion(Game game, string id) =>
        Check(game.Process(PlayCardTask.Minion(game.CurrentPlayer, CardInHand(game, id))), "play " + id);

    private static void PlaySparePart(Game game)
    {
        var player = game.CurrentPlayer;
        var part = player.HandZone.Single(card => card.Card.Type == CardType.SPELL && card.Card[GameTag.SPARE_PART] > 0);
        Check(game.Process(PlayCardTask.SpellTarget(player, part, player.BoardZone.First())), "play the generated Spare Part");
    }

    private static IPlayable CardInHand(Game game, string id) =>
        Entity.FromCard(game.CurrentPlayer, game.CampaignCards.FromId(id), zone: game.CurrentPlayer.HandZone);

    private static Game Start(CampaignRun run, int seed)
    {
        const string mage = "HERO_08";
        var game = run.StartRankedMatch(mage, run.DefaultDeck(mage).Cards, seed);
        if (game.CurrentPlayer == game.Player2) EndTurn(game);
        game.Player1.BaseMana = 10;
        return game;
    }

    private static void EndTurn(Game game)
    {
        Check(game.Process(EndTurnTask.Any(game.CurrentPlayer)), "advance to the next turn");
        game.CurrentPlayer.BaseMana = 10;
    }

    private static void Win(CampaignRun run, Game game)
    {
        Check(game.Process(ConcedeTask.Any(game.Player2)), "finish the ranked win");
        Check(run.SettleMatchWithReward().Gold > 0, "settle the win");
    }

    private static bool IsGvg(CampaignMissionProgress row) => row.Mission.Group == CampaignMissionGroup.Gvg;

    private static void ExpectProgress(CampaignRun run, int[] expected) =>
        Check(run.Missions.Where(IsGvg).Select(row => row.Value).SequenceEqual(expected), "GvG progress equals " + string.Join(", ", expected));

    private static void CheckLegacyTrack(CampaignRun run, CampaignRules gvg)
    {
        var track = run.Roadmap(gvg.EraId);
        Check(track.Scrolls == 1230 && track.Rewards.Take(10).All(reward => reward.Claimed) &&
            !track.Rewards[10].Unlocked && run.UnopenedPacks == 0, "the fully claimed old track reopens intact");
        ExpectProgress(run, [0, 0, 0]);
    }

    private static void RejectClaim(CampaignRun run, CampaignRules gvg)
    {
        try { run.ClaimRoadmapReward(gvg, 10); }
        catch (InvalidOperationException) { return; }
        throw new InvalidOperationException("GvG missions: accepted an unavailable reward");
    }

    private static XElement Track(string era, int scrolls, int claimed) => new("Era", new XAttribute("id", era),
        new XAttribute("scrolls", scrolls), new XAttribute("claimed", claimed));

    private static XElement Save(CampaignRun run)
    {
        using var data = new MemoryStream();
        run.Write(data);
        data.Position = 0;
        return XElement.Load(data);
    }

    private static CampaignRun Reload(CampaignRules gvg, CampaignEraCatalog eras, XElement save)
    {
        using var data = new MemoryStream();
        save.Save(data);
        data.Position = 0;
        return CampaignRun.Read(gvg, data, eras);
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("GvG missions: " + message);
    }
}
