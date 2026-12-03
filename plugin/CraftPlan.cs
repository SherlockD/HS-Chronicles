using System;
using System.Collections.Generic;

public enum CraftDirection { Craft, Disenchant, Upgrade }
public sealed class CraftCardDelta
{
    public string CardId;
    public int Premium;
    public int CountDelta;
    public int CountBefore;
    public int AcquiredBefore;
    public int AcquiredAfter;
}
public sealed class CraftPlan
{
    public bool Ok;
    public string Error;
    public long DustDelta;
    // Set when a ranked craft token pays for this Normal craft (#74): DustDelta is then 0 and one token of it is spent.
    public LocalTokenRarity? TokenRarity;
    public List<CraftCardDelta> Cards = new List<CraftCardDelta>();
}
public sealed class CraftLedgerView
{
    public long Dust;
    public IReadOnlyDictionary<string, int> Counts;
    public IReadOnlyDictionary<string, int> Acquired;
    public bool PackRevealPending;
    // Craft tokens a Normal craft may spend; null spends none (an infinite-dust profile never spends them).
    public LocalCardTokens Tokens;
}
public static partial class LocalCrafting
{
    public static CraftPlan PlanUpgrade(CraftLedgerView view, string cardId, int count, int goldenCount,
        int goldenAcquired, int expectedNormal, int expectedGolden)
    {
        if (!ValidView(view) || goldenCount < 0 || goldenAcquired < 0) return Refuse("Invalid crafting ledger.");
        if (view.PackRevealPending) return Refuse("Finish the pending pack reveal first.");
        if (!TryGetUpgradePrice(cardId, out int cost)) return Refuse("This card cannot be upgraded.");
        int normal = Owned(view.Counts, cardId), acquired = Owned(view.Acquired, cardId);
        if (normal < 0 || acquired < 0) return Refuse("Invalid card counts.");
        if (normal != expectedNormal || goldenCount != expectedGolden) return Refuse("Owned count changed.");
        if (count < 1 || normal < count) return Refuse("Not enough Normal copies to upgrade.");
        if ((long)goldenCount + count > Playset(cardId)) return Refuse("Golden upgrade limit reached.");
        long dustDelta = -(long)count * cost;
        if (view.Dust + dustDelta < 0) return Refuse("Not enough dust.");
        return new CraftPlan { Ok = true, DustDelta = dustDelta, Cards = new List<CraftCardDelta> {
            new CraftCardDelta { CardId = cardId, Premium = 0, CountDelta = -count, CountBefore = normal,
                AcquiredBefore = acquired, AcquiredAfter = acquired },
            new CraftCardDelta { CardId = cardId, Premium = 1, CountDelta = count, CountBefore = goldenCount,
                AcquiredBefore = goldenAcquired, AcquiredAfter = (int)Math.Min(2, (long)goldenAcquired + count) }
        } };
    }
}
