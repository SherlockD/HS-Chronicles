using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Campaigns
{
    internal static partial class CampaignBlackrockEncounter
    {
        private static bool IsBlackrock(Game game) => game.CampaignCards?.Id == "blackrock-mountain";

        internal static void Setup(Game game)
        {
            if (!IsBlackrock(game)) return;
            var boss = game.Player2;
            if (boss.Hero.Card.Id == "BRMA02_1H") boss.BaseMana = 3;
            if (boss.Hero.HeroPower.Card.Id is "BRMA08_2" or "BRMA08_2H")
            {
                game.Player1[GameTag.MAXRESOURCES] = 1;
                boss[GameTag.MAXRESOURCES] = boss.Hero.HeroPower.Card.Id == "BRMA08_2H" ? 2 : 1;
                boss.BaseMana = boss[GameTag.MAXRESOURCES];
            }
            boss.Hero.HeroPower.Power?.Aura?.Activate(boss.Hero.HeroPower);
        }

        // Reserve Sprint before the opening deal, including when both copies would otherwise be dealt.
        internal static void AfterShuffle(Game game)
        {
            if (!IsBlackrock(game) || game.Player2.Hero.Card.Id != "BRMA08_1H") return;
            var deck = game.Player2.DeckZone;
            var sprint = deck.FirstOrDefault(e => e.Card.Id == "CS2_077");
            if (sprint == null || deck.Count < 5) return;
            int fifth = deck.Count - 5;
            deck.Remove(sprint);
            deck.Add(sprint, fifth);
        }

        internal static void DetachGaze(HeroPower power)
        {
            if (power?.Card.Id is not ("BRMA08_2" or "BRMA08_2H") || !IsBlackrock(power.Game)) return;
            power.OngoingEffect?.Remove();
            power.Controller[GameTag.MAXRESOURCES] = Controller.MaxResources;
            power.Controller.Opponent[GameTag.MAXRESOURCES] = Controller.MaxResources;
        }

        internal static void TurnStart(Game game)
        {
            if (!IsBlackrock(game)) return;
            var boss = game.Player2;
            var hero = boss.Hero;
            if (game.CurrentPlayer == boss) return;

            var player = game.CurrentPlayer;
            if (game.Turn <= 2 && hero.Card.Id == "BRMA16_1")
                new AddCardTo(game.CardById("BRMA16_4"), EntityType.HAND, 3).Process(game, player, hero, null);

            int turn = (game.Turn + 1) / 2;
            if (turn >= 3 && (hero.Card.Id == "BRMA13_3" || turn == 3 && hero.Card.Id == "BRMA13_3H"))
            {
                var gift = Pick(game, new[] { "BRMA13_5", "BRMA13_6", "BRMA13_7", "BRMA13_8" });
                new AddCardTo(game.CardById(gift), EntityType.HAND).Process(game, player, hero, null);
            }
        }

        internal static void ResolvePhase(Game game)
        {
            if (!IsBlackrock(game) || game.State != State.RUNNING) return;
            var boss = game.Player2;
            var hero = boss.Hero;
            string suffix = hero.Card.Id.EndsWith("H", StringComparison.Ordinal) ? "H" : "";
            switch (hero.Card.Id)
            {
                case "BRMA06_1":
                case "BRMA06_1H":
                    if (hero.IsDead)
                    {
                        ReplaceBoss(boss, "BRMA06_3" + suffix);
                        boss.Hero.Armor = suffix.Length == 0 ? 8 : 30;
                    }
                    break;
                case "BRMA17_2":
                case "BRMA17_2H":
                    if (hero.Armor == 0 && !hero.IsDead && hero[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0)
                    {
                        ReplaceBoss(boss, "BRMA17_3" + suffix);
                        boss.Hero[GameTag.TAG_SCRIPT_DATA_NUM_1] = hero.Health;
                        new WeaponTask(game.CardById("BRMA17_9")).Process(game, boss, boss.Hero, null);
                    }
                    break;
                case "BRMA17_3":
                case "BRMA17_3H":
                    if (hero.IsDead)
                    {
                        hero.RemoveWeapon();
                        ReplaceBoss(boss, "BRMA17_2" + suffix);
                        boss.Hero.Damage = Math.Max(0, boss.Hero.BaseHealth - hero[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                        boss.Hero[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                        new DestroyTask(EntityType.OP_MINIONS).Process(game, boss, boss.Hero, null);
                    }
                    break;
            }
        }

        private static void ReplaceBoss(Controller boss, string id)
        {
            var previous = boss.Hero;
            previous.HeroPower.ActivatedTrigger?.Remove();
            previous.HeroPower.OngoingEffect?.Remove();
            boss.AddHeroAndPower(boss.Game.CardById(id));
            HeroSwapRules.ActivateHeroPowerTrigger(boss.Hero);
            HeroSwapRules.RebindAuras(boss, previous, boss.Hero);
        }

        internal static bool IntenseGaze(Game game) => game.Player2?.Hero?.HeroPower?.Card.Id is "BRMA08_2" or "BRMA08_2H"
            && IsBlackrock(game);

        private static bool IsMoira(Minion m) => m.Card.Id is ("BRMA03_3" or "BRMA03_3H") && !m.IsSilenced && !m.IsDead;

        internal static bool MoiraAllows(Minion source, Minion target) => source.Card.Id is not ("BRMA03_3" or "BRMA03_3H")
            || source.IsSilenced || target.HasTaunt || !IsBlackrock(source.Game);

        private static T Pick<T>(Game game, T[] choices)
        {
            game.OnRandomHappened(true);
            return choices.Choose(game.Random);
        }
    }
}
