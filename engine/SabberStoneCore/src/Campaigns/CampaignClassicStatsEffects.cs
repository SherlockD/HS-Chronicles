using System;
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
using ScriptEnchants = SabberStoneCore.Enchants.Enchants;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignClassicStatsEffects
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            var enchantment = card.Entourage.Length == 1 ? resolve(card.Entourage[0]) : null;
            var enchant = enchantment?.Power?.Enchant;
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            bool minion = card.Type == CardType.MINION;
            bool battlecry = minion && card[GameTag.BATTLECRY] == 1 && !card.RequiresTarget && !card.RequiresTargetIfAvailable;
            bool minionTargetSpell = card.Type == CardType.SPELL && card.RequiresTarget &&
                card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET);

            Power power;
            switch (recipe)
            {
                case "set-attack-from-script" when card.Type == CardType.ENCHANTMENT:
                    power = new Power { Enchant = ScriptEnchants.SetAttackScriptTag };
                    break;
                case "add-attack-from-script" when card.Type == CardType.ENCHANTMENT:
                    power = new Power { Enchant = ScriptEnchants.AddAttackScriptTag };
                    break;
                case "add-health-from-script" when card.Type == CardType.ENCHANTMENT:
                    power = new Power { Enchant = ScriptEnchants.AddHealthScriptTag };
                    break;
                case "add-attack-health-from-script" when card.Type == CardType.ENCHANTMENT:
                    power = new Power { Enchant = ScriptEnchants.AddAttackHealthScriptTag };
                    break;
                case "attack-windfury-enchantment" when card.Type == CardType.ENCHANTMENT && amount > 0:
                    power = new Power { Enchant = new Enchant(Effects.Attack_N(amount), new Effect(GameTag.WINDFURY, EffectOperator.SET, 1)) };
                    break;
                case "weapon-attack-enchantment" when card.Type == CardType.ENCHANTMENT && amount > 0:
                    power = new Power { Enchant = new Enchant(new Effect(GameTag.ATK, EffectOperator.ADD, amount)) };
                    break;
                case "multiply-attack-enchantment" when card.Type == CardType.ENCHANTMENT && amount > 1:
                    power = new Power { Enchant = new Enchant(ATK.Effect(EffectOperator.MUL, amount)) };
                    break;
                case "set-target-attack-to-current-health" when minionTargetSpell && enchant == ScriptEnchants.SetAttackScriptTag:
                    power = new Power { PowerTask = AffectTarget(enchantment, target => target.Health) };
                    break;
                case "double-target-health" when minionTargetSpell && enchant == ScriptEnchants.AddHealthScriptTag:
                    power = new Power { PowerTask = AffectTarget(enchantment, target => target.Health) };
                    break;
                case "buff-per-other-friendly-minion" when battlecry && amount > 0 && enchant == ScriptEnchants.AddAttackHealthScriptTag:
                    power = new Power { PowerTask = BuffSource(enchantment, source => amount *
                        source.Controller.BoardZone.CountInteractable(friend => friend != source)) };
                    break;
                case "buff-health-per-hand-card" when battlecry && amount > 0 && enchant == ScriptEnchants.AddHealthScriptTag:
                    power = new Power { PowerTask = BuffSource(enchantment, source => amount * source.Controller.HandZone.Count) };
                    break;
                case "buff-by-weapon-attack" when battlecry && enchant == ScriptEnchants.AddAttackScriptTag:
                    card.PoweredUpWhen(LegacyPoweredUpRules.WeaponEquipped);
                    power = new Power { PowerTask = BuffSource(enchantment, WeaponAttack) };
                    break;
                case "trade-divine-shields-for-stats" when battlecry && amount > 0 && enchant == ScriptEnchants.AddAttackHealthScriptTag:
                    power = new Power { PowerTask = BuffSource(enchantment, source => amount * RemoveDivineShields(source.Controller)) };
                    break;
                case "buff-source-while-damaged" when minion && enchant is { IsOneTurnEffect: false, UseScriptTag: false } &&
                    (enchant.Effects is [{ Tag: GameTag.ATK, Operator: EffectOperator.ADD }] ||
                     enchant.Effects is [{ Tag: GameTag.ATK, Operator: EffectOperator.ADD }, { Tag: GameTag.WINDFURY, Operator: EffectOperator.SET, Value: 1 }]):
                    power = new Power { Aura = new EnrageEffect(AuraType.SELF, enchantment) };
                    break;
                case "buff-weapon-while-damaged" when minion && enchant is { IsOneTurnEffect: false, UseScriptTag: false } &&
                    enchant.Effects.Length == 1 && enchant.Effects[0] is Effect { Tag: GameTag.ATK, Operator: EffectOperator.ADD }:
                    power = new Power { Aura = new EnrageEffect(AuraType.WEAPON, enchantment) };
                    break;
                case "attack-per-other-murloc" when minion && amount > 0:
                    power = new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, owner => amount *
                        (owner.Controller.BoardZone.CountInteractable(friend => friend != owner && friend.IsRace(Race.MURLOC)) +
                         owner.Controller.Opponent.BoardZone.CountInteractable(enemy => enemy.IsRace(Race.MURLOC)))) };
                    break;
                case "attack-equals-health" when minion:
                    power = new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.SET, owner => ((Minion)owner).Health) };
                    break;
                case "discount-per-other-hand-card" when minion && amount > 0:
                    power = new Power { Aura = new AdaptiveCostEffect(owner => amount *
                        (owner.Controller.HandZone.Count - (owner.Zone == owner.Controller.HandZone ? 1 : 0))) };
                    break;
                case "discount-per-board-minion" when minion && amount > 0:
                    power = new Power { Aura = new AdaptiveCostEffect(owner => amount *
                        (owner.Controller.BoardZone.CountInteractable() + owner.Controller.Opponent.BoardZone.CountInteractable())) };
                    break;
                case "discount-by-weapon-attack" when minion:
                    power = new Power { Aura = new AdaptiveCostEffect(WeaponAttack) };
                    break;
                case "hero-immune-while-attacking" when card.Type == CardType.WEAPON:
                    power = new Power { Aura = new Aura(AuraType.HERO, new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.SET, 1)) };
                    break;
                case "lose-weapon-attack" when card.Type == CardType.ENCHANTMENT && amount > 0:
                    power = new Power { Enchant = new OngoingEnchant(new Effect(GameTag.ATK, EffectOperator.SUB, amount)) };
                    break;
                case "preserve-durability-for-attack" when card.Type == CardType.ENCHANTMENT && enchantment?.Type == CardType.ENCHANTMENT:
                    power = new Power
                    {
                        Enchant = new Enchant(Effects.Immune),
                        Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                        {
                            TriggerSource = TriggerSource.HERO,
                            FastExecution = true,
                            SingleTask = ComplexTask.Create(RemoveEnchantmentTask.Task, new AddEnchantmentTask(enchantment, EntityType.WEAPON))
                        }
                    };
                    break;
                case "spend-weapon-attack-on-minions" when card.Type == CardType.WEAPON && enchant != null &&
                    enchantment.Power.Trigger?.Type == TriggerType.AFTER_ATTACK:
                    power = new Power
                    {
                        Trigger = new Trigger(TriggerType.TARGET)
                        {
                            TriggerSource = TriggerSource.HERO,
                            Condition = SelfCondition.IsProposedDefender(CardType.MINION),
                            FastExecution = true,
                            SingleTask = new AddEnchantmentTask(enchantment, EntityType.SOURCE)
                        }
                    };
                    break;
                case "shorten-turn-clock" when minion && amount > 0 && amount < 75:
                    power = new Power { Aura = new Aura(AuraType.CONTROLLERS, new Effect(GameTag.TIMEOUT, EffectOperator.SET, amount - 75)) };
                    break;
                default:
                    return false;
            }

            card.Power = power;
            card.Implemented = true;
            return true;
        }

        private static CustomTask AffectTarget(Card enchantment, Func<Minion, int> value) =>
            new CustomTask((game, controller, source, target, stack) =>
            {
                if (target is Minion minion)
                    Generic.AddEnchantmentBlock(game, enchantment, (IPlayable)source, minion, value(minion));
            });

        private static CustomTask BuffSource(Card enchantment, Func<IPlayable, int> value) =>
            new CustomTask((game, controller, source, target, stack) =>
            {
                var minion = (IPlayable)source;
                int bonus = value(minion);
                if (bonus > 0)
                    Generic.AddEnchantmentBlock(game, enchantment, minion, minion, bonus);
            });

        private static int WeaponAttack(IPlayable source) => source.Controller.Hero.Weapon?.AttackDamage ?? 0;

        private static int RemoveDivineShields(Controller owner)
        {
            var targets = owner.BoardZone.Interactable.Concat(owner.Opponent.BoardZone.Interactable);
            int removed = 0;
            foreach (var minion in targets)
            {
                if (!minion.HasDivineShield) continue;
                minion.HasDivineShield = false;
                removed++;
            }
            return removed;
        }
    }
}
