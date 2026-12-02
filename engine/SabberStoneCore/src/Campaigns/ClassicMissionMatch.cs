using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Campaigns
{
    internal static class ClassicMissionMatch
    {
        private sealed class Evidence
        {
            internal CardClass HeroClass;
            internal int BehindOnTurn;
            internal bool RetookBoard;
            internal int Healed, Recruits, Totems, Armor;
            internal readonly HashSet<long> DaggerAttacks = new HashSet<long>();
        }

        // Only the original campaign match is observed. Bot simulations and history packets are independent.
        private static readonly ConditionalWeakTable<Game, Evidence> Tracked = new ConditionalWeakTable<Game, Evidence>();

        internal static Game Track(Game game, Card hero)
        {
            if (game.CampaignCards.Id == CampaignEraCatalog.FirstEraId)
                Tracked.Add(game, new Evidence { HeroClass = hero.Class });
            return game;
        }

        internal static CardClass HeroClass(Game game) =>
            Tracked.TryGetValue(game, out var evidence) ? evidence.HeroClass : game.Player1.HeroClass;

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

        internal static void Healed(IPlayable source, ICharacter target, int amount)
        {
            if (amount > 0 && target is Minion && target.Controller == source?.Controller &&
                target.Controller == target.Game.Player1 && Tracked.TryGetValue(target.Game, out var evidence))
                evidence.Healed = DamageArithmetic.Add(evidence.Healed, amount);
        }

        internal static void Summoned(IEntity source, IPlayable target)
        {
            if (source is HeroPower && target.Controller == target.Game.Player1 &&
                source.Controller == target.Controller && Tracked.TryGetValue(target.Game, out var evidence))
            {
                if (source.Card.Id == "CS2_101") evidence.Recruits++;
                if (source.Card.Id == "CS2_049") evidence.Totems++;
            }
        }

        internal static void ArmorGained(IEntity source, ICharacter target, int amount)
        {
            if (amount > 0 && source?.Card.Id == "CS2_102" && source.Controller == target.Controller &&
                target.Controller == target.Game.Player1 && Tracked.TryGetValue(target.Game, out var evidence))
                evidence.Armor = DamageArithmetic.Add(evidence.Armor, amount);
        }

        internal static void CombatStarted(ICharacter source, long attackId)
        {
            if (source is Hero hero && hero.Controller == hero.Game.Player1 && hero.Weapon?.Card.Id == "CS2_082" &&
                Tracked.TryGetValue(hero.Game, out var evidence))
                evidence.DaggerAttacks.Add(attackId);
        }

        internal static void Record(Game game, ClassicMissions missions, bool ranked, bool won)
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

            string CardId(int entityId) => game.IdEntityDic.TryGetValue(entityId, out var entity) ? entity.Card.Id : null;
            switch (HeroClass(game))
            {
                case CardClass.DRUID:
                    missions.Add(ClassicMissionId.Druid, attacks.Count(attack => attack.AttackerType == CardType.HERO &&
                        killingAttacks[attack.AttackId].Any(death => death.EntityId == attack.TargetId) &&
                        powers.Any(power => power.Turn == attack.Turn && power.Sequence < attack.AttackId &&
                            CardId(power.SourceId) == "CS2_017")));
                    break;
                case CardClass.HUNTER:
                    missions.Add(ClassicMissionId.Hunter, damage.Values.Where(hit => hit.ControllerId == player &&
                        hit.Cause == HistoryDamageCause.HeroPower && CardId(hit.SourceId) == "DS1h_292")
                        .Aggregate(0, (total, hit) => DamageArithmetic.Add(total, hit.Amount)));
                    break;
                case CardClass.MAGE:
                    missions.Add(ClassicMissionId.Mage, kills.Count(death => CardId(death.SourceId) == "CS2_034"));
                    break;
                case CardClass.PALADIN:
                    missions.Add(ClassicMissionId.Paladin, evidence?.Recruits ?? 0);
                    break;
                case CardClass.PRIEST:
                    missions.Add(ClassicMissionId.Priest, evidence?.Healed ?? 0);
                    break;
                case CardClass.ROGUE:
                    missions.Add(ClassicMissionId.Rogue, attacks.Count(attack => evidence?.DaggerAttacks.Contains(attack.AttackId) == true &&
                        killingAttacks[attack.AttackId].Any(death => death.EntityId == attack.TargetId)));
                    break;
                case CardClass.SHAMAN:
                    missions.Add(ClassicMissionId.Shaman, evidence?.Totems ?? 0);
                    break;
                case CardClass.WARLOCK:
                    missions.Add(ClassicMissionId.Warlock, query.HandEntries().Count(entry => entry.ControllerId == player &&
                        entry.EntryKind == HistoryHandEntryKind.Draw && CardId(entry.SourceId) == "CS2_056"));
                    break;
                case CardClass.WARRIOR:
                    missions.Add(ClassicMissionId.Warrior, evidence?.Armor ?? 0);
                    break;
            }
        }
    }
}
