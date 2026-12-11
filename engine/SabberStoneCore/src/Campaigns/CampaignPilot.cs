
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Campaigns
{
    /// <summary>Classic tactics over legal actions, public board information and the pilot's own hand.</summary>
    public static partial class CampaignPilot
    {
        public static List<int> Mulligan(CampaignDeckPlan plan, Controller own, int stars) => Mulligan(plan, own, null);

        public static List<int> Mulligan(CampaignLadderDeck deck, Controller own) => Mulligan(deck.Plan, own, deck.Strategy);

        private static List<int> Mulligan(CampaignDeckPlan plan, Controller own, CampaignDeckStrategy strategy)
        {
            var offered = own.Choice.Choices.Select(id => own.Game.IdEntityDic[id]).ToArray();
            bool fastOpponent = own.Opponent.Hero.Card.Class is CardClass.HUNTER or CardClass.WARLOCK or CardClass.ROGUE;
            bool hasEarly = offered.Any(card => card.Card.Type == CardType.MINION && card.Card.Cost <= 2);
            var keep = new List<int>();
            foreach (var card in offered)
            {
                string id = card.Card.Id;
                int cost = card.Card.Cost;
                bool preferred = strategy?.Keeps(id) == true;
                bool hold = id switch
                {
                    "CS2_013" => plan == CampaignDeckPlan.Ramp,
                    "EX1_169" => plan is CampaignDeckPlan.Ramp or CampaignDeckPlan.Token,
                    "EX1_105" => plan == CampaignDeckPlan.Handlock && !fastOpponent,
                    "EX1_043" => plan == CampaignDeckPlan.Handlock && !fastOpponent,
                    "EX1_012" => plan is CampaignDeckPlan.Freeze or CampaignDeckPlan.Miracle,
                    "NEW1_021" => plan == CampaignDeckPlan.Freeze && fastOpponent,
                    "CS2_023" => plan == CampaignDeckPlan.Freeze && !fastOpponent,
                    "EX1_095" => plan == CampaignDeckPlan.Miracle && !fastOpponent && own.Game.FirstPlayer != own,
                    "CS2_106" => plan == CampaignDeckPlan.Warrior,
                    "CS2_074" or "CS2_072" => preferred || plan is CampaignDeckPlan.Miracle or CampaignDeckPlan.Backspace,
                    "EX1_124" => (plan is CampaignDeckPlan.Miracle or CampaignDeckPlan.Backspace) && fastOpponent,
                    "CS2_062" => plan == CampaignDeckPlan.Handlock && fastOpponent,
                    "CS2_087" => hasEarly && preferred,
                    "NEW1_031" => plan is CampaignDeckPlan.BeastHunter or CampaignDeckPlan.FaceHunter,
                    _ => preferred || cost <= (hasEarly ? 3 : 2) && card.Card.Type == CardType.MINION &&
                         id is not ("EX1_045" or "EX1_012" or "NEW1_021" or "EX1_570")
                };
                if (hold && (cost <= 2 || !keep.Any(other => own.Game.IdEntityDic[other].Card.Id == id)))
                    keep.Add(card.Id);
            }
            return keep;
        }

        public static PlayerTask Choose(CampaignDeckPlan plan, Controller own, IReadOnlyList<PlayerTask> legal, int stars) =>
            Choose(plan, own, legal, null);

        public static PlayerTask Choose(CampaignLadderDeck deck, Controller own, IReadOnlyList<PlayerTask> legal) =>
            Choose(deck.Plan, own, legal, deck.Strategy);

        private static PlayerTask Choose(CampaignDeckPlan plan, Controller own, IReadOnlyList<PlayerTask> legal, CampaignDeckStrategy strategy)
        {
            if (legal.Count == 0) return null;
            if (own.Choice?.ChoiceType == ChoiceType.MULLIGAN)
                return ChooseTask.Mulligan(own, Mulligan(plan, own, strategy));
            var board = own.BoardZone.Interactable;
            var enemy = own.Opponent.BoardZone.Interactable;
            var hand = own.HandZone.ToArray();
            int theirLife = own.Opponent.Hero.Health + own.Opponent.Hero.Armor;
            bool danger = CampaignTactics.UnderPressure(own);
            int spellPower = own.CurrentSpellPower;
            int readyAttack = legal.Where(task => task.Target == own.Opponent.Hero && IsAttack(task))
                .GroupBy(task => task.Source?.Id ?? own.Hero.Id).Sum(group =>
                {
                    var attacker = group.First().Source as Character ?? own.Hero;
                    return attacker.AttackDamage * Math.Max(1, CombatRules.AttackLimit(attacker) - attacker.NumAttacksThisTurn);
                });
            if (readyAttack >= theirLife)
                return legal.First(task => task.Target == own.Opponent.Hero && IsAttack(task));
            if (CampaignTactics.FindLethal(own, legal) is PlayerTask tactic)
                return tactic;
            if (Finish(own, legal, hand, theirLife - readyAttack, spellPower) is PlayerTask finish)
                return finish;
            if (plan == CampaignDeckPlan.Freeze &&
                CampaignFreezePlan.PrepareFinish(own, legal, hand.Where(card => CanBurn(card.Card.Id)).Sum(card =>
                    card.Card.Id == "CS2_031" ? 4 + spellPower :
                    DirectDamage(card.Card.Id, own, own.Opponent.Hero, spellPower))) is PlayerTask setup)
                return setup;
            var view = new Lazy<Game>(() => CampaignTactics.CreateView(own, hideOpponentSecrets: true));
            bool pendingClear = enemy.Any(IsDoomsayer) && own.Choice == null;
            bool pyromancer = board.Any(IsPyromancer);
            var withoutPyromancers = pyromancer ? new Lazy<Game>(() => WithoutPyromancerTriggers(view.Value, own.Id)) : null;
            if (!pendingClear && strategy?.ChooseSequence(own, legal, danger) is PlayerTask sequence && SafeTarget(sequence)
                && !(pyromancer && sequence.Source?.Card.Type == CardType.SPELL))
                return sequence;
            bool combo = plan is CampaignDeckPlan.Ramp or CampaignDeckPlan.Token;
            double trade = strategy?.TradeWeight ?? 1;
            double face = strategy?.FaceWeight ?? (plan switch
            {
                CampaignDeckPlan.FaceHunter or CampaignDeckPlan.Backspace or CampaignDeckPlan.Shockadin => 1.13,
                CampaignDeckPlan.Zoo or CampaignDeckPlan.Murloc => .70,
                CampaignDeckPlan.Freeze or CampaignDeckPlan.Miracle => .42,
                _ => .62
            });
            // With no draw or minions, Patchwerk's Hook is his only sustained damage to the hero.
            if (own.Hero.Weapon?.Card.Id == "NAX10_02") face = 1.4;
            if (theirLife <= 12) face += .4;
            if (danger && theirLife > readyAttack) face *= .68;

            // The same legality and tactical priorities are used by HsSim and the client.
            var scored = new List<(PlayerTask Task, double Score)>(legal.Count);
            foreach (var task in legal)
            {
                double score;
                if (IsAttack(task))
                {
                    var attacker = task.Source as Character ?? own.Hero;
                    score = task.Target == own.Opponent.Hero
                        ? attacker.AttackDamage >= theirLife ? 10000 : attacker.AttackDamage * face + .18
                        : task.Target is Minion victim ? Hit(victim, attacker.AttackDamage) * trade
                            - (attacker is Minion minion && !minion.HasDivineShield && victim.AttackDamage >= minion.Health
                                ? Worth(minion) : victim.AttackDamage * (attacker is Hero && danger ? .60 : .14))
                        : -20;
                    if ((combo && hand.Any(card => card.Card.Id == "CS2_011") || plan == CampaignDeckPlan.Zoo)
                        && task.Target == own.Opponent.Hero)
                        score -= .2;
                }
                else if (task is ChooseTask choice && choice.Choices.Count == 1)
                {
                    var card = own.Game.IdEntityDic[choice.Choices[0]].Card;
                    score = card.Type == CardType.MINION ? (card.ATK + card.Health) * .3 - card.Cost * .2 : .5;
                }
                else if (task.PlayerTaskType is PlayerTaskType.PLAY_CARD or PlayerTaskType.HERO_POWER)
                {
                    var source = task.Source ?? own.Hero.HeroPower;
                    string id = source.Card.Id;
                    var target = task.Target;
                    var minion = target as Minion;
                    bool friendly = target?.Controller == own;
                    int damage = DirectDamage(id, own, target, spellPower);
                    bool faceTarget = target == own.Opponent.Hero || id is "DS1h_292" or "DS1_233" or "CS2_075";
                    score = source.Card.Type switch
                    {
                        CardType.MINION => (source.Card.ATK + source.Card.Health) * .39 + (source.Card.Taunt ? .7 : 0)
                            + (source.Card.DivineShield ? .7 : 0) + .35 + source.Cost * .37,
                        CardType.WEAPON => WeaponValue(source, own, enemy.Length > 0),
                        CardType.HERO_POWER => .25,
                        _ => -.6
                    };
                    if (damage > 0 && faceTarget)
                    {
                        bool reserve = (plan is CampaignDeckPlan.Freeze or CampaignDeckPlan.Miracle) && source.Card.Type != CardType.HERO_POWER;
                        score += damage >= theirLife ? 10000 :
                            damage + readyAttack >= theirLife ? 100 :
                            damage * face - (source.Card.Type == CardType.MINION ? 0 : reserve ? 4.2 : 1.0);
                    }
                    if (damage > 0 && minion != null)
                        score += friendly ? -Worth(minion) : Hit(minion, damage) * trade + (danger ? .45 : 0);
                    if (damage > 0 && target == own.Hero)
                        score -= damage >= own.Hero.Health + own.Hero.Armor ? 10000 : damage * (danger ? 2 : 1);

                    score += id switch
                    {
                        "GAME_005" or "EX1_169" => hand.Any(card => card.Id != source.Id && card.Cost > own.RemainingMana &&
                            card.Cost <= own.RemainingMana + (id == "GAME_005" ? 1 : 2)) ? 3.5 : -8,
                        "CS2_013" => own.BaseMana < 9 ? own.BaseMana <= 4 ? 6 : 2 : -3,
                        "CS2_011" => Roar(own, readyAttack, theirLife),
                        "EX1_571" => hand.Any(card => card.Card.Id == "CS2_011" && card.Cost + source.Cost <= own.RemainingMana)
                            && !enemy.Any(card => card.HasTaunt && !card.HasStealth) && board.Length <= 4 && readyAttack + 14 + board.Count(card => card.CanAttack) * 2 >= theirLife
                                ? 120 : enemy.Length >= 2 && danger ? 4 : -3,
                        "CS2_056" => Tap(plan, own, hand.Length, danger),
                        "CS2_083b" when own.Hero.Weapon == null && CanFollowWith("GVG_023", source.Cost) => 4.5,
                        "CS2_083b" => own.Hero.Weapon == null ? 1.6 : .2 - own.Hero.Weapon.Durability,
                        "CS2_102" or "CS2_017" => danger ? 1.5 : .55,
                        "CS2_101" when own.BoardZone.FreeSpace >= 2 && !board.Any(SelfCondition.IsSilverHandRecruit.Eval)
                            && CanFollowWith("GVG_060", source.Cost) => 5.5,
                        "CS2_101" or "CS2_049" => board.Length >= 6 ? -.4 : 1.2,
                        "CS1h_001" or "EX1_011" or "CS2_117" or "CS2_089" => board.Any(card => card.Card.Id == "EX1_591")
                            ? minion != null && !friendly ? Hit(minion, 2) : -4
                            : friendly ? Healing(target, id == "CS2_089" ? 6 : id == "CS2_117" ? 3 : 2, danger) : -4,
                        "EX1_621" => board.Any(card => card.Card.Id == "EX1_591")
                            ? Clear(board, enemy, 4, true)
                            : board.Sum(card => Math.Min(4, card.Damage)) * .7 - enemy.Sum(card => Math.Min(4, card.Damage)) * .6,
                        "CS1_112" => Clear(board, enemy, 2 + spellPower, false) + board.Sum(card => Math.Min(2, card.Damage)) * .6,
                        "CS2_023" or "CS2_077" => Draw(own, hand.Length, 2),
                        "EX1_129" => Draw(own, hand.Length, 1) + Clear(board, enemy, 1 + spellPower, false),
                        "EX1_349" => Draw(own, hand.Length - 1, Math.Max(0, own.Opponent.HandZone.Count - hand.Length + 1)),
                        "EX1_050" => Draw(own, hand.Length, 2) - (own.Opponent.HandZone.Count >= 8 ? -1 : 1.6),
                        "EX1_606" => Draw(own, hand.Length, 1) + (danger ? 2.5 : .9),
                        "EX1_339" => hand.Length < 8 ? 1.6 : -3,
                        "EX1_544" => own.Opponent.SecretZone.Count * 3 + Draw(own, hand.Length, 1) - .8,
                        "EX1_354" => friendly ? Healing(target, 8, danger) + Draw(own, hand.Length, 3) : -10,
                        "EX1_095" => plan == CampaignDeckPlan.Miracle
                            ? hand.Count(card => card.Id != source.Id && card.Card.Type == CardType.SPELL &&
                                card.Cost <= own.RemainingMana - source.Cost) * 1.6 - 2.5 : .5,
                        "EX1_145" => plan == CampaignDeckPlan.Miracle && hand.Any(card => card.Card.Id != id &&
                            card.Card.Type == CardType.SPELL && card.Cost >= 2 && card.Cost <= own.RemainingMana + 3) &&
                            (board.Any(card => card.Card.Id == "EX1_095") || danger) ? 4.5 : -9,
                        "EX1_144" => minion != null && friendly && minion.Card.Id == "EX1_116" &&
                            minion.NumAttacksThisTurn > 0 && own.RemainingMana >= Math.Max(0, minion.Card.Cost - 2) &&
                            theirLife <= 6 && !enemy.Any(card => card.HasTaunt && !card.HasStealth) ? 150 :
                            minion != null && friendly && minion.Card.Id == "EX1_134" &&
                            own.RemainingMana >= 1 && enemy.Length > 0 ? 1.8 : -5,
                        "EX1_128" => board.Any(card => card.Card.Id is "EX1_095" or "EX1_613") ? 5.5 : -4,
                        "EX1_613" => own.NumCardsPlayedThisTurn * 1.55 - 1.5,
                        "EX1_043" => plan == CampaignDeckPlan.Handlock ? hand.Length * .48 : 0,
                        "EX1_045" => plan == CampaignDeckPlan.Handlock && hand.Any(card => card.Card.Id is "EX1_058" or "EX1_093" or "EX1_303") ? .35 : -4,
                        "EX1_058" or "EX1_093" when plan is CampaignDeckPlan.Handlock => TauntPlacement(task, board, danger),
                        "EX1_162" or "EX1_565" => AuraPlacement(task, board),
                        "EX1_508" or "EX1_507" or "EX1_103" when plan == CampaignDeckPlan.Murloc =>
                            board.Count(card => card.Card.IsRace(Race.MURLOC)) * .8,
                        "CS2_032" => Clear(board, enemy, 4 + spellPower, false),
                        "CS2_028" => Clear(board, enemy, 2 + spellPower, false) + enemy.Sum(card => card.AttackDamage) * .38,
                        "CS2_026" => enemy.Sum(card => card.IsFrozen ? 0 : card.AttackDamage) * (danger ? .95 : .37) - 1.9,
                        "NEW1_021" => board.Sum(Worth) > enemy.Sum(Worth) ? -5 :
                            enemy.Any(card => card.IsFrozen) ? enemy.Sum(Worth) * .55 : danger ? 3.5 : 0,
                        "EX1_295" => own.SecretZone.Count == 0 || danger ? 2.2 : .6,
                        "EX1_561" => target == own.Opponent.Hero ? Math.Max(0, theirLife - 15) * .75 - (theirLife < 15 ? 14 : 0) :
                            target == own.Hero ? Math.Max(0, 15 - own.Hero.Health) * (danger ? 1.2 : .5) - (own.Hero.Health > 15 ? 14 : 0) : 0,
                        "CS2_062" => Clear(board, enemy, 3 + spellPower, true) + (danger ? .8 : -1),
                        "CS2_093" => Clear(board, enemy, 2 + spellPower, false) + .5 * face,
                        "EX1_259" => Clear(board, enemy, 2 + spellPower, false) - .4,
                        "EX1_400" => Clear(board, enemy, 1 + spellPower, true),
                        "EX1_407" => (enemy.Sum(Worth) - board.Sum(Worth)) * .72 - 2,
                        "EX1_619" => hand.Any(card => card.Id != source.Id && card.Card.Id is "CS2_093" or "NEW1_020" &&
                            card.Cost + source.Cost <= own.RemainingMana) && enemy.Length >= 2 ? 8 : -4,
                        "NAX3_03" or "NAX10_03" => minion != null && !friendly ? Worth(minion) +
                            (id == "NAX10_03" && own.Hero.CanAttack ? minion.AttackDamage : 0) : -8,
                        "EX1_002" or "EX1_246" or "EX1_622" or "CS2_022" or "CS2_108" or "EX1_005" or "CS2_076" or "CS2_234" or "EX1_309" or "EX1_581" or "CS2_063" =>
                            minion != null && !friendly ? Worth(minion) * .9 - 1.5 : -6,
                        "EX1_371" when minion?.HasDivineShield == true => -8,
                        "GVG_010" when friendly && minion != null => 3.5 + (minion.CanAttack ? 1.5 : 0),
                        "PART_007" when friendly && minion != null => minion.CanAttack ? 2.8 : 1.1,
                        "PART_001" when friendly && minion != null => 1.1 + (minion.HasTaunt ||
                            enemy.Any(attacker => attacker.AttackDamage == minion.Health) ? 1.4 : 0),
                        "GVG_010" or "PART_001" or "PART_007" => -8,
                        "GVG_011" when minion != null => friendly ? -Math.Min(2, minion.AttackDamage) :
                            Math.Min(2, minion.AttackDamage),
                        "GVG_015" when !danger && minion != null && !friendly => -.6 * Math.Max(0, damage - minion.Health),
                        "GVG_045" when minion != null && !friendly && !minion.HasDivineShield && !minion.IsImmune =>
                            Math.Min(damage, own.BoardZone.FreeSpace),
                        "NAX11_04" or "CS2_087" or "CS2_009" or "CS2_092" or "CS2_188" or "EX1_019" or "EX1_046" or "CS2_004" or "EX1_316" or "EX1_371" or "CS2_073" or "CS2_039" or "EX1_587" =>
                            minion != null && friendly ? 2 + (minion[GameTag.EXHAUSTED] != 0 ? 0 : 1.3) : -8,
                        "EX1_538" => Math.Min(enemy.Length, 7 - board.Length) * (plan == CampaignDeckPlan.FaceHunter ? 1.55 : 1.3)
                            + (board.Any(card => card.Card.Id == "CS2_237") ? 2 : 0),
                        "CS2_237" => hand.Any(card => card.Id != source.Id && card.Card.IsRace(Race.BEAST) &&
                            card.Cost + source.Cost <= own.RemainingMana) ? 3.1 : -.5,
                        "DS1_070" => minion != null && friendly ? 2.8 : 0,
                        "EX1_594" or "EX1_294" or "EX1_289" or "EX1_287" or "EX1_610" or "EX1_611" or "EX1_533" or "EX1_554" or "EX1_130" => 2.45,
                        "EX1_116" => enemy.Any(card => card.HasTaunt && !card.HasStealth) ? -7 :
                            6 + readyAttack >= theirLife ? 120 :
                            plan is CampaignDeckPlan.Miracle or CampaignDeckPlan.Handlock or CampaignDeckPlan.Backspace
                                ? !danger && theirLife > (hand.Any(card => card.Card.Id == "EX1_144" &&
                                    card.Cost + source.Cost * 2 - 2 <= own.RemainingMana) ? 12 : 7) ? -7 : 4 : -.5,
                        "EX1_564" when minion != null && friendly && minion.Card.Id == "EX1_116" &&
                            6 + readyAttack >= theirLife && !enemy.Any(card => card.HasTaunt && !card.HasStealth) => 110,
                        "EX1_248" => board.Length <= 5 ? danger ? 5.6 : 4.5 : -2,
                        "CS2_027" => danger ? 3.2 : enemy.Length == 0 ? -.5 : 1.4,
                        "NEW1_031" => board.Length < 7 ? 5.05 : -3,
                        "EX1_591" when hand.Any(card => card.Card.Id == "EX1_621") =>
                            Clear(board, enemy, 4, true) + (danger ? 1 : 0),
                        "CS2_236" => friendly && minion != null ? minion.Health * .65 + (minion.HasTaunt ? 1 : 0) : -7,
                        "EX1_590" => (enemy.Count(card => card.HasDivineShield) + board.Count(card => card.HasDivineShield) * .65) * 2.0 - .35,
                        "EX1_310" => hand.Length <= 2 ? 1.8 : -Math.Min(3, hand.Length - 1),
                        "EX1_308" => hand.Length >= 5 && damage < theirLife ? -1.7 : 0,
                        "EX1_302" => minion != null && !friendly && damage >= minion.Health && !minion.HasDivineShield ? 2 : -2,
                        "EX1_603" => minion != null && friendly && minion.Health > 1 ? 2.4 : 0,
                        "CS2_084" => minion != null && !friendly && minion.Health > 1 && (readyAttack > 0 || board.Length > 0 || own.Hero.Weapon != null)
                            ? minion.Health * .46 + .25 : -4,
                        "CS2_074" => own.Hero.Weapon != null ? Math.Min(4, own.Hero.Weapon.Durability * 1.4) : -8,
                        "GVG_022" => (own.Hero.Weapon == null ? 0 : 1.8 * Math.Min(3, own.Hero.Weapon.Durability)
                            + (own.Hero.CanAttack ? 2 : 0)) +
                            (own.IsComboActive && board.Length > 0 ? 2.5 : 0),
                        "GVG_060" => 2 * board.Count(SelfCondition.IsSilverHandRecruit.Eval),
                        "GVG_061" => 1.3 * Math.Min(3, own.BoardZone.FreeSpace) +
                            (own.Hero.Weapon == null ? 1 : -.7 * own.Hero.Weapon.AttackDamage * own.Hero.Weapon.Durability) +
                            (own.BoardZone.FreeSpace >= 2 && CanFollowWith("GVG_060", source.Cost) ? 3 : 0),
                        "CS2_233" => own.Hero.Weapon != null
                            ? Clear(board, enemy, own.Hero.Weapon.AttackDamage + spellPower, false) + own.Hero.Weapon.AttackDamage * face -
                                own.Hero.Weapon.Durability * 1.3 + (theirLife <= own.Hero.Weapon.AttackDamage + spellPower ? 120 : 0)
                            : -8,
                        "EX1_303" => friendly && minion != null ? Clear(board, enemy, minion.AttackDamage + spellPower, false) - Worth(minion) : -8,
                        "EX1_617" => enemy.Length > 0 ? enemy.Average(Worth) * .95 - 1.4 : -8,
                        "EX1_384" or "EX1_277" => enemy.Length == 0 ? (id == "EX1_384" ? 8 : 3) * face : 1.85,
                        "EX1_066" or "EX1_558" => own.Opponent.Hero.Weapon != null ? 4 : -.45,
                        "CS2_005" or "CS2_105" => own.Hero.NumAttacksThisTurn == 0 ? 2.2 + (danger ? .6 : 0) : -6,
                        "CS2_045" => friendly && (target == own.Hero ? own.Hero.NumAttacksThisTurn == 0 : minion?[GameTag.EXHAUSTED] == 0)
                            ? 2.3 + .25 * face : -6,
                        "CS2_046" => 2 + own.BoardZone.CountInteractable(card => card[GameTag.EXHAUSTED] == 0) * 1.5
                            - (board.Length < 2 ? 6 : 0),
                        "EX1_382" when minion != null && !friendly => Math.Max(0, minion.AttackDamage - 1) * .85,
                        "EX1_564" when minion != null => Worth(minion) - 2.3,

                        "CS2_114" => enemy.Length >= 2 ? 2.5 : -6,
                        "EX1_154" when minion != null && !friendly => task.ChooseOne == 2 ? Hit(minion, 1 + spellPower) + 1.1 :
                            Hit(minion, 3 + spellPower),
                        "EX1_165" => task.ChooseOne == 2 ? 3.4 + (danger ? 2 : .5) : 3.8 + (theirLife <= 6 ? 5 : 0),
                        "EX1_160" => task.ChooseOne == 1 ? board.Length * 1.7 - 1 : 3.45,
                        "NEW1_008" => task.ChooseOne == 2 && friendly ? Healing(target, 5, danger) : Draw(own, hand.Length, 2),
                        "NAX1_04" => 2.4,
                        "EX1_283" when target != null => friendly ? -2 : target.IsFrozen ? 0 :
                            1 + .6 * (minion?.AttackDamage ?? own.Opponent.Hero.Weapon?.AttackDamage ?? 0),
                        "NAX3_02" => enemy.Length == 0 ? -1 : enemy.Average(Worth) * .55,
                        "NAX6_02" => source.Card[GameTag.TAG_SCRIPT_DATA_NUM_1] * face,
                        "NAX8_02" or "NAX9_06" => Draw(own, hand.Length, source.Card[GameTag.TAG_SCRIPT_DATA_NUM_1]),
                        "NAX1_05" or "NAX4_05" or "NAX6_03" or "NAX6_04" or "NAX11_02" or "NAX12_02" =>
                            BoardSwing(view.Value, own, task),
                        _ when source.Card.Type == CardType.SPELL && !task.HasTarget && source.Card.Power?.PowerTask != null &&
                            damage == 0 && source.Cost > 0 && id is not ("EX1_570" or "EX1_607" or "EX1_303") => 1.45,
                        _ => 0
                    };
                    if (source.Card.Combo && own.NumCardsPlayedThisTurn == 0 && hand.Any(card => card.Id != source.Id &&
                        card.Cost + source.Cost <= own.RemainingMana))
                        score -= id == "CS2_072" ? 0 : 1.65;
                    if (plan == CampaignDeckPlan.Miracle && source.Card.Type == CardType.SPELL &&
                        board.Any(card => card.Card.Id == "EX1_095") && own.DeckZone.Count > 0 && hand.Length <= 8)
                        score += 2.4;
                    score -= source.Cost * .12 + (strategy?.HoldingCost(task, own, danger) ?? 0);
                }
                else score = task.PlayerTaskType == PlayerTaskType.END_TURN ? 0 : -1000;

                if (pyromancer && task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Type == CardType.SPELL)
                    score += PyromancerSwing(view.Value, withoutPyromancers.Value, own.Id, task);
                scored.Add((task, score));
            }
            var ordered = scored.OrderByDescending(item => item.Score).Select(item => item.Task).ToArray();
            var safe = ordered.Where(SafeTarget);
            return (danger && own.Choice == null ? CampaignTactics.FindDefense(view.Value, own.Id, safe) : null)
                ?? (pendingClear ? ChooseBeforeDoomsayer(view.Value, own.Id, safe) : null)
                ?? safe.FirstOrDefault() ?? ordered[0];

            bool SafeTarget(PlayerTask task) => task.Target != own.Hero ||
                !CampaignTactics.HarmsOwnHero(view.Value, own, task);

            bool CanFollowWith(string cardId, int setupCost) => legal.Any(option =>
                option.PlayerTaskType == PlayerTaskType.PLAY_CARD && option.Source.Card.Id == cardId &&
                setupCost + option.Source.Cost <= own.RemainingMana);
        }

        private static PlayerTask Finish(Controller own, IReadOnlyList<PlayerTask> legal, IPlayable[] hand,
            int needed, int spellPower)
        {
            var burn = hand.Where(card => CanBurn(card.Card.Id) && card.Cost <= own.RemainingMana).ToArray();
            var hero = own.Opponent.Hero;
            if (burn.Sum(card => card.Card.Id switch
                {
                    "CS2_031" or "EX1_124" => 4 + spellPower,
                    _ => DirectDamage(card.Card.Id, own, hero, spellPower)
                }) < needed) return null;
            var visited = new HashSet<(int Used, int Next, int Life, bool Frozen, bool Combo)>();
            foreach (var task in legal)
            {
                if (task.PlayerTaskType != PlayerTaskType.PLAY_CARD ||
                    !(task.Target == hero || !task.HasTarget && HitsHero(task.Source.Card.Id))) continue;
                var source = task.Source;
                int index = Array.FindIndex(burn, card => card.Id == source.Id);
                if (index < 0 || source.Card.Id == "CS2_031" && !hero.IsFrozen) continue;
                if (Search(needed, own.RemainingMana, 0, hero.IsFrozen, own.NumCardsPlayedThisTurn > 0, index))
                    return task;
            }
            return null;

            bool Search(int life, int mana, int used, bool frozen, bool combo, int index)
            {
                var card = burn[index];
                string id = card.Card.Id;
                if ((used & (1 << index)) != 0 || card.Cost > mana || id == "CS2_031" && !frozen ||
                    !visited.Add((used, index, life, frozen, combo))) return false;
                int damage = id == "CS2_031" ? 4 + spellPower : id == "EX1_124" && combo
                    ? 4 + spellPower : DirectDamage(id, own, hero, spellPower);
                if (damage >= life) return true;
                if (id == "EX1_308") return false;
                for (int next = 0; next < burn.Length; next++)
                    if (Search(life - damage, mana - card.Cost, used | (1 << index), frozen || id == "CS2_024", true, next))
                        return true;
                return false;
            }
        }

        private static bool HitsHero(string id) => id is "CS2_075" or "DS1_233";

        internal static bool CanBurn(string id) => HitsHero(id) ||
            id is "CS2_029" or "CS2_024" or "EX1_279" or "CS2_031" or "EX1_124" or "EX1_308" or
                "DS1_185" or "EX1_539" or "CS2_012" or "EX1_238" or "EX1_241" or "CS1_130" or
                "EX1_624" or "CS2_094" or "EX1_278" or "GVG_015" or "GVG_038";

        private static bool IsAttack(PlayerTask task) =>
            task.PlayerTaskType is PlayerTaskType.HERO_ATTACK or PlayerTaskType.MINION_ATTACK;

        private static double Worth(Minion card) => .63 * card.AttackDamage + .34 * card.Health +
            (card.HasDivineShield ? .9 : 0) + (card.HasTaunt ? .55 : 0) + .7;

        // Resolve symmetric clears and deathrattles on the visible board before spending the mana.
        private static double BoardSwing(Game view, Controller own, PlayerTask task)
        {
            var result = CampaignTactics.Apply(view, own.Id, task);
            if (result == null) return -1;
            var after = result.ControllerById(own.Id);
            return Value(after) - Value(own) - (Value(after.Opponent) - Value(own.Opponent));

            static double Value(Controller side)
            {
                var board = side.BoardZone.Interactable;
                // A Spore exposes every surviving opposing minion to its +8 Attack deathrattle.
                int spores = board.Count(card => card.Card.Id == "NAX6_03t" && !card.IsSilenced);
                return board.Sum(Worth) + .5 * (side.Hero.Health + side.Hero.Armor)
                    - spores * (1 + 4 * side.Opponent.BoardZone.CountInteractable());
            }
        }

        private static double Hit(Minion target, int damage) => target.HasDivineShield ? .8 :
            damage >= target.Health ? Worth(target) + .6 : damage * .46;

        private static double Clear(Minion[] board, Minion[] enemy, int damage, bool hitsOwn) =>
            enemy.Sum(card => Hit(card, damage)) - (hitsOwn ? board.Sum(card => Hit(card, damage)) : 0) - 2.4;

        private static double WeaponValue(IPlayable source, Controller own, bool enemyHasBoard)
        {
            var current = own.Hero.Weapon;
            return source.Card.ATK * .65 + source.Card[GameTag.DURABILITY] * .9 + (enemyHasBoard ? 1 : .3)
                - (current == null ? 0 : current.Durability * current.AttackDamage * .72 + .7);
        }

        private static double Healing(ICharacter target, int amount, bool danger) =>
            target == null ? 0 : Math.Min(target.Damage, amount) * (target is Hero ? danger ? .86 : .38 : .9);

        private static double Draw(Controller own, int cards, int amount)
        {
            int useful = Math.Min(amount, Math.Min(own.DeckZone.Count, 10 - cards));
            return useful * (cards < 4 ? 2 : 1.15) - (amount - useful) * 3 - .5;
        }

        private static double Tap(CampaignDeckPlan plan, Controller own, int cards, bool danger)
        {
            if (danger || own.Hero.Health <= 5 || cards >= 9 || own.DeckZone.Count == 0) return -5;
            if (plan == CampaignDeckPlan.Handlock)
                return own.BaseMana <= 3 ? 4.2 : own.Hero.Health >= 15 && cards <= 7 ? 2.6 : .3;
            return cards <= 4 ? 2.3 : cards < 7 ? .8 : -.5;
        }

        private static double Roar(Controller own, int readyAttack, int theirLife)
        {
            if (own.Opponent.BoardZone.AnyInteractable(card => card.HasTaunt && !card.HasStealth)) return -2.2;
            int attackers = own.BoardZone.CountInteractable(card => card[GameTag.EXHAUSTED] == 0 && !card.CantAttack && !card.IsFrozen);
            int damage = readyAttack + (attackers + (own.Hero.NumAttacksThisTurn > 0 || own.Hero.IsFrozen ? 0 : 1)) * 2;
            if (damage >= theirLife) return 140;
            return attackers >= 3 && theirLife - damage <= 5 ? 4.5 : -3;
        }

        private static double AuraPlacement(PlayerTask task, Minion[] board)
        {
            if (!(task is PlayCardTask play)) return 0;
            int left = play.ZonePosition;
            return Neighbor(left - 1) + Neighbor(left) - 1.2;
            double Neighbor(int index) => index >= 0 && index < board.Length ? board[index][GameTag.EXHAUSTED] != 0 ? .7 : 1.55 : 0;
        }

        private static double TauntPlacement(PlayerTask task, Minion[] board, bool danger)
        {
            if (!(task is PlayCardTask play)) return 0;
            int left = play.ZonePosition;
            return Neighbor(left - 1) + Neighbor(left) - 1.1;
            double Neighbor(int index) => index >= 0 && index < board.Length && !board[index].HasTaunt
                ? board[index].Health * (danger ? .65 : .33) : 0;
        }

        internal static int DirectDamage(string id, Controller own, ICharacter target, int spellPower)
        {
            int damage = id switch
            {
                "CS2_029" => 6, "CS2_024" => 3, "EX1_279" => 10,
                "CS2_031" => target?.IsFrozen == true ? 4 : 0,
                "CS2_072" => 2, "CS2_075" => 3, "EX1_124" => own.NumCardsPlayedThisTurn > 0 ? 4 : 2,
                "EX1_302" => 1, "EX1_308" => 4, "EX1_278" => 1, "EX1_320" => 2,
                "NAX7_03" => 3,
                // Use the guaranteed damage when a GvG spell rolls its amount.
                "GVG_015" or "GVG_038" or "GVG_073" => 3, "GVG_045" => 2,
                "DS1_185" => 2, "EX1_539" => own.BoardZone.AnyInteractable(card => card.Card.IsRace(Race.BEAST)) ? 5 : 3,
                "CS2_012" or "CS2_057" => 4, "EX1_238" => 3, "EX1_241" => 5, "EX1_245" => 1,
                "CS1_130" => 2, "EX1_624" => 5, "EX1_410" => own.Hero.Armor,
                "CS2_061" or "EX1_391" => 2, "CS2_189" or "EX1_603" => 1,
                "CS2_094" or "CS2_042" => 3, "CS2_037" => 1,
                "CS2_034" => 1, "DS1h_292" => 2, "DS1_233" => 5,
                "EX1_134" when own.NumCardsPlayedThisTurn > 0 => 2,
                _ => 0
            };
            return damage <= 0 ? 0 : id is "NAX7_03" or "CS2_034" or "DS1h_292" or "CS2_189" or "EX1_603" or "EX1_134" or "CS2_042" or "EX1_410"
                ? damage : damage + spellPower;
        }
    }
}
