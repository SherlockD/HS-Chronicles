using System.Xml.Linq;
using SabberStoneCore.Campaigns;

internal static class CampaignRevisionProof
{
    internal static void Run()
    {
        const string eraId = CampaignEraCatalog.FirstEraId;
        const string publishedHash = "chOuXRhRyMHkDZxKIXXE/WmrzdIT5fBMLT5J2CExU58=";
        var assets = new Dictionary<string, int>();
        var old = CampaignRules.Load(CampaignEraCatalog.Installed.Find(eraId), (id, _) =>
            assets.TryGetValue(id, out int asset) ? asset : assets[id] = assets.Count + 1);
        var run = new CampaignRun(old, 37);
        run.GrantArenaReward(1000, 0, 1);
        run.BuyPack();
        var saved = Save(run);
        saved.SetAttributeValue("rulesHash", publishedHash);
        foreach (var pack in saved.Element("Packs")!.Elements("Pack"))
            pack.SetAttributeValue("rulesHash", publishedHash);
        var originalPacks = saved.Element("Packs")!.Elements("Pack")
            .Select(pack => pack.Elements("Card").Select(card => (string)card.Attribute("id")).ToArray()).ToArray();

        var xml = Resource("CampaignRules." + old.RulesId);
        xml.Element("Economy")!.Element("Pack")!.SetAttributeValue("gold", 101);
        using var updatedPrice = StreamOf(xml);
        var sameRevision = CampaignRules.Read(CampaignEraCatalog.Installed.Find(eraId), old.Cards, updatedPrice);
        Check(Reload(sameRevision, saved).Gold == run.Gold, "a price-only edit reopens a published profile");
        xml.Element("Opponents")!.Elements("Opponent").First().SetAttributeValue("name", "Adjusted opponent");
        xml.Element("Economy")!.SetAttributeValue("startingGold", 125);
        xml.Element("Economy")!.Elements("Craft").First().SetAttributeValue("dust", 2000);

        var content = Resource("CampaignContent." + eraId);
        var updatedContent = new XElement(content);
        updatedContent.SetAttributeValue("rules", "classic-balance-two");
        using var eraFile = StreamOf(new XElement("CampaignEras", new XAttribute("schemaVersion", 1),
            new XElement("Era", new XAttribute("id", eraId), new XAttribute("title", "Classic"), new XAttribute("month", "2014-03"),
                content, new XElement("Update", new XAttribute("id", "balance-two"), new XAttribute("month", "2014-04"), updatedContent))));
        var era = CampaignEraCatalog.Read(eraFile).Find(eraId);
        xml.SetAttributeValue("id", "classic-balance-two");
        CampaignRules ReadRevision()
        {
            using var stream = StreamOf(xml);
            return CampaignRules.Read(era, old.Cards, stream, id => id == old.RulesId ? old : null);
        }
        var updated = ReadRevision();
        var migrated = Reload(updated, saved);
        var rewritten = Save(migrated);
        Check((string)rewritten.Attribute("rules") == updated.RulesId &&
            rewritten.Element("Packs")!.Elements().All(pack => (string)pack.Attribute("rules") == old.RulesId),
            "new profile revision preserves each sealed pack's original revision");
        var reopened = Reload(updated, rewritten);
        Check(XNode.DeepEquals(rewritten, Save(reopened)), "reopening the migrated profile is idempotent");
        reopened.BuyPack();
        Check(reopened.Gold == run.Gold - 101, "a new purchase uses the updated price");
        foreach (var expected in originalPacks)
            Check(reopened.OpenPack().SequenceEqual(expected), "pre-update purchase keeps every original draw");
        var corrupt = new XElement(rewritten);
        corrupt.Element("Packs")!.Elements().First().SetAttributeValue("rulesHash", "unknown-revision");
        Reject(() => Reload(updated, corrupt), "unknown sealed-pack revision");
        corrupt = new XElement(saved);
        corrupt.SetAttributeValue("rulesHash", "unknown-revision");
        Reject(() => Reload(updated, corrupt), "unknown profile revision");
        xml.Element("Economy")!.Element("Pack")!.Elements("Card").Last().Remove();
        Reject(() => Reload(ReadRevision(), saved), "a changed pack pool needs an explicit migration");
        Console.WriteLine("PASS campaign rules revisions, legacy profile migration and sealed packs");
    }

    private static XElement Resource(string name)
    {
        using var stream = typeof(CampaignRules).Assembly.GetManifestResourceStream("SabberStoneCore.Resources." + name + ".xml");
        return XElement.Load(stream ?? throw new InvalidDataException("Missing " + name));
    }

    private static CampaignRun Reload(CampaignRules rules, XElement xml)
    {
        using var stream = StreamOf(xml);
        return CampaignRun.Read(rules, stream);
    }

    private static MemoryStream StreamOf(XElement xml)
    {
        var stream = new MemoryStream();
        xml.Save(stream);
        stream.Position = 0;
        return stream;
    }

    private static XElement Save(CampaignRun run)
    {
        using var stream = new MemoryStream();
        run.Write(stream);
        stream.Position = 0;
        return XElement.Load(stream);
    }

    private static void Reject(Action action, string message)
    {
        try { action(); }
        catch (InvalidDataException) { return; }
        throw new Exception("Accepted " + message);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
