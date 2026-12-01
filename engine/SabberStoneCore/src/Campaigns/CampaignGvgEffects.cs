using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignGvgEffects
    {
        internal const string Recipe = "gvg-legacy";
        internal const string EraId = "goblins-vs-gnomes";

        internal static Dictionary<string, CardDef> Definitions(Func<string, Card> find)
        {
            var definitions = new Dictionary<string, CardDef>(StringComparer.Ordinal);
            GvgCardsGen.AddAll(definitions, id => Required(find, id), HistoricalEnchantment);
            return definitions;
        }

        internal static void Apply(Card card, Dictionary<string, CardDef> definitions, Func<string, Card> find)
        {
            if (!definitions.TryGetValue(card.Id, out var definition))
                throw new InvalidDataException("Missing Goblins vs Gnomes effect for " + card.Id);

            if (card.PlayRequirements.Count == 0 && definition.PlayReqs != null)
                card.SetPlayRequirements(new Dictionary<PlayReq, int>(definition.PlayReqs));
            if (card.Entourage.Length == 0 && definition.Entourage != null)
                card.Entourage = (string[])definition.Entourage.Clone();
            card.Power = definition.Power;
            card.Implemented = true;
            definition.Configure?.Invoke(card);

            switch (card.Id)
            {
                case "GVG_007":
                    card.Power.TopdeckTask = new DamageTask(2, EntityType.ALL);
                    break;
                case "GVG_035":
                    card.Power.DeathrattleTask = card.Power.PowerTask;
                    card.Power.PowerTask = null;
                    break;
                case "GVG_046":
                    card.Power.PowerTask = new CustomTask((game, controller, source, target, stack) =>
                    {
                        var minion = (Minion)source;
                        int beasts = controller.BoardZone.CountInteractable(other => other != minion && other.IsRace(Race.BEAST));
                        if (beasts > 0) Generic.AddEnchantmentBlock(game, Required(find, "GVG_046e"), minion, minion, beasts);
                    });
                    break;
                case "GVG_046e":
                    card.Power.Enchant = Enchants.Enchants.AddAttackScriptTag;
                    break;
                case "GVG_072":
                    card.Power.Trigger.TriggerSource = TriggerSource.ALL;
                    break;
                case "GVG_103":
                    card.Power.Trigger.EitherTurn = true;
                    break;
                case "GVG_117":
                    card.Power.Trigger.SingleTask = ComplexTask.Create(
                        new RandomCardTask(CardType.MINION, CardClass.INVALID, Race.MECHANICAL), new AddStackTo(EntityType.HAND));
                    break;
            }
        }

        internal static bool BindHeroPower(Card card, string effectId)
        {
            if (effectId != "gvg-steady-shot") return false;
            if (card.Type != CardType.HERO_POWER || card.Id != "DS1h_292")
                throw new InvalidDataException("Invalid Goblins vs Gnomes hero power " + card.Id);

            card.SetPlayRequirements(new Dictionary<PlayReq, int> { [PlayReq.REQ_TARGET_IF_AVAILABLE] = 0 });
            card.TargetingAvailabilityPredicate = (controller, _) => controller.BoardZone.AnyInteractable(
                minion => minion.Card.Id == "GVG_087" && !minion.IsSilenced);
            card.SourceTargetingPredicate = (power, target) => target is Minion || target.Controller != power.Controller;
            card.Power = new Power
            {
                PowerTask = new CustomTask((game, controller, source, target, _) =>
                    ((ICharacter)(target ?? controller.Opponent.Hero)).TakeDamage((IPlayable)source, card[GameTag.TAG_SCRIPT_DATA_NUM_1]))
            };
            card.Implemented = true;
            return true;
        }

        internal static ICharacter RedirectAttack(Game game, ICharacter attacker, ICharacter defender)
        {
            if (game.CampaignCards?.Id != EraId) return defender;
            int rolls = attacker switch
            {
                Hero hero => hero.Weapon?.Card.Id == "GVG_054" ? 1 : 0,
                Minion minion => (!minion.IsSilenced && minion.Card.Id is "GVG_065" or "GVG_066" or "GVG_088" ? 1 : 0) +
                    minion.Controller.BoardZone.CountInteractable(IsMogor) +
                    minion.Controller.Opponent.BoardZone.CountInteractable(IsMogor),
                _ => 0
            };
            if (rolls == 0) return defender;

            // A misdirected swing can hit a different enemy through Taunt or Stealth.
            var targets = new List<ICharacter> { defender };
            var enemy = attacker.Controller.Opponent;
            if (enemy.Hero != defender) targets.Add(enemy.Hero);
            foreach (var minion in enemy.BoardZone.Interactable)
                if (minion != defender && !minion.ToBeDestroyed) targets.Add(minion);
            if (targets.Count == 1) return defender;

            game.OnRandomHappened(true);
            int current = 0;
            for (int roll = 0; roll < rolls; roll++)
            {
                if (game.Random.Next(2) != 0) continue;
                int next = game.Random.Next(targets.Count - 1);
                current = next < current ? next : next + 1;
            }
            return targets[current];
        }

        private static bool IsMogor(Minion minion) => minion.Card.Id == "GVG_112" && !minion.IsSilenced;

        private static Card Required(Func<string, Card> find, string id) =>
            find(id) ?? throw new InvalidDataException("Missing Goblins vs Gnomes dependency " + id);

        private static Enchant HistoricalEnchantment(string id) => id switch
        {
            "GVG_030ae" or "GVG_043e" or "GVG_051e" or "PART_007e" => new Enchant(Effects.Attack_N(1)),
            "GVG_030be" or "PART_001e" => new Enchant(Effects.Health_N(1)),
            "GVG_041c" => new Enchant(Effects.Attack_N(5), Effects.Health_N(5), Effects.TauntEff),
            "GVG_048e" => new Enchant(Effects.Attack_N(2)),
            "GVG_060e" or "GVG_036e" or "GVG_021e" or "GVG_055e" or "GVG_104a" => new Enchant(Effects.AttackHealth_N(2)),
            "GVG_069a" => new Enchant(Effects.Health_N(4)),
            "GVG_019e" => new Enchant(Effects.AttackHealth_N(5)),
            "GVG_022b" => new Enchant(Effects.Attack_N(3)),
            "GVG_057a" => new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true },
            "GVG_102e" => new Enchant(Effects.AttackHealth_N(1)),
            _ => throw new InvalidDataException("Missing Goblins vs Gnomes enchantment " + id)
        };
    }
}
