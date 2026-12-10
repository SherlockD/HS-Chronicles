using System.Text;
using SabberStoneCore.Campaigns;

internal static class CampaignPackageProof
{
    internal static void Run()
    {
        CheckPackagedUpdate();
        var eras = new List<string> { "classic-2014", "curse-of-naxxramas", "goblins-vs-gnomes" };
        var resources = new List<string>
        {
            "PlayErrors.xml", "CampaignEras.xml", "Facts.curse-of-naxxramas.encounters.json"
        };
#if CAMPAIGN_PREVIEW
        eras.Add("blackrock-mountain");
        resources.Add("Facts.blackrock-mountain.encounters.json");
#endif
        foreach (var era in eras)
        {
            resources.Add("CampaignContent." + era + ".xml");
            resources.Add("CampaignRules." + era + "-local.xml");
            resources.Add("Facts." + era + ".json");
            resources.Add("CampaignStats." + era + "-stats.xml");
            if (era != "blackrock-mountain") resources.Add("CampaignLadder." + era + ".xml");
        }

        const string prefix = "SabberStoneCore.Resources.";
        // These two independent engine inputs are optional in a public checkout.
        var actual = typeof(CampaignRules).Assembly.GetManifestResourceNames().Except(new[]
            { prefix + "OfflinePoolCatalog.xml", prefix + "LegacyGenerationV1.xml" });
        CheckSet("embedded engine resources", resources.Select(name => prefix + name), actual);
        var catalog = CampaignEraCatalog.Installed;
        CheckSet("declared playable eras", eras, catalog.Eras.Where(era => era.Content != null).Select(era => era.Id));
        CheckSet("installed campaign rules", eras, catalog.Eras.Where(CampaignRules.IsInstalled).Select(era => era.Id));
    }

    private static void CheckPackagedUpdate()
    {
        const string timeline = "<CampaignEras schemaVersion='1'><Era id='classic-2014' title='Test' month='2014-06'/></CampaignEras>";
        const string content = "<Content rules='v1' cards='cards' heroes='heroes' collection='starter' economy='shop' opponents='opponents'/>";
        string package = $"<EraContent>{content}<Update id='balance' month='2014-07'>{content.Replace("v1", "v2")}</Update></EraContent>";
        using var release = new MemoryStream(Encoding.UTF8.GetBytes(timeline));
        using var preview = new MemoryStream(Encoding.UTF8.GetBytes(timeline));
        var empty = CampaignEraCatalog.Read(release, id => null).Eras.Single();
        var staged = CampaignEraCatalog.Read(preview, id => new MemoryStream(Encoding.UTF8.GetBytes(package))).Eras.Single();
        if (empty.Content != null || empty.Updates.Count != 0 || staged.Content.RulesId != "v1" ||
            staged.Updates.Single().Content.RulesId != "v2")
            throw new InvalidDataException("The selected package must supply the era and its rule revisions together.");
    }

    private static void CheckSet(string label, IEnumerable<string> expected, IEnumerable<string> actual)
    {
        var missing = expected.Except(actual).OrderBy(name => name).ToArray();
        var unexpected = actual.Except(expected).OrderBy(name => name).ToArray();
        if (missing.Length != 0 || unexpected.Length != 0)
            throw new InvalidDataException($"Incorrect {label}. Missing [{string.Join(", ", missing)}], unexpected [{string.Join(", ", unexpected)}].");
    }
}
