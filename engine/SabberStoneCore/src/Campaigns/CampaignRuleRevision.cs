using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace SabberStoneCore.Campaigns
{
    // Historical profiles hash the complete XML, including formatting. A published alias
    // is valid only for the declared shape. A sealed pack already contains its actual draws.
    internal sealed class CampaignRuleRevision
    {
        internal string ProfileHash { get; }
        internal string CompatibilityHash { get; }
        private readonly string exactHash;
        private readonly string[] publishedHashes;

        internal CampaignRuleRevision(XElement rules)
        {
            var payload = new XElement(rules);
            string legacyShape = (string)payload.Attribute("legacyShape");
            string legacyHashes = (string)payload.Attribute("legacyHashes");
            payload.Attribute("legacyShape")?.Remove();
            payload.Attribute("legacyHashes")?.Remove();
            exactHash = Digest(payload);
            payload.DescendantNodes().OfType<XText>().Where(node => string.IsNullOrWhiteSpace(node.Value)).Remove();
            payload.DescendantNodes().OfType<XComment>().Remove();
            // The profile records balances and acquired cards. These terms only affect future
            // transactions. Opponents are selected when starting a match and never saved here.
            var economy = payload.Element("Economy");
            economy.Attribute("startingGold")?.Remove();
            economy.Attribute("startingDust")?.Remove();
            foreach (var craft in economy.Elements("Craft"))
            {
                craft.Attribute("dust")?.Remove();
                craft.Attribute("refund")?.Remove();
            }
            foreach (var pack in economy.Elements("Pack"))
                pack.Attribute("gold")?.Remove();
            payload.Element("Opponents")?.RemoveNodes();
            string shape = Digest(payload);
            ProfileHash = "profile-v1/" + shape;
            if ((legacyShape == null) != (legacyHashes == null))
                throw new InvalidDataException("A legacy rules migration needs both its shape and hashes.");
            publishedHashes = legacyShape == shape
                ? legacyHashes.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                : Array.Empty<string>();
            payload.Attribute("id").Remove();
            CompatibilityHash = Digest(payload);
        }

        internal bool Recognizes(string hash) => hash == ProfileHash || hash == exactHash ||
            publishedHashes.Contains(hash, StringComparer.Ordinal);

        private static string Digest(XElement rules)
        {
            using var sha = SHA256.Create();
            return Convert.ToBase64String(sha.ComputeHash(Encoding.UTF8.GetBytes(rules.ToString(SaveOptions.DisableFormatting))));
        }
    }
}
