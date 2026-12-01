using System;
using System.IO;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignTriggers
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (recipe == null || !recipe.StartsWith("trigger:", StringComparison.Ordinal)) return false;
            var parts = recipe.Split(':');
            if (card.Type != CardType.MINION || card.RequiresTarget || card.ChooseOne || card.Deathrattle ||
                card[GameTag.BATTLECRY] != 0 || card[GameTag.COMBO] != 0 || parts.Length != 3)
                throw Invalid(card, recipe);

            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var race = (Race)card[GameTag.TAG_SCRIPT_DATA_NUM_2];
            bool hasRace = race != Race.INVALID && race != Race.ALL && Enum.IsDefined(typeof(Race), race);
            var (timing, participants, condition) = parts[1] switch
            {
                "turn-start" => (TriggerType.TURN_START, TriggerSource.ALL, (SelfCondition)null),
                "turn-end" or "each-turn-end" => (TriggerType.TURN_END, TriggerSource.ALL, null),
                "turn-end-with-secret" => (TriggerType.TURN_END, TriggerSource.ALL, SelfCondition.IsControllingSecret),
                "own-spell" => (TriggerType.CAST_SPELL, TriggerSource.FRIENDLY, null),
                "any-secret" => (TriggerType.CAST_SPELL, TriggerSource.ALL, SelfCondition.IsSecret),
                "own-card" => (TriggerType.PLAY_CARD, TriggerSource.FRIENDLY, null),
                "own-overload" => (TriggerType.PLAY_CARD, TriggerSource.FRIENDLY, SelfCondition.IsOverloadCard),
                "minion-healed" => (TriggerType.HEAL, TriggerSource.ALL_MINIONS, null),
                "character-healed" => (TriggerType.HEAL, TriggerSource.ALL, null),
                "self-damaged" => (TriggerType.TAKE_DAMAGE, TriggerSource.SELF, null),
                "friendly-minion-damaged" => (TriggerType.TAKE_DAMAGE, TriggerSource.MINIONS, null),
                "minion-damaged" => (TriggerType.TAKE_DAMAGE, TriggerSource.ALL_MINIONS, null),
                "friendly-minion-summoned" => (TriggerType.AFTER_SUMMON, TriggerSource.MINIONS_EXCEPT_SELF, null),
                "friendly-deathrattle-minion-summoned" => (TriggerType.AFTER_SUMMON, TriggerSource.MINIONS_EXCEPT_SELF, SelfCondition.IsDeathrattleMinion),
                "friendly-race-summoned" when hasRace => (TriggerType.AFTER_SUMMON, TriggerSource.MINIONS_EXCEPT_SELF, SelfCondition.IsRace(race)),
                "race-summoned" when hasRace => (TriggerType.AFTER_SUMMON, TriggerSource.ALL_MINIONS, SelfCondition.IsRace(race)),
                "friendly-minion-died" => (TriggerType.DEATH, TriggerSource.MINIONS_EXCEPT_SELF, null),
                "friendly-race-died" when hasRace => (TriggerType.DEATH, TriggerSource.MINIONS_EXCEPT_SELF, SelfCondition.IsRace(race)),
                "minion-died" => (TriggerType.DEATH, TriggerSource.ALL_MINIONS, null),
                _ => throw Invalid(card, recipe)
            };

            var dependency = card.Entourage.Length == 1 ? resolve(card.Entourage[0]) : null;
            ISimpleTask task = parts[2] switch
            {
                "draw" when amount > 0 => new DrawTask(amount),
                "armor" when amount > 0 => new ArmorTask(amount),
                "heal-source-full" => new HealFullTask(EntityType.SOURCE),
                "buff-source" when dependency?.Power?.Enchant != null => new AddEnchantmentTask(dependency, EntityType.SOURCE),
                "buff-random-other-ally" when dependency?.Power?.Enchant != null => ComplexTask.Create(
                    new RandomTask(1, EntityType.MINIONS_NOSOURCE), new AddEnchantmentTask(dependency, EntityType.STACK)),
                "damage-random-enemy" when amount > 0 => ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, amount),
                "damage-other-characters" when amount > 0 => new DamageTask(amount, EntityType.ALL_NOSOURCE),
                "destroy-minions" => new DestroyTask(EntityType.ALLMINIONS),
                "summon-right" when dependency?.Type == CardType.MINION => new SummonTask(SummonSide.RIGHT, card: dependency),
                "damage-self-and-summon" when dependency?.Type == CardType.MINION && amount > 0 => ComplexTask.Create(
                    new DamageTask(amount, EntityType.SOURCE), new SummonTask(SummonSide.RIGHT, card: dependency)),
                "add-to-hand" when dependency != null => new AddCardTo(dependency, EntityType.HAND),
                _ => throw Invalid(card, recipe)
            };

            card.Power = new Power
            {
                Trigger = new Trigger(timing)
                {
                    TriggerSource = participants,
                    Condition = condition,
                    EitherTurn = parts[1] == "each-turn-end",
                    SingleTask = task
                }
            };
            card.Implemented = true;
            return true;
        }

        private static InvalidDataException Invalid(Card card, string recipe) =>
            new InvalidDataException("Invalid campaign trigger: " + recipe + " (" + card.Id + ")");
    }
}
