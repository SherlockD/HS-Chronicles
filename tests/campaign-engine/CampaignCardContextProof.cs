using System.Runtime.Serialization;
using System.Text;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class CampaignCardContextProof
{
    internal static void VerifyInstalledClientTables()
    {
        const string catalogId = "classic-2014";
        const string hero = "HERO_08";
        Func<string, CardType, int> Table(int firstAsset)
        {
            var ids = new Dictionary<string, int>();
            return (id, _) =>
            {
                if (!ids.TryGetValue(id, out int asset)) ids.Add(id, asset = firstAsset + ids.Count);
                return asset;
            };
        }

        var client = Table(10000);
        var first = CampaignCardCatalog.Load(catalogId, client);
        var firstGame = Start(first, "CS2_182", 17);
        var second = CampaignCardCatalog.Load(catalogId, Table(20000));
        Check(first.FromId(hero).AssetId + 10000 == second.FromId(hero).AssetId, "each client resolves its own hero");
        Check(firstGame.CardByAssetId(first.FromId(hero).AssetId) == first.FromId(hero) &&
            firstGame.CardByAssetId(second.FromId(hero).AssetId) == null, "an existing match retains the first table");
        Check(CampaignCardCatalog.Load(catalogId, client) == first, "repeated loads on one client reuse its catalog");
        Reject<InvalidDataException>(() => CampaignCardCatalog.Load(catalogId), "client identity requires its own resolver");
        Reject<SerializationException>(() => Game.LoadSnapshot(firstGame.SaveSnapshot(), new GameConfig { CampaignCards = second }),
            "a snapshot rejects a different installed client table");
    }

    internal static void Run()
    {
        const string redirect = "\"ogre-redirection/1\"";
        const string source = "\"random-pool-includes-source/1\"";
        var first = Catalog("fixture-a", redirect + "," + source);
        var later = Catalog("fixture-b", redirect);
        var other = Catalog("fixture-c", source);
        bool observedRedirect = false;
        for (int seed = 0; seed < 12; seed++)
        {
            bool redirected = Attack(first, seed, includesSource: true);
            Check(Attack(later, seed, includesSource: false) == redirected, "two catalogs use identical redirect rolls");
            Check(!Attack(other, seed, includesSource: true), "without the rule the selected defender takes the hit");
            observedRedirect |= redirected;
        }
        Check(observedRedirect, "the versioned redirect rule changes an attack");
        Reject<InvalidDataException>(() => Catalog("fixture-bad", "\"ogre-redirection/2\""), "unknown match rule");
        Reject<InvalidDataException>(() => Catalog("fixture-bad", redirect + "," + redirect), "duplicate match rule");
        Reject<InvalidDataException>(() => Catalog("fixture-bad", "", """
            ,{"id":"invalid","dbf":6,"tags":[[202,4],[217,1],[218,1],[2,1]],"effect":"deathrattle-draw"}
            """), "deathrattle recipe with a conflicting battlecry");
        Reject<InvalidDataException>(() => Catalog("fixture-bad", "", """
            ,{"id":"invalid","dbf":6,"tags":[[202,4],[217,1]],"effect":"deathrattle-summon","entourage":["coin"]}
            """), "deathrattle summon with a spell dependency");
    }

    private static CampaignCardCatalog Catalog(string id, string rules, string extra = "")
    {
        using var data = new MemoryStream(Encoding.UTF8.GetBytes($$"""
            {"schemaVersion":1,"meta":"{{id}}","coin":"coin","matchRules":[{{rules}}],"cards":[
              {"id":"hero","dbf":1,"tags":[[202,3],[199,4],[45,30],[380,2]]},
              {"id":"power","dbf":2,"tags":[[202,10],[199,4],[48,2],[2,1]],"effect":"temporary-mana"},
              {"id":"coin","dbf":3,"tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
              {"id":"ogre","dbf":4,"tags":[[202,4],[199,12],[321,1],[183,3],[47,4],[45,4],[389,1]]},
              {"id":"guard","dbf":5,"tags":[[202,4],[199,12],[183,3],[47,1],[45,8],[190,1]]}
              {{extra}}
            ]}
            """));
        return CampaignCardCatalog.Read(id, data);
    }

    private static bool Attack(CampaignCardCatalog cards, int seed, bool includesSource)
    {
        var game = Start(cards, "ogre", seed);
        var player = game.Player1;
        var ogre = (Minion)Entity.FromCard(player, cards.FromId("ogre"), zone: player.BoardZone);
        var guard = (Minion)Entity.FromCard(player.Opponent, cards.FromId("guard"), zone: player.Opponent.BoardZone);
        var pool = Cards.RandomPool(game, PoolDestination.Summon, ogre);
        Check(pool.WithoutSource(pool.All, ogre).Contains(ogre.Card) == includesSource, "generation follows its own match rule");
        ogre.IsExhausted = false;
        Check(game.Process(MinionAttackTask.Any(player, ogre, guard)), "attack through the normal entry point");
        return player.Opponent.Hero.Damage == ogre.Card.ATK;
    }

    private static Game Start(CampaignCardCatalog cards, string filler, int seed)
    {
        var deck = Enumerable.Repeat(cards.FromId(filler), 14).ToList();
        var game = new Game(new GameConfig
        {
            CampaignCards = cards, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = deck, Player2Deck = deck.ToList(), StartPlayer = 1, RandomSeed = seed,
            Shuffle = false, SkipMulligan = true
        });
        game.StartGame();
        return game;
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }

    private static void Reject<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { return; }
        throw new InvalidOperationException(message);
    }
}
