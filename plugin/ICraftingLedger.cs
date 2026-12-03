using System.Collections.Generic;

internal interface ICraftingLedger
{
    long DustBalance { get; }
    IReadOnlyDictionary<string, int> OwnedCounts();
    int OwnedCount(string cardId);
    bool PackRevealPending { get; }
    // A Normal craft of this card would spend a held craft token instead of dust (#74).
    bool CraftsWithToken(string cardId);
    CraftPlan CommitBatch(string cardId, CraftDirection direction, int count, int expectedOwnedCount);
    CraftPlan PlanMassDisenchant();
    CraftPlan CommitMassDisenchant();
}

internal static class CraftingLedgerRegistry
{
    internal static ICraftingLedger Current; // bound with ArenaServiceRegistry in NativeUIProbe.BindSave
}
