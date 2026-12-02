using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;
using EngineGame = SabberStoneCore.Model.Game;
using EngineSpell = SabberStoneCore.Model.Entities.Spell;

internal static class ClassicHandGlowProof
{
    internal static readonly string[] ComboCards =
        { "CS2_073", "EX1_124", "EX1_131", "EX1_133", "EX1_134", "EX1_137", "EX1_613", "NEW1_005" };

    internal static void Run(CampaignCardCatalog cards, Action<EngineGame, IPlayable, int> observe = null)
    {
        var checkedIds = new HashSet<string>(StringComparer.Ordinal);
        Verify(new[] { "EX1_539", "DS1_070" }, game => Board(game.Player1, cards, "CS2_172"));
        Verify(new[] { "EX1_408" }, game => {
            game.Player1.Hero.Damage = 18;
            return () => game.Player1.Hero.Damage = 17;
        });
        Verify(new[] { "EX1_409", "NEW1_018", "NEW1_024", "CS2_146", "EX1_578" }, game => Equip(game.Player1, cards));
        Verify(new[] { "EX1_066", "EX1_558", "NEW1_025" }, game => Equip(game.Player2, cards));
        Verify(new[] { "EX1_085" }, game => {
            for (int i = 0; i < 3; i++)
                EngineEntity.FromCard(game.Player2, cards.FromId("CS2_182"), zone: game.Player2.BoardZone);
            return Board(game.Player2, cards, "CS2_182");
        });
        Verify(new[] { "EX1_625" }, game => {
            var old = game.Player1.Hero.HeroPower.Card;
            new ReplaceHeroPower(cards.FromId("EX1_625t")).Process(game, game.Player1, null, null);
            return () => new ReplaceHeroPower(old).Process(game, game.Player1, null, null);
        });
        Verify(new[] { "CS2_031" }, game => {
            game.Player2.Hero.IsFrozen = true;
            return () => game.Player2.Hero.IsFrozen = false;
        });
        Verify(new[] { "EX1_596" }, game => Board(game.Player1, cards, "EX1_301"));
        Verify(new[] { "CS2_226", "EX1_058", "EX1_093", "EX1_304", "EX1_584" },
            game => Board(game.Player1, cards, "CS2_182"));
        Verify(new[] { "EX1_043" }, game => Hand(game.Player1, cards));
        Verify(new[] { "EX1_062", "NEW1_017" }, game => Board(game.Player2, cards, "CS2_168"));
        Verify(new[] { "EX1_590" }, game => Board(game.Player2, cards, "EX1_008"));
        Verify(new[] { "EX1_349" }, game => Hand(game.Player2, cards));
        Verify(new[] { "EX1_392" }, game => {
            game.Player1.Hero.Damage = 1;
            return () => game.Player1.Hero.Damage = 0;
        });
        Verify(new[] { "EX1_410" }, game => {
            game.Player1.Hero.Armor = 1;
            return () => game.Player1.Hero.Armor = 0;
        });
        Verify(new[] { "NEW1_041", "EX1_091", "EX1_382", "EX1_626" }, game => Board(game.Player2, cards, "CS2_231"));
        Verify(new[] { "EX1_544" }, game => Secret(game.Player2, cards));
        Verify(new[] { "EX1_274" }, game => Secret(game.Player1, cards));
        Verify(new[] { "EX1_002" }, game => Board(game.Player2, cards, "CS2_121"));
        Verify(new[] { "EX1_005" }, game => Board(game.Player2, cards, "EX1_620"));
        Verify(new[] { "CS2_188", "CS2_203", "EX1_019", "EX1_046", "EX1_048", "EX1_049", "EX1_057", "EX1_059",
            "EX1_362", "EX1_564", "EX1_587", "EX1_603", "EX1_623", "NEW1_014" }, game => Board(game.Player1, cards, "CS2_182"));

        var collectible = cards.All.Where(card => card.Collectible).ToArray();
        Check(collectible.Length == 382 && checkedIds.SetEquals(collectible.Where(PoweredUp.HasCondition).Select(card => card.Id)),
            "every Classic POWERED_UP definition has an on/off scenario");
        Check(ComboCards.ToHashSet(StringComparer.Ordinal).SetEquals(collectible.Where(card => card.Combo).Select(card => card.Id)),
            "all Classic Combo definitions use the printed Combo keyword");

        var restricted = Start(cards);
        var houndmaster = EngineEntity.FromCard(restricted.Player1, cards.FromId("DS1_070"), zone: restricted.Player1.HandZone);
        Board(restricted.Player2, cards, "CS2_172");
        Check(!PoweredUp.IsMet(houndmaster), "Houndmaster does not accept an opposing Beast");
        var blackKnight = EngineEntity.FromCard(restricted.Player1, cards.FromId("EX1_002"), zone: restricted.Player1.HandZone);
        var hiddenTaunt = (Minion)EngineEntity.FromCard(restricted.Player2, cards.FromId("CS2_121"), zone: restricted.Player2.BoardZone);
        hiddenTaunt.HasStealth = true;
        Check(!PoweredUp.IsMet(blackKnight), "an opposing Stealthed Taunt cannot activate The Black Knight");

        var combo = Start(cards);
        foreach (string id in ComboCards) EngineEntity.FromCard(combo.Player1, cards.FromId(id), zone: combo.Player1.HandZone);
        var starter = (Minion)EngineEntity.FromCard(combo.Player1, cards.FromId("CS2_231"), zone: combo.Player1.HandZone);
        Check(!combo.Player1.IsComboActive && combo.Process(PlayCardTask.Minion(combo.Player1, starter)) && combo.Player1.IsComboActive,
            "the first real card play makes Combo available");

        Console.WriteLine($"Classic hand glow: {checkedIds.Count} conditional cards and {ComboCards.Length} Combo definitions.");

        void Verify(string[] ids, Func<EngineGame, Action> activate)
        {
            foreach (string id in ids)
            {
                var game = Start(cards);
                var card = EngineEntity.FromCard(game.Player1, cards.FromId(id), zone: game.Player1.HandZone);
                Check(checkedIds.Add(id) && PoweredUp.HasCondition(card.Card), id + " has a unique glow condition");
                Expect(0);
                Action deactivate = activate(game);
                Expect(1);
                deactivate();
                Expect(0);

                void Expect(int value)
                {
                    Check(PoweredUp.IsMet(card) == (value == 1), id + " expected POWERED_UP=" + value);
                    observe?.Invoke(game, card, value);
                }
            }
        }
    }

    private static EngineGame Start(CampaignCardCatalog cards)
    {
        var game = new EngineGame(new GameConfig
        {
            CampaignCards = cards, Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 14).ToList(),
            Player2Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 14).ToList(),
            StartPlayer = 1, RandomSeed = 17, Shuffle = false, SkipMulligan = true, History = true,
        });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
            foreach (var card in player.HandZone.ToArray())
                player.HandZone.Remove(card);
        game.Player1.BaseMana = 10;
        return game;
    }

    private static Action Board(Controller controller, CampaignCardCatalog cards, string id)
    {
        var minion = (Minion)EngineEntity.FromCard(controller, cards.FromId(id), zone: controller.BoardZone);
        return () => controller.BoardZone.Remove(minion);
    }

    private static Action Hand(Controller controller, CampaignCardCatalog cards)
    {
        var card = EngineEntity.FromCard(controller, cards.FromId("CS2_182"), zone: controller.HandZone);
        return () => controller.HandZone.Remove(card);
    }

    private static Action Secret(Controller controller, CampaignCardCatalog cards)
    {
        var secret = (EngineSpell)EngineEntity.FromCard(controller, cards.FromId("EX1_287"), zone: controller.SecretZone);
        return () => controller.SecretZone.Remove(secret);
    }

    private static Action Equip(Controller controller, CampaignCardCatalog cards)
    {
        controller.Hero.Weapon = (Weapon)EngineEntity.FromCard(controller, cards.FromId("CS2_106"));
        return () => controller.Hero.Weapon = null;
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException("Classic hand glow: " + message);
    }
}
