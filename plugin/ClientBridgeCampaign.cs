#if ENGINE_SOURCE
using System;
using System.Linq;
using SabberStoneCore.Campaigns;
using UnityEngine;
using EngineGame = SabberStoneCore.Model.Game;
using EnginePlayState = SabberStoneCore.Enums.PlayState;
using EngineState = SabberStoneCore.Enums.State;

internal static partial class ClientBridge
{
    private sealed class CampaignMatch
    {
        internal NativeCampaignProfile Profile;
        internal NativeMatch Native;
        internal Action<string> Return;
        internal CampaignEncounter Encounter;
        internal EndGameScreen EndScreen;
        internal float RetryAt;
        internal string Result;
        internal string ReturnMessage;
    }

    private static CampaignMatch campaign;
    internal static bool OwnsCampaignMatch => campaign != null;

    internal static void StartCampaignMatch(NativeCampaignProfile profile, string opponent, int seed, Action<string> onReturn,
        NativeCampaignProfile.SavedDeck deck)
    {
        if (!profile.Rules.OpponentIds.Contains(opponent))
            throw new InvalidOperationException("The opponent is unavailable in this era.");
        bool complete = deck.Cards.Values.Sum() == profile.Rules.DeckSize;
        StartCampaignGame(profile, complete, seed, () => profile.StartSavedMatch(opponent, seed, deck), onReturn, null);
    }

    internal static void StartCampaignAdventure(NativeCampaignProfile profile, CampaignEncounter encounter, string opponentName,
        int seed, Action<string> onReturn)
    {
        if (!profile.IsAdventureUnlocked(encounter))
            throw new InvalidOperationException("The encounter is unavailable in this era.");
        StartCampaignGame(profile, profile.HasCompleteDeck, seed, () => profile.StartAdventure(encounter, seed, opponentName), onReturn, encounter);
    }

    private static void StartCampaignGame(NativeCampaignProfile profile, bool completeDeck, int seed, Func<EngineGame> start,
        Action<string> onReturn, CampaignEncounter encounter)
    {
        if (!campaignMode || staged || GameMgr.Get() == null || Network.Get() == null || !SceneMgr.IsInitialized() || SceneMgr.Get().IsTransitioning())
            throw new InvalidOperationException("The campaign match is not ready.");
        if (!completeDeck)
            throw new InvalidOperationException("Choose a complete deck before starting a match.");
        match = new NativeMatch(Send, profile.Rules.Cards, seed, start);
        match.CampaignEncounter = encounter;
        match.MatchId = matchId = Guid.NewGuid().ToString("N");
        campaign = new CampaignMatch { Profile = profile, Native = match, Return = onReturn, Encounter = encounter };
        npcFailed = false;
        try
        {
            ConfigureNativeMatch();
            QueueLocalGame(false, null, encounter?.ScenarioId ?? 0, encounter?.BoardId ?? 0);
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
            if (session.Result == null && Time.realtimeSinceStartup >= session.RetryAt)
            {
                try
                {
                    var game = session.Native.Game;
                    var reward = session.Profile.CompleteMatch(game);
                    session.Result = session.Encounter == null ? "Золото за матч: " + reward.Gold
                        : reward.Cards.Count > 0 ? "Добавлены в коллекцию\n" +
                            string.Join("\n", reward.Cards.Select(card => CampaignRewardLabel(session.Profile.Rules, card)))
                        : game.Player1.PlayState == EnginePlayState.WON ? "Победа."
                        : "Бой завершён. Босса можно вызвать снова.";
                }
                catch (Exception error)
                {
                    session.RetryAt = Time.realtimeSinceStartup + 2;
                    log.LogError("CAMPAIGN_SAVE_FAILED " + error);
                }
            }
            if (!gameplay && npcGameplaySeen && session.Result != null) EndCampaignMatch(session.Result);
        }
        else if (npcFailed || staged && !localConnected || npcGameplaySeen && !gameplay)
            EndCampaignMatch("Матч прерван.");
    }

    private static string CampaignRewardLabel(CampaignRules rules, CampaignCardReward card)
    {
        string label = card.CardId;
        try
        {
            string name = NativeCampaignMenu.CardName(rules, card.CardId);
            if (name != card.CardId) label = name + " (" + card.CardId + ")";
        }
        catch (Exception error) { log.LogWarning("CAMPAIGN_REWARD_CARD_NAME " + card.CardId + " " + error.Message); }
        return label + " ×" + card.Copies;
    }

    private static void EndCampaignMatch(string message)
    {
        var session = campaign;
        if (session == null) return;
        if (SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY)
        {
            if (session.ReturnMessage == null) SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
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
        if (campaign != null && campaign.EndScreen == screen && campaign.Native.Game?.State == EngineState.COMPLETE)
        {
            ObserveCampaign(true);
            if (campaign?.Result is string result) EndCampaignMatch(result);
        }
        return false;
    }
}
#endif
