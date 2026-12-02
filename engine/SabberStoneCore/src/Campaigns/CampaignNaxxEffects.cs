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
    internal static class CampaignNaxxEffects
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (recipe == null || !recipe.StartsWith("naxx:", StringComparison.Ordinal)) return false;

            var dependencies = card.Entourage.Select(resolve).ToArray();
            var minion = dependencies.Length == 1 && dependencies[0].Type == CardType.MINION ? dependencies[0] : null;
            var enchantment = dependencies.Length == 1 && dependencies[0].Type == CardType.ENCHANTMENT ? dependencies[0] : null;
            bool isMinion = card.Type == CardType.MINION;
            bool isSpell = card.Type == CardType.SPELL;
            bool battlecry = isMinion && card[GameTag.BATTLECRY] == 1;
            bool aura = isMinion && card[GameTag.AURA] == 1;
            bool minionDeathrattle = isMinion && card.Deathrattle;
            int amount = card[GameTag.TAG_SCRIPT_DATA_NUM_1];
            var race = (Race)card[GameTag.TAG_SCRIPT_DATA_NUM_2];

            card.Power = recipe switch
            {
                "naxx:deathrattle-heal-enemy-hero" when minionDeathrattle && amount > 0 =>
                    Deathrattle(new HealTask(amount, EntityType.OP_HERO)),
                "naxx:deathrattle-put-secret-from-deck" when minionDeathrattle =>
                    Deathrattle(ComplexTask.PutSecretFromDeck),
                "naxx:deathrattle-summon-minion-from-enemy-deck" when minionDeathrattle =>
                    Deathrattle(new CustomTask(SummonFromEnemyDeck)),
                "naxx:deathrattle-add-random-beast" when minionDeathrattle =>
                    Deathrattle(new CustomTask(AddRandomBeast)),
                "naxx:deathrattle-summon-if-paired-minion-died" when minionDeathrattle &&
                    dependencies.Length == 2 && dependencies.All(entry => entry.Type == CardType.MINION) =>
                    Deathrattle(SummonIfPartnerDied(dependencies[0], dependencies[1])),
                "naxx:deathrattle-damage-all-minions" when card.Deathrattle &&
                    (isMinion || card.Type == CardType.WEAPON) && amount > 0 =>
                    Deathrattle(new DamageTask(amount, EntityType.ALLMINIONS)),
                "naxx:deathrattle-summon-minion-from-hand" when minionDeathrattle && race != Race.INVALID &&
                    race != Race.ALL && Enum.IsDefined(typeof(Race), race) =>
                    Deathrattle(ComplexTask.Create(
                        new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
                        ComplexTask.True(ComplexTask.Create(
                            new IncludeTask(EntityType.HAND),
                            new FilterStackTask(SelfCondition.IsMinion, SelfCondition.IsRace(race)),
                            new RandomTask(1, EntityType.STACK),
                            new SummonStackTask(removeFromZone: true))))),
                "naxx:deathrattle-buff-random-ally" when minionDeathrattle && enchantment?.Power?.Enchant != null =>
                    Deathrattle(ComplexTask.Create(
                        new RandomTask(1, EntityType.MINIONS), new AddEnchantmentTask(enchantment, EntityType.STACK))),
                "naxx:deathrattle-return-random-ally" when minionDeathrattle =>
                    Deathrattle(ComplexTask.Create(new RandomTask(1, EntityType.MINIONS), new ReturnHandTask(EntityType.STACK))),
                "naxx:deathrattle-draw-opponent" when minionDeathrattle =>
                    Deathrattle(new DrawOpTask()),
                "naxx:battlecry-copy-at-turn-end" when battlecry =>
                    new Power
                    {
                        PowerTask = new SetGameTagTask(GameTag.CUSTOM_KEYWORD_EFFECT, 1, EntityType.SOURCE),
                        Trigger = new Trigger(TriggerType.TURN_END)
                        {
                            RemoveAfterTriggered = true,
                            SingleTask = ComplexTask.Create(
                                new ConditionTask(EntityType.SOURCE, SelfCondition.IsTagValue(GameTag.CUSTOM_KEYWORD_EFFECT, 1)),
                                ComplexTask.True(ComplexTask.Create(
                                    new SetGameTagTask(GameTag.CUSTOM_KEYWORD_EFFECT, 0, EntityType.SOURCE),
                                    new SummonCopyTask(EntityType.SOURCE, side: SummonSide.RIGHT))))
                        }
                    },
                "naxx:battlecry-silence-other-friendly-minions" when battlecry =>
                    new Power { PowerTask = new SilenceTask(EntityType.MINIONS_NOSOURCE) },
                "naxx:battlecry-apply-opponent-enchantment" when battlecry && enchantment?.Power?.Aura != null =>
                    new Power { PowerTask = CampaignClassicTriggerEffects.ApplyOpponentControllerAura(enchantment) },
                "naxx:each-turn-end-revive-friendly-minions" when isMinion && !card.Deathrattle && !battlecry =>
                    new Power
                    {
                        Trigger = new Trigger(TriggerType.TURN_END)
                        {
                            EitherTurn = true,
                            SingleTask = ComplexTask.Create(
                                new CustomTask((game, controller, source, target, stack) => game.DeathProcessingAndAuraUpdate()),
                                ComplexTask.SummonAllFriendlyDiedThisTurn())
                        }
                    },
                "naxx:battlecry-minion-surcharge-aura" when aura && amount > 0 =>
                    new Power
                    {
                        Aura = new Aura(AuraType.HANDS, Effects.AddCost(amount)) { Condition = SelfCondition.IsBattlecryMinion }
                    },
                "naxx:double-minion-deathrattles-aura" when aura =>
                    new Power
                    {
                        Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_MINION_DEATHRATTLES_BASE, EffectOperator.SET, 1))
                    },
                "naxx:spell-surcharge-next-turn" when card.Type == CardType.ENCHANTMENT && amount > 0 =>
                    new Power
                    {
                        Aura = new Aura(AuraType.HAND, Effects.AddCost(amount))
                        {
                            Condition = new SelfCondition(spell => spell is Spell && spell.Controller == spell.Game.CurrentPlayer),
                            RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsMyTurn),
                            Restless = true
                        }
                    },
                "naxx:replace-all-minions" when isSpell && !card.RequiresTarget && minion != null =>
                    new Power { PowerTask = ReplaceAllMinions(minion) },
                "naxx:destroy-and-resummon-target" when isSpell && card.RequiresTarget &&
                    card.PlayRequirements.ContainsKey(PlayReq.REQ_MINION_TARGET) =>
                    new Power
                    {
                        PowerTask = ComplexTask.Create(
                            new DestroyTask(EntityType.TARGET, forcedDeathPhase: true),
                            new ConditionTask(EntityType.TARGET, RelaCondition.IsFriendly),
                            ComplexTask.True(new CopyTask(EntityType.TARGET, Zone.PLAY)),
                            ComplexTask.False(new CopyTask(EntityType.TARGET, Zone.PLAY, toOpponent: true)))
                    },
                _ => throw new InvalidDataException("Invalid Naxxramas campaign effect " + recipe + " (" + card.Id + ")")
            };
            card.Implemented = true;
            return true;
        }

        private static Power Deathrattle(ISimpleTask task) => new Power { DeathrattleTask = task };

        private static void SummonFromEnemyDeck(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var opponent = controller.Opponent;
            if (opponent.BoardZone.IsFull) return;
            if (opponent.DeckZone.Any(card => card is Unknown))
                game.OnRandomHappened(true);
            var candidates = opponent.DeckZone.OfType<Minion>().ToArray();
            if (candidates.Length == 0) return;

            var minion = candidates.Choose(game.Random);
            game.OnRandomHappened(true);
            opponent.DeckZone.Remove(minion);
            Generic.SummonBlock(game, minion, -1, source);
        }

        private static void AddRandomBeast(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            var candidates = Cards.RandomPool(game, PoolDestination.Hand, source).All
                .Where(entry => entry.Type == CardType.MINION && entry.IsRace(Race.BEAST)).ToArray();
            // In 2014 Webspinner could generate another Webspinner.
            if (candidates.Length == 0) return;
            var beast = candidates.Choose(game.Random);
            game.OnRandomHappened(true);
            new AddCardTo(beast, EntityType.HAND).Process(game, controller, source, target, stack);
        }

        private static ISimpleTask SummonIfPartnerDied(Card partner, Card token) =>
            ComplexTask.Conditional(new SelfCondition(source =>
                    source.Controller.GraveyardZone.Any(entity => entity.Card == partner && entity.ToBeDestroyed) ||
                    source.Controller.Opponent.GraveyardZone.Any(entity => entity.Card == partner && entity.ToBeDestroyed)),
                new SummonTask(SummonSide.DEATHRATTLE, card: token));

        private static ISimpleTask ReplaceAllMinions(Card treant) =>
            new CustomTask((game, controller, source, target, stack) =>
            {
                int friendlyCount = controller.BoardZone.CountInteractable();
                int enemyCount = controller.Opponent.BoardZone.CountInteractable();
                new DestroyTask(EntityType.ALLMINIONS, forcedDeathPhase: true).Process(game, controller, source, target, stack);
                new SummonTask(card: treant, amount: friendlyCount).Process(game, controller, source, target, stack);
                new SummonOpTask(treant, enemyCount).Process(game, controller, source, target, stack);
            });
    }
}
