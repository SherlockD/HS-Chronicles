using System;
using System.Collections.Generic;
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
    internal static class CampaignClassicSpellEffects
    {
        private static bool CanUpgradeHeroPower(IPlayable source) =>
            source.Controller.Hero.HeroPower.Card.Id == source.Card.Entourage[0];

        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            bool spell = card.Type == CardType.SPELL;
            bool minion = card.Type == CardType.MINION;
            bool enchantment = card.Type == CardType.ENCHANTMENT;
            bool battlecry = minion && card[GameTag.BATTLECRY] == 1;
            Card Attachment() => card.Entourage.Length == 1 && resolve(card.Entourage[0]) is { Type: CardType.ENCHANTMENT } attachment
                ? attachment : null;

            switch (recipe)
            {
                case "draw-and-enchant" when spell && !card.RequiresTarget && Attachment() is { } discount:
                    card.Power = new Power { PowerTask = ComplexTask.Create(new DrawTask(toStack: true),
                        new FilterStackTask(SelfCondition.IsInZone(Zone.HAND)),
                        new AddEnchantmentTask(discount, EntityType.STACK)) };
                    break;
                case "drawn-card-discount" when enchantment && amount > 0:
                    card.Power = new Power
                    {
                        Enchant = new Enchant(Effects.ReduceCost(amount)),
                        Trigger = new Trigger(TriggerType.PLAY_CARD)
                        {
                            TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                            RemoveAfterTriggered = true,
                            SingleTask = RemoveEnchantmentTask.Task
                        }
                    };
                    break;
                case "draw-one-of-top-discard-rest" when spell && !card.RequiresTarget && amount > 0:
                    card.Power = new Power { PowerTask = new TrackingTask(amount) };
                    break;
                case "draw-to-match-opponent-hand" when spell && !card.RequiresTarget:
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new FuncNumberTask(source => Math.Max(0, source.Controller.Opponent.HandZone.Count - source.Controller.HandZone.Count)),
                        new DrawNumberTask()) };
                    break;
                case "draw-and-damage-target-by-cost" when spell && card.RequiresTarget:
                    card.Power = new Power { PowerTask = ComplexTask.Create(new DrawAndMeasureCostTask(), ScaleSpellDamage(),
                        new DamageNumberTask(EntityType.TARGET)) };
                    break;
                case "destroy-enemy-weapon-and-draw-durability" when battlecry:
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new GetGameTagTask(GameTag.DURABILITY, EntityType.OP_WEAPON),
                        new GetGameTagTask(GameTag.DAMAGE, EntityType.OP_WEAPON, numberIndex: 1),
                        new MathNumberIndexTask(0, 1, MathOperation.SUB),
                        new DestroyTask(EntityType.OP_WEAPON), new DrawNumberTask()) };
                    break;
                case "apply-controller-enchantment-and-draw" when spell && !card.RequiresTarget && Attachment() is { } controllerBuff:
                    card.Power = new Power { PowerTask = ComplexTask.Create(new AddEnchantmentTask(controllerBuff, EntityType.CONTROLLER),
                        new DrawTask()) };
                    break;
                case "friendly-minion-health-floor-aura" when enchantment && card[GameTag.TAG_ONE_TURN_EFFECT] == 1 && Attachment() is { } floor:
                    card.Power = new Power { Aura = new Aura(AuraType.BOARD, floor) };
                    break;
                case "minion-health-floor" when enchantment && card[GameTag.TAG_ONE_TURN_EFFECT] == 1 && amount > 0:
                    card.Power = new Power
                    {
                        Enchant = new Enchant(GameTag.HEALTH_MINIMUM, EffectOperator.SET, amount) { IsOneTurnEffect = true },
                        Trigger = new Trigger(TriggerType.PREDAMAGE)
                        {
                            TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                            FastExecution = true,
                            SingleTask = new CustomTask((game, controller, source, target, stack) =>
                            {
                                var minionTarget = ((Enchantment)source).Target as Minion;
                                if (minionTarget != null && game.CurrentEventData is { } damage)
                                    damage.EventNumber = Math.Min(damage.EventNumber, Math.Max(0, minionTarget.Health - amount));
                            })
                        }
                    };
                    break;
                case "damage-minions-adjacent-to-target" when spell && card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && card.PlayRequirements.ContainsKey(PlayReq.REQ_ENEMY_TARGET):
                    card.Power = new Power { PowerTask = SpecificTask.Betrayal };
                    break;
                case "double-spell-and-hero-power-amounts" when minion:
                    // The controller uses the same multiplier for spell damage and spell or Hero Power healing.
                    card.Power = new Power { Aura = new Aura(AuraType.CONTROLLER,
                        new Effect(GameTag.SPELLPOWER_DOUBLE, EffectOperator.ADD, 1),
                        new Effect(GameTag.HERO_POWER_DOUBLE, EffectOperator.ADD, 1)) };
                    break;
                case "apply-adjacent-minions-enchantment" when battlecry && Attachment() is { } neighborBuff:
                    card.Power = new Power { PowerTask = ComplexTask.Create(new IncludeAdjacentTask(EntityType.SOURCE),
                        new AddEnchantmentTask(neighborBuff, EntityType.STACK)) };
                    break;
                case "spell-damage-enchantment" when enchantment && amount > 0:
                    card.Power = new Power { Enchant = new Enchant(GameTag.SPELLPOWER, EffectOperator.ADD, amount) };
                    break;
                case "enchant-friendly-race-or-damage-target" when spell && card.RequiresTarget && amount > 0 &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && Attachment() is { } raceBuff:
                    var race = (Race)card[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    if (race is Race.INVALID or Race.ALL || !Enum.IsDefined(typeof(Race), race)) return false;
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new ConditionTask(EntityType.TARGET, RelaCondition.IsFriendly, RelaCondition.IsOther(SelfCondition.IsRace(race))),
                        new FlagTask(true, new AddEnchantmentTask(raceBuff, EntityType.TARGET)),
                        new FlagTask(false, new DamageTask(amount, EntityType.TARGET, spellDmg: true))) };
                    break;
                case "discount-per-missing-hero-health" when minion:
                    card.Power = new Power { Aura = new AdaptiveCostEffect(source => source.Controller.Hero.Damage) };
                    break;
                case "replace-or-upgrade-hero-power" when spell && !card.RequiresTarget && card.Entourage.Length == 2 &&
                    resolve(card.Entourage[0]) is { Type: CardType.HERO_POWER } first &&
                    resolve(card.Entourage[1]) is { Type: CardType.HERO_POWER } upgrade && first != upgrade:
                    card.PoweredUpWhen(CanUpgradeHeroPower);
                    card.Power = new Power { PowerTask = ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, new SelfCondition(source =>
                            source.Controller.Hero.HeroPower.Card == first || source.Controller.Hero.HeroPower.Card == upgrade)),
                        new FlagTask(true, new ReplaceHeroPower(upgrade)),
                        new FlagTask(false, new ReplaceHeroPower(first))) };
                    break;
                case "damage-enemy-hero-combo-return-next-turn" when spell && card.Combo && !card.RequiresTarget && amount > 0:
                    card.Power = new Power
                    {
                        PowerTask = ComplexTask.Create(new CustomTask((game, controller, source, target, stack) =>
                        {
                            var cast = (Spell)source;
                            if (cast[GameTag.HEADCRACK_COMBO] == 0) cast.ActivatedTrigger?.Remove();
                        }), new DamageTask(amount, EntityType.OP_HERO, spellDmg: true)),
                        ComboTask = ComplexTask.Create(new DamageTask(amount, EntityType.OP_HERO, spellDmg: true),
                            new SetGameTagTask(GameTag.HEADCRACK_COMBO, 1, EntityType.SOURCE)),
                        // The return happens before the opponent's turn begins.
                        Trigger = new Trigger(TriggerType.TURN_END)
                        {
                            RemoveAfterTriggered = true,
                            SingleTask = new CustomTask((game, controller, source, target, stack) =>
                            {
                                if (source is Spell returned && returned.Zone == controller.GraveyardZone && returned[GameTag.HEADCRACK_COMBO] == 1)
                                {
                                    returned[GameTag.HEADCRACK_COMBO] = 0;
                                    controller.GraveyardZone.Remove(returned);
                                    Generic.AddHandPhase(controller, returned);
                                }
                            })
                        }
                    };
                    break;
                case "combo-buff-per-card-played" when minion && card.Combo && amount > 0 && Attachment() is { } comboBuff:
                    card.Power = new Power { ComboTask = ComplexTask.Create(
                        new GetGameTagControllerTask(GameTag.NUM_CARDS_PLAYED_THIS_TURN), new MathSubstractionTask(1),
                        new MathMultiplyTask(amount),
                        new CustomTask((game, controller, source, target, stack) => stack.Number1 = stack.Number),
                        new AddEnchantmentTask(comboBuff, EntityType.SOURCE, useScriptTag: true)) };
                    break;
                case "add-stats-from-script" when enchantment:
                    card.Power = new Power { Enchant = Enchants.Enchants.AddAttackHealthScriptTag };
                    break;
                case "destroy-weapon-and-damage-enemies" when spell && !card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_WEAPON_EQUIPPED):
                    card.Power = new Power { PowerTask = ComplexTask.Create(new GetGameTagTask(GameTag.ATK, EntityType.WEAPON),
                        new DestroyTask(EntityType.WEAPON), ScaleSpellDamage(), new DamageNumberTask(EntityType.ENEMIES)) };
                    break;
                case "destroy-friendly-minion-and-damage-enemy-minions" when spell && card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) && card.PlayRequirements.ContainsKey(PlayReq.REQ_FRIENDLY_TARGET):
                    card.Power = new Power { PowerTask = ComplexTask.Create(new GetGameTagTask(GameTag.ATK, EntityType.TARGET),
                        new DestroyTask(EntityType.TARGET), ScaleSpellDamage(), new DamageNumberTask(EntityType.OP_MINIONS)) };
                    break;
                case "destroy-adjacent-minions-and-gain-stats" when battlecry && Attachment() is { } devourBuff:
                    card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
                    {
                        var devourer = (Minion)source;
                        var neighbors = devourer.GetAdjacentMinions();
                        if (neighbors.Length == 0) return;
                        int attack = neighbors.Sum(neighbor => neighbor.AttackDamage);
                        int health = neighbors.Sum(neighbor => neighbor.Health);
                        foreach (var neighbor in neighbors)
                        {
                            DeathContextRules.RecordDestroy(neighbor, source);
                            neighbor.Destroy();
                        }
                        Generic.AddEnchantmentBlock(game, devourBuff, devourer, devourer, attack, health);
                    }) };
                    break;
                case "destroy-optional-minion-and-buff-self" when battlecry && card.RequiresTargetIfAvailable &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_WITH_RACE) && Attachment() is { } eaterBuff:
                    card.Power = new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
                    {
                        if (target is not Minion victim) return;
                        DeathContextRules.RecordDestroy(victim, source);
                        victim.Destroy();
                        Generic.AddEnchantmentBlock(game, eaterBuff, (Minion)source, source);
                    }) };
                    break;
                default:
                    return false;
            }

            card.Implemented = true;
            return true;
        }

        private static ISimpleTask ScaleSpellDamage() => new CustomTask((game, controller, source, target, stack) =>
            stack.Number = SpellDamageRules.Amount((Spell)source, stack.Number));

        private sealed class DrawAndMeasureCostTask : SimpleTask
        {
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
                in TaskStack stack = null)
            {
                var deck = controller.DeckZone;
                var selected = deck.IsEmpty ? null : deck[deck.NextDrawIndex()];
                int cost = selected?.Cost ?? 0;
                if (Generic.Draw(controller, selected) == null) return TaskState.STOP;
                stack.Number = cost;
                return TaskState.COMPLETE;
            }
        }

        private sealed class TrackingTask : SimpleTask
        {
            private readonly int _count;
            private readonly FinishTrackingTask _finish = new FinishTrackingTask();

            internal TrackingTask(int count) => _count = count;

            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
                in TaskStack stack = null)
            {
                var deck = controller.DeckZone;
                if (deck.IsEmpty || controller.Choice != null) return TaskState.STOP;

                using var offersScope = game.Facts.ChoiceOffers();
                int count = Math.Min(_count, deck.Count);
                var offers = new List<int>(count);
                for (int index = 0; index < count; index++)
                {
                    var original = deck[deck.NextDrawIndex()];
                    var display = Entity.FromCard(controller, original.Card, new EntityData
                    {
                        [Generic.PrivateDecisionOfferTag] = controller.PlayerId,
                        [DiscoverRealRules.BoundEntity] = original.Id,
                        [GameTag.CREATOR] = source.Id,
                        [GameTag.DISPLAYED_CREATOR] = source.Id
                    }, controller.SetasideZone);
                    DiscoverRealRules.CopyDisplay(display, original);
                    original[Generic.PrivateDecisionOfferTag] = controller.PlayerId;
                    controller.SetasideZone.Add(deck.Remove(original));
                    offers.Add(display.Id);
                }

                Generic.CreateChoice(controller, source, ChoiceType.GENERAL, ChoiceAction.STACK, offers);
                controller.Choice.AfterChooseTask = _finish;
                return TaskState.COMPLETE;
            }
        }

        private sealed class FinishTrackingTask : SimpleTask
        {
            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
                in TaskStack stack = null)
            {
                if (!game.IdEntityDic.TryGetValue(target[DiscoverRealRules.BoundEntity], out var original) ||
                    original.Zone != controller.SetasideZone) return TaskState.STOP;

                // Tracking sets the cards aside during the choice. Only the chosen card goes to hand.
                controller.SetasideZone.Remove(original);
                Generic.AddHandPhase(controller, original);
                original[Generic.PrivateDecisionOfferTag] = 0;
                return TaskState.COMPLETE;
            }
        }
    }
}
