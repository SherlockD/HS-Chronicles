#if ENGINE_SOURCE
using System.Linq;
using SabberStoneCore.Enums;
using EngineZone = SabberStoneCore.Enums.Zone;
using NativePowerHistory = PegasusGame.PowerHistory;

internal static class NativeBurnTransitions
{
    // Retail SHOW is the DECK/HAND -> GRAVEYARD transition, not a separate reveal followed by a move.
    // ZoneChangeList must not wait for the just-milled opponent actor a second time.
    internal static void Normalize(NativePowerHistory packet)
    {
        var rows = packet.List;
        for (int i = 0; i + 1 < rows.Count; i++)
        {
            var show = rows[i].ShowEntity;
            var move = rows[i + 1].TagChange;
            if (show == null || string.IsNullOrEmpty(show.Name) || move == null || move.Entity != show.Entity
                || move.Tag != (int)GameTag.ZONE || move.Value != (int)EngineZone.GRAVEYARD) continue;
            var zone = show.Tags.FirstOrDefault(t => t.Name == (int)GameTag.ZONE);
            if (zone == null || zone.Value != (int)EngineZone.DECK && zone.Value != (int)EngineZone.HAND) continue;
            zone.Value = move.Value;
            var revealed = show.Tags.FirstOrDefault(t => t.Name == (int)GameTag.REVEALED);
            if (revealed != null) revealed.Value = 0;
            rows.RemoveAt(i + 1);
        }
    }
}
#endif
