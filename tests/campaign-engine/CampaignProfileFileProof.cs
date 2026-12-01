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
        CampaignRules ResolveRules(string id) => id == classic.EraId ? classic : id == naxx.EraId ? naxx : null;

        string folder = Path.Combine(Path.GetTempPath(), "hs-campaign-profile-" + Guid.NewGuid().ToString("N"));
        try
        {
            using (var profile = NativeCampaignProfile.Create(folder, classic, "Fixture", 48))
            {
                profile.UseStarterDeck("HERO_01");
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
            string[] boughtCards = before.Element("CampaignRun").Element("Packs").Descendants("Card")
                .Select(card => (string)card.Attribute("id")).ToArray();
            using var advanced = NativeCampaignProfile.Open(folder, ResolveRules, id);
            Check(advanced.Rules == naxx && advanced.HeroId == "HERO_01" && advanced.RankLabel == "Bronze 10",
                "the same slot reopens with Naxxramas rules and a fresh rank");
            Check(advanced.OpenPack().SequenceEqual(boughtCards), "purchased Classic pack opens from the Naxxramas profile");
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
        Console.WriteLine("Campaign profile file checks passed.");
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
