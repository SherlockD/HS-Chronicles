using System;
using System.IO;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignDeathrattles
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (!card.Deathrattle && recipe?.StartsWith("deathrattle-", StringComparison.Ordinal) != true) return false;
            if (card.Type != CardType.MINION || !card.Deathrattle || card.ChooseOne ||
                card[GameTag.BATTLECRY] != 0 || card[GameTag.COMBO] != 0)
                throw new InvalidDataException("Invalid campaign deathrattle card: " + card.Id);

            var dependency = card.Entourage.Length == 1 ? resolve(card.Entourage[0]) : null;
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            ISimpleTask task = recipe switch
            {
                "deathrattle-draw" when amount > 0 => new DrawTask(amount),
                "deathrattle-damage-enemy-hero" when amount > 0 => new DamageTask(amount, EntityType.OP_HERO),
                "deathrattle-damage-all" when amount > 0 => new DamageTask(amount, EntityType.ALL),
                "deathrattle-summon" when dependency?.Type == CardType.MINION =>
                    new SummonTask(SummonSide.DEATHRATTLE, card: dependency, amount: Math.Max(1, amount)),
                "deathrattle-summon-opponent" when dependency?.Type == CardType.MINION => new SummonOpTask(dependency),
                "deathrattle-equip-weapon" when dependency?.Type == CardType.WEAPON => new WeaponTask(dependency),
                "deathrattle-control-random-enemy-minion" => ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsBoardFull),
                    ComplexTask.False(ComplexTask.Create(new RandomTask(1, EntityType.OP_MINIONS), new ControlTask(EntityType.STACK)))),
                _ => throw new InvalidDataException("Unknown or incomplete campaign deathrattle: " + recipe + " (" + card.Id + ")")
            };
            card.Power = new Power { DeathrattleTask = task };
            card.Implemented = true;
            return true;
        }
    }
}
