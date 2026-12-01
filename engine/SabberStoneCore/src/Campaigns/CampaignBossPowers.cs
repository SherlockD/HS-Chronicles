using System;
using System.IO;
using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignBossPowers
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (recipe == null || !recipe.StartsWith("boss:", StringComparison.Ordinal)) return false;
            if (card.Type != CardType.HERO_POWER) throw Invalid(card, recipe);

            var dependency = card.Entourage.Length == 1 ? resolve(card.Entourage[0]) : null;
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            card.Power = recipe switch
            {
                "boss:hand-size-missiles" => Active(RainOfFire),
                "boss:bounce-enemy" => Active(ComplexTask.Create(
                    new RandomTask(1, EntityType.OP_MINIONS), new ReturnHandTask(EntityType.STACK))),
                "boss:summon-on-enemy-death" when card.HideStat && dependency?.Type == CardType.MINION =>
                    new Power
                    {
                        Trigger = new Trigger(TriggerType.DEATH)
                        {
                            TriggerSource = TriggerSource.OP_MINIONS,
                            SingleTask = new SummonTask(card: dependency)
                        }
                    },
                "boss:damage-leftmost-enemy" when amount > 0 => Active(new CustomTask((game, controller, source, target, stack) =>
                    controller.Opponent.BoardZone.FirstInteractable?.TakeDamage((IPlayable)source, amount))),
                "boss:poison-cloud" when amount > 0 && dependency?.Type == CardType.MINION =>
                    Active(PoisonCloud(amount, dependency)),
                "boss:set-minions-health" when dependency?.Power?.Enchant != null =>
                    Active(new AddEnchantmentTask(dependency, EntityType.ALLMINIONS)),
                "boss:swap-minion-stats" when dependency?.Power?.Enchant != null =>
                    Active(new SwapAttackHealthTask(EntityType.ALLMINIONS, dependency)),
                "boss:destroy-unfrozen-enemies" => Active(ComplexTask.Create(
                    new IncludeTask(EntityType.OP_MINIONS),
                    new FilterStackTask(new SelfCondition(target => target is Minion minion && !minion.IsFrozen)),
                    new DestroyTask(EntityType.STACK))),
                "boss:frost-blast" when amount > 0 && dependency?.Type == CardType.HERO_POWER =>
                    Active(FrostBlast(amount, card[GameTag.TAG_SCRIPT_DATA_NUM_2], dependency)),
                "boss:borrow-enemy" when dependency?.Power?.Trigger != null => Active(ComplexTask.Create(
                    new RandomTask(1, EntityType.OP_MINIONS),
                    new ControlTask(EntityType.STACK),
                    new AddEnchantmentTask(dependency, EntityType.STACK))),
                _ => throw Invalid(card, recipe)
            };
            card.Implemented = true;
            return true;
        }

        private static InvalidDataException Invalid(Card card, string recipe) =>
            new InvalidDataException("Invalid adventure hero power " + recipe + " (" + card.Id + ")");

        private static Power Active(ISimpleTask task) => new Power { PowerTask = task };

        private static readonly ISimpleTask RainOfFire = new CustomTask((game, controller, source, target, stack) =>
            SplitHits.Inline(game, controller, source, controller.Opponent.HandZone.Count,
                ComplexTask.Create(new RandomTask(1, EntityType.ENEMIES), new DamageTask(1, EntityType.STACK)),
                deathProcessing: true));

        private static ISimpleTask PoisonCloud(int amount, Card slime)
        {
            var damage = new DamageTask(amount, EntityType.ALLMINIONS);
            var summon = new SummonTask(card: slime);
            return new CustomTask((game, controller, source, target, stack) =>
            {
                var victims = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                    .Where(minion => !minion.IsDead).ToArray();
                damage.Process(game, controller, source, target, stack);
                int killed = victims.Count(minion => minion.IsDead);
                if (killed == 0) return;
                game.DeathProcessingAndAuraUpdate();
                for (int i = 0; i < killed; i++)
                    summon.Process(game, controller, source, target, stack);
            });
        }

        private static ISimpleTask FrostBlast(int amount, int phaseHealth, Card chains)
        {
            var replace = new ReplaceHeroPower(chains);
            return ComplexTask.Create(new DamageTask(amount, EntityType.OP_HERO), ComplexTask.Freeze(EntityType.OP_HERO),
                new CustomTask((game, controller, source, target, stack) =>
                {
                    if (controller.Hero.Health <= phaseHealth)
                    {
                        replace.Process(game, controller, source, target, stack);
                        controller.Hero.HeroPower.IsExhausted = true;
                    }
                }));
        }
    }
}
