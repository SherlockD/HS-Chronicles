using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Campaigns
{
    internal sealed class CampaignDeckStrategy
    {
        internal enum Window { Board, Pressure, Removal, Ramp, Weapon, Finish, Heal, Guard }
        private enum Style { Tempo, Aggro, Board, Control, Combo }

        private readonly HashSet<string> _keeps;
        private readonly Style _style;
        internal string Setup { get; }
        internal string FollowUp { get; }
        internal Window SequenceWindow { get; }

        private CampaignDeckStrategy(string[] keeps, string[] sequence, Window window, Style style)
        {
            _keeps = new HashSet<string>(keeps, StringComparer.Ordinal);
            Setup = sequence[0];
            FollowUp = sequence[1];
            SequenceWindow = window;
            _style = style;
        }

        internal static CampaignDeckStrategy Load(XElement row, CampaignDeckPlan plan, IReadOnlyList<Card> cards)
        {
            var keeps = ReadIds("keepCards");
            var sequence = ReadIds("sequence");
            if (keeps.Length < 2 || sequence.Length != 2)
                throw new InvalidOperationException("The deck strategy needs opening keeps and a two-card sequence.");
            var window = Parse<Window>(CampaignRules.Required(row, "window"));
            string configuredStyle = (string)row.Attribute("style");
            var style = configuredStyle != null ? Parse<Style>(configuredStyle) : plan switch
            {
                CampaignDeckPlan.FaceHunter or CampaignDeckPlan.Backspace or CampaignDeckPlan.Shockadin => Style.Aggro,
                CampaignDeckPlan.Zoo or CampaignDeckPlan.Murloc or CampaignDeckPlan.BeastHunter => Style.Board,
                CampaignDeckPlan.Paladin or CampaignDeckPlan.Priest or CampaignDeckPlan.Handlock => Style.Control,
                CampaignDeckPlan.Freeze or CampaignDeckPlan.Miracle or CampaignDeckPlan.Token => Style.Combo,
                _ => Style.Tempo
            };
            return new CampaignDeckStrategy(keeps, sequence, window, style);

            string[] ReadIds(string attribute)
            {
                var ids = CampaignRules.Required(row, attribute).Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (ids.Distinct(StringComparer.Ordinal).Count() != ids.Length ||
                    ids.Any(id => !cards.Any(card => card.Id == id)))
                    throw new InvalidOperationException("The deck strategy has duplicate or missing cards in " + attribute + ".");
                return ids;
            }

            static T Parse<T>(string value) where T : struct, Enum =>
                Enum.TryParse(value, out T parsed) && Enum.IsDefined(typeof(T), parsed) && parsed.ToString() == value
                    ? parsed : throw new InvalidOperationException("Invalid deck strategy value " + value + ".");
        }

        internal bool Keeps(string cardId) => _keeps.Contains(cardId);

        internal double FaceWeight => _style switch
        {
            Style.Aggro => 1.13, Style.Board => .70, Style.Control => .49, Style.Combo => .42, _ => .62
        };

        internal double TradeWeight => _style switch
        {
            Style.Aggro => .9, Style.Control => 1.18, Style.Board => 1.10, _ => 1
        };

        internal double HoldingCost(PlayerTask task, Controller own, bool danger) =>
            !danger && task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == FollowUp &&
            own.HandZone.Any(card => card.Card.Id == Setup) ? 1.35 : 0;

        internal PlayerTask ChooseSequence(Controller own, IReadOnlyList<PlayerTask> legal, bool danger)
        {
            if (danger) return null;
            var payoff = own.HandZone.FirstOrDefault(card => card.Card.Id == FollowUp);
            if (payoff == null || !InWindow(own)) return null;
            if (own.CardsPlayedThisTurn.Any(card => card.Id == Setup))
            {
                var followUps = BestPayoffs(legal);
                if (SequenceWindow != Window.Finish) return followUps.FirstOrDefault();
                var current = CampaignTactics.CreateView(own);
                return current == null ? null : followUps.FirstOrDefault(task => ConfirmsFinish(current, own.Id, task));
            }

            var setups = legal.Where(IsSetup)
                .OrderByDescending(task => TargetValue(task, own))
                .ThenByDescending(task => PlacementValue(task, own)).ToArray();
            if (setups.Length == 0 || SequenceWindow == Window.Ramp && payoff.Cost <= own.RemainingMana)
                return null;
            var view = CampaignTactics.CreateView(own);
            if (view == null) return null;
            foreach (var setup in setups.Take(8))
            {
                var prepared = CampaignTactics.Apply(view, own.Id, setup);
                if (prepared?.State == State.RUNNING && prepared.CurrentPlayer.Id == own.Id &&
                    prepared.CurrentPlayer.Choice == null && InWindow(prepared.CurrentPlayer) &&
                    BestPayoffs(prepared.CurrentPlayer.Options()).Any(task =>
                        SequenceWindow != Window.Finish || ConfirmsFinish(prepared, own.Id, task)))
                    return setup;
            }
            return null;
        }

        private bool InWindow(Controller own)
        {
            var enemy = own.Opponent;
            return SequenceWindow switch
            {
                Window.Board => own.BoardZone.AnyInteractable(),
                Window.Pressure => enemy.Hero.Health + enemy.Hero.Armor <= 20 ||
                    own.BoardZone.Interactable.Where(minion => minion.CanAttack).Sum(minion => minion.AttackDamage) >= 5,
                Window.Removal => enemy.BoardZone.CountInteractable() >= 2 ||
                    enemy.BoardZone.AnyInteractable(minion => minion.AttackDamage >= 5),
                Window.Heal => enemy.BoardZone.AnyInteractable() &&
                    own.BoardZone.AnyInteractable(minion => minion.Damage > 0),
                Window.Guard => own.HandZone.Count >= 5 ||
                    own.BoardZone.AnyInteractable(minion => minion.Card.Id == Setup && !minion.HasTaunt),
                Window.Weapon => !own.Hero.IsFrozen && (own.Hero.NumAttacksThisTurn == 0 || own.Hero.CanAttack) &&
                    (enemy.BoardZone.AnyInteractable() || enemy.Hero.Health + enemy.Hero.Armor <= 20),
                Window.Finish => !enemy.BoardZone.AnyInteractable(minion => minion.HasTaunt && !minion.HasStealth),
                _ => true
            };
        }

        private static bool ConfirmsFinish(Game position, int ownerId, PlayerTask payoff)
        {
            var ready = CampaignTactics.Apply(position, ownerId, payoff);
            if (ready == null) return false;
            var own = ready.ControllerById(ownerId);
            int budget = 16;
            return own.PlayState == PlayState.WON ||
                ready.State == State.RUNNING && CampaignTactics.CanFinishWithAttacks(ready, own, ref budget);
        }

        private bool IsSetup(PlayerTask task) =>
            task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == Setup;

        private IEnumerable<PlayerTask> BestPayoffs(IEnumerable<PlayerTask> legal) => legal
            .Where(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == FollowUp &&
                UsefulTarget(task))
            .OrderByDescending(task => TargetValue(task, task.Controller))
            .ThenByDescending(task => PlacementValue(task, task.Controller));

        private bool UsefulTarget(PlayerTask task) => !task.HasTarget || (SequenceWindow switch
        {
            Window.Board => task.Target?.Controller == task.Controller,
            Window.Pressure => task.Target == task.Controller.Opponent.Hero,
            Window.Removal or Window.Heal => task.Target is Minion minion && minion.Controller == task.Controller.Opponent,
            Window.Weapon => task.Target == task.Controller.Hero,
            _ => true
        });

        private int TargetValue(PlayerTask task, Controller own)
        {
            if (task.Target == null) return 0;
            if (SequenceWindow == Window.Pressure && task.Target == own.Opponent.Hero) return 12;
            if (SequenceWindow == Window.Weapon && task.Target == own.Hero) return 12;
            if (!(task.Target is Minion minion)) return -1;
            if (SequenceWindow == Window.Board)
                return minion.Controller == own ? (minion.CanAttack ? 12 : 0) + minion.AttackDamage + minion.Health : -1;
            if (minion.Controller != own.Opponent) return -1;
            int damage = CampaignPilot.DirectDamage(task.Source.Card.Id, own, minion, own.CurrentSpellPower);
            return minion.AttackDamage + minion.Health +
                (damage >= minion.Health && !minion.HasDivineShield ? 20 : 0);
        }

        private static int PlacementValue(PlayerTask task, Controller own)
        {
            if (!(task is PlayCardTask play) || play.ZonePosition < 0) return 0;
            var board = own.BoardZone.Interactable;
            return Adjacent(play.ZonePosition - 1) + Adjacent(play.ZonePosition);

            int Adjacent(int index) => index >= 0 && index < board.Length
                ? (board[index].CanAttack ? board[index].AttackDamage + 2 : 1)
                : 0;
        }
    }
}
