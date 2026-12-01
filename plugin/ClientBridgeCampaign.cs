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
        internal CampaignMatchReward Reward;
        internal bool Returning;
        internal bool RewardsStarted;
        internal string Result;
        internal string ReturnMessage;
    }

    private static CampaignMatch campaign;
    internal static bool OwnsCampaignMatch => campaign != null;

    private static readonly string[] CampaignOpponentsRu =
    {
        "ГномНаТабуретке", "МурлокБезЛужи", "Тостомант", "ХмельныйЭлементаль", "КротСПеченькой",
        "ДворфНаПерерыве", "ЧайныйОгр", "ГоблинСКупоном", "ОркВТапочках", "БарсукСТопором",
        "СэрКрошки", "ВорчливыйТотем", "ТролльВПанаме", "МагБезЧайника", "МокрыйФитиль"
    };
    private static readonly string[] CampaignOpponentsEn =
    {
        "StoolGnome", "PuddlelessMurloc", "Toastomancer", "HoppyElemental", "CookieMole",
        "DwarfOnBreak", "TeaOgre", "CouponGoblin", "OrcInSlippers", "AxeBadger",
        "SirCrumbs", "GrumpyTotem", "BucketHatTroll", "KettlelessMage", "SoggyFuse"
    };
    private static readonly System.Random CampaignNameRandom = new System.Random();

    internal static void StartCampaignMatch(NativeCampaignProfile profile, int seed, Action<string> onReturn,
        NativeCampaignProfile.SavedDeck deck)
    {
        bool complete = deck.Cards.Values.Sum() == profile.Rules.DeckSize;
        var names = NativeLanguageOption.Running == "ruRU" ? CampaignOpponentsRu : CampaignOpponentsEn;
        string alias = names[CampaignNameRandom.Next(names.Length)];
        StartCampaignGame(profile, complete, seed, () => profile.StartRankedMatch(seed, deck, alias), onReturn, null);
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
        if (encounter == null)
        {
            match.CampaignLadderOpponent = () => profile.RankedOpponent;
            match.CampaignLadderStars = profile.Ladder.StarIndex;
        }
        match.MatchId = matchId = Guid.NewGuid().ToString("N");
        campaign = new CampaignMatch { Profile = profile, Native = match, Return = onReturn, Encounter = encounter };
        npcFailed = false;
        try
        {
            ConfigureNativeMatch();
            QueueLocalGame(encounter == null, null, encounter?.ScenarioId ?? 0, encounter?.BoardId ?? 0);
        }
        catch
        {
            campaign = null;
            NativeMatchmaking.Cancel();
            ClearLocalStage();
            throw;
        }
    }

    private static void ObserveCampaign(bool gameplay)
    {
        var session = campaign;
        if (session == null) return;
        if (session.Returning)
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
                    var reward = session.Reward = session.Profile.CompleteMatch(game);
                    session.Result = session.Encounter == null
                        ? reward.Gold > 0 || reward.Dust > 0
                            ? $"Золото за матч: {reward.Gold}\nЧародейская пыль: {reward.Dust}"
                            : "Матч завершён."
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
            if (gameplay) NativeRewardUI.UpdateCampaignRewards();
            else if (npcGameplaySeen && session.Result != null) EndCampaignMatch(session.Result);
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
        NativeRewardUI.CancelCampaignRewards();
        if (SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY)
        {
            if (session.Returning) return;
            session.Returning = true;
            session.ReturnMessage = message;
            SceneMgr.Get().SetNextMode(SceneMgr.Mode.HUB);
            return;
        }
        session.Profile.CancelMatch();
        NativeMatchmaking.Cancel();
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
        var session = campaign;
        if (session != null && !session.Returning && !session.RewardsStarted && session.EndScreen == screen
            && session.Native.Game?.State == EngineState.COMPLETE)
        {
            ObserveCampaign(true);
            if (session.Result == null) return false;
            session.RewardsStarted = true;
            var reward = session.Reward;
            if (session.Encounter != null || !NativeRewardUI.BeginCampaignRewards(session.Native.MatchId, screen,
                reward.Gold, reward.Dust, opened => EndCampaignMatch(opened ? null : session.Result)))
                EndCampaignMatch(session.Result);
        }
        return false;
    }
}
#endif
