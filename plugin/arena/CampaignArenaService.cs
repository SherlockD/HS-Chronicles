#if ENGINE_SOURCE
using System;
using System.Linq;

internal sealed class CampaignArenaService : IArenaService
{
    private readonly NativeCampaignProfile profile;
    private readonly DraftRules rules;
    private readonly Action<NativeCampaignProfile, DraftBotResult, int> launch;

    internal CampaignArenaService(NativeCampaignProfile profile, Action<NativeCampaignProfile, DraftBotResult, int> launch)
    {
        this.profile = profile;
        this.launch = launch;
        rules = DraftRules.ForCampaign(profile.Rules);
    }

    private int EntryCost => profile.ArenaEntries.Count == 0 ? 0 : rules.EntryGold;

    public ArenaView View()
    {
        var run = profile.ActiveArena;
        var view = ArenaRun.View(run, rules, profile.Gold, GrindTiers.StandardId, ArenaReward.ClassicPack);
        view.EntryCost = run?.EntryGold ?? EntryCost;
        return view;
    }

    public ArenaView Begin(string requestId)
    {
        if (!profile.ArenaAvailable) return Error("Arena is unavailable in this era.");
        if (!ArenaRun.ValidRequest(requestId)) return Error("Invalid entry request id.");
        var run = profile.ActiveArena;
        if (profile.ArenaEntries.Contains(requestId))
            return run?.EntryRequestId == requestId ? View() : Error("Entry request already used.");
        if (run != null) return Error("An Arena run is already active.");
        if (profile.ArenaEntries.Count >= CampaignArenaState.MaximumEntries) return Error("Arena entry limit reached.");
        return Save(ArenaRun.Begin(rules, requestId, GrindTiers.StandardId, EntryCost), entry: true);
    }

    public ArenaView Choose(int slot, int index)
    {
        var run = profile.ActiveArena?.Copy();
        if (run == null) return Error("No Arena run.");
        try
        {
            if (!run.TryChoose(rules, slot, index, out string error))
                return error == null ? View() : Error(error);
            return Save(run);
        }
        catch (InvalidOperationException error) { return Error(error.Message); }
    }

    public ArenaView Retire()
    {
        var run = profile.ActiveArena?.Copy();
        if (run == null) return Error("No Arena run.");
        if (run.Phase == ArenaPhase.RewardPending) return View();
        run.End(true, ArenaReward.ClassicPack);
        return Save(run);
    }

    public ArenaView AcknowledgeReward(string runId)
    {
        var run = profile.ActiveArena;
        if (run == null) return View();
        if (run.Phase != ArenaPhase.RewardPending || run.RunId != runId) return Error("No matching Arena reward.");
        return Save(null);
    }

    public bool StartMatch(out string error)
    {
        var run = profile.ActiveArena;
        if (!profile.ArenaAvailable || run?.Phase != ArenaPhase.Ready) { error = "No Arena deck is ready."; return false; }
        // The same run and score keep the opponent stable after restarting an interrupted match.
        int seed = StableSeed.Derive(run.Seed, run.Wins, run.Losses, 0x41524e41) & int.MaxValue;
        double skill = Math.Min(1, .45 + .05 * run.Wins);
        var opponent = DraftBot.Draft(rules, profile.Rules.Cards.FromId, seed, skill);
        launch(profile, opponent, seed);
        error = null;
        return true;
    }

    private ArenaView Save(ArenaRun run, bool entry = false)
    {
        try { profile.SaveArena(run, entry); return View(); }
        catch (Exception error) { return Error(error.GetBaseException().Message); }
    }

    private ArenaView Error(string message)
    {
        var view = View();
        view.Error = message;
        return view;
    }
}
#endif
