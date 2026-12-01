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
    internal static class CampaignRandomEffects
    {
        private static bool EnoughEnemies(IPlayable source) =>
            source.Controller.Opponent.BoardZone.CountInteractable() >= source.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];

        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int maximum = card[GameTag.TAG_SCRIPT_DATA_NUM_2];
            ISimpleTask task;
            switch (recipe)
            {
                case "transform-random-other-minion":
                    var forms = RequirePool(card, resolve, CardType.MINION, 2);
                    task = ComplexTask.Create(new RandomTask(1, EntityType.ALLMINIONS_NOSOURCE), new ChanceTask(true),
                        ComplexTask.True(new TransformTask(forms[0], EntityType.STACK)),
                        ComplexTask.False(new TransformTask(forms[1], EntityType.STACK)));
                    break;
                case "control-random-minion-if-enough-enemies" when amount > 0:
                    card.PoweredUpWhen(EnoughEnemies);
                    task = ComplexTask.Conditional(new SelfCondition(EnoughEnemies),
                        ComplexTask.Create(new RandomTask(1, EntityType.OP_MINIONS), new ControlTask(EntityType.STACK)));
                    break;
                case "transform-into-target-copy" when card.Type == CardType.MINION && card.RequiresTargetIfAvailable:
                    task = new TransformCopyTask();
                    break;
                case "spell-damage-and-summon-random-on-kill" when card.Type == CardType.SPELL && card.RequiresTarget && amount > 0:
                    task = ComplexTask.Create(new DamageTask(amount, EntityType.TARGET, spellDmg: true),
                        new ConditionTask(EntityType.TARGET, new SelfCondition(target => target is ICharacter character && character.Health <= 0)),
                        ComplexTask.True(SummonRandom(RequirePool(card, resolve, CardType.MINION))));
                    break;
                case "give-both-random-spells":
                    var spells = RequirePool(card, resolve, CardType.SPELL);
                    task = new CustomTask((game, controller, source, target, stack) =>
                    {
                        new AddCardTo(Pick(game, spells), EntityType.HAND).Process(game, controller, source, target, stack);
                        new AddCardTo(Pick(game, spells), EntityType.OP_HAND).Process(game, controller, source, target, stack);
                    });
                    break;
                case "summon-random-count" when amount > 0 && maximum >= amount && maximum <= Game.MAX_MINIONS_ON_BOARD:
                    var token = RequirePool(card, resolve, CardType.MINION, 1)[0];
                    task = new CustomTask((game, controller, source, target, stack) =>
                    {
                        int count = game.Random.Next(amount, maximum + 1);
                        game.OnRandomHappened(true);
                        new SummonTask(card: token, amount: count).Process(game, controller, source, target, stack);
                    });
                    break;
                case "turn-start-destroy-self-and-draw" when card.Type == CardType.MINION && amount > 0:
                    return SetTrigger(card, TriggerType.TURN_START,
                        ComplexTask.Create(new DestroyTask(EntityType.SOURCE), new DrawTask(amount)));
                case "turn-end-heal-random-damaged-character" when card.Type == CardType.MINION && amount > 0:
                    return SetTrigger(card, TriggerType.TURN_END, ComplexTask.Create(new IncludeTask(EntityType.ALL),
                        new FilterStackTask(SelfCondition.IsDamaged, SelfCondition.IsNotDead), new RandomTask(1, EntityType.STACK),
                        new HealTask(amount, EntityType.STACK)));
                case "turn-end-buff-random-minion" when card.Type == CardType.MINION:
                    var enchantment = RequirePool(card, resolve, CardType.ENCHANTMENT, 1)[0];
                    if (enchantment.Power?.Enchant == null) throw Invalid(card);
                    return SetTrigger(card, TriggerType.TURN_END, ComplexTask.Create(new RandomTask(1, EntityType.ALLMINIONS),
                        new AddEnchantmentTask(enchantment, EntityType.STACK)));
                case "turn-start-transform-random-minion" when card.Type == CardType.MINION:
                    var transformation = RequirePool(card, resolve, CardType.MINION, 1)[0];
                    return SetTrigger(card, TriggerType.TURN_START, ComplexTask.Create(new RandomTask(1, EntityType.ALLMINIONS),
                        new TransformTask(transformation, EntityType.STACK)));
                default:
                    return false;
            }

            if (card.Type != CardType.SPELL && !(card.Type == CardType.MINION && card[GameTag.BATTLECRY] == 1))
                throw Invalid(card);
            card.Power = new Power { PowerTask = task };
            card.Implemented = true;
            return true;
        }

        private static bool SetTrigger(Card card, TriggerType type, ISimpleTask task)
        {
            card.Power = new Power { Trigger = new Trigger(type) { SingleTask = task } };
            card.Implemented = true;
            return true;
        }

        private static Card[] RequirePool(Card card, Func<string, Card> resolve, CardType type, int count = 0)
        {
            var cards = card.Entourage.Select(resolve).ToArray();
            if (cards.Length == 0 || (count > 0 && cards.Length != count) || cards.Any(entry => entry?.Type != type) ||
                cards.Distinct().Count() != cards.Length)
                throw Invalid(card);
            return cards;
        }

        private static CustomTask SummonRandom(Card[] cards) => new CustomTask((game, controller, source, target, stack) =>
        {
            if (controller.BoardZone.IsFull) return;
            new SummonTask(card: Pick(game, cards)).Process(game, controller, source, target, stack);
        });

        private static Card Pick(Game game, Card[] cards)
        {
            var card = cards[game.Random.Next(cards.Length)];
            game.OnRandomHappened(true);
            return card;
        }

        private static InvalidDataException Invalid(Card card) =>
            new InvalidDataException("Invalid campaign effect dependencies: " + card.Id);
    }
}
