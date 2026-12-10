using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class BlackrockCardsProof
{
    internal static void VerifyPreview()
    {
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        int Resolve(string id, CardType _)
        {
            if (!ids.TryGetValue(id, out int asset)) ids.Add(id, asset = ids.Count + 1);
            return asset;
        }
        var eras = CampaignEraCatalog.Installed;
        var brm = CampaignRules.Load(eras.Find("blackrock-mountain"), Resolve);
        var gvg = CampaignRules.Load(eras.Find("goblins-vs-gnomes"), Resolve);
        foreach (var pack in brm.PackOffers)
            Check(pack.Pool.SequenceEqual(gvg.PackOffers.Single(p => p.Id == pack.Id).Pool));
        Check(brm.PackOffers.Count == 2);
        foreach (var card in brm.Cards.All.Where(c => c.Set == CardSet.BRM && c.Collectible))
            Check(!brm.TryGetCraftCost(card.Id, out _));
        var patron = brm.MetaDecks.Single(d => d.Id == "brm-patron-warrior");
        Check(patron.HeroId == "HERO_01" && patron.Cards.Values.Sum() == 30 && patron.Cards["BRM_019"] == 2 &&
            patron.Cards["EX1_084"] == 2 && patron.Cards["BRM_028"] == 1 && patron.Cards["FP1_021"] == 2);
        Run(brm.Cards);
        BlackrockProgressProof.Run(gvg, brm);
    }

    internal static void Run(CampaignCardCatalog cards)
    {
        var checkedIds = new HashSet<string>();
        var failures = new List<string>();
        void Case(string id, Action<Table> play)
        {
            var f = new Table(cards);
            try { play(f); }
            catch (Exception ex) { failures.Add(id + ": " + ex); }
            if (!checkedIds.Add(id)) throw new InvalidOperationException("Duplicate proof " + id);
        }

        Case("BRM_001", f =>
        {
            var vigil = f.Hand("BRM_001");
            f.Kill(f.Summon("CS2_182"));
            f.Kill(f.Summon("CS2_182", enemy: true));
            Check(vigil.Cost == 3);
            int deck = f.Player.DeckZone.Count;
            f.Play(vigil);
            Check(f.Player.DeckZone.Count == deck - 2 && f.Player.HandZone.Count == 2);
        });
        Case("BRM_002", f =>
        {
            f.Play("BRM_002");
            f.Play("GAME_005");
            Check(f.Enemy.Hero.Damage == 2);
        });
        Case("BRM_003", f =>
        {
            var breath = f.Hand("BRM_003");
            f.Kill(f.Summon("CS2_182"));
            Check(breath.Cost == 4);
            f.Play(breath, f.Enemy.Hero);
            Check(f.Enemy.Hero.Damage == 4);
        });
        Case("BRM_004", f =>
        {
            var first = (Minion)f.Play("BRM_004");
            f.Hand("BRM_025");
            Check(first.Health == 1 && ((Minion)f.Play("BRM_004")).Health == 3);
        });
        Case("BRM_005", f =>
        {
            var demon = f.Summon("BRM_006t");
            var ally = f.Summon("CS2_182");
            var enemy = f.Summon("CS2_182", enemy: true);
            f.Play("BRM_005");
            Check(demon.Damage == 0 && ally.Damage == 2 && enemy.Damage == 2);
        });
        Case("BRM_006", f =>
        {
            var boss = f.Play("BRM_006");
            f.Play("CS2_008", boss);
            Check(f.Player.BoardZone.Last().Card.Id == "BRM_006t" && f.Player.BoardZone.Last().Health == 1);
        });
        Case("BRM_007", f =>
        {
            var victim = f.Summon("CS2_179", enemy: true);
            f.Play("BRM_007", victim);
            Check(f.Player.DeckZone.Count(c => c.Card == victim.Card) == 3 && victim.Controller == f.Enemy);
        });
        Case("BRM_008", f =>
        {
            var fresh = f.Summon("CS2_182", enemy: true);
            var hurt = f.Summon("CS2_182", enemy: true);
            hurt.Damage = 1;
            f.Play("BRM_008");
            Check(fresh.Damage == 2 && hurt.Damage == 1);
        });
        Case("BRM_009", f =>
        {
            var tree = f.Hand("BRM_009");
            f.Kill(f.Summon("CS2_182", enemy: true));
            Check(tree.Cost == 8 && tree.Card.Taunt);
            f.Play(tree);
        });
        Case("BRM_010", f =>
        {
            f.Play(f.Hand("BRM_010"), choice: 1);
            var cat = f.Player.BoardZone.Single();
            Check(cat.Card.Id == "BRM_010t" && cat.AttackDamage == 5 && cat.Health == 2);
            f.Play(f.Hand("BRM_010"), choice: 2);
            var forms = f.Player.BoardZone.ToArray();
            var hawk = forms.Single(m => m != cat);
            Check(hawk.Card.Id == "BRM_010t2" && hawk.AttackDamage == 2 && hawk.Health == 5);
            Check(forms.All(m => m.IsRace(Race.BEAST) && !m.IsRace(Race.ELEMENTAL)));
        });
        Case("BRM_011", f =>
        {
            f.Player[GameTag.OVERLOAD_LOCKED] = 2;
            f.Player[GameTag.OVERLOAD_OWED] = 1;
            f.Play("BRM_011", f.Enemy.Hero);
            Check(f.Enemy.Hero.Damage == 2 && f.Player[GameTag.OVERLOAD_LOCKED] == 0 && f.Player[GameTag.OVERLOAD_OWED] == 0);
        });
        Case("BRM_012", f =>
        {
            var destroyer = (Minion)f.Play("BRM_012");
            Check(destroyer.AttackDamage is >= 4 and <= 7 && !destroyer.IsRace(Race.ELEMENTAL) && f.Player[GameTag.OVERLOAD_OWED] == 1);
        });
        Case("BRM_013", f =>
        {
            f.Play("BRM_013", f.Enemy.Hero);
            Check(f.Player.HandZone.Count == 1 && f.Enemy.Hero.Damage == 3);
            f.Play("BRM_013", f.Enemy.Hero);
            Check(f.Player.HandZone.Count == 1 && f.Enemy.Hero.Damage == 6);
        });
        Case("BRM_014", f =>
        {
            var rager = (Minion)f.Play("BRM_014");
            Check(rager.AttackDamage == 7 && rager.Health == 7);
        });
        Case("BRM_015", f =>
        {
            var victim = f.Summon("CS2_182", enemy: true);
            f.Player.Hero.Damage = 17;
            f.Play("BRM_015");
            f.Player.Hero.Damage = 18;
            f.Play("BRM_015");
            Check(victim.Damage == 4);
        });
        Case("BRM_016", f =>
        {
            var flinger = (Minion)f.Play("BRM_016");
            Check(flinger.Health == 5);
            f.Play("CS2_008", flinger);
            Check(f.Enemy.Hero.Damage == 2);
        });
        Case("BRM_017", f =>
        {
            f.Play("BRM_017");
            Check(f.Player.BoardZone.IsEmpty);
            var dead = f.Summon("CS2_182");
            f.Kill(dead);
            f.Play("BRM_017");
            Check(f.Player.BoardZone.Single().Card == dead.Card && f.Player.BoardZone.Single().Id != dead.Id);
        });
        Case("BRM_018", f =>
        {
            var first = f.Hand("BRM_024");
            var second = f.Hand("BRM_024");
            f.Kill((Minion)f.Play("BRM_018"));
            Check(first.Cost == 4 && second.Cost == 4);
            f.Play(first);
            Check(second.Cost == 6);
        });
        Case("BRM_019", f =>
        {
            f.Play("EX1_084");
            var original = (Minion)f.Play("BRM_019");
            f.Play("EX1_400");
            Check(f.Player.UsedMana == 9 && original.Damage == 1);
            var fresh = f.Player.BoardZone.Single(m => m.Card == original.Card && m != original);
            Check(fresh.Damage == 0 && fresh.HasCharge);
            var attack = f.Player.Options().OfType<MinionAttackTask>().Single(t => t.Source == fresh && t.Target == f.Enemy.Hero);
            Check(f.Game.Process(attack) && f.Enemy.Hero.Damage == 3);
            f.Play("DS1_185", original);
            Check(f.Player.BoardZone.Count(m => m.Card == original.Card) == 1);
        });
        Case("BRM_020", f =>
        {
            var sorcerer = (Minion)f.Play("BRM_020");
            f.Play("CS2_008", sorcerer);
            Check(sorcerer.AttackDamage == 4 && sorcerer.Health == 5 && sorcerer.Damage == 1);
        });
        Case("BRM_022", f =>
        {
            var egg = f.Play("BRM_022");
            f.Play("CS2_008", egg);
            var whelp = f.Player.BoardZone.Last();
            Check(whelp.Card.Id == "BRM_022t" && whelp.AttackDamage == 2 && whelp.Health == 1 && whelp.IsRace(Race.DRAGON));
        });
        Case("BRM_024", f =>
        {
            f.Enemy.Hero.Damage = 15;
            var crusher = (Minion)f.Play("BRM_024");
            Check(crusher.AttackDamage == 9 && crusher.Health == 9);
        });
        Case("BRM_025", f =>
        {
            var drake = f.Hand("BRM_025");
            f.Kill(f.Summon("CS2_182"));
            Check(drake.Cost == 5);
            f.Play(drake);
        });
        Case("BRM_026", f =>
        {
            f.Play("BRM_026");
            var one = f.Enemy.BoardZone.Single().Card;
            Check(one.Cost == 1 && one.Collectible && one == cards.FromId(one.Id));
        });
        Case("BRM_027", f =>
        {
            var majordomo = (Minion)f.Play("BRM_027");
            f.Kill(majordomo);
            Check(f.Player.Hero.Health == 8 && f.Player.Hero.Card.Id == "BRM_027h");
            f.Player.UsedMana = 0;
            Check(f.Game.Process(HeroPowerTask.Any(f.Player)) && f.Enemy.Hero.Damage == 8);
            cards.FromId("BRM_027pH").Power.PowerTask.Process(f.Game, f.Player, f.Player.Hero.HeroPower, null);
            f.Game.ProcessTasks();
            Check(f.Enemy.Hero.Damage == 24);
        });
        Case("BRM_028", f =>
        {
            var emperor = (Minion)f.Play("BRM_028");
            var patron = f.Hand("BRM_019");
            Check(emperor.Card.Cost == 6 && emperor.Health == 5 && emperor.AttackDamage == 5);
            Check(f.Game.Process(EndTurnTask.Any(f.Player)) && patron.Cost == 4);
        });
        Case("BRM_029", f =>
        {
            f.Hand("BRM_024");
            var legend = f.Summon("BRM_028", enemy: true);
            f.Play("BRM_029", legend);
            Check(legend.Zone == f.Enemy.GraveyardZone);
        });
        Case("BRM_030", f =>
        {
            f.Play("BRM_030");
            Check(f.Player.HandZone.Count == 2 && f.Player.HandZone.All(e => e.Card.Type == CardType.SPELL && e.Card.Class == CardClass.MAGE));
            f.Kill(f.Summon("BRM_027", enemy: true));
            f.Player.UsedMana = 0;
            f.Play("BRM_030");
            Check(f.Player.HandZone.Count(e => e.Card.Id == "BRM_030t") == 2);
            f.Player.UsedMana = 0;
            f.Play(f.Player.HandZone.First(e => e.Card.Id == "BRM_030t"), f.Enemy.Hero);
            Check(f.Enemy.Hero.Health == 4);
        });
        Case("BRM_031", f =>
        {
            f.Play("BRM_031");
            f.Player.UsedMana = 0;
            f.Play("CS2_023");
            Check(f.Player.HandZone.Count == 4 && f.Player.HandZone.All(e => e.Card.Id == "CS2_182"));
        });
        Case("BRM_033", f =>
        {
            f.Hand("BRM_024");
            var tech = (Minion)f.Play("BRM_033");
            Check(tech.AttackDamage == 3 && tech.Health == 5);
        });
        Case("BRM_034", f =>
        {
            f.Hand("BRM_024");
            f.Play("BRM_034", f.Enemy.Hero);
            Check(f.Enemy.Hero.Damage == 3);
        });

        if (failures.Count != 0) throw new Exception(string.Join(Environment.NewLine, failures));
        var collectible = cards.All.Where(c => c.Set == CardSet.BRM && c.Collectible).ToArray();
        Check(checkedIds.Count == 31 && checkedIds.SetEquals(collectible.Select(c => c.Id)) && collectible.All(c => c.Implemented));
        var undertaker = new Table(cards);
        var minion = (Minion)undertaker.Play("FP1_028");
        undertaker.Play("EX1_096");
        Check(minion.AttackDamage == 2 && minion.Health == 2);
        Console.WriteLine("Passed 31 Blackrock Mountain collectible scenarios at build 8311, original Warsong/Patron/Whirlwind attack and Undertaker revision.");
    }

    private static void Check(bool success, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(success))] string assertion = "")
    {
        if (!success) throw new InvalidOperationException(assertion);
    }

    private sealed class Table
    {
        internal readonly Game Game;
        internal Controller Player => Game.Player1;
        internal Controller Enemy => Game.Player2;
        internal Table(CampaignCardCatalog cards)
        {
            var deck = Enumerable.Repeat(cards.FromId("CS2_182"), 20).ToList();
            Game = new Game(new GameConfig
            {
                CampaignCards = cards, Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.MAGE,
                Player1Deck = deck, Player2Deck = deck.ToList(), StartPlayer = 1, RandomSeed = 17, Shuffle = false,
                SkipMulligan = true, History = true
            });
            Game.StartGame();
            foreach (var card in Player.HandZone.ToArray()) Player.SetasideZone.Add(Player.HandZone.Remove(card));
            Player.BaseMana = 10;
        }
        internal IPlayable Hand(string id) => Entity.FromCard(Player, Game.CardById(id), zone: Player.HandZone);
        internal Minion Summon(string id, bool enemy = false)
        {
            var owner = enemy ? Enemy : Player;
            return (Minion)Entity.FromCard(owner, Game.CardById(id), zone: owner.BoardZone);
        }
        internal void Kill(Minion minion)
        {
            minion.Destroy();
            Game.DeathProcessingAndAuraUpdate();
        }
        internal IPlayable Play(string id, IPlayable target = null) => Play(Hand(id), target);
        internal IPlayable Play(IPlayable source, IPlayable target = null, int choice = 0)
        {
            var action = Player.Options().OfType<PlayCardTask>()
                .FirstOrDefault(t => t.Source == source && t.Target == target && (choice == 0 || t.ChooseOne == choice));
            if (action == null || !Game.Process(action)) throw new InvalidOperationException("No legal play for " + source.Card.Id);
            return source;
        }
    }
}
