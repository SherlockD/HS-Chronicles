using System;
using System.IO;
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
    internal static class CampaignSecrets
    {
        internal static Trigger Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (card.Type != CardType.SPELL || card.RequiresTarget)
                throw new InvalidDataException("Invalid campaign secret card: " + card.Id);

            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var dependency = card.Entourage.Length == 1 ? resolve(card.Entourage[0]) : null;
            return recipe switch
            {
                "secret-counter-spell" => new Trigger(TriggerType.CAST_SPELL)
                {
                    SingleTask = ComplexTask.CounterSpellSecret,
                    FastExecution = true
                },
                "secret-armor-when-hero-attacked" when amount > 0 => new Trigger(TriggerType.ATTACK)
                {
                    Condition = IsAttackDefender(CardType.HERO),
                    SingleTask = ComplexTask.Secret(new ArmorTask(amount))
                },
                "secret-summon-defender" when dependency?.Type == CardType.MINION => new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = WithBoardSpace(new SummonTask(SummonSide.SPELL, dependency, addToStack: true),
                        new ChangeAttackingTargetTask(EntityType.TARGET, EntityType.STACK))
                },
                "secret-reflect-hero-damage" => new Trigger(TriggerType.TAKE_DAMAGE)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = ComplexTask.Secret(new GetEventNumberTask(), new DamageNumberTask(EntityType.OP_HERO, true))
                },
                "secret-revive-minion" => new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    RemoveAfterTriggered = true,
                    SingleTask = WithBoardSpace(new CopyTask(EntityType.TARGET, Zone.PLAY, addToStack: true),
                        new FuncPlayablesTask(list =>
                        {
                            var minion = (Minion)list[0];
                            minion.Health = 1;
                            minion.IsIgnoreDamage = false;
                            return list;
                        }))
                },
                "secret-copy-friendly-minion-on-death" when amount > 0 => new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, SelfCondition.IsHandFull),
                        ComplexTask.False(ComplexTask.Secret(new CopyTask(EntityType.TARGET, Zone.HAND, amount))))
                },
                "secret-buff-friendly-minion-on-death" when dependency?.Power?.Enchant != null => new Trigger(TriggerType.DEATH)
                {
                    TriggerSource = TriggerSource.MINIONS,
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, new SelfCondition(source => source.Controller.BoardZone.AnyInteractable())),
                        ComplexTask.True(ComplexTask.Secret(new RandomTask(1, EntityType.MINIONS),
                            new AddEnchantmentTask(dependency, EntityType.STACK))))
                },
                "secret-copy-played-minion" => OnEnemyMinionPlayed(
                    WithBoardSpace(new SummonCopyTask(EntityType.EVENT_SOURCE))),
                "secret-prevent-fatal-damage" when dependency?.Power?.Enchant is { IsOneTurnEffect: true } enchant &&
                    Array.Exists(enchant.Effects, effect => effect.Tag == GameTag.IMMUNE) => new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.HERO,
                    Condition = SelfCondition.IsHeroLethalPreDamaged,
                    FastExecution = true,
                    SingleTask = ComplexTask.Secret(new AddEnchantmentTask(dependency, EntityType.HERO))
                },
                "secret-enchant-played-minion" when dependency?.Power?.Enchant != null => OnEnemyMinionPlayed(
                    ComplexTask.Secret(new AddEnchantmentTask(dependency, EntityType.EVENT_SOURCE))),
                "secret-redirect-hero-attack" => new Trigger(TriggerType.ATTACK)
                {
                    Condition = IsAttackDefender(CardType.HERO),
                    SingleTask = ComplexTask.Create(
                        new IncludeTask(EntityType.ALL, new[] { EntityType.TARGET, EntityType.HERO }),
                        new FilterStackTask(SelfCondition.IsNotDead, SelfCondition.IsNotImmune),
                        new ConditionTask(EntityType.STACK, SelfCondition.IsInZone(Zone.PLAY)),
                        ComplexTask.True(new ConditionTask(EntityType.TARGET, SelfCondition.IsInZone(Zone.PLAY), SelfCondition.IsNotDead)),
                        ComplexTask.True(ComplexTask.Secret(new RandomTask(1, EntityType.STACK),
                            new ChangeAttackingTargetTask(EntityType.TARGET, EntityType.STACK))))
                },
                "secret-summon-when-minion-attacked" when amount > 0 && dependency?.Type == CardType.MINION => new Trigger(TriggerType.ATTACK)
                {
                    Condition = IsAttackDefender(CardType.MINION),
                    SingleTask = WithBoardSpace(ComplexTask.Repeat(new SummonTask(card: dependency), amount))
                },
                "secret-destroy-minion-attacking-hero" => new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    Condition = IsAttackDefender(CardType.HERO),
                    FastExecution = true,
                    SingleTask = ComplexTask.Secret(new DestroyTask(EntityType.TARGET))
                },
                "secret-damage-played-minion" when amount > 0 => OnEnemyMinionPlayed(
                    ComplexTask.Secret(new DamageTask(amount, EntityType.TARGET, spellDmg: true))),
                "secret-damage-enemies-when-hero-attacked" when amount > 0 => new Trigger(TriggerType.ATTACK)
                {
                    Condition = IsAttackDefender(CardType.HERO),
                    SingleTask = ComplexTask.Secret(new DamageTask(amount, EntityType.ENEMIES, spellDmg: true))
                },
                "secret-return-minion-attacker" when amount > 0 => new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.OP_MINIONS,
                    SingleTask = ComplexTask.Create(new ConditionTask(EntityType.TARGET, SelfCondition.IsNotDead),
                        ComplexTask.True(ComplexTask.Secret(new ReturnHandTask(EntityType.TARGET),
                            new AddAuraEffect(Effects.AddCost(amount), EntityType.TARGET))))
                },
                "secret-intercept-targeted-spell" when dependency?.Type == CardType.MINION => new Trigger(TriggerType.TARGET)
                {
                    Condition = SelfCondition.IsSpellTargetingMinion,
                    SingleTask = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull, SelfCondition.IsTagValue(GameTag.CANT_PLAY, 0)),
                        ComplexTask.True(ComplexTask.Secret(new SummonTask(card: dependency, addToStack: true),
                            new IncludeTask(EntityType.TARGET, null, true),
                            new FuncPlayablesTask(list =>
                            {
                                list[1].CardTarget = list[0].Id;
                                return list;
                            }))))
                },
                _ => throw new InvalidDataException("Unknown or incomplete campaign secret: " + recipe + " (" + card.Id + ")")
            };
        }

        private static SelfCondition IsAttackDefender(CardType type) => new SelfCondition(entity =>
            entity.Game.CurrentEventData?.EventTarget?.Card.Type == type ||
            entity.Game.CurrentEventData?.DeclaredAttackTarget?.Card.Type == type);

        private static Trigger OnEnemyMinionPlayed(ISimpleTask task) => new Trigger(TriggerType.AFTER_PLAY_MINION)
        {
            SingleTask = ComplexTask.Create(
                new ConditionTask(EntityType.EVENT_SOURCE, SelfCondition.IsNotDead, SelfCondition.IsNotUntouchable),
                ComplexTask.True(task))
        };

        private static ISimpleTask WithBoardSpace(params ISimpleTask[] tasks) => ComplexTask.Create(
            new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull), ComplexTask.True(ComplexTask.Secret(tasks)));
    }
}
