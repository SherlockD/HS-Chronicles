using System;
using System.Collections.Generic;
using System.IO;
using SabberStoneCore.CardSets;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.src.Loader;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Campaigns
{
    internal static class CampaignBrmEffects
    {
        internal const string Recipe = "brm-8311";

        internal static Dictionary<string, CardDef> Definitions(Func<string, Card> find)
        {
            var definitions = new Dictionary<string, CardDef>(StringComparer.Ordinal);
            BrmCardsGen.AddAll(definitions, find, id => id switch
            {
                "BRM_014e" or "BRM_024e" => new Enchant(Effects.AttackHealth_N(3)),
                "BRM_033e" => new Enchant(Effects.AttackHealth_N(1)),
                _ => throw new InvalidDataException("Unknown Blackrock Mountain enchantment " + id)
            });
            return definitions;
        }

        internal static void Apply(Card card, Dictionary<string, CardDef> definitions, Func<string, Card> find)
        {
            if (!definitions.TryGetValue(card.Id, out var definition))
                throw new InvalidDataException("Missing Blackrock Mountain effect for " + card.Id);

            // The archive supplies targeting (Resurrect could be cast before a friendly death).
            card.Power = definition.Power;
            definition.Configure?.Invoke(card);
            card.Implemented = true;
            switch (card.Id)
            {
                case "BRM_018":
                    // This battlecry survives the loss or Silence of its source.
                    card.Power.PowerTask = new AddEnchantmentTask(find("BRM_018e"), EntityType.CONTROLLER);
                    break;
                case "BRM_030":
                    card.Power.PowerTask = new CustomTask((game, controller, source, target, stack) =>
                    {
                        var heroClass = controller.Opponent.Hero.Card.Class;
                        var spells = RandomCardTask.GetCardList(source, CardType.SPELL, heroClass);
                        bool neutral = heroClass == CardClass.NEUTRAL || heroClass == CardClass.INVALID;
                        for (int i = 0; i < 2; i++)
                        {
                            if (!neutral && spells.Count == 0) break;
                            var spell = neutral ? find("BRM_030t") : spells.Choose(game.Random);
                            if (!neutral) game.OnRandomHappened(true);
                            new AddCardTo(spell, EntityType.HAND).Process(game, controller, source, target, stack);
                        }
                    });
                    break;
            }
        }
    }
}
