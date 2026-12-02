using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Campaigns
{
    /// <summary>Bonuses that can be previewed from public game state or the hand card's owner.</summary>
    internal static class CampaignHandGlow
    {
        internal static void Bind(Card card, string recipe)
        {
            if (card.Combo || card.CampaignPoweredUpCondition != null) return;

            // Preview conditions present on the board now. Bonuses that depend on the result of damage,
            // such as Mortal Coil's draw, resolve after the player selects a target and the damage is dealt.
            Func<IPlayable, bool> condition = recipe switch
            {
                "freeze-or-damage-target" => HasFrozenTarget,
                "enchant-friendly-race-or-damage-target" => HasFriendlyRaceTarget,
                "charge-with-weapon-aura" => LegacyPoweredUpRules.WeaponEquipped,
                "apply-weapon-enchantment" when card.Type == CardType.MINION => LegacyPoweredUpRules.WeaponEquipped,
                "destroy-enemy-weapon" or "destroy-enemy-weapon-and-draw-durability" or "damage-enemy-weapon" => HasEnemyWeapon,
                "buff-per-other-friendly-minion" or "apply-adjacent-enchantment" or "grant-adjacent-taunt" or
                "apply-adjacent-minions-enchantment" or "destroy-adjacent-minions-and-gain-stats" => HasFriendlyMinion,
                "buff-health-per-hand-card" => HasOtherHandCard,
                "attack-per-other-murloc" => HasMurloc,
                "trade-divine-shields-for-stats" => HasDivineShield,
                "draw-to-match-opponent-hand" => CanDrawToMatchEnemy,
                "draw-for-damaged-friends" => HasDamagedFriend,
                "damage-target-by-hero-armor" => HasArmor,
                "damage-target-by-hero-attack" => HasHeroAttack,
                "destroy-random-enemy-minion-max-attack" => HasLowAttackEnemy,
                "reveal-minions-destroy-enemy-secrets-and-draw" => CanReveal,
                "silence-enemy-minions-and-draw" => HasEnemyMinion,
                "trigger:turn-end-with-secret:buff-source" => HasFriendlySecret,
                _ when card.Type == CardType.MINION && card[GameTag.BATTLECRY] == 1 && card.RequiresTargetIfAvailable
                    && (card.TargetingType is TargetingType.AllMinions or TargetingType.FriendlyMinions or TargetingType.EnemyMinions
                        || card.PlayRequirements.ContainsKey(PlayReq.REQ_TARGET_WITH_RACE))
                    => HasBattlecryTarget,
                _ => null
            };
            if (condition != null) card.PoweredUpWhen(condition);
        }

        private static bool HasFrozenTarget(IPlayable source) => source.ValidPlayTargets.Any(target => target.IsFrozen);

        private static bool HasFriendlyRaceTarget(IPlayable source)
        {
            var race = (Race)source.Card[GameTag.TAG_SCRIPT_DATA_NUM_2];
            return source.ValidPlayTargets.Any(target => target.Controller == source.Controller && target.IsRace(race));
        }

        private static bool HasBattlecryTarget(IPlayable source) =>
            source.Card.IsPlayableByCardReq(source.Controller) && source.ValidPlayTargets.Any();

        private static bool HasEnemyWeapon(IPlayable source) => source.Controller.Opponent.Hero.Weapon != null;
        private static bool HasFriendlyMinion(IPlayable source) => source.Controller.BoardZone.AnyInteractable();
        private static bool HasEnemyMinion(IPlayable source) => source.Controller.Opponent.BoardZone.AnyInteractable();
        private static bool HasOtherHandCard(IPlayable source) => source.Controller.HandZone.Count > 1;
        private static bool CanDrawToMatchEnemy(IPlayable source) =>
            source.Controller.Opponent.HandZone.Count >= source.Controller.HandZone.Count;

        private static bool HasMurloc(IPlayable source) =>
            source.Controller.BoardZone.AnyInteractable(minion => minion.IsRace(Race.MURLOC))
            || source.Controller.Opponent.BoardZone.AnyInteractable(minion => minion.IsRace(Race.MURLOC));

        private static bool HasDivineShield(IPlayable source) =>
            source.Controller.BoardZone.AnyInteractable(minion => minion.HasDivineShield)
            || source.Controller.Opponent.BoardZone.AnyInteractable(minion => minion.HasDivineShield);

        private static bool HasDamagedFriend(IPlayable source) => source.Controller.Hero.Damage > 0
            || source.Controller.BoardZone.AnyInteractable(minion => minion.Damage > 0);

        private static bool HasArmor(IPlayable source) => source.Controller.Hero.Armor > 0;
        private static bool HasHeroAttack(IPlayable source) => source.Controller.Hero.AttackDamage > 0;

        private static bool HasLowAttackEnemy(IPlayable source)
        {
            int maximum = source.Card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            return source.Controller.Opponent.BoardZone.AnyInteractable(minion => minion[GameTag.ATK] <= maximum);
        }

        private static bool CanReveal(IPlayable source) => !source.Controller.Opponent.SecretZone.IsEmpty
            || source.Controller.BoardZone.AnyInteractable(minion => minion.HasStealth)
            || source.Controller.Opponent.BoardZone.AnyInteractable(minion => minion.HasStealth);

        private static bool HasFriendlySecret(IPlayable source) => !source.Controller.SecretZone.IsEmpty;
    }
}
