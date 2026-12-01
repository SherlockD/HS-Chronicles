using System;
using System.Linq;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Model
{
    public static class PackRarityRules
    {
        // Per-slot weights, calibrated with pity to Blizzard's published normal-pack averages.
        public const int LegendaryWeight = 9505953, EpicWeight = 41688853, RareWeight = 200000000;
        public const int WeightTotal = 1000000000;
        public const int LegendaryLimit = 40, EpicLimit = 10, FirstLegendaryLimit = 10;

        public static Rarity[] Roll(int size, Func<int, int> next, int sinceLegendary, int sinceEpic, bool firstLegendaryDue)
        {
            var rarities = new Rarity[size];
            for (int i = 0; i < size; i++)
            {
                int roll = next(WeightTotal);
                rarities[i] = roll < LegendaryWeight ? Rarity.LEGENDARY
                    : roll < LegendaryWeight + EpicWeight ? Rarity.EPIC
                    : i == 0 || roll < LegendaryWeight + EpicWeight + RareWeight ? Rarity.RARE : Rarity.COMMON;
            }
            if ((sinceLegendary == LegendaryLimit - 1 || firstLegendaryDue) && !rarities.Contains(Rarity.LEGENDARY))
                Guarantee(rarities, Rarity.LEGENDARY);
            if (sinceEpic == EpicLimit - 1 && !rarities.Contains(Rarity.EPIC)) Guarantee(rarities, Rarity.EPIC);
            return rarities;
        }

        private static void Guarantee(Rarity[] rarities, Rarity rarity)
        {
            int slot = Array.FindIndex(rarities, r => r == Rarity.COMMON || r == Rarity.RARE);
            rarities[Math.Max(0, slot)] = rarity;
        }
    }
}
