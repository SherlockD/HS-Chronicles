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
    internal static class CampaignClassicTriggerEffects
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (recipe == null || !recipe.StartsWith("classic-trigger:", StringComparison.Ordinal)) return false;

            var dependencies = card.Entourage.Select(resolve).ToArray();
            Card enchantment = dependencies.Length == 1 && dependencies[0]?.Type == CardType.ENCHANTMENT
                ? dependencies[0] : null;
            Card minion = dependencies.Length == 1 && dependencies[0]?.Type == CardType.MINION
                ? dependencies[0] : null;
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            int health = card[GameTag.TAG_SCRIPT_DATA_NUM_2];

            card.Power = recipe switch
            {
                "classic-trigger:resummon-enchanted-minion" when card.Type == CardType.ENCHANTMENT =>
                    new Power { DeathrattleTask = new CopyTask(EntityType.SOURCE, Zone.PLAY) },
                "classic-trigger:apply-target-attachment" when card.Type == CardType.SPELL && card.RequiresTarget && enchantment?.Power != null =>
                    new Power { PowerTask = new AddEnchantmentTask(enchantment, EntityType.TARGET) },
                "classic-trigger:apply-friendly-minion-attachments" when card.Type == CardType.SPELL && !card.RequiresTarget &&
                    enchantment?.Power?.DeathrattleTask != null =>
                    new Power { PowerTask = new AddEnchantmentTask(enchantment, EntityType.MINIONS) },
                "classic-trigger:destroy-target-next-turn" when card.Type == CardType.ENCHANTMENT =>
                    On(TriggerType.TURN_START, new DestroyTask(EntityType.TARGET)),
                "classic-trigger:heal-on-hero-attack" when card.Type == CardType.WEAPON && amount > 0 =>
                    On(TriggerType.ATTACK, new HealTask(amount, EntityType.HERO), TriggerSource.HERO),
                "classic-trigger:swap-with-hand-minion" when card.Type == CardType.MINION =>
                    On(TriggerType.TURN_START, new CustomTask(SwapWithHandMinion)),
                "classic-trigger:copy-spell-to-other-player" when card.Type == CardType.MINION =>
                    On(TriggerType.CAST_SPELL, ComplexTask.Create(
                        new ConditionTask(EntityType.TARGET, RelaCondition.IsFriendly),
                        new FlagTask(true, new CopyTask(EntityType.TARGET, Zone.HAND, toOpponent: true)),
                        new FlagTask(false, new CopyTask(EntityType.TARGET, Zone.HAND)))),
                "classic-trigger:heal-random-damaged-friend" when card.Type == CardType.MINION && amount > 0 =>
                    On(TriggerType.TURN_START, ComplexTask.Create(
                        new IncludeTask(EntityType.FRIENDS), new FilterStackTask(SelfCondition.IsDamaged),
                        new RandomTask(1, EntityType.STACK), new HealTask(amount, EntityType.STACK))),
                "classic-trigger:draw-on-enchanted-attack" when card.Type == CardType.ENCHANTMENT =>
                    On(TriggerType.ATTACK, new DrawTask(), TriggerSource.ENCHANTMENT_TARGET),
                "classic-trigger:draw-for-caster-when-target-attacks" when card.Type == CardType.SPELL &&
                    card.RequiresTarget && dependencies.Length == 2 &&
                    dependencies.All(c => c.Type == CardType.ENCHANTMENT && c.Power?.Trigger != null) =>
                    new Power
                    {
                        PowerTask = ComplexTask.Create(new ConditionTask(EntityType.TARGET, RelaCondition.IsFriendly),
                            new FlagTask(true, new AddEnchantmentTask(dependencies[0], EntityType.TARGET)),
                            new FlagTask(false, new AddEnchantmentTask(dependencies[1], EntityType.TARGET)))
                    },
                "classic-trigger:buff-summon-and-wear-weapon" when card.Type == CardType.WEAPON && enchantment?.Power?.Enchant != null =>
                    On(TriggerType.AFTER_SUMMON, ComplexTask.Create(
                        new AddEnchantmentTask(enchantment, EntityType.TARGET), new DamageWeaponTask(false)),
                        TriggerSource.MINIONS),
                "classic-trigger:durability-on-any-secret" when card.Type == CardType.WEAPON && enchantment?.Power?.Enchant != null =>
                    On(TriggerType.SECRET_REVEALED, new AddEnchantmentTask(enchantment, EntityType.SOURCE)),
                "classic-trigger:durability-on-friendly-secret" when card.Type == CardType.WEAPON && enchantment?.Power?.Enchant != null =>
                    On(TriggerType.SECRET_REVEALED, new AddEnchantmentTask(enchantment, EntityType.SOURCE), TriggerSource.FRIENDLY),
                "classic-trigger:durability-enchantment" when card.Type == CardType.ENCHANTMENT && amount > 0 =>
                    new Power { Enchant = new Enchant(GameTag.DURABILITY, EffectOperator.ADD, amount) },
                "classic-trigger:turn-start-half-chance-draw" when card.Type == CardType.MINION =>
                    On(TriggerType.TURN_START, ComplexTask.Create(new ChanceTask(), new DrawTask())),
                "classic-trigger:destroy-source-at-turn-end" when card.Type == CardType.MINION =>
                    On(TriggerType.TURN_END, new DestroyTask(EntityType.SOURCE), eitherTurn: true),
                "classic-trigger:generate-random-entourage-at-turn-end" when card.Type == CardType.MINION &&
                    dependencies.Length > 0 && dependencies.All(c => c.Type == CardType.MINION || c.Type == CardType.SPELL) =>
                    On(TriggerType.TURN_END, new CustomTask((game, controller, source, target, stack) =>
                    {
                        var generated = dependencies.Choose(game.Random);
                        new AddCardTo(generated, EntityType.HAND).Process(game, controller, source, target, stack);
                        game.OnRandomHappened(true);
                    })),
                "classic-trigger:damage-characters-except-entourage" when card.Type == CardType.SPELL && minion != null && amount > 0 =>
                    new Power
                    {
                        PowerTask = ComplexTask.Create(new IncludeTask(EntityType.ALL),
                            new FilterStackTask(new SelfCondition(p => p.Card.Id != minion.Id)),
                            new DamageTask(amount, EntityType.STACK, true))
                    },
                "classic-trigger:gain-control-until-turn-end" when card.Type == CardType.SPELL &&
                    card.RequiresTarget && card.TargetingType == TargetingType.EnemyMinions && enchantment?.Power?.Trigger != null =>
                    new Power
                    {
                        PowerTask = ComplexTask.Create(new ControlTask(EntityType.TARGET),
                            new AddEnchantmentTask(enchantment, EntityType.TARGET))
                    },
                "classic-trigger:return-control-at-turn-end" when card.Type == CardType.ENCHANTMENT =>
                    new Power
                    {
                        Aura = new Aura(AuraType.ATTACHED, new Effect(GameTag.CHARGE, EffectOperator.ADD, 1)),
                        Enchant = new Enchant(new Effect(GameTag.CONTROLLER_CHANGED_THIS_TURN, EffectOperator.SET, 1)),
                        Trigger = new Trigger(TriggerType.TURN_END)
                        {
                            EitherTurn = true,
                            SingleTask = ComplexTask.Create(RemoveEnchantmentTask.Task, new ControlTask(EntityType.TARGET, true))
                        }
                    },
                "classic-trigger:next-secret-free-this-turn" when card.Type == CardType.ENCHANTMENT && card[GameTag.TAG_ONE_TURN_EFFECT] == 1 =>
                    new Power
                    {
                        Aura = new Aura(AuraType.HAND, Effects.SetCost(0)) { Condition = SelfCondition.IsSecret },
                        Trigger = new Trigger(TriggerType.CAST_SPELL)
                        {
                            TriggerSource = TriggerSource.FRIENDLY,
                            Condition = SelfCondition.IsSecret,
                            SingleTask = RemoveEnchantmentTask.Task
                        }
                    },
                "classic-trigger:discount-own-next-secret" when card.Type == CardType.MINION &&
                    card[GameTag.BATTLECRY] == 1 && enchantment?.Power?.Aura != null =>
                    new Power { PowerTask = new AddEnchantmentTask(enchantment, EntityType.CONTROLLER) },
                "classic-trigger:make-enemy-spells-free-next-turn" when card.Type == CardType.MINION &&
                    card[GameTag.BATTLECRY] == 1 && enchantment?.Power?.Aura != null =>
                    new Power { PowerTask = ApplyOpponentControllerAura(enchantment) },
                "classic-trigger:free-spells-next-turn" when card.Type == CardType.ENCHANTMENT =>
                    new Power
                    {
                        Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                        {
                            Condition = new SelfCondition(p => p is Spell && p.Controller == p.Game.CurrentPlayer),
                            RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsMyTurn),
                            Restless = true
                        }
                    },
                "classic-trigger:after-spell-damage-all-minions" when card.Type == CardType.MINION && amount > 0 =>
                    On(TriggerType.AFTER_CAST, new DamageTask(amount, EntityType.ALLMINIONS), TriggerSource.FRIENDLY),
                "classic-trigger:stealth-until-next-turn" when card.Type == CardType.ENCHANTMENT =>
                    Power.OneTurnStealthEnchantmentPower,
                "classic-trigger:conceal-friendly-minions" when card.Type == CardType.SPELL && enchantment?.Power?.Enchant != null =>
                    new Power
                    {
                        PowerTask = ComplexTask.Create(new IncludeTask(EntityType.MINIONS),
                            new FilterStackTask(new SelfCondition(p => p is Minion m && !m.HasStealth)),
                            new AddEnchantmentTask(enchantment, EntityType.STACK))
                    },
                "classic-trigger:grant-permanent-stealth" when card.Type == CardType.MINION && card[GameTag.BATTLECRY] == 1 &&
                    card.RequiresTargetIfAvailable =>
                    new Power
                    {
                        PowerTask = new CustomTask((game, controller, source, target, stack) =>
                        {
                            if (target is not Minion minion) return;
                            foreach (var actor in minion.AppliedEnchantments?.Where(e => e.Card.Id == "EX1_128e").ToArray()
                                ?? Array.Empty<Enchantment>())
                                RemoveEnchantmentTask.Task.Process(game, controller, actor, minion);
                            minion.HasStealth = true;
                        })
                    },
                "classic-trigger:buff-and-destroy-at-turn-end" when card.Type == CardType.ENCHANTMENT && amount > 0 && health > 0 =>
                    StatBuffUntilDestroyed(TriggerType.TURN_END, amount, health, eitherTurn: true),
                "classic-trigger:buff-and-destroy-next-turn" when card.Type == CardType.ENCHANTMENT && amount > 0 && health > 0 =>
                    StatBuffUntilDestroyed(TriggerType.TURN_START, amount, health, eitherTurn: false),
                "classic-trigger:grant-deathrattle-summon" when card.Type == CardType.ENCHANTMENT && minion != null =>
                    new Power { DeathrattleTask = new SummonTask(SummonSide.DEATHRATTLE, card: minion) },
                "classic-trigger:first-minion-discount" when card.Type == CardType.MINION && card[GameTag.AURA] == 1 && amount > 0 =>
                    new Power
                    {
                        Aura = new Aura(AuraType.HAND, Effects.ReduceCost(amount))
                        {
                            Condition = new SelfCondition(p => p is Minion && p.Controller == p.Game.CurrentPlayer &&
                                p.Controller.NumMinionsPlayedThisTurn == 0),
                            Restless = true
                        }
                    },
                "classic-trigger:minion-discount-to-one" when card.Type == CardType.MINION && card[GameTag.AURA] == 1 && amount > 0 =>
                    new Power
                    {
                        Aura = new Aura(AuraType.HAND, Cost.Effect(EffectOperator.SUB_FROM_PRINTED_COST_TO_ONE, amount))
                        {
                            Condition = SelfCondition.IsMinion
                        }
                    },
                _ => throw new InvalidDataException("Invalid Classic campaign effect " + recipe + " (" + card.Id + ")")
            };
            card.Implemented = true;
            return true;
        }

        private static Power On(TriggerType timing, ISimpleTask task, TriggerSource source = TriggerSource.ALL, bool eitherTurn = false) =>
            new Power { Trigger = new Trigger(timing) { TriggerSource = source, SingleTask = task, EitherTurn = eitherTurn } };

        internal static ISimpleTask ApplyOpponentControllerAura(Card enchantment) =>
            new CustomTask((game, controller, source, target, stack) =>
            {
                var opponent = controller.Opponent;
                var instance = Enchantment.GetInstance(opponent, (IPlayable)source, opponent, enchantment);
                enchantment.Power.Aura.Activate(instance);
            });

        private static Power StatBuffUntilDestroyed(TriggerType timing, int attack, int health, bool eitherTurn)
        {
            var power = On(timing, new DestroyTask(EntityType.TARGET), eitherTurn: eitherTurn);
            power.Enchant = new Enchant(Effects.Attack_N(attack), Effects.Health_N(health));
            return power;
        }

        private static void SwapWithHandMinion(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (source is not Minion bot || bot.Zone != controller.BoardZone || bot.ToBeDestroyed) return;
            var candidates = controller.HandZone.OfType<Minion>().ToArray();
            if (candidates.Length == 0) return;

            var replacement = candidates.Choose(game.Random);
            game.OnRandomHappened(true);
            int position = bot.ZonePosition;
            controller.SetasideZone.Add(controller.BoardZone.Remove(bot));
            controller.HandZone.Remove(replacement);
            Generic.SummonBlock(game, replacement, position, bot);
            Generic.ReturnToHandBlock(controller, bot);
        }
    }
}
