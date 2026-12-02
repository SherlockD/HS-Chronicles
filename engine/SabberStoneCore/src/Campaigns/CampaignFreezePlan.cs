using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignFreezePlan
    {
        private const string FreezeBoard = "CS2_026", Doomsayer = "NEW1_021", SetHealth = "EX1_561";

        internal static PlayerTask PrepareFinish(Controller own, IReadOnlyList<PlayerTask> legal, int handDamage)
        {
            var pass = legal.FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.END_TURN);
            if (pass == null) return null;
            var enemy = own.Opponent.Hero;
            var defenses = legal.Where(IsSetup)
                .Where(task => task.Source.Card.Id != SetHealth || task.Target == enemy)
                .GroupBy(task => task.Source.Card.Id).Select(group => group.First()).ToArray();
            int minimumLife = enemy.Health + enemy.Armor;
            if (defenses.Any(task => task.Source.Card.Id == SetHealth) && enemy.Health > 15)
                minimumLife = 15 + enemy.Armor;
            // This estimate is only a gate for starting a simulation. The engine verifies the working line.
            if (handDamage < minimumLife) return null;
            if (defenses.Length == 0 && !own.Opponent.BoardZone.AnyInteractable()) return null;
            var view = CampaignTactics.CreateView(own);
            if (view == null) return null;

            PlayerTask best = null;
            int bestScore = int.MinValue;
            Consider(view, pass, 0);
            foreach (var defense in defenses)
            {
                var defended = CampaignTactics.Apply(view, own.Id, defense);
                if (defended == null) continue;
                Consider(defended, defense, 1);
                string partner = defense.Source.Card.Id == FreezeBoard ? Doomsayer :
                    defense.Source.Card.Id == Doomsayer ? FreezeBoard : null;
                if (partner == null) continue;
                var second = defended.CurrentPlayer.Options().FirstOrDefault(task =>
                    task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == partner);
                if (second != null)
                    Consider(CampaignTactics.Apply(defended, own.Id, second), defense, 2);
            }
            return best;

            void Consider(Game defended, PlayerTask first, int spent)
            {
                if (defended == null) return;
                var projected = CampaignTactics.AfterVisibleReply(defended, own.Id);
                if (projected?.State != State.RUNNING || projected.CurrentPlayer.Id != own.Id) return;
                var next = projected.CurrentPlayer;
                int score = (next.Hero.Health + next.Hero.Armor) * 4 +
                    next.SecretZone.Count * 5 - spent * 3 -
                    next.Opponent.BoardZone.Interactable.Sum(minion => minion.AttackDamage + 1);
                if (score <= bestScore || CampaignTactics.SearchLethal(projected, own.Id, next.Options(),
                    budget: 64, include: HitsHero) == null)
                    return;
                best = first;
                bestScore = score;
            }
        }

        private static bool IsSetup(PlayerTask task) => task.PlayerTaskType == PlayerTaskType.PLAY_CARD &&
            task.Source.Card.Id is FreezeBoard or Doomsayer or SetHealth or "EX1_295" or "EX1_289" or "CS2_028" or "CS2_032";

        private static bool HitsHero(PlayerTask task) => task.Target == task.Controller.Opponent.Hero &&
            (task.PlayerTaskType != PlayerTaskType.PLAY_CARD || CampaignPilot.CanBurn(task.Source.Card.Id));
    }
}
