#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Campaigns;
using UnityEngine;
using EngineGame = SabberStoneCore.Model.Game;
using EngineState = SabberStoneCore.Enums.State;

internal static partial class ClientBridge
{
    private sealed class CampaignMatch
    {
        internal NativeCampaignProfile Profile;
        internal NativeMatch Native;
        internal Action<string, bool> Return;
        internal EndGameScreen EndScreen;
        internal float RetryAt;
        internal CampaignMatchReward? Reward;
        internal bool Returning;
        internal bool RewardsStarted;
        internal string ReturnMessage;
        internal bool Interrupted;
        internal bool Arena;
    }

    private static CampaignMatch campaign;
    internal static bool OwnsCampaignMatch => campaign != null;
    internal static bool OwnsCampaignArenaMatch => campaign?.Arena == true;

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

    internal static void StartCampaignMatch(NativeCampaignProfile profile, int seed, Action<string, bool> onReturn,
        NativeCampaignProfile.SavedDeck deck)
    {
        bool complete = deck.Cards.Values.Sum() == profile.Rules.DeckSize;
        var names = NativeLanguageOption.Running == "ruRU" ? CampaignOpponentsRu : CampaignOpponentsEn;
        string alias = names[CampaignNameRandom.Next(names.Length)];
        StartCampaignGame(profile, complete, seed, () => profile.StartRankedMatch(seed, deck, alias), onReturn, null,
            goldenCards: deck.GoldenCards);
    }

    internal static void StartCampaignAdventure(NativeCampaignProfile profile, CampaignEncounter encounter, string opponentName,
        int seed, Action<string, bool> onReturn, NativeCampaignProfile.SavedDeck deck)
    {
        if (!profile.IsAdventureUnlocked(encounter))
            throw new InvalidOperationException("The encounter is unavailable in this era.");
        StartCampaignGame(profile, deck != null || encounter.PlayerHeroId != null, seed, () => profile.StartAdventure(encounter, seed, deck, opponentName), onReturn, encounter,
            goldenCards: deck?.GoldenCards);
    }

    internal static void StartCampaignArena(NativeCampaignProfile profile, DraftBotResult opponent, int seed)
    {
        var names = NativeLanguageOption.Running == "ruRU" ? CampaignOpponentsRu : CampaignOpponentsEn;
        string name = names[seed % names.Length];
        StartCampaignGame(profile, true, seed, () => profile.StartArenaMatch(opponent, name, seed),
            NativeCampaignHub.ReturnFromMatch, null, arena: true);
    }

    private static void StartCampaignGame(NativeCampaignProfile profile, bool completeDeck, int seed, Func<EngineGame> start,
        Action<string, bool> onReturn, CampaignEncounter encounter, bool arena = false, IReadOnlyDictionary<string, int> goldenCards = null)
    {
        if (!campaignMode || staged || GameMgr.Get() == null || Network.Get() == null || !SceneMgr.IsInitialized() || SceneMgr.Get().IsTransitioning())
            throw new InvalidOperationException("The campaign match is not ready.");
        if (!completeDeck)
            throw new InvalidOperationException("Choose a complete deck before starting a match.");
        match = new NativeMatch(Send, profile.Rules.Cards, seed, start, goldenCards);
        match.CampaignEncounter = encounter;
        match.CampaignArena = arena;
        if (encounter == null && !arena)
            match.CampaignLadderOpponent = () => profile.RankedOpponent;
        match.MatchId = matchId = Guid.NewGuid().ToString("N");
        campaign = new CampaignMatch { Profile = profile, Native = match, Return = onReturn, Arena = arena };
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
            if (!gameplay) EndCampaignMatch(session.ReturnMessage, session.Interrupted);
            return;
        }
        if (session.Native.Game?.State == EngineState.COMPLETE)
        {
            if (!session.Reward.HasValue && Time.realtimeSinceStartup >= session.RetryAt)
            {
                try
                {
                    session.Reward = session.Profile.CompleteMatch(session.Native.Game);
                }
                catch (Exception error)
                {
                    session.RetryAt = Time.realtimeSinceStartup + 2;
                    log.LogError("CAMPAIGN_SAVE_FAILED " + error);
                }
            }
            if (gameplay) NativeRewardUI.UpdateCampaignRewards();
            else if (npcGameplaySeen && session.Reward.HasValue) EndCampaignMatch(CampaignRewardSummary(session));
        }
        else if (npcFailed || staged && !localConnected || npcGameplaySeen && !gameplay)
            InterruptCampaignMatch("The campaign match was interrupted.");
    }

    private static string CampaignRewardSummary(CampaignMatch session)
    {
        var reward = session.Reward.Value;
        var lines = new System.Collections.Generic.List<string>();
        if (reward.Gold > 0) lines.Add(NativeCampaignText.Local($"Золото ×{reward.Gold}", $"Gold ×{reward.Gold}"));
        if (reward.Dust > 0) lines.Add(NativeCampaignText.Local($"Чародейская пыль ×{reward.Dust}", $"Arcane Dust ×{reward.Dust}"));
        lines.AddRange(reward.Cards.Select(card => CampaignRewardLabel(session.Profile.Rules, card)));
        if (reward.CardBackId > 0) lines.Add(GameDbf.CardBack.GetRecord(reward.CardBackId)?.Name?.GetString()
            ?? NativeCampaignText.Local("Рубашка карт", "Card back"));
        return lines.Count == 0 ? null : string.Join("\n", lines);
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

    private static void InterruptCampaignMatch(string reason)
    {
        log.LogWarning("CAMPAIGN_MATCH_INTERRUPTED " + reason);
        EndCampaignMatch(NativeCampaignText.MatchInterrupted, interrupted: true);
    }

    private static void EndCampaignMatch(string message, bool interrupted = false)
    {
        var session = campaign;
        if (session == null) return;
        NativeRewardUI.CancelCampaignRewards();
        if (SceneMgr.IsInitialized() && SceneMgr.Get().GetMode() == SceneMgr.Mode.GAMEPLAY)
        {
            if (session.Returning) return;
            session.Returning = true;
            session.ReturnMessage = message;
            session.Interrupted = interrupted;
            SceneMgr.Get().SetNextMode(session.Arena && !interrupted ? SceneMgr.Mode.DRAFT : SceneMgr.Mode.HUB);
            return;
        }
        if (session.Reward.HasValue)
            NativeCampaignQuests.QueueProgress(session.Profile, session.Reward.Value.Missions);
        session.Profile.CancelMatch();
        NativeMatchmaking.Cancel();
        campaign = null;
        ClearLocalStage();
        if (session.Arena && !interrupted)
        {
            var scene = SceneMgr.Get();
            if (scene.GetMode() != SceneMgr.Mode.DRAFT) scene.SetNextMode(SceneMgr.Mode.DRAFT);
        }
        else session.Return(message, interrupted);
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
            && session.Native.Game?.State == EngineState.COMPLETE && NativeResultsUI.CanContinueCelebration(screen))
        {
            ObserveCampaign(true);
            if (!session.Reward.HasValue) return false;
            session.RewardsStarted = true;
            if (session.Arena)
            {
                EndCampaignMatch(null);
                return false;
            }
            try
            {
                var reward = session.Reward.Value;
                var cards = reward.Cards.Select(card => new CardRewardData(
                    NativeMatch.TransportCardId(session.Profile.Rules.Cards.ClientIdFor(card.CardId) ?? card.CardId),
                    TAG_PREMIUM.NORMAL, card.Copies));
                if (NativeRewardUI.BeginCampaignRewards(session.Native.MatchId, screen, reward.Gold, reward.Dust, cards,
                    opened => { if (ReferenceEquals(campaign, session)) EndCampaignMatch(opened ? null : CampaignRewardSummary(session)); }, reward.CardBackId))
                    return false;
            }
            catch (Exception error) { log.LogWarning("CAMPAIGN_REWARD_PRESENTATION " + error); }
            EndCampaignMatch(CampaignRewardSummary(session));
        }
        return false;
    }
}
#endif
