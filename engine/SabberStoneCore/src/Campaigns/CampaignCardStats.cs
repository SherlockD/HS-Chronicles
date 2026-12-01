using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignCardStats
    {
        internal static byte[] ApplyEmbedded(CardFacts.Document facts)
        {
            string resource = "SabberStoneCore.Resources.CampaignStats." + facts.Meta + "-stats.xml";
            using (var stream = typeof(CampaignCardStats).Assembly.GetManifestResourceStream(resource))
            {
                if (stream == null) return Array.Empty<byte>();
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    buffer.Position = 0;
                    Apply(facts, buffer);
                    return buffer.ToArray();
                }
            }
        }

        private static void Apply(CardFacts.Document facts, Stream stream)
        {
            using (var reader = XmlReader.Create(stream, new XmlReaderSettings
            {
                DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 2 * 1024 * 1024
            }))
            {
                var root = XDocument.Load(reader).Root;
                if (root == null || root.Name != "CampaignStats" || (string)root.Attribute("schemaVersion") != "1" ||
                    (string)root.Attribute("catalog") != facts.Meta)
                    throw new InvalidDataException("Invalid campaign stats for " + facts.Meta);
                var rows = new Dictionary<string, XElement>(StringComparer.Ordinal);
                foreach (var row in root.Elements())
                {
                    if (row.Name != "Card" || row.HasElements || !rows.TryAdd(CampaignRules.Required(row, "id"), row))
                        throw new InvalidDataException("Invalid or repeated campaign stats row for " + facts.Meta);
                }
                foreach (var card in facts.Cards)
                {
                    var type = (CardType)(int)card.Tags.FirstOrDefault(tag => tag.GameTag == GameTag.CARDTYPE).TagValue;
                    if (type == CardType.ENCHANTMENT) continue;
                    if (!rows.TryGetValue(card.Id, out var row) || (string)row.Attribute("type") != type.ToString())
                        throw new InvalidDataException("Missing or mismatched historical stats for " + card.Id);
                    card.Tags = card.Tags.Where(tag => !IsStat(tag.GameTag)).Concat(ReadStats(row, type)).ToArray();
                }
            }
        }

        private static bool IsStat(GameTag tag) => tag == GameTag.COST || tag == GameTag.ATK ||
            tag == GameTag.HEALTH || tag == GameTag.DURABILITY || tag == GameTag.ARMOR;

        private static IEnumerable<Tag> ReadStats(XElement row, CardType type)
        {
            yield return new Tag(GameTag.COST, CampaignRules.Number(row, "cost", 0));
            if (type == CardType.HERO || type == CardType.MINION || type == CardType.WEAPON)
                yield return new Tag(GameTag.ATK, CampaignRules.Number(row, "attack", 0));
            if (type == CardType.HERO || type == CardType.MINION)
                yield return new Tag(GameTag.HEALTH, CampaignRules.Number(row, "health", 1));
            if (type == CardType.HERO)
                yield return new Tag(GameTag.ARMOR, CampaignRules.Number(row, "armor", 0));
            if (type == CardType.WEAPON)
                yield return new Tag(GameTag.DURABILITY, CampaignRules.Number(row, "durability", 1));
        }
    }
}
