using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Campaigns
{
    public static partial class CampaignPilot
    {
        private static bool IsPyromancer(Minion minion) => minion.Card.Id == "NEW1_020" && !minion.IsSilenced;
        private static bool IsDoomsayer(Minion minion) => minion.Card.Id == "NEW1_021" && !minion.IsSilenced;

        private static Game WithoutPyromancerTriggers(Game view, int ownerId)
        {
            var copy = view.CloneForSimulation(0);
            foreach (var minion in copy.ControllerById(ownerId).BoardZone.Interactable.Where(IsPyromancer))
                minion.ActivatedTrigger?.Remove();
            return copy;
        }

        // The spell already has a score. Add only what the after-cast triggers change.
        private static double PyromancerSwing(Game view, Game withoutTriggers, int ownerId, PlayerTask spell)
        {
            var actual = CampaignTactics.Apply(view, ownerId, spell, allowDraw: true);
            var spellOnly = CampaignTactics.Apply(withoutTriggers, ownerId, spell, allowDraw: true);
            return actual == null || spellOnly == null ? 0 :
                ClearPositionValue(actual.ControllerById(ownerId)) - ClearPositionValue(spellOnly.ControllerById(ownerId));
        }

        private static PlayerTask ChooseBeforeDoomsayer(Game view, int ownerId, IEnumerable<PlayerTask> ordered)
        {
            var pass = ordered.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN);
            if (pass == null) return null;
            var passed = CampaignTactics.Apply(view, ownerId, pass, allowDraw: true);
            if (passed == null) return null;
            double best = ClearPositionValue(passed.ControllerById(ownerId));
            PlayerTask chosen = pass;
            foreach (var action in ordered)
            {
                if (action == pass) continue;
                var position = CampaignTactics.Apply(view, ownerId, action, allowDraw: true);
                // A partial hit can save the whole board when the other ready attackers finish the job.
                if (position?.State == State.RUNNING && action.Target is Minion victim && victim.Controller.Id != ownerId
                    && IsDoomsayer(victim) && position.IdEntityDic[victim.Id] is Minion damaged
                    && (damaged.Health < victim.Health || victim.HasDivineShield && !damaged.HasDivineShield))
                {
                    while (position?.State == State.RUNNING && position.CurrentPlayer.Choice == null)
                    {
                        var target = position.IdEntityDic[victim.Id] as Minion;
                        if (target == null || target.Zone != position.CurrentOpponent.BoardZone || !IsDoomsayer(target)) break;
                        var hit = position.CurrentPlayer.Options().FirstOrDefault(task => IsAttack(task) && task.Target == target);
                        if (hit == null) break;
                        position = CampaignTactics.Apply(position, ownerId, hit);
                    }
                }
                if (position?.State == State.RUNNING)
                    position = CampaignTactics.Apply(position, ownerId, pass, allowDraw: true);
                if (position == null) continue;
                double score = ClearPositionValue(position.ControllerById(ownerId));
                if (score <= best) continue;
                best = score;
                chosen = action;
            }
            return chosen;
        }

        private static double ClearPositionValue(Controller player)
        {
            if (player.PlayState == PlayState.WON) return 10000;
            if (player.PlayState == PlayState.LOST) return -10000;
            return Value(player) - Value(player.Opponent);

            static double Value(Controller side) => side.BoardZone.Interactable.Sum(Worth) +
                .65 * (side.Hero.Health + side.Hero.Armor) + 1.5 * side.HandZone.Count +
                1.5 * side.SecretZone.Count + .7 * (side.Hero.Weapon?.AttackDamage * side.Hero.Weapon?.Durability ?? 0);
        }
    }
}
