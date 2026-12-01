#if ENGINE_SOURCE
using System;
using System.Linq;
using UnityEngine;
using EngineState = SabberStoneCore.Enums.State;

internal static partial class ClientBridge
{
    private sealed class CampaignMatch
    {
        internal NativeCampaignProfile Profile;
        internal NativeMatch Native;
        internal Action<string> Return;
        internal EndGameScreen EndScreen;
        internal float RetryAt;
        internal int? Reward;
        internal string ReturnMessage;
    }

    private static CampaignMatch campaign;
    internal static bool OwnsCampaignMatch => campaign != null;

    internal static void StartCampaignMatch(NativeCampaignProfile profile, string opponent, int seed, Action<string> onReturn)
    {
        if (!campaignMode || staged || GameMgr.Get() == null || Network.Get() == null || !SceneMgr.IsInitialized() || SceneMgr.Get().IsTransitioning())
            throw new InvalidOperationException("The campaign match is not ready.");
        if (!profile.HasCompleteDeck || !profile.Rules.OpponentIds.Contains(opponent))
            throw new InvalidOperationException("Choose a legal deck and opponent before starting a match.");
        match = new NativeMatch(Send, profile.Rules.Cards, seed, () => profile.StartMatch(opponent, seed));
        match.MatchId = matchId = Guid.NewGuid().ToString("N");
        campaign = new CampaignMatch { Profile = profile, Native = match, Return = onReturn };
        npcFailed = false;
        try
        {
            ConfigureNativeMatch();
            QueueLocalGame(false, null, 0, 0);
        }
        catch
        {
            campaign = null;
            ClearLocalStage();
            throw;
        }
    }

    private static void ObserveCampaign(bool gameplay)
    {
        var session = campaign;
        if (session == null) return;
        if (session.ReturnMessage != null)
        {
            if (!gameplay) EndCampaignMatch(session.ReturnMessage);
            return;
        }
        if (session.Native.Game?.State == EngineState.COMPLETE)
        {
            if (!session.Reward.HasValue && Time.realtimeSinceStartup >= session.RetryAt)
            {
                try { session.Reward = session.Profile.CompleteMatch(session.Native.Game); }
                catch (Exception error)
                {
                    session.RetryAt = Time.realtimeSinceStartup + 2;
                    log.LogError("CAMPAIGN_SAVE_FAILED " + error);
                }
            }
            if (!gameplay && npcGameplaySeen && session.Reward.HasValue) EndCampaignMatch("Золото за матч: " + session.Reward.Value);
        }
        else if (npcFailed || staged && !localConnected || npcGameplaySeen && !gameplay)
            EndCampaignMatch("Матч прерван.");
    }

    private static void EndCampaignMatch(string message)
    {
        var session = campaign;
        if (session == null) return;
        if (SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY)
        {
            if (session.ReturnMessage == null) SceneMgr.Get().SetNextMode(SceneMgr.Mode.LOGIN);
            session.ReturnMessage = message;
            return;
        }
        session.Profile.CancelMatch();
        campaign = null;
        ClearLocalStage();
        session.Return(message);
    }

    private static void CampaignEndScreenShown(EndGameScreen screen)
    {
        var session = campaign;
        if (session == null || session.Native.Game?.State != EngineState.COMPLETE || screen?.m_hitbox == null || session.EndScreen == screen) return;
        session.EndScreen = screen;
        screen.m_hitbox.AddEventListener(UIEventType.RELEASE, _ => { if (ReferenceEquals(session, campaign)) CampaignContinue(screen); });
    }

    private static bool CampaignContinue(EndGameScreen screen)
    {
        if (campaign.EndScreen == screen && campaign.Native.Game?.State == EngineState.COMPLETE)
        {
            ObserveCampaign(true);
            if (campaign.Reward.HasValue) EndCampaignMatch("Золото за матч: " + campaign.Reward.Value);
        }
        return false;
    }
}
#endif
