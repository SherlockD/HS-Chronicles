#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using System.Xml.Serialization;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using EngineGame = SabberStoneCore.Model.Game;

internal sealed class CampaignArenaState
{
    internal const int MaximumEntries = 10000;
    internal static readonly CampaignArenaState Empty = new CampaignArenaState(null, Array.Empty<string>());
    private static readonly Lazy<XmlSerializer> Serializer = new Lazy<XmlSerializer>(() => new XmlSerializer(typeof(ArenaRun)));

    internal ArenaRun Run { get; }
    internal IReadOnlyList<string> Entries { get; }

    internal CampaignArenaState(ArenaRun run, IReadOnlyList<string> entries)
    {
        Run = run;
        Entries = entries;
    }

    internal static bool Supported(CampaignRules rules) => rules?.EraId == CampaignEraCatalog.FirstEraId;

    internal static CampaignArenaState Read(CampaignRules rules, XmlElement element)
    {
        if (element == null) return Empty;
        var rows = element.ChildNodes.OfType<XmlElement>().ToArray();
        var entries = rows.Where(row => row.Name == "Entry").Select(row => row.GetAttribute("id")).ToArray();
        var runElement = element["ArenaRun"];
        if (!Supported(rules) || rows.Length != entries.Length + (runElement == null ? 0 : 1) ||
            entries.Length > MaximumEntries || entries.Any(id => !ArenaRun.ValidRequest(id)) ||
            entries.Distinct(StringComparer.Ordinal).Count() != entries.Length)
            throw new InvalidDataException("Invalid Classic Arena history.");
        if (runElement == null) return new CampaignArenaState(null, entries);

        using var reader = new XmlNodeReader(runElement);
        var run = (ArenaRun)Serializer.Value.Deserialize(reader);
        run.Validate(allowFreeEntry: true);
        if (!entries.Contains(run.EntryRequestId) || run.EntryGold == 0 && entries[0] != run.EntryRequestId ||
            run.HeroOffers.Any(id => !rules.HeroIds.Contains(id)) ||
            run.Reward?.PackTypes.Any(pack => pack != ArenaReward.ClassicPack) == true)
            throw new InvalidDataException("Invalid Classic Arena run.");
        return new CampaignArenaState(run, entries);
    }

    internal void Write(XmlWriter writer)
    {
        if (Entries.Count == 0) return;
        writer.WriteStartElement("Arena");
        foreach (string id in Entries)
        {
            writer.WriteStartElement("Entry");
            writer.WriteAttributeString("id", id);
            writer.WriteEndElement();
        }
        if (Run != null) Serializer.Value.Serialize(writer, Run);
        writer.WriteEndElement();
    }
}

internal sealed partial class NativeCampaignProfile
{
    private CampaignArenaState arena = CampaignArenaState.Empty;
    private bool arenaMatch;
    internal bool ArenaAvailable => CampaignArenaState.Supported(Rules);
    internal ArenaRun ActiveArena => arena.Run;
    internal IReadOnlyList<string> ArenaEntries => arena.Entries;

    internal void SaveArena(ArenaRun next, bool entry = false)
    {
        RequireIdle();
        var entries = entry ? arena.Entries.Append(next.EntryRequestId).ToArray() : arena.Entries;
        var progress = new CampaignArenaState(next, entries);
        var campaign = ReadRun(Rules, ReadRoot(path)["CampaignRun"]);
        if (entry && next.EntryGold > 0) campaign.PayArenaEntry(next.EntryGold);
        if (next?.Reward != null && arena.Run?.Reward == null) GrantArenaReward(campaign, next.Reward);
        Commit(campaign, HeroId, Deck, newArena: progress);
    }

    internal EngineGame StartArenaMatch(DraftBotResult opponent, string opponentName, int seed)
    {
        RequireIdle();
        var draft = arena.Run;
        if (draft?.Phase != ArenaPhase.Ready) throw new InvalidOperationException("No Arena deck is ready.");
        activeMatch = run.CreateArenaMatch(draft.Hero, draft.Deck, opponent.Hero, opponent.Deck, opponentName,
            seed, openingMulligan: true);
        arenaMatch = true;
        return activeMatch;
    }

    private CampaignMatchReward CompleteArenaMatch(EngineGame game)
    {
        if (game.State != State.COMPLETE) throw new InvalidOperationException("No completed Arena match to settle.");
        string result = game.Player1.PlayState == PlayState.WON ? "Won" :
            game.Player1.PlayState == PlayState.TIED ? "Tied" : "Lost";
        var next = arena.Run.SettleMatch(result, ArenaReward.ClassicPack);
        var campaign = ReadRun(Rules, ReadRoot(path)["CampaignRun"]);
        if (next.Reward != null) GrantArenaReward(campaign, next.Reward);
        var missions = campaign.SettleArenaMissions(game, next.Wins, next.Reward != null);
        Commit(campaign, HeroId, Deck, newArena: new CampaignArenaState(next, arena.Entries));
        activeMatch = null;
        arenaMatch = false;
        return missions;
    }

    private static void GrantArenaReward(CampaignRun campaign, ArenaReward reward) =>
        campaign.GrantArenaReward(reward.Gold, reward.Dust, reward.PackTypes.Count);
}
#endif
