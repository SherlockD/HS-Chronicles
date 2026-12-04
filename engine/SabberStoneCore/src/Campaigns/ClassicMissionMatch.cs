using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Campaigns
{
    internal static class ClassicMissionMatch
    {
        private sealed class Evidence
        {
            internal IReadOnlyDictionary<string, int> StartingDeck;
            internal int BehindOnTurn;
            internal bool RetookBoard;
        }

        // Only the original campaign match is observed. Bot simulations and history packets are independent.
        private static readonly ConditionalWeakTable<Game, Evidence> Tracked = new ConditionalWeakTable<Game, Evidence>();

        internal static Game Track(Game game, bool hasMissions)
        {
            if (hasMissions)
                Tracked.Add(game, new Evidence { StartingDeck = game.Player1.DeckCards
                    .GroupBy(card => card.Id).ToDictionary(group => group.Key, group => group.Count()) });
            return game;
        }

        internal static IReadOnlyDictionary<string, int> StartingDeck(Game game) => Tracked.TryGetValue(game, out var evidence)
            ? evidence.StartingDeck : throw new System.InvalidOperationException("The initial campaign deck was not recorded.");

        internal static void TurnStarted(Game game)
        {
            if (game.CurrentPlayer == game.Player1 && Tracked.TryGetValue(game, out var evidence))
                evidence.BehindOnTurn = game.Player1.BoardZone.Count < game.Player2.BoardZone.Count ? game.Turn : -1;
        }

        internal static void TurnEnded(Game game)
        {
            if (game.CurrentPlayer == game.Player1 && Tracked.TryGetValue(game, out var evidence) &&
                evidence.BehindOnTurn == game.Turn && game.Player1.BoardZone.Count > game.Player2.BoardZone.Count)
                evidence.RetookBoard = true;
        }

        internal static void Record(Game game, ClassicMissions missions, CampaignEraContent content, bool ranked, bool won)
        {
            var query = game.HistoryFacts.Query;
            int player = game.Player1.Id;
            int opponent = game.Player2.Id;
            var turns = new HashSet<int>(query.Events<TurnStartedFact>()
                .Where(turn => turn.ControllerId == player && turn.TurnsTaken <= 2).Select(turn => turn.Turn));
            var plays = query.Plays().Where(play => play.ControllerId == player).ToArray();
            var powers = query.PlayerActions().Where(action => action.ControllerId == player &&
                action.Kind == HistoryPlayerActionKind.HeroPower).ToArray();
            var deaths = query.Deaths().ToArray();
            var kills = deaths.Where(death => death.ControllerId == opponent && death.SourceControllerId == player).ToArray();
            var damage = query.Damage().ToDictionary(hit => hit.Sequence);
            var attacks = query.AttacksFinished().Where(attack => attack.ControllerId == player && attack.ReachedCombat &&
                attack.Origin == HistoryAttackOrigin.Player).ToArray();
            var killingAttacks = kills.Where(death => damage.TryGetValue(death.FatalDamageSequence, out var hit) && hit.AttackId != 0)
                .ToLookup(death => damage[death.FatalDamageSequence].AttackId);
            var spells = new HashSet<long>(query.Casts().Where(cast => cast.ControllerId == player).Select(cast => cast.CastId));

            if (ranked && plays.Any(play => play.StartedInDeck && missions.Acquired(play.Definition.ReadDefinition().Id)))
                missions.Add(ClassicMissionId.Upgrade, 1);
            if (ranked && content.HasGvgMissions) RecordGvgPlays(missions, plays);
            missions.Add(ClassicMissionId.Opening, plays.Count(play => turns.Contains(play.Turn) && play.PaidCost is 1 or 2));
            if (powers.Length > 0) missions.Add(ClassicMissionId.HeroPower, 1);
            missions.Add(ClassicMissionId.Trade, attacks.Count(attack => attack.AttackerType == CardType.MINION &&
                killingAttacks[attack.AttackId].Any(death => death.EntityId == attack.TargetId) &&
                !deaths.Any(death => death.EntityId == attack.AttackerId && death.Sequence > attack.AttackId &&
                    (death.Sequence < attack.Sequence || damage.TryGetValue(death.FatalDamageSequence, out var hit) &&
                        hit.AttackId == attack.AttackId))));
            missions.Add(ClassicMissionId.Deathrattles, query.DeathrattlesResolved().Count(fact => fact.ControllerId == player));
            missions.Add(ClassicMissionId.SpellRemoval, kills.Count(death => spells.Contains(death.CastId) ||
                (game.IdEntityDic.TryGetValue(death.SourceId, out var source) && source is Spell)));

            Tracked.TryGetValue(game, out var evidence);
            if (evidence?.RetookBoard == true) missions.Add(ClassicMissionId.RetakeBoard, 1);
            if (attacks.Any(attack => attack.AttackerType == CardType.MINION && plays.Any(play =>
                play.EntityId == attack.AttackerId && play.CardType == CardType.MINION && play.PaidCost >= 6 &&
                play.Sequence < attack.AttackId)))
                missions.Add(ClassicMissionId.HeavyMinion, 1);
            if (won && query.HealthChanges().Any(change => change.ControllerId == player && change.NewHealth is > 0 and <= 10))
                missions.Add(ClassicMissionId.Comeback, 1);
            if (kills.Where(death => death.ActiveControllerId == player).GroupBy(death => death.Turn).Any(turn => turn.Count() >= 3) ||
                damage.Values.Where(hit => hit.ControllerId == player && hit.ActiveControllerId == player &&
                    hit.VictimType == CardType.HERO && hit.VictimControllerId == opponent).GroupBy(hit => hit.Turn)
                    .Any(turn => turn.Sum(hit => (long)hit.Amount) >= 10))
                missions.Add(ClassicMissionId.DecisiveTurn, 1);
        }

        private static void RecordGvgPlays(ClassicMissions missions, CardPlayedFact[] plays)
        {
            var mechTurns = plays.Where(play => play.CardType == CardType.MINION &&
                play.Definition.ReadDefinition().IsRace(Race.MECHANICAL)).Select(play => play.Turn).ToArray();
            var sparePartTurns = plays.Where(play => play.CardType == CardType.SPELL &&
                play.Definition.ReadDefinition()[GameTag.SPARE_PART] > 0).Select(play => play.Turn).ToArray();
            missions.Add(ClassicMissionId.GvgMechs, mechTurns.Length);
            missions.Add(ClassicMissionId.GvgSpareParts, sparePartTurns.Length);
            if (mechTurns.Intersect(sparePartTurns).Any()) missions.Add(ClassicMissionId.GvgWorkshop, 1);
        }
    }
}
