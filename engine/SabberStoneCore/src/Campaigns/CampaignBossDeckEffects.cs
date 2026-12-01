using System;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    internal static class CampaignBossDeckEffects
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (recipe == null || !recipe.StartsWith("bossdeck:", StringComparison.Ordinal)) return false;

            var dependency = card.Entourage.Length == 1 ? resolve(card.Entourage[0]) : null;
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            bool spell = card.Type == CardType.SPELL;
            bool minion = card.Type == CardType.MINION;
            bool weapon = card.Type == CardType.WEAPON;
            card.Power = recipe switch
            {
                "bossdeck:damage-enemy-minions-heal-hero" when spell && amount > 0 =>
                    Cast(ComplexTask.Create(new DamageTask(amount, EntityType.OP_MINIONS, spellDmg: true),
                        new HealTask(amount, EntityType.HERO))),
                "bossdeck:hero-attack-on-own-turn" when minion && amount > 0 =>
                    new Power
                    {
                        Aura = new Aura(AuraType.HERO, Effects.Attack_N(amount))
                        {
                            Condition = SelfCondition.IsMyTurn,
                            Restless = true
                        }
                    },
                "bossdeck:destroy-minions-except-token" when spell && dependency?.Type == CardType.MINION =>
                    Cast(ComplexTask.Create(new IncludeTask(EntityType.ALLMINIONS),
                        new FilterStackTask(new SelfCondition(target => target.Card != dependency)),
                        new DestroyTask(EntityType.STACK))),
                "bossdeck:both-draw-and-gain-mana" when spell && amount > 0 =>
                    Cast(ComplexTask.Create(new DrawTask(amount), ComplexTask.Repeat(new DrawOpTask(), amount),
                        new ManaCrystalEmptyTask(1), new ManaCrystalEmptyTask(1, opponent: true))),
                "bossdeck:damage-and-summon" when spell && amount > 0 && dependency?.Type == CardType.MINION =>
                    Cast(ComplexTask.Create(new DamageTask(amount, card.RequiresTarget ? EntityType.TARGET : EntityType.OP_MINIONS,
                        spellDmg: true), new SummonTask(card: dependency))),
                "bossdeck:deathrattle-buff-opposing-minions" when minion && card.Deathrattle && dependency?.Power?.Enchant != null =>
                    Deathrattle(new AddEnchantmentTask(dependency, EntityType.OP_MINIONS)),
                "bossdeck:double-combat-damage-to-heroes" when weapon =>
                    DoubleHeroDamage(card),
                "bossdeck:damage-own-hero-on-turn-start" when minion && amount > 0 =>
                    new Power { Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new DamageTask(amount, EntityType.HERO) } },
                "bossdeck:weapon-attack-without-guards" when weapon && amount > 0 &&
                    card.Entourage.Length > 0 && card.Entourage.All(id => resolve(id)?.Type == CardType.MINION) =>
                    new Power
                    {
                        Aura = new Aura(AuraType.SELF, Effects.Attack_N(amount))
                        {
                            Condition = new SelfCondition(owner => !owner.Controller.BoardZone.AnyInteractable(
                                minion => card.Entourage.Contains(minion.Card.Id))),
                            Restless = true
                        }
                    },
                "bossdeck:buff-troops-and-weapon" when spell && dependency?.Power?.Enchant != null =>
                    Cast(ComplexTask.Create(new AddEnchantmentTask(dependency, EntityType.MINIONS),
                        new AddEnchantmentTask(dependency, EntityType.WEAPON))),
                "bossdeck:troops-and-weapon-enchantment" when card.Type == CardType.ENCHANTMENT && amount > 0 =>
                    new Power { Enchant = new Enchant(Effects.Attack_N(amount), new HealthOrDurability(amount)) },
                "bossdeck:deathrattle-return-weapon" when weapon && card.Deathrattle =>
                    Deathrattle(new AddCardTo(card, EntityType.HAND)),
                "bossdeck:weapon-grows-on-deathrattle-death" when weapon && dependency?.Power?.Enchant != null =>
                    new Power
                    {
                        Trigger = new Trigger(TriggerType.DEATH)
                        {
                            TriggerSource = TriggerSource.ALL_MINIONS,
                            Condition = SelfCondition.IsDeathrattleMinion,
                            SingleTask = new AddEnchantmentTask(dependency, EntityType.SOURCE)
                        }
                    },
                "bossdeck:damage-and-freeze-enemy-hero" when spell && amount > 0 =>
                    Cast(ComplexTask.Create(new DamageTask(amount, EntityType.OP_HERO, spellDmg: true),
                        ComplexTask.Freeze(EntityType.OP_HERO))),
                "bossdeck:deathrattle-destroy-neighbours" when minion && card.Deathrattle =>
                    DestroyNeighbours(card),
                "bossdeck:deathrattle-destroy-enemy-weapon" when minion && card.Deathrattle =>
                    Deathrattle(new DestroyTask(EntityType.OP_WEAPON, forcedDeathPhase: true)),
                "bossdeck:deathrattle-damage-own-hero" when minion && card.Deathrattle && amount > 0 =>
                    Deathrattle(new DamageTask(amount, EntityType.HERO)),
                _ => throw new InvalidDataException("Invalid adventure deck effect " + recipe + " (" + card.Id + ")")
            };
            card.Implemented = true;
            return true;
        }

        private static Power Cast(ISimpleTask task) => new Power { PowerTask = task };
        private static Power Deathrattle(ISimpleTask task) => new Power { DeathrattleTask = task };

        private static Power DoubleHeroDamage(Card card)
        {
            card.Tags[CombatRules.WeaponHeroDamageMultiplier] = 2;
            return new Power();
        }

        private static Power DestroyNeighbours(Card card)
        {
            card.Tags[DeathContextRules.PositionAnchor] = 1;
            return Deathrattle(new CustomTask((game, controller, source, target, stack) =>
            {
                foreach (var minion in DeathContextRules.DeathNeighbours(source))
                {
                    DeathContextRules.RecordDestroy(minion, source);
                    minion.Destroy();
                }
            }));
        }

        private sealed class HealthOrDurability : ITargetedEffect
        {
            private readonly IEffect health;
            private readonly IEffect durability;
            public GameTag Tag => GameTag.HEALTH;
            public EffectOperator Operator => EffectOperator.ADD;
            public int Value { get; }

            internal HealthOrDurability(int amount)
            {
                Value = amount;
                health = Effects.Health_N(amount);
                durability = new Effect(GameTag.DURABILITY, Operator, amount);
            }

            private IEffect For(IEntity entity) => entity is Weapon ? durability : health;
            public GameTag TagFor(IEntity entity) => For(entity).Tag;
            public void ApplyTo(IEntity entity, bool isOneTurnEffect = false) => For(entity).ApplyTo(entity, isOneTurnEffect);
            public void ApplyAuraTo(IPlayable entity, int sourceId = 0) => For(entity).ApplyAuraTo(entity, sourceId);
            public void RemoveFrom(IEntity entity) => For(entity).RemoveFrom(entity);
            public void RemoveAuraFrom(IPlayable entity, int sourceId = 0) => For(entity).RemoveAuraFrom(entity, sourceId);
            public IEffect ChangeValue(int value) => new HealthOrDurability(value);
        }
    }
}
