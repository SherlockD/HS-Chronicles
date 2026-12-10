using PegasusGame;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using EngineGame = SabberStoneCore.Model.Game;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;
using EngineZone = SabberStoneCore.Enums.Zone;

BurnTransitionChecks.Run();
BlackrockPacketProof.Run();

const int seed = 17;
var ids = new Dictionary<string, int>();
int Resolve(string id, CardType type)
{
    if (!ids.TryGetValue(id, out int value)) ids.Add(id, value = ids.Count + 1);
    return value;
}
using var facts = File.OpenRead("facts/classic-2014.json");
var cards = CampaignCardCatalog.Read(CampaignEraCatalog.FirstEraId, facts, Resolve);
var packets = new List<IReadOnlyList<PowerHistoryData>>();
EntityChoices mulligan = null;
AllOptions options = null;
var match = new NativeMatch((id, message) => {
    if (id == 17) mulligan = (EntityChoices)message;
    if (id == 14) options = (AllOptions)message;
    if (id != 19) return;
    using var wire = new MemoryStream();
    message.Serialize(wire);
    wire.Position = 0;
    var packet = new PowerHistory();
    packet.Deserialize(wire);
    packets.Add(packet.List);
}, cards, seed, () => {
    var game = new EngineGame(new GameConfig {
        CampaignCards = cards, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
        Player1Deck = Enumerable.Repeat(cards.FromId("EX1_050"), 2)
            .Concat(Enumerable.Repeat(cards.FromId("CS2_182"), 28)).ToList(),
        Player2Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 30).ToList(),
        StartPlayer = 1, RandomSeed = seed, Shuffle = false, SkipMulligan = false, History = true,
    });
    game.StartGame();
    game.Player1.BaseMana = 3;
    for (int missing = 10 - game.Player2.HandZone.Count; missing > 0; missing--)
        EngineEntity.FromCard(game.Player2, cards.FromId("CS2_182"), zone: game.Player2.HandZone);
    return game;
}, new Dictionary<string, int> { ["EX1_050"] = 1 });
match.Start();
match.SendChoices(mulligan.Id, match.Game.Player1.HandZone.Select(card => card.Id).ToList());
var copies = match.Game.Player1.HandZone.Where(card => card.Card.Id == "EX1_050").OrderBy(card => card.Id).ToArray();
Check(copies.Length == 2, "Both opening copies should be in hand");
var shownCopies = packets.SelectMany(packet => packet).Select(row => row.ShowEntity ?? row.FullEntity)
    .Where(entity => entity != null && entity.Name == cards.ClientIdFor("EX1_050")).ToArray();
bool ShowsGolden(int id) => shownCopies.Any(entity => entity.Entity == id &&
    entity.Tags.Any(tag => tag.Name == (int)GameTag.PREMIUM && tag.Value == 1));
var oracle = copies[0];
Check(ShowsGolden(oracle.Id) && shownCopies.Any(entity => entity.Entity == copies[1].Id) &&
    !ShowsGolden(copies[1].Id), "Opening hand must show exactly the selected golden copy");

int index = options.Options.FindIndex(option => option.MainOption?.Id == oracle.Id);
Check(index >= 0, "Oracle missing from native options");
int beforePlay = packets.Count;
var graveyardBefore = match.Game.Player2.GraveyardZone.Select(card => card.Id).ToHashSet();
match.SendOption(options.Id, index, 0, -1, 1);
var rows = packets.Skip(beforePlay).SelectMany(packet => packet).ToArray();
Check(rows.Any(row => row.HasPowerStart && (int)row.PowerStart.Type == (int)BlockType.PLAY
    && row.PowerStart.Source == oracle.Id), "Missing Oracle PLAY block");
Check(match.Game.Player2.GraveyardZone.Count == graveyardBefore.Count + 1 && match.Game.Player2.HandZone.Count == 10,
    "Expected the second draw to overfill the opposing hand");
foreach (var card in match.Game.Player2.GraveyardZone.Where(card => !graveyardBefore.Contains(card.Id)))
{
    var show = rows.Single(row => row.HasShowEntity && row.ShowEntity.Entity == card.Id).ShowEntity;
    Check(show.Name == cards.ClientIdFor("CS2_182") && show.Tags.Single(tag => tag.Name == (int)GameTag.ZONE).Value == (int)EngineZone.GRAVEYARD
        && !show.Tags.Any(tag => tag.Name == (int)GameTag.REVEALED && tag.Value != 0),
        "Burn must reveal its identity straight into the graveyard");
    Check(!rows.Any(row => row.HasTagChange && row.TagChange.Entity == card.Id
        && row.TagChange.Tag == (int)GameTag.ZONE && row.TagChange.Value == (int)EngineZone.GRAVEYARD),
        "Duplicate graveyard move for overdrawn entity " + card.Id);
    Check(!packets.Take(beforePlay).SelectMany(packet => packet)
        .Any(row => (row.FullEntity ?? row.ShowEntity ?? row.ChangeEntity) is { } entity
            && entity.Entity == card.Id && !string.IsNullOrEmpty(entity.Name)), "Opposing deck identity leaked before overdraw");
}
var faults = NativeAdmission.ValidatePackets(packets).Where(fault => fault.Rule == "R7").ToArray();
Check(faults.Length == 0, string.Join("\n", faults.Select(fault => fault.ToString())));
// A second card moved beside the human's predicted drop would disappear in the client.
var corrupted = packets.Select(packet => packet.ToList()).ToList();
bool EntersPlay(PowerHistoryData row) => row.HasTagChange && row.TagChange.Entity == oracle.Id
    && row.TagChange.Tag == (int)GameTag.ZONE && row.TagChange.Value == (int)EngineZone.PLAY;
var playPacket = corrupted.Skip(beforePlay).Single(packet => packet.Exists(EntersPlay));
int entersPlay = playPacket.FindIndex(EntersPlay);
int other = match.Game.Player1.HandZone.First().Id;
playPacket.Insert(entersPlay + 1, new PowerHistoryData { TagChange = new PowerHistoryTagChange {
    Entity = other, Tag = (int)GameTag.ZONE, Value = (int)EngineZone.GRAVEYARD
} });
Check(NativeAdmission.ValidatePackets(corrupted).Any(fault => fault.Rule == "R7" &&
    fault.Source == oracle.Id && fault.Entity == other), "R7 missed a foreign move in the predicted drop");
Console.WriteLine("PASS Classic campaign human play, native R7, opposing overdraw and hidden deck identity");

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}
