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
    internal static partial class CampaignBlackrockEncounter
    {
        internal static bool Bind(Card card, string recipe, Func<string, Card> resolve)
        {
            if (recipe != "brm-encounter") return false;
            bool heroic = card.Id.EndsWith("H", StringComparison.Ordinal);
            string id = heroic ? card.Id.Substring(0, card.Id.Length - 1) : card.Id;
            string suffix = heroic ? "H" : "";
            Card Get(string dependency) => resolve(dependency) ??
                throw new InvalidDataException("Missing Blackrock dependency " + dependency + " for " + card.Id);
            ISimpleTask Summon(string token, int count = 1) => new SummonTask(card: Get(token), amount: count);
            ISimpleTask Buff(string enchant, EntityType group) => new AddEnchantmentTask(Get(enchant), group);
            Power Cast(params ISimpleTask[] tasks) => new Power { PowerTask = ComplexTask.Create(tasks) };
            Power On(TriggerType type, ISimpleTask task, TriggerSource who = TriggerSource.ALL, bool inHand = false) =>
                new Power { Trigger = new Trigger(type) { SingleTask = task, TriggerSource = who,
                    TriggerActivation = inHand ? TriggerActivation.HAND : TriggerActivation.PLAY } };
            Power Stats(params IEffect[] effects) => new Power { Enchant = new Enchant(effects) };
            ISimpleTask Hit(int amount, EntityType group) => new DamageTask(amount, group, card.Type == CardType.SPELL);
            ISimpleTask RandomHit(int amount) => ComplexTask.Create(new RandomTask(1, EntityType.ENEMIES), Hit(amount, EntityType.STACK));

            switch (id)
            {
                case "BRMA_01": card.Power = Cast(new DrawTask(2), new ArmorTask(4)); break;
                case "BRMA01_2":
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) =>
                    {
                        Recruit(controller, source);
                        if (heroic) Recruit(controller, source);
                        Recruit(controller.Opponent, source);
                    }));
                    break;
                case "BRMA01_3":
                    // Brawl chooses among unsilenced Bouncers before choosing among all minions.
                    card.Power = new Power();
                    break;
                case "BRMA01_4": card.Power = Cast(Summon("BRMA01_4t", 4)); break;
                case "BRMA02_2": card.Power = Cast(Summon("BRMA02_2t")); break;
                case "BRMA03_2":
                    card.PlayAvailabilityPredicate += (controller, _) => !controller.BoardZone.AnyInteractable(IsMoira) && !controller.Opponent.BoardZone.AnyInteractable(IsMoira);
                    card.Power = Cast(Hit(30, EntityType.TARGET));
                    break;
                case "BRMA03_3":
                    // Power of the Firelord checks both sides. A stolen Moira still protects the player.
                    card.Power = new Power();
                    break;
                case "BRMA04_2": card.Power = Cast(Hit(1, EntityType.ALLMINIONS)); break;
                case "BRMA04_3":
                    card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) =>
                    {
                        int dead = DeadFiresworn(controller) + DeadFiresworn(controller.Opponent);
                        controller.Opponent.Hero.TakeDamage((IPlayable)source, (heroic ? 3 : 1) * dead);
                    }) };
                    break;
                case "BRMA04_4": card.Power = Cast(Summon("BRMA04_3" + suffix, 3)); break;
                case "BRMA05_2":
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) =>
                    {
                        if (controller.Opponent.RemainingMana > 0) controller.Opponent.Hero.TakeDamage((IPlayable)source, heroic ? 10 : 5);
                    }));
                    break;
                case "BRMA05_3":
                    card.Power = Cast(Buff(heroic ? "BRMA05_3He" : "BRMA05_3e", EntityType.TARGET));
                    break;
                case "BRMA05_3e":
                case "BRMA05_3He":
                    card.Power = On(TriggerType.TURN_START, new CustomTask((game, controller, source, target, stack) =>
                    {
                        var bomb = (Enchantment)source;
                        if (!(bomb.Target is Minion m) || m.IsDead || m.Zone?.Type != Zone.PLAY) return;
                        var caster = bomb.Creator;
                        new DamageTask(id == "BRMA05_3e" ? 5 : 10, EntityType.ENEMIES, true)
                            .Process(game, caster.Controller, caster, null, stack);
                        bomb.Remove();
                    }));
                    break;
                case "BRMA06_2": card.Power = Cast(Summon("BRMA06_4" + suffix)); break;
                case "BRMA07_2":
                    if (!heroic) card.PlayAvailabilityPredicate += (controller, _) => controller.Opponent.BoardZone.AnyInteractable(m => m.Damage > 0 && !m.IsDead);
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) =>
                    {
                        var targets = controller.Opponent.BoardZone.Interactable.Where(m => !m.IsDead && (heroic || m.Damage > 0)).ToArray();
                        if (targets.Length != 0) Pick(game, targets).Destroy();
                    }));
                    break;
                case "BRMA07_3": card.Power = Cast(RandomHit(5), new ArmorTask(5)); break;
                case "BRMA08_2": card.Power = new Power { Aura = new Aura(AuraType.HANDS, Effects.SetCost(1)) }; break;
                case "BRMA08_3": card.Power = Cast(new DestroyTask(EntityType.TARGET), new ArmorTask(10)); break;
                case "BRMA09_2":
                case "BRMA09_3":
                case "BRMA09_4":
                case "BRMA09_5":
                    var otherPowers = new[] { "BRMA09_2", "BRMA09_3", "BRMA09_4", "BRMA09_5" }
                        .Where(p => p != id).Select(p => Get(p + suffix)).ToArray();
                    card.Power = Cast(Summon(card.Id + "t", id == "BRMA09_2" ? 3 : id == "BRMA09_3" ? 2 : 1),
                        new CustomTask((game, controller, source, target, stack) => NextPower(controller, Pick(game, otherPowers))));
                    break;
                case "BRMA09_6":
                    card.Power = Cast(new DestroyTask(EntityType.TARGET));
                    break;
                case "BRMA10_3":
                    var health = Get("BRMA10_3e");
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) =>
                    {
                        foreach (var m in controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable).Where(IsEgg).ToArray())
                            Generic.AddEnchantmentBlock(game, health, (IPlayable)source, m);
                        HatchEggs(game);
                    }), Summon("BRMA10_4" + suffix));
                    break;
                case "BRMA10_3e": card.Power = Stats(Effects.Health_N(1)); break;
                case "BRMA10_4":
                    // Egg hatching also reacts to health changes from players' cards at the aura boundary.
                    Get("BRMA10_5" + suffix);
                    card.Power = new Power();
                    break;
                case "BRMA16_5e": card.Power = Stats(Effects.Attack_N(1)); break;
                case "BRMA11_2":
                    card.Power = Cast(new DrawTask(heroic ? 3 : 2), ComplexTask.Repeat(new DrawOpTask(), heroic ? 3 : 2));
                    if (heroic) card.Power.PowerTask = ComplexTask.Create(card.Power.PowerTask, new ManaCrystalFullTask(1));
                    break;
                case "BRMA11_3": card.Power = Cast(Hit(2, EntityType.OP_HERO)); break;
                case "BRMA12_2":
                    var afflictions = new[] { "BRMA12_4", "BRMA12_3", "BRMA12_5", "BRMA12_7", "BRMA12_6" }
                        .Select(p => Get(p + suffix)).ToArray();
                    card.Power = On(TriggerType.TURN_END, new CustomTask((game, controller, source, target, stack) =>
                    {
                        int count = source[GameTag.TAG_SCRIPT_DATA_NUM_1]++;
                        var affliction = count < afflictions.Length ? afflictions[count] : Pick(game, afflictions);
                        new AddCardTo(affliction, EntityType.OP_HAND).Process(game, controller, source, null, stack);
                    }));
                    break;
                case "BRMA12_3": card.Power = On(TriggerType.TURN_START, new DamageTask(heroic ? 3 : 1, EntityType.HERO), inHand: true); break;
                case "BRMA12_4": card.Power = On(TriggerType.TURN_START, new HealTask(heroic ? 6 : 2, EntityType.OP_HERO), inHand: true); break;
                case "BRMA12_5":
                case "BRMA12_7":
                    var aura = new Aura(AuraType.OP_HAND, Effects.ReduceCost(heroic ? 3 : 1)) {
                        Condition = id == "BRMA12_5" ? SelfCondition.IsSpell : SelfCondition.IsMinion };
                    card.Power = new Power { Aura = aura, AuraInHand = true };
                    break;
                case "BRMA12_6": card.Power = On(TriggerType.DRAW, new CopyTask(EntityType.TARGET, Zone.HAND, toOpponent: true), TriggerSource.ENEMY, inHand: true); break;
                case "BRMA12_8t":
                    card.Power = On(TriggerType.CAST_SPELL, Buff("BRMA15_2He", EntityType.SOURCE), TriggerSource.ENEMY);
                    break;
                case "BRMA13_2":
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) =>
                    {
                        ReplaceBoss(controller, "BRMA13_3" + suffix);
                        controller.Hero.Armor = heroic ? 50 : 30;
                        controller.BaseMana = 10;
                        controller.UsedMana = 0;
                        new DrawTask(2).Process(game, controller, source, null, stack);
                        controller.Hero.HeroPower.IsExhausted = true;
                    }));
                    break;
                case "BRMA13_4":
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) =>
                    {
                        var spells = Cards.RandomPool(game, PoolDestination.Hand, source).All
                            .Where(p => p.Type == CardType.SPELL && p.Class == controller.Opponent.HeroClass).ToArray();
                        if (spells.Length != 0)
                            new AddCardTo(Pick(game, spells), EntityType.HAND).Process(game, controller, source, null, stack);
                    }));
                    break;
                case "BRMA13_5": card.Power = Cast(Hit(6, EntityType.TARGET)); break;
                case "BRMA13_8": card.Power = Cast(RandomHit(8)); break;
                case "BRMA14_2":
                case "BRMA14_4":
                case "BRMA14_6":
                case "BRMA14_8":
                    string prefix = "BRMA14_";
                    int number = int.Parse(id.Substring(prefix.Length), System.Globalization.CultureInfo.InvariantCulture);
                    var next = Get(prefix + (number + 2) + suffix);
                    card.Power = Cast(Summon(prefix + (number + 1) + (number == 2 ? "" : suffix)),
                        new CustomTask((game, controller, source, target, stack) => NextPower(controller, next)));
                    break;
                case "BRMA14_10":
                    var trons = new[] { Get("BRMA14_3"), Get("BRMA14_5" + suffix), Get("BRMA14_7" + suffix), Get("BRMA14_9" + suffix) };
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) => new SummonTask(card: Pick(game, trons)).Process(game, controller, source, target, stack)));
                    break;
                case "BRMA14_3": card.Power = new Power { Aura = new Aura(AuraType.OPPONENT, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)) }; break;
                case "BRMA14_5": card.Power = On(TriggerType.TURN_START, Hit(1, EntityType.ALLMINIONS_NOSOURCE)); break;
                case "BRMA14_7": card.Power = new Power { Aura = new Aura(AuraType.HANDS, Effects.ReduceCost(3)) { Condition = SelfCondition.IsSpell } }; break;
                case "BRMA14_9":
                    card.Power = On(TriggerType.PLAY_CARD, new CustomTask((game, controller, source, target, stack) => target.Controller.Hero.TakeDamage((IPlayable)source, 2)));
                    break;
                case "BRMA14_11":
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) => controller.UsedMana = 0));
                    break;
                case "BRMA15_2":
                    var swap = new SwapAttackHealthTask(EntityType.TARGET, Get("EX1_059e"));
                    var might = Get("BRMA15_2He");
                    card.Power = On(TriggerType.SUMMON, new CustomTask((game, controller, source, target, stack) =>
                    {
                        if (!(target is Minion minion) || minion.Zone?.Type != Zone.PLAY) return;
                        if (heroic && minion.Controller == controller) Generic.AddEnchantmentBlock(game, might, (IPlayable)source, minion);
                        swap.Process(game, controller, source, minion, stack);
                    }), TriggerSource.ALL_MINIONS);
                    break;
                case "BRMA15_2He": card.Power = Stats(Effects.AttackHealth_N(2)); break;
                case "BRMA15_3": card.Power = Cast(Summon("BRMA15_4", 3)); break;
                case "BRMA16_2":
                    card.PlayAvailabilityPredicate += (controller, _) => controller.Hero.Weapon == null;
                    card.Power = Cast(new WeaponTask(Get("BRMA16_5")));
                    break;
                case "BRMA16_3": card.Power = Cast(Hit(3, EntityType.TARGET), Buff("BRMA16_3e", EntityType.WEAPON)); break;
                case "BRMA16_3e": card.Power = Stats(Effects.Attack_N(3)); break;
                case "BRMA16_4": card.Power = Cast(new DestroyTask(EntityType.OP_WEAPON)); break;
                case "BRMA16_5": card.Power = On(TriggerType.PLAY_CARD, Buff("BRMA16_5e", EntityType.SOURCE), TriggerSource.ENEMY); break;
                case "BRMA17_4": card.Power = Cast(Hit(2, EntityType.ALLMINIONS)); break;
                case "BRMA17_5": card.Power = Cast(Summon("BRMA17_6" + suffix, 2)); break;
                case "BRMA17_8":
                    int[] fire = { 1, 2, 1, 3, 1, 4, 0, 20 };
                    card.Power = Cast(new CustomTask((game, controller, source, target, stack) =>
                    {
                        int damage = fire[Math.Min(fire.Length - 1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]++)];
                        if (damage > 0) controller.Opponent.Hero.TakeDamage((IPlayable)source, damage);
                    }));
                    break;
                default: throw new InvalidDataException("Unknown Blackrock encounter effect for " + card.Id);
            }
            card.Implemented = true;
            return true;
        }

        private static void NextPower(Controller controller, Card next)
        {
            new ReplaceHeroPower(next).Process(controller.Game, controller, controller.Hero.HeroPower, null);
            controller.Hero.HeroPower.IsExhausted = true;
        }

        private static void Recruit(Controller controller, IEntity source)
        {
            if (controller.BoardZone.IsFull) return;
            var options = controller.DeckZone.OfType<Minion>().ToArray();
            if (options.Length == 0) return;
            var minion = Pick(controller.Game, options);
            controller.DeckZone.Remove(minion);
            Generic.SummonBlock(controller.Game, minion, -1, source);
        }

        private static int DeadFiresworn(Controller owner) => owner.GraveyardZone.Reverse()
            .Where(p => p is Minion && p.ToBeDestroyed).Take(owner.NumFriendlyMinionsThatDiedThisTurn)
            .Count(p => p.Card.Id is "BRMA04_3" or "BRMA04_3H");

        private static bool IsEgg(Minion m) => m.Card.Id is "BRMA10_4" or "BRMA10_4H";

        internal static void HatchEggs(Game game)
        {
            if (!IsBlackrock(game)) return;
            Hatch(game.Player1);
            Hatch(game.Player2);

            static bool Ready(Minion egg) => IsEgg(egg) && !egg.IsSilenced && !egg.IsDead &&
                egg.Health >= (egg.Card.Id == "BRMA10_4" ? 4 : 5);

            static void Hatch(Controller owner)
            {
                if (!owner.BoardZone.AnyInteractable(Ready)) return;
                foreach (var egg in owner.BoardZone.Interactable.Where(Ready).ToArray())
                    Generic.TransformBlock(owner, owner.Game.CardById(egg.Card.Id == "BRMA10_4" ? "BRMA10_5" : "BRMA10_5H"), egg);
            }
        }

        internal static ISimpleTask BrawlWinner() => new CustomTask((game, controller, source, target, stack) =>
        {
            var bouncers = controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable)
                .Where(m => m.Card.Id == "BRMA01_3" && !m.IsSilenced).ToArray();
            if (bouncers.Length == 0) new RandomTask(1, EntityType.ALLMINIONS).Process(game, controller, source, target, stack);
            else stack.Playables = new System.Collections.Generic.List<IPlayable> { Pick(game, bouncers) };
        });
    }
}
