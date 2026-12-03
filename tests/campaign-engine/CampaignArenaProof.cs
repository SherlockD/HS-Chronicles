using SabberStoneCore.Actions;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineCard = SabberStoneCore.Model.Card;

internal static class CampaignArenaProof
{
    internal static void Run(CampaignRules classic, CampaignRules naxx)
    {
        string folder = Path.Combine(Path.GetTempPath(), "hs-classic-arena-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var initial = NativeCampaignProfile.Create(folder, classic, "Arena fixture", 49);
            string id = initial.Id;
            SabberStoneCore.Model.Game game = null;
            var service = new CampaignArenaService(initial, (profile, opponent, seed) =>
                game = profile.StartArenaMatch(opponent, "Draft bot", seed));
            Check(service.View().EntryCost == 0 && initial.Gold == 0, "the first Arena run is free");
            int balance = initial.Gold;
            var entry = service.Begin("draft");
            Check(entry.GoldBalance == balance - entry.EntryCost && entry.HeroOffers.Count == 3 &&
                entry.HeroOffers.All(classic.HeroIds.Contains) && service.Begin("draft").RunId == entry.RunId &&
                entry.EntryCost == 0 && initial.Gold == balance, "Classic heroes and a single free admission");
            var first = service.Choose(0, 0);
            Check(first.Offers.Count == 3 && first.Offers.All(card => classic.Cards.FromId(card).Rarity == Rarity.LEGENDARY),
                "Classic legendary offer");
            initial.Dispose();

            using var resumed = NativeCampaignProfile.Open(folder, classic, id);
            service = new CampaignArenaService(resumed, (profile, opponent, seed) =>
                game = profile.StartArenaMatch(opponent, "Draft bot", seed));
            Check(service.View().Offers.SequenceEqual(first.Offers), "reopening preserves the pending offer");
            for (int slot = 1; slot <= 30; slot++)
            {
                var view = service.View();
                Check(view.Slot == slot && view.Offers.Distinct().Count() == 3 && view.Offers.All(card =>
                    CardClassRules.IsAllowedInDeck(classic.Cards.FromId(card), classic.Cards.FromId(view.HeroCardId).Class)),
                    "every offer belongs to the selected class or is neutral");
                Check(service.Choose(slot, 0).Error == null, "draft a card");
            }
            Check(service.Choose(30, 0).Phase == ArenaPhase.Ready && service.View().Deck.Count == 30,
                "repeat pick keeps the completed deck");
            int rank = resumed.Ladder.StarIndex;
            int packs = resumed.UnopenedPacks;
            int paidBalance = resumed.Gold;
            for (int match = 0; match < 3; match++)
            {
                Check(service.StartMatch(out _) && game.Player2.Name == "Draft bot" &&
                    ReferenceEquals(game.Player2.Hero.Card, classic.Cards.FromId(game.Player2.Hero.Card.Id)), "Classic bot starts");
                Check(game.Process(ConcedeTask.Any(game.Player1)), "finish an Arena match");
                resumed.CompleteMatch(game);
            }
            var reward = service.View();
            Check(reward.Phase == ArenaPhase.RewardPending && reward.Losses == 3 && resumed.Ladder.StarIndex == rank &&
                resumed.Gold == paidBalance && resumed.UnopenedPacks == packs + 1 && resumed.Roadmap(classic.EraId).Scrolls == 0,
                "three losses grant one base pack without moving rank or counting unopened quests");
            Check(service.Retire().Reward.PackTypes.Single() == ArenaReward.ClassicPack && resumed.UnopenedPacks == packs + 1,
                "a repeat request does not pay again");
            Check(service.AcknowledgeReward(reward.RunId).Phase == ArenaPhase.None &&
                service.Begin("draft").Error != null && service.View().EntryCost == 150 && service.Begin("paid").Error != null,
                "an acknowledged free run cannot bypass a paid entry");
            for (int seed = 0; seed < 4; seed++)
            {
                var ranked = resumed.StartMatch(classic.OpponentIds[0], seed);
                Check(ranked.Process(ConcedeTask.Any(ranked.Player2)), "fund the paid run with campaign wins");
                resumed.CompleteMatch(ranked);
            }
            balance = resumed.Gold;
            Check(service.Begin("paid").Error == null && resumed.Gold == balance - 150, "the next run charges full price");
            for (int slot = 0; slot <= 30; slot++) Check(service.Choose(slot, 0).Error == null, "draft a second deck");
            packs = resumed.UnopenedPacks;
            int scrolls = resumed.Roadmap(classic.EraId).Scrolls;
            for (int match = 0; match < 12; match++)
            {
                Check(service.StartMatch(out _) && game.Process(ConcedeTask.Any(game.Player2)), "win an Arena match");
                resumed.CompleteMatch(game);
            }
            Check(resumed.UnopenedPacks == packs + 5 && resumed.Roadmap(classic.EraId).Scrolls == scrolls + 50 && resumed.Missions.Count(progress =>
                progress.Mission.Group == CampaignMissionGroup.Arena && progress.Completed) == 2 &&
                resumed.ActiveMissions.Any(progress => progress.Mission.Key == "ArenaSixTotal" && progress.Value == 0),
                "a twelve-win run grants five base packs and opens the next Arena quest for later games");
            Check(!CampaignArenaState.Supported(naxx), "Arena only appears in Classic");
            Console.WriteLine("PASS Classic Arena draft, reopen, campaign match and one-time reward");
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception("Classic Arena: " + message);
    }
}

// Global Standard dependencies must never be used by the Classic draft or its rewards.
internal static class LocalCardCatalog
{
    internal static IEnumerable<string> ActivePoolIds() => throw new InvalidOperationException("Unexpected Standard pool");
    internal static bool IsStandard(EngineCard card) => throw new InvalidOperationException("Unexpected Standard card");
}

internal static class FairPackRules
{
    internal const string Standard = "STANDARD";
    internal static IReadOnlyList<string> PackTypes => throw new InvalidOperationException("Unexpected Standard packs");
}

internal static class LocalDecks
{
    internal static CardClass HeroClass(string hero) => throw new InvalidOperationException("Unexpected Standard hero");
    internal static int[] RuneCounts(IEnumerable<EngineCard> deck) => throw new InvalidOperationException("Unexpected rune deck");
    internal static IReadOnlyList<string> FabledBundle(string id) => Array.Empty<string>();
    internal static bool IsFabledCompanion(string id) => false;
}

internal static class EmbeddedJson
{
    internal static object Read(Stream stream)
    {
        using var reader = new StreamReader(stream);
        return MiniJSON.Json.Deserialize(reader.ReadToEnd());
    }

    internal static MiniJSON.JsonNode Object(object value) => (MiniJSON.JsonNode)value;
    internal static MiniJSON.JsonList Array(object value) => (MiniJSON.JsonList)value;
    internal static string Text(MiniJSON.JsonNode row, string key) => (string)row[key];
    internal static int? Integer(MiniJSON.JsonNode row, string key) => checked((int)(long)row[key]);
}
