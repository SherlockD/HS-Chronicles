using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Exceptions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Campaigns
{
    // Both the client and the simulator use this bounded search over the match's card definitions.
    internal static class CampaignTactics
    {
        private const int Width = 5, Depth = 8, Attempts = 84;
        private const int DefenseActions = 24, ReplyAttempts = 32;

        private sealed class Line
        {
            public Game Position { get; }
            public PlayerTask First { get; }
            public int Score { get; }

            public Line(Game position, PlayerTask first, int score)
            {
                Position = position;
                First = first;
                Score = score;
            }
        }

        internal static PlayerTask FindLethal(Controller own, IReadOnlyList<PlayerTask> legal)
        {
            if (own.Choice != null) return null;
            int candidates = legal.Count(IsCandidate);
            if (candidates == 0) return null;
            int budget = Math.Min(Attempts, 48 + 6 * candidates);
            var position = CreateView(own);
            return position == null ? null : SearchLethal(position, own.Id, legal, budget);
        }

        internal static PlayerTask SearchLethal(Game position, int ownerId, IReadOnlyList<PlayerTask> legal,
            int budget = Attempts, Func<PlayerTask, bool> include = null)
        {
            var front = new[] { new Line(position, null, 0) };
            for (int depth = 0; depth < Depth && front.Length > 0 && budget > 0; depth++)
            {
                var next = new List<Line>();
                foreach (var line in front)
                {
                    if (budget <= 0) break;
                    var player = line.Position.ControllerById(ownerId);
                    var options = line.First == null ? legal : player.Options();
                    foreach (var action in Candidates(options, include).Take(Math.Min(budget, depth == 0 ? 16 : 5)))
                    {
                        if (budget <= 0) break;
                        budget--;
                        var result = Apply(line.Position, ownerId, action);
                        if (result == null) continue;
                        var after = result.ControllerById(ownerId);
                        var first = line.First ?? action;
                        if (after.PlayState == PlayState.WON) return first;
                        if (result.State != State.RUNNING || after.Choice != null) continue;
                        if (CanFinishWithAttacks(result, after, ref budget))
                            return first;
                        next.Add(new Line(result, first, Score(after)));
                    }
                }
                // A tempting first play must not fill the beam with near-identical permutations.
                front = next.OrderByDescending(line => line.Score).GroupBy(line => line.First)
                    .SelectMany(group => group.Select((line, index) => (Line: line, Rank: index)))
                    .OrderBy(item => item.Rank).ThenByDescending(item => item.Line.Score)
                    .Take(Width).Select(item => item.Line).ToArray();
            }
            return null;
        }

        internal static bool CanFinishWithAttacks(Game position, Controller own, ref int budget)
        {
            if (own.Opponent.BoardZone.AnyInteractable(minion => minion.HasTaunt && !minion.HasStealth))
                return false;
            int face = ReadyAttack(own);
            if (face < own.Opponent.Hero.Health + own.Opponent.Hero.Armor) return false;
            while (budget > 0)
            {
                var attack = position.CurrentPlayer.Options().FirstOrDefault(IsFaceAttack);
                if (attack == null) return false;
                budget--;
                position = Apply(position, own.Id, attack);
                if (position == null) return false;
                if (position.ControllerById(own.Id).PlayState == PlayState.WON) return true;
                if (position.State != State.RUNNING || position.CurrentPlayer.Choice != null) return false;
            }
            return false;

        }

        private static bool IsAttack(PlayerTask task) =>
            task.PlayerTaskType is PlayerTaskType.MINION_ATTACK or PlayerTaskType.HERO_ATTACK;

        private static bool IsFaceAttack(PlayerTask task) => IsAttack(task) && task.Target == task.Controller.Opponent.Hero;

        private static bool IsCandidate(PlayerTask task) =>
            (task.PlayerTaskType is PlayerTaskType.PLAY_CARD or PlayerTaskType.HERO_POWER or
                PlayerTaskType.HERO_ATTACK or PlayerTaskType.MINION_ATTACK) && !(task.Source is Unknown);

        private static IEnumerable<PlayerTask> Candidates(IEnumerable<PlayerTask> options, Func<PlayerTask, bool> include) => options
            .Where(task => IsCandidate(task) && (include == null || include(task)))
            .GroupBy(task => (task.PlayerTaskType, task.Source?.Id))
            .SelectMany(group => group.OrderByDescending(task => task.Target == task.Controller.Opponent.Hero)
                .Select((task, index) => (Task: task, Variant: index)))
            .OrderBy(item => item.Variant)
            // The fast path already tries sequences of face attacks. Leave room for setup actions.
            .ThenBy(item => IsFaceAttack(item.Task))
            .ThenByDescending(item => item.Task.Target == item.Task.Controller.Opponent.Hero)
            .ThenBy(item => item.Task.Source?.Cost ?? 0)
            .Select(item => item.Task);

        private static int Score(Controller player)
        {
            var enemy = player.Opponent;
            int attack = ReadyAttack(player);
            int taunt = enemy.BoardZone.Interactable.Where(minion => minion.HasTaunt && !minion.HasStealth)
                .Sum(minion => minion.Health + (minion.HasDivineShield ? 2 : 0));
            // Ready attack can still be amplified by buffs. Preserve setup lines alongside already-dealt damage.
            return -(enemy.Hero.Health + enemy.Hero.Armor) * 4 + attack * 5 - taunt * 3 +
                player.RemainingMana * 2 + player.HandZone.Count;
        }

        private static int ReadyAttack(Controller player)
        {
            int attack = player.BoardZone.Interactable.Where(minion => minion.CanAttack ||
                minion.HasCharge && minion.NumAttacksThisTurn == 0 && !minion.IsFrozen && !minion.CantAttack)
                .Sum(AttackLeft);
            return player.Hero.CanAttack ? attack + AttackLeft(player.Hero) : attack;

            static int AttackLeft(Character attacker) =>
                attacker.AttackDamage * Math.Max(0, CombatRules.AttackLimit(attacker) - attacker.NumAttacksThisTurn);
        }

        internal static bool UnderPressure(Controller own) => Pressure(own) >= 0;

        private static long Pressure(Controller own)
        {
            var enemy = own.Opponent;
            long swings = enemy.BoardZone.Interactable.Where(minion => !minion.IsFrozen && !minion.CantAttack)
                .Sum(minion => (long)minion.AttackDamage * CombatRules.AttackLimit(minion));
            if (!enemy.Hero.IsFrozen && enemy.Hero.Weapon != null)
                swings += (long)enemy.Hero.Weapon.AttackDamage * CombatRules.AttackLimit(enemy.Hero);
            // Leave room for a damaging hero power. The reply search verifies actual damage and blockers.
            int power = DamageArithmetic.Double(DamageArithmetic.Add(3, enemy.Hero.HeroPowerDamage),
                enemy.ControllerAuraEffects[GameTag.HERO_POWER_DOUBLE]);
            if (enemy.RestoreToDamage)
                power = Math.Max(power, HealingRules.Amount(enemy.Hero.HeroPower, 3));
            return swings + power - Life(own.Hero);
        }

        internal static bool HarmsOwnHero(Game view, Controller own, PlayerTask task)
        {
            if (view == null) return false;
            var result = Apply(view, own.Id, task, allowDraw: true);
            if (result == null) return false;
            var after = result.ControllerById(own.Id);
            return after.PlayState == PlayState.LOST || Life(after.Hero) < Life(own.Hero) ||
                after.Hero.IsFrozen && !own.Hero.IsFrozen;
        }

        internal static PlayerTask FindDefense(Game view, int ownerId, IEnumerable<PlayerTask> ordered)
        {
            if (view == null || VisibleReplyWins(view, ownerId) != true) return null;

            // Prefer the existing score among moves that prevent the demonstrated lethal.
            PlayerTask lowerPressure = null;
            long lowestPressure = Pressure(view.ControllerById(ownerId));
            foreach (var task in ordered.Where(IsCandidate).Take(DefenseActions))
            {
                var defended = Apply(view, ownerId, task, allowDraw: true);
                if (defended == null) continue;
                bool? loses = VisibleReplyWins(defended, ownerId);
                if (loses == false) return task;
                if (loses.HasValue) continue;

                // When a reply is inconclusive, favor the biggest reduction in visible pressure.
                long pressure = Pressure(defended.ControllerById(ownerId));
                if (pressure < lowestPressure)
                {
                    lowerPressure = task;
                    lowestPressure = pressure;
                }
            }
            return lowerPressure;
        }

        private static bool? VisibleReplyWins(Game position, int ownerId)
        {
            var own = position.ControllerById(ownerId);
            if (position.State != State.RUNNING) return own.PlayState == PlayState.LOST;
            if (own.Choice != null) return null;
            var reply = Apply(position, ownerId, EndTurnTask.Any(own), allowDraw: true);
            if (reply == null) return null;
            int remaining = ReplyAttempts;
            return SearchVisibleReply(reply, ownerId, ref remaining);
        }

        private static bool? SearchVisibleReply(Game position, int ownerId, ref int remaining)
        {
            if (position.State != State.RUNNING) return position.ControllerById(ownerId).PlayState == PlayState.LOST;
            var enemy = position.CurrentPlayer;
            if (enemy.Choice != null || enemy.Id == ownerId) return null;

            var actions = enemy.Options().Where(task => IsAttack(task) || task.PlayerTaskType == PlayerTaskType.HERO_POWER)
                .OrderByDescending(IsFaceAttack);
            bool complete = true;
            foreach (var action in actions)
            {
                if (remaining-- <= 0) return null;
                var next = Apply(position, ownerId, action, allowDraw: true);
                bool? wins = next == null ? null : SearchVisibleReply(next, ownerId, ref remaining);
                if (wins == true) return true;
                complete &= wins.HasValue;
            }
            // An unprojectable or truncated reply cannot certify safety.
            return complete ? false : (bool?)null;
        }

        private static long Life(Hero hero) => (long)hero.Health + hero.Armor;

        internal static Game CreateView(Controller own, bool hideOpponentSecrets = false)
        {
            // Hidden secrets can change the outcome of an otherwise deterministic line.
            if (!hideOpponentSecrets && own.Opponent.SecretZone.Any(secret => secret.IsSecret)) return null;
            var copy = own.Game.CloneForSimulation(0);
            var player = copy.ControllerById(own.Id);
            if (hideOpponentSecrets)
                foreach (var secret in player.Opponent.SecretZone.Where(secret => secret.IsSecret).ToArray())
                    Mask(copy, secret);
            foreach (var card in player.Opponent.HandZone.ToArray()) Mask(copy, card);
            foreach (var side in new[] { player, player.Opponent })
            {
                side.DeckCards.Clear();
                foreach (var card in side.DeckZone.ToArray()) Mask(copy, card);
            }
            copy.ProjectHistoryForFairView(own.PlayerId);
            return copy;
        }

        private static void Mask(Game game, IPlayable card)
        {
            card.ActivatedTrigger?.Remove();
            card.OngoingEffect?.Remove();
            var player = card.Controller;
            var zone = card.Zone;
            bool isSecret = zone is SecretZone;
            var hidden = new Unknown(player, new Dictionary<GameTag, int>
            {
                [GameTag.CONTROLLER] = player.PlayerId,
                [GameTag.ZONE] = (int)(isSecret ? Enums.Zone.SETASIDE : zone.Type),
                [GameTag.ZONE_POSITION] = isSecret ? 0 : card.ZonePosition + 1
            }, card.Id);
            if (zone is SecretZone secrets)
            {
                secrets.Remove((Spell)card);
                player.SetasideZone.Add(hidden);
            }
            else ((Zone<IPlayable>)zone).ChangeEntity(card, hidden);
            game.IdEntityDic[card.Id] = hidden;
        }

        internal static Game Apply(Game position, int ownerId, PlayerTask action, bool allowDraw = false)
        {
            var result = position.CloneForSimulation(0);
            var player = result.ControllerById(action.Controller.Id);
            var forOwner = result.ControllerById(ownerId);
            int hiddenBefore = forOwner.HandZone.Count(card => card is Unknown);
            int enemyHiddenBefore = forOwner.Opponent.HandZone.Count(card => card is Unknown);
            var target = action.ActionTarget == null ? null : result.IdEntityDic[action.ActionTarget.Id];
            var source = action.Source == null ? null : result.IdEntityDic[action.Source.Id];
            PlayerTask task = action.PlayerTaskType switch
            {
                PlayerTaskType.PLAY_CARD => new PlayCardTask(player, source, target,
                    ((PlayCardTask)action).ZonePosition, action.ChooseOne, action.SkipPrePhase),
                PlayerTaskType.HERO_POWER => HeroPowerTask.Any(player, target as ICharacter,
                    action.ChooseOne, action.SkipPrePhase, source?.Id ?? 0),
                PlayerTaskType.MINION_ATTACK => MinionAttackTask.Any(player, source as Minion, target as ICharacter, action.SkipPrePhase),
                PlayerTaskType.HERO_ATTACK => HeroAttackTask.Any(player, target as ICharacter, action.SkipPrePhase),
                PlayerTaskType.END_TURN => EndTurnTask.Any(player),
                _ => null
            };
            if (task == null || source is Unknown) return null;

            bool random = false;
            result.RandomHappenedEvent += (_, happened) => random |= happened;
            try
            {
                if (!result.Process(task) || random || result.Random.DrawCount != 0) return null;
            }
            catch (SabberStoneExceptions)
            {
                // Some effects require a hidden entity to have a definition. This projected line is unavailable.
                return null;
            }
            if (!allowDraw && (forOwner.HandZone.Count(card => card is Unknown) != hiddenBefore ||
                forOwner.Opponent.HandZone.Count(card => card is Unknown) != enemyHiddenBefore))
                return null;
            return result;
        }

        // Project the known board response. The opponent's hidden hand stays masked throughout.
        internal static Game AfterVisibleReply(Game position, int ownerId)
        {
            var own = position.ControllerById(ownerId);
            if (own.Choice != null || position.State != State.RUNNING) return null;
            var reply = Apply(position, ownerId, EndTurnTask.Any(own), allowDraw: true);
            for (int remaining = 20; remaining > 0 && reply?.State == State.RUNNING; remaining--)
            {
                var enemy = reply.CurrentPlayer;
                if (enemy.Choice != null || enemy.Id == ownerId) return null;
                var options = enemy.Options();
                var attack = options.FirstOrDefault(IsFaceAttack);
                if (attack == null)
                {
                    // A blocked face attack can become legal after a trade. This reply model cannot certify that line.
                    if (options.Any(IsAttack)) return null;
                    Game stronger = null;
                    int best = ReplyScore(enemy);
                    foreach (var power in options.Where(task => task.PlayerTaskType == PlayerTaskType.HERO_POWER))
                    {
                        var powered = Apply(reply, ownerId, power);
                        if (powered == null) continue;
                        if (powered.ControllerById(ownerId).PlayState == PlayState.LOST) return null;
                        int value = ReplyScore(powered.ControllerById(enemy.Id));
                        if (value <= best) continue;
                        stronger = powered;
                        best = value;
                    }
                    if (stronger == null) return Apply(reply, ownerId, EndTurnTask.Any(enemy), allowDraw: true);
                    reply = stronger;
                    continue;
                }
                reply = Apply(reply, ownerId, attack);
            }
            return null;
        }

        private static int ReplyScore(Controller enemy) => (enemy.Hero.Health + enemy.Hero.Armor -
            enemy.Opponent.Hero.Health - enemy.Opponent.Hero.Armor) * 6 + enemy.Hero.AttackDamage * 4 +
            enemy.BoardZone.Interactable.Sum(minion => minion.AttackDamage + minion.Health) -
            enemy.Opponent.BoardZone.Interactable.Sum(minion => minion.AttackDamage + minion.Health) -
            enemy.Opponent.SecretZone.Count * 5;
    }
}
