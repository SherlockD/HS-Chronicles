using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace SabberStoneCore.Campaigns
{
    public enum CampaignCosmeticKind { CardBack, Coin }

    public sealed partial class CampaignRun
    {
        private readonly HashSet<int> _cardBacks = new HashSet<int>();
        private readonly HashSet<int> _coins = new HashSet<int>();

        public static int CosmeticPrice(CampaignCosmeticKind kind) => kind switch
        {
            CampaignCosmeticKind.CardBack => 500,
            CampaignCosmeticKind.Coin => 1000,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        public IReadOnlyList<int> OwnedCosmetics(CampaignCosmeticKind kind)
        {
            lock (_gate) return Cosmetics(kind).ToArray();
        }

        public bool OwnsCosmetic(CampaignCosmeticKind kind, int id)
        {
            lock (_gate) return Cosmetics(kind).Contains(id);
        }

        public bool IsAdventureCardBack(int id) => id > 0 && _eras.Eras.Any(era =>
            era.Content != null && era.Adventures.Any(adventure => adventure.HeroicCardBack == id));

        public void BuyCosmetic(CampaignCosmeticKind kind, int id)
        {
            int cost = CosmeticPrice(kind);
            if (id < FirstPurchasableId(kind)) throw new ArgumentOutOfRangeException(nameof(id));
            if (kind == CampaignCosmeticKind.CardBack && IsAdventureCardBack(id))
                throw new InvalidOperationException("Earn this card back by completing the adventure on Heroic.");
            lock (_gate)
            {
                if (_match != null) throw new InvalidOperationException("Settle the current match before buying cosmetics.");
                if (_gold < cost) throw new InvalidOperationException("Not enough gold.");
                if (!Cosmetics(kind).Add(id)) throw new InvalidOperationException("This cosmetic is already owned.");
                _gold -= cost;
            }
        }

        private HashSet<int> Cosmetics(CampaignCosmeticKind kind) => kind switch
        {
            CampaignCosmeticKind.CardBack => _cardBacks,
            CampaignCosmeticKind.Coin => _coins,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

        private static int FirstPurchasableId(CampaignCosmeticKind kind) => kind == CampaignCosmeticKind.Coin ? 2 : 1;

        private XElement WriteCosmetics() => _cardBacks.Count + _coins.Count == 0 ? null
            : new XElement("Cosmetics",
                _cardBacks.OrderBy(id => id).Select(id => new XElement("CardBack", new XAttribute("id", id))),
                _coins.OrderBy(id => id).Select(id => new XElement("Coin", new XAttribute("id", id))));

        private void ReadCosmetics(XElement section)
        {
            if (section == null) return;
            foreach (var row in section.Elements())
            {
                var kind = row.Name == "CardBack" ? CampaignCosmeticKind.CardBack
                    : row.Name == "Coin" ? CampaignCosmeticKind.Coin
                    : throw new InvalidDataException("Invalid cosmetic type.");
                int id = CampaignRules.Number(row, "id", FirstPurchasableId(kind));
                if (row.HasElements || !Cosmetics(kind).Add(id))
                    throw new InvalidDataException("Invalid cosmetic entry.");
            }
        }
    }
}
