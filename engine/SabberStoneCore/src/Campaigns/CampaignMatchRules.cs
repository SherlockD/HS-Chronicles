using System.Collections.Generic;
using System.IO;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Campaigns
{
    internal sealed class CampaignMatchRules
    {
        private readonly bool _ogreRedirection;
        internal bool RandomPoolIncludesSource { get; }

        internal CampaignMatchRules(string[] rules, bool usesLegacyGvg)
        {
            // Version 1 catalogs packaged both rules with the gvg-legacy recipes.
            if (rules == null)
            {
                _ogreRedirection = RandomPoolIncludesSource = usesLegacyGvg;
                return;
            }
            foreach (string rule in rules)
            {
                switch (rule)
                {
                    case "ogre-redirection/1" when !_ogreRedirection: _ogreRedirection = true; break;
                    case "random-pool-includes-source/1" when !RandomPoolIncludesSource: RandomPoolIncludesSource = true; break;
                    default: throw new InvalidDataException("Unknown or duplicate campaign match rule: " + rule);
                }
            }
        }

        internal ICharacter RedirectAttack(Game game, ICharacter attacker, ICharacter defender)
        {
            if (!_ogreRedirection) return defender;
            int rolls = attacker switch
            {
                Hero hero => IsForgetful(hero.Weapon?.Card) ? 1 : 0,
                Minion minion => (!minion.IsSilenced && IsForgetful(minion.Card) ? 1 : 0) +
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

        // These three archived GvG rows have the effect without the FORGETFUL tag.
        private static bool IsForgetful(Card card) => card != null &&
            (card[GameTag.FORGETFUL] != 0 || card.Id is "GVG_054" or "GVG_065" or "GVG_088");

        private static bool IsMogor(Minion minion) => minion.Card.Id == "GVG_112" && !minion.IsSilenced;
    }
}
