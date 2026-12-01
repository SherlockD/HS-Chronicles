using System.Linq;
using System.Text;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Auras
{
	/// <summary>
	/// Implementation of the Enrage effect.
	/// </summary>
	public class EnrageEffect : Aura
	{
		private bool _enraged;
		private IPlayable _target;
		private Enchantment _currentInstance;
		internal bool IsCampaignSelf => Type == AuraType.SELF && Game.CampaignCards != null;

		public EnrageEffect(AuraType type, params IEffect[] effects) : base(type, effects)
		{
		}

		public EnrageEffect(AuraType type, string enchantmentId) : base(type, enchantmentId)
		{

		}

		internal EnrageEffect(AuraType type, Card enchantment) : base(type, enchantment)
		{
		}

		private EnrageEffect(EnrageEffect prototype, IPlayable owner) : base(prototype, owner)
		{
			_enraged = prototype._enraged;
			Restless = true;            //	can cause performance issue; should replace with heal trigger ?
			switch (Type)
			{
				case AuraType.SELF:
					_target = owner;
					break;
				case AuraType.WEAPON:
					_target = owner.Controller.Hero.Weapon;
					break;
			}
		}

		public override void Activate(IPlayable owner, bool cloning = false)
		{
			//if (owner is Enchantment e)
			//	owner = (IPlayable)e.Target;

			var instance = new EnrageEffect(this, owner);

			owner.Game.Auras.Add(instance);
			owner.OngoingEffect = instance;
		}

		public override void Update()
		{
			var m = (Minion) Owner;
			if (IsCampaignSelf)
			{
				UpdateCampaignSelf(m);
				return;
			}

			// Remove this EnrageEffect from the target
			if (!On)
			{
				Game.Auras.Remove(this);

				if (!_enraged) return;

				// Spiteful Smith
				if (Type == AuraType.WEAPON)
				{
					Weapon weapon = m.Controller.Hero.Weapon;
					if (weapon == null)
						return;

					if (_target != weapon)
						return;
				}

				foreach (IEffect eff in EnchantmentCard.Power.Enchant.Effects)
				{
					eff.RemoveFrom(_target);
				}
				if (_currentInstance != null)
				{
					_currentInstance.Remove();
					foreach (IEffect eff in EnchantmentCard.Power.Enchant.Effects)
						Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(
							m.Id, eff.Tag, m[eff.Tag]));
				}
                _enraged = false;
                _currentInstance = null;
                return;
				//if (_target != null)
				//	for (int i = 0; i < Effects.Length; i++)
				//		Effects[i].RemoveFrom(_target.AuraEffects);
			}

			if (Type == AuraType.WEAPON)
			{
				Weapon weapon = m.Controller.Hero.Weapon;
				if (weapon == null)
					return;

				if (_target != weapon)
				{
					_currentInstance?.Remove();
					_currentInstance = null;

					_target = weapon;
					_enraged = false;
				}
			}

			if (!_enraged)
			{
				if (m.Damage == 0) return;
				//if (_target != null)
				//	for (int i = 0; i < Effects.Length; i++)
				//		Effects[i].ApplyTo(_target.AuraEffects);
				Generic.AddEnchantmentBlock(Game, EnchantmentCard, m, _target, 0, 0, 0);
				if (Game.History)
					_currentInstance = _target.AppliedEnchantments.Last();
				_enraged = true;
			}
			else
			{
				if (m.Damage != 0) return;

				for (int i = 0; i < EnchantmentCard.Power.Enchant.Effects.Length; i++)
					EnchantmentCard.Power.Enchant.Effects[i].RemoveFrom(_target);

				if (_currentInstance != null)
				{
					_currentInstance.Remove();
					foreach (IEffect eff in EnchantmentCard.Power.Enchant.Effects)
						Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(
							_target.Id, eff.Tag, _target[eff.Tag]));
				}
				_enraged = false;
			}
		}

		private void UpdateCampaignSelf(Minion minion)
		{
			if (!On) Game.Auras.Remove(this);
			bool wasWounded = _enraged;
			_enraged = On && minion.Damage > 0;
			if (_enraged == wasWounded) return;

			if (_enraged)
			{
				using var statGain = StatGainRules.Begin(minion, minion, EnchantmentCard);
				if (Game.History)
					_currentInstance = Enchantment.GetInstance(minion.Controller, minion, minion, EnchantmentCard);
				foreach (IEffect effect in EnchantmentCard.Power.Enchant.Effects)
				{
					if (effect.Tag == GameTag.WINDFURY)
						effect.ApplyAuraTo(minion, minion.Id);
					else
					{
						int before = minion._modifiedATK ?? minion.Card.ATK;
						effect.ApplyTo(minion);
						minion.NativeTags[StatGainRules.EnrageAttackContribution] = minion._modifiedATK.GetValueOrDefault() - before;
					}
				}
			}
			else
			{
				RemoveCopiedAttack(minion, minion);
				foreach (IEffect effect in EnchantmentCard.Power.Enchant.Effects)
					if (effect.Tag == GameTag.WINDFURY)
						effect.RemoveAuraFrom(minion, minion.Id);
				if (_currentInstance != null && minion.AppliedEnchantments?.Contains(_currentInstance) == true)
					_currentInstance.Remove();
				_currentInstance = null;
			}

			minion.IsEnraged = _enraged;
			if (Game.History)
				foreach (IEffect effect in EnchantmentCard.Power.Enchant.Effects)
					Game.PowerHistory.Add(PowerHistoryBuilder.TagChange(minion.Id, effect.Tag, minion[effect.Tag]));
		}

		// A later SET absorbs the existing Attack bonus. A multiplier scales the amount that healing withdraws.
		internal static void UpdateAttackContribution(Playable entity, EffectOperator operation, int value)
		{
			if (!(entity is Minion minion) || !entity.NativeTags.TryGetValue(StatGainRules.EnrageAttackContribution, out int contribution)) return;
			int attack = minion._modifiedATK ?? minion.Card.ATK;
			int full = AttributeArithmetic.Apply(attack, operation, value);
			int baseAttack = AttributeArithmetic.Apply(AttributeArithmetic.Clamp((long)attack - contribution), operation, value);
			minion.NativeTags[StatGainRules.EnrageAttackContribution] = AttributeArithmetic.Clamp((long)full - baseAttack);
		}

		internal static void RemoveCopiedAttack(Minion source, Minion target)
		{
			if (source.NativeTags.TryGetValue(StatGainRules.EnrageAttackContribution, out int contribution))
			{
				int attack = target._modifiedATK ?? target.Card.ATK;
				target._modifiedATK = AttributeArithmetic.Clamp((long)attack - contribution);
			}
			target.NativeTags.Remove(StatGainRules.EnrageAttackContribution);
		}

		public override void Clone(IPlayable clone)
		{
			Activate(clone, true);
			var instance = (EnrageEffect)clone.OngoingEffect;
			instance._target = _target == null ? null : clone.Game.IdEntityDic[_target.Id];
			instance._currentInstance = _currentInstance == null ? null :
				(Enchantment)clone.Game.IdEntityDic[_currentInstance.Id];
		}

		public override string ToString()
		{
			var sb = new StringBuilder("[EE:");
			sb.Append(Owner.Card.Name);
			sb.Append("]");
			return sb.ToString();
		}
	}
}
