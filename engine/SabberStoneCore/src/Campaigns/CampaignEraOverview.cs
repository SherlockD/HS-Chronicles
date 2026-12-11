using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Campaigns
{
    public sealed class CampaignEraOverview
    {
        public int AddedCards { get; }
        public string Summary { get; }
        public IReadOnlyDictionary<string, string> CardChanges { get; }

        public CampaignEraOverview(CampaignRules previous, CampaignRules current, bool russian)
        {
            string Text(string ru, string en) => russian ? ru : en;
            AddedCards = current.Cards.All.Count(card => current.CanOwn(card.Id) && !previous.CanOwn(card.Id));
            var summary = new List<string> { Text($"Новых коллекционных карт — {AddedCards}.", $"New collectible cards — {AddedCards}.") };
            foreach (var group in current.Encounters.Where(e => !previous.Content.AdventureIds.Contains(e.AdventureId))
                         .GroupBy(e => e.AdventureId))
            {
                var adventure = CampaignEraCatalog.Installed.FindAdventure(group.Key);
                int wings = group.Select(e => e.WingFirstScenario).Distinct().Count();
                summary.Add(Text($"{adventure?.Title ?? group.Key} · крыльев — {wings}.",
                    $"{adventure?.EnglishTitle ?? group.Key} · wings — {wings}."));
            }
            foreach (var pack in current.PackOffers.Where(p => !previous.PackOffers.Any(old =>
                (old.ClientBooster ?? old.Id) == (p.ClientBooster ?? p.Id))))
                summary.Add(Text($"Новый комплект в магазине — {pack.Gold} золота.", $"New pack in the shop — {pack.Gold} gold."));

            var intro = current.Content.Introduction;
            if (intro.Ru != null) summary.Add(Text(intro.Ru, intro.En));
            Summary = string.Join("\n", summary);

            var changes = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var card in current.Cards.All)
            {
                bool annotated = current.Content.CardChanges.TryGetValue(card.Id, out var note);
                var old = previous.Cards.FromId(card.Id);
                if (old == null || !annotated && !(current.CanOwn(card.Id) && previous.CanOwn(card.Id))) continue;
                var lines = new List<string>();
                Compare(GameTag.COST, Text("Мана", "Mana"));
                Compare(GameTag.ATK, Text("Атака", "Attack"));
                Compare(GameTag.HEALTH, Text("Здоровье", "Health"));
                Compare(GameTag.DURABILITY, Text("Прочность", "Durability"));
                if (old.GetRawRace() != card.GetRawRace())
                    lines.Add(Text("Тип", "Type") + $" · {RaceName(old.GetRawRace())} → {RaceName(card.GetRawRace())}");
                if (annotated) lines.Add(Text(note.Ru, note.En));
                if (lines.Count != 0) changes.Add(card.Id, string.Join("\n", lines));

                void Compare(GameTag tag, string label)
                {
                    if (old[tag] != card[tag]) lines.Add($"{label} · {old[tag]} → {card[tag]}");
                }
            }
            foreach (var id in current.Content.CardChanges.Keys)
                if (!changes.ContainsKey(id)) throw new InvalidDataException("Era change refers to a card missing from either catalog: " + id);
            CardChanges = changes;

            string RaceName(Race race) => race switch
            {
                Race.INVALID or Race.BLANK => Text("без типа", "none"),
                Race.MECHANICAL => Text("механизм", "Mech"),
                Race.BEAST => Text("зверь", "Beast"),
                Race.DEMON => Text("демон", "Demon"),
                Race.DRAGON => Text("дракон", "Dragon"),
                Race.MURLOC => Text("мурлок", "Murloc"),
                Race.PIRATE => Text("пират", "Pirate"),
                Race.TOTEM => Text("тотем", "Totem"),
                Race.ELEMENTAL => Text("элементаль", "Elemental"),
                _ => race.ToString()
            };
        }
    }
}
