using PegasusGame;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class BlackrockPacketProof
{
    internal static void Run()
    {
        var era = CampaignEraCatalog.Installed.Find("blackrock-mountain");
        if (!CampaignRules.IsInstalled(era)) throw new InvalidDataException("Build the campaign packet suite with CampaignPreview=true.");
        var ids = new Dictionary<string, int>();
        var rules = CampaignRules.Load(era, (id, _) => ids.TryGetValue(id, out int value) ? value : ids[id] = ids.Count + 1);
        VerifyPatron(rules.Cards);
        var run = new CampaignRun(rules, 8311);
        var deck = run.DefaultDeck();
        while (run.Gold < rules.Encounters.GroupBy(e => e.WingFirstScenario).Sum(group => group.First().WingGold))
        {
            var game = run.StartRankedMatch(deck.HeroId, deck.Cards, run.Gold);
            game.Process(ConcedeTask.Any(game.Player2));
            run.SettleMatch();
        }
        int started = 0;
        foreach (var group in rules.Encounters.GroupBy(e => e.WingFirstScenario))
        {
            run.BuyWing(group.First());
            foreach (var encounter in group)
            {
                var packets = new List<IReadOnlyList<PowerHistoryData>>();
                EntityChoices choices = null;
                AllOptions options = null;
                var match = new NativeMatch((id, message) => {
                    if (id == 17) choices = (EntityChoices)message;
                    if (id == 14) options = (AllOptions)message;
                    if (id != 19) return;
                    using var wire = new MemoryStream();
                    message.Serialize(wire);
                    wire.Position = 0;
                    var packet = new PowerHistory();
                    packet.Deserialize(wire);
                    packets.Add(packet.List);
                }, rules.Cards, encounter.ScenarioId, () => run.StartAdventure(deck.HeroId, deck.Cards,
                    encounter, encounter.ScenarioId, openingMulligan: true)) { CampaignEncounter = encounter };
                match.Start();
                if (choices == null) throw new InvalidDataException("Missing mulligan for " + encounter.ScenarioId);
                match.SendChoices(choices.Id, match.Game.Player1.HandZone.Select(card => card.Id).ToList());
                var entities = packets.SelectMany(packet => packet).Select(row => row.FullEntity ?? row.ShowEntity)
                    .Where(entity => entity != null).ToArray();
                string hero = rules.Cards.ClientIdFor(encounter.HeroId) ?? encounter.HeroId;
                var faults = NativeAdmission.ValidatePackets(packets).Where(fault => fault.Rule == "R7").ToArray();
                if (options == null || !entities.Any(entity => entity.Name == hero) || faults.Length != 0)
                    throw new InvalidDataException($"Scenario {encounter.ScenarioId}: options={options?.Options.Count}, expected hero={hero}, " +
                        $"visible cards={string.Join(",", entities.Select(e => e.Name).Where(name => !string.IsNullOrEmpty(name)).Distinct())}, " +
                        $"admission={string.Join(",", faults.Select(f => f.ToString()))}");
                if (!match.Game.Process(ConcedeTask.Any(match.Game.Player2))) throw new InvalidDataException("Settle " + encounter.ScenarioId);
                run.SettleMatch();
                started++;
            }
        }
        if (started != 43) throw new InvalidDataException("Expected 43 adventure openings.");
        Console.WriteLine("PASS 43 Blackrock native scenario openings, boss identity, mulligan and legal options");
    }

    private static void VerifyPatron(CampaignCardCatalog cards)
    {
        EntityChoices opening = null;
        AllOptions options = null;
        var packets = new List<IReadOnlyList<PowerHistoryData>>();
        var match = new NativeMatch((id, message) => {
            if (id == 17) opening = (EntityChoices)message;
            if (id == 14) options = (AllOptions)message;
            if (id != 19) return;
            using var wire = new MemoryStream();
            message.Serialize(wire);
            wire.Position = 0;
            var packet = new PowerHistory();
            packet.Deserialize(wire);
            packets.Add(packet.List);
        }, cards, 8311, () => {
            var filler = Enumerable.Repeat(cards.FromId("CS2_182"), 30);
            var game = new SabberStoneCore.Model.Game(new GameConfig {
                CampaignCards = cards, Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.MAGE,
                Player1Deck = new[] { "EX1_084", "BRM_019", "EX1_400" }.Select(cards.FromId).Concat(filler.Take(27)).ToList(),
                Player2Deck = filler.ToList(), StartPlayer = 1, RandomSeed = 8311, Shuffle = false, SkipMulligan = false, History = true
            });
            game.StartGame();
            game.Player1.BaseMana = 9;
            return game;
        });
        match.Start();
        match.SendChoices(opening.Id, match.Game.Player1.HandZone.Select(card => card.Id).ToList());
        var player = match.Game.Player1;
        void Send(int entity, int position = 0, int target = 0)
        {
            int index = options.Options.FindIndex(option => option.MainOption?.Id == entity);
            if (index < 0) throw new InvalidDataException("Patron combo missing native option for entity " + entity);
            match.SendOption(options.Id, index, target, -1, position);
        }
        foreach (var play in new[] { ("EX1_084", 1), ("BRM_019", 2), ("EX1_400", 0) })
            Send(player.HandZone.Single(card => card.Card.Id == play.Item1).Id, play.Item2);
        var copy = player.BoardZone.Single(card => card.Card.Id == "BRM_019" && card.Damage == 0);
        int before = player.Opponent.Hero.Health;
        Send(copy.Id, target: player.Opponent.Hero.Id);
        if (player.Opponent.Hero.Health != before - 3 || NativeAdmission.ValidatePackets(packets).Any(fault => fault.Rule == "R7"))
            throw new InvalidDataException("Native Grim Patron combo did not attack for 3 with valid drop history.");
        Console.WriteLine("PASS 8311 Patron combo and spawned Patron face attack through native options, R7");
    }
}
