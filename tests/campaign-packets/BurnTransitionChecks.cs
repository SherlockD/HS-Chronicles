using PegasusGame;
using SabberStoneCore.Enums;
using EngineZone = SabberStoneCore.Enums.Zone;

internal static class BurnTransitionChecks
{
    internal static void Run()
    {
        var grave = EngineZone.GRAVEYARD;
        var deck = EngineZone.DECK;
        var hand = EngineZone.HAND;
        var play = EngineZone.PLAY;
        PowerHistory Example(bool expected) => new() { List = new() {
            Show(10, "A", expected ? grave : deck, expected ? 0 : 1),
            Show(11, "B", expected ? grave : hand, null),
            Show(12, "", deck, 1), Move(12, grave),              // anonymous opposing card
            Show(13, "C", play, 1), Move(13, grave),            // leaving the board
            Show(14, "D", deck, 1), Move(15, grave),            // different entity
            Show(16, "E", hand, 1), Move(16, play),             // ordinary play
            Show(17, "F", deck, 1), Change(17, GameTag.DAMAGE, 4), Move(17, grave),
            Show(18, "G", null, 1), Move(18, grave),            // missing zone
            Show(19, "H", hand, 1),                             // last row of the packet
        } };
        var expected = Serialize(Example(true));
        var input = Example(false);
        input.List.Insert(1, Move(10, grave));
        input.List.Insert(3, Move(11, grave));
        NativeBurnTransitions.Normalize(input);
        if (!expected.SequenceEqual(Serialize(input)))
            throw new InvalidOperationException("Burn normalization changed an unrelated row, tag or the order of the wire history.");
        NativeBurnTransitions.Normalize(input);
        if (!expected.SequenceEqual(Serialize(input)))
            throw new InvalidOperationException("Normalized burn rows changed on a second pass.");
        Console.WriteLine("PASS burn row order, protobuf bytes, privacy and idempotence");
    }

    private static PowerHistoryData Show(int entity, string card, EngineZone? zone, int? revealed)
    {
        var show = new PowerHistoryEntity { Entity = entity, Name = card };
        show.Tags.Add(new Tag { Name = (int)GameTag.CONTROLLER, Value = 2 });
        if (zone.HasValue) show.Tags.Add(new Tag { Name = (int)GameTag.ZONE, Value = (int)zone.Value });
        if (revealed.HasValue) show.Tags.Add(new Tag { Name = (int)GameTag.REVEALED, Value = revealed.Value });
        return new PowerHistoryData { ShowEntity = show };
    }

    private static PowerHistoryData Move(int entity, EngineZone zone) => Change(entity, GameTag.ZONE, (int)zone);
    private static PowerHistoryData Change(int entity, GameTag tag, int value) => new() {
        TagChange = new PowerHistoryTagChange { Entity = entity, Tag = (int)tag, Value = value }
    };

    private static byte[] Serialize(PowerHistory packet)
    {
        using var wire = new MemoryStream();
        packet.Serialize(wire);
        return wire.ToArray();
    }
}
