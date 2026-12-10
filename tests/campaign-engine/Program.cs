using System.Runtime.Serialization;
using System.Text;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

const string summon = "fixture_summon";
const string token = "fixture_runner";
const string baseCard = "fixture_sentinel";
const string copy = "fixture_copy";
const string transform = "fixture_transform";

#if CAMPAIGN_PREVIEW
const string buildMode = "--preview";
#else
const string buildMode = "--release";
#endif
if (args.Length > 1 || (args.Length == 1 && args[0] != buildMode))
    throw new ArgumentException($"This build expects {buildMode}.");
CampaignPackageProof.Run();
CampaignProgressProof.Run();
CampaignCardContextProof.Run();
CampaignProfileFileProof.Run();
CampaignRevisionProof.Run();

Check(Cards.Count == 0 && !Cards.All.Any() && !Cards.AllStandard.Any(), "engine initializes without embedded current cards");
Check(!CampaignCardCatalog.IsInstalled("fixture-not-installed"), "catalog availability checks do not load missing resources");
Reject<InvalidDataException>(() => CampaignCardCatalog.Load("fixture-not-installed"), "missing declared catalog");

var early = Read("fixture-early", 1, 2);
var later = Read("fixture-later", 3, 5);
var earlyConfig = Config(early, later);
var earlyGame = new Game(earlyConfig);
earlyConfig.CampaignCards = later;
var laterGame = new Game(Config(later, early));
earlyGame.StartGame();
laterGame.StartGame();

Check(earlyGame.CampaignCards == early && laterGame.CampaignCards == later, "each match pins its configured definitions");
Check(earlyGame.Player1.Hero.HeroPower.Card == early.FromId("fixture_power"), "hero power resolves in the match catalog");
Check(earlyGame.Player2.HandZone.Any(card => card.Card.Id == "fixture_credit"), "startup resource resolves in the match catalog");
Check(earlyGame.Player1.HandZone.First(card => card.Card.Id == summon).Cost == 1, "earlier match uses earlier cost");
Check(laterGame.Player1.HandZone.First(card => card.Card.Id == summon).Cost == 3, "later match uses later cost");
Check(earlyGame.CardByAssetId(90005) == earlyGame.CardById(baseCard), "ID and dbf resolve to same catalog definition");
Check(early.FromId(token).Taunt && later.FromId(token).Taunt, "engine applies printed keyword tags");

foreach (var game in new[] { earlyGame, laterGame })
{
    var matchCard = game.CardById(summon);
    var filter = new OfflinePoolFilter(cardIds: new[] { summon, token });
    Check(OfflineCardPools.Candidates(game, CardClass.MAGE, filter, 0).Single() == matchCard,
        "random effects share scoped definitions and exclude noncollectible dependencies");
    Check(Cards.RandomPool(game).All.Contains(matchCard), "legacy random task pool uses the match catalog");
}
Check(earlyGame.OfflinePools.Hash != laterGame.OfflinePools.Hash, "catalog version participates in the snapshot hash");
Check(earlyGame.Process(PlayCardTask.Spell(earlyGame.Player1, earlyGame.Player1.HandZone.First(card => card.Card.Id == summon))),
    "existing summon task executes through the play entry point");
Check(earlyGame.Player1.BoardZone.Single().Card == early.FromId(token), "generated token uses earlier definition");
Check(laterGame.CardById(token).ATK == 5 && laterGame.Player1.BoardZone.IsEmpty,
    "creation in the earlier match does not affect the later match");

var runner = earlyGame.Player1.BoardZone.Single();
Check(earlyGame.Process(PlayCardTask.SpellTarget(earlyGame.Player1,
    earlyGame.Player1.HandZone.First(card => card.Card.Id == copy), runner)), "copy uses the ordinary play path");
Check(earlyGame.Player1.HandZone.Any(card => card.Card == early.FromId(token)), "copy retains the match definition");
Check(earlyGame.Process(PlayCardTask.SpellTarget(earlyGame.Player1,
    earlyGame.Player1.HandZone.First(card => card.Card.Id == transform), runner)), "transform uses the ordinary play path");
Check(earlyGame.Player1.BoardZone.Single().Card == early.FromId(baseCard), "transform uses the match definition");

var clone = earlyGame.CloneExact(history: true);
Check(clone.CampaignCards == early && clone.Player1.BoardZone.Single().Card == early.FromId(baseCard), "clone preserves catalog and card binding");
var snapshot = earlyGame.SaveSnapshot();
var reloaded = Game.LoadSnapshot(snapshot, Config(early, early));
Check(reloaded.CampaignCards == early && reloaded.Player1.BoardZone.Single().Card == early.FromId(baseCard), "snapshot restores the pinned definitions");
Check(snapshot.SequenceEqual(reloaded.SaveSnapshot()), "snapshot round trip preserves bytes");
Reject<SerializationException>(() => Game.LoadSnapshot(snapshot, Config(later, later)), "snapshot rejected against a different catalog");
var revised = Read("fixture-early", 4, 2);
Reject<SerializationException>(() => Game.LoadSnapshot(snapshot, Config(revised, revised)), "snapshot rejected against revised definitions under the same ID");
Reject<InvalidDataException>(() => Read("fixture-bad", 1, 2, "fixture_absent"), "missing token dependency");
Reject<InvalidDataException>(() => Read("fixture-bad", 1, 2, extraTag: ",[217,1]"), "unsupported death trigger");
Reject<InvalidDataException>(() => Read("fixture-bad", 1, 2, extraText: "Unbound rules text."), "unbound rules text");
Reject<InvalidDataException>(() => Read("fixture-bad", 1, 2, summonEffect: "unsupported-effect"), "unknown effect recipe");
var withSideboard = Config(early, early);
withSideboard.Player1Sideboards = new Dictionary<string, string[]> { [summon] = new[] { baseCard } };
Reject<ArgumentException>(() => new Game(withSideboard), "unsupported sideboard selection");
VerifyAdditionalEffects();
VerifyClientIdentities();
VerifyHistoricalStats();
VerifyClassicSpellEffects();
VerifyClassicSummonTrigger();
VerifyClassicBattlecries();
VerifyClassicCombo();
VerifyClassicTargetingAndForms();
ClassicRulesProof.Run();
NaxxCampaignCardsProof.Run();
GvgCampaignProof.Run();
#if CAMPAIGN_PREVIEW
BlackrockCardsProof.VerifyPreview();
BlackrockEncounterDataProof.Run();
#endif
GvgMissionProof.Run();
NaxxAdventureProof.Run();
#if CAMPAIGN_PREVIEW
BlackrockEncounterProof.Run();
#endif
Console.WriteLine("Completed Classic profile and progression, rules revisions, Naxxramas cards and encounters, GvG cards, missions and packs.");
Console.WriteLine("Campaign engine checks passed.");

static void VerifyAdditionalEffects()
{
    const string spellDamage = "fixture_conduit";
    const string spell = "fixture_arc";
    const string fixedDamage = "fixture_impact";
    const string swarm = "fixture_dispatch";
    const string token = "fixture_runner";
    const string minion = "fixture_sentinel";
    const string additionalCards = """
        ,{"id":"fixture_conduit","dbf":90009,"name":"Signal Conduit","text":"<b>Spell Damage +2</b>","tags":[[202,4],[199,12],[47,1],[45,3],[192,2]]}
        ,{"id":"fixture_arc","dbf":90010,"name":"Focused Arc","tags":[[202,5],[199,4],[2,4]],"effect":"spell-damage-target","reqs":[[11,0]]}
        ,{"id":"fixture_impact","dbf":90011,"name":"Fixed Impact","tags":[[202,5],[199,4],[2,4]],"effect":"damage-target","reqs":[[11,0]]}
        ,{"id":"fixture_dispatch","dbf":90012,"name":"Dispatch Runners","tags":[[202,5],[199,4]],"effect":"summon-per-enemy-minion","entourage":["fixture_runner"]}
        """;
    var catalog = Read("fixture-effects", 1, 2, additionalCards: additionalCards);
    var game = new Game(Config(catalog, catalog));
    game.StartGame();
    var player = game.Player1;
    var enemy = game.Player2;
    Entity.FromCard(player, catalog.FromId(spellDamage), zone: player.BoardZone);
    Check(player.CurrentSpellPower == 2, "printed spell damage agrees with the live board bonus");

    var arc = Entity.FromCard(player, catalog.FromId(spell), zone: player.HandZone);
    Check(game.Process(PlayCardTask.SpellTarget(player, arc, enemy.Hero)) && enemy.Hero.Damage == 6,
        "targeted spell damage adds spell power");
    var impact = Entity.FromCard(player, catalog.FromId(fixedDamage), zone: player.HandZone);
    Check(game.Process(PlayCardTask.SpellTarget(player, impact, enemy.Hero)) && enemy.Hero.Damage == 10,
        "fixed damage keeps its old behavior");

    var dispatch = Entity.FromCard(player, catalog.FromId(swarm), zone: player.HandZone);
    Check(game.Process(PlayCardTask.Spell(player, dispatch)) && player.BoardZone.Count == 1,
        "no enemy minions gives no summons");
    for (int i = 0; i < 3; i++)
        Entity.FromCard(enemy, catalog.FromId(minion), zone: enemy.BoardZone);
    dispatch = Entity.FromCard(player, catalog.FromId(swarm), zone: player.HandZone);
    Check(game.Process(PlayCardTask.Spell(player, dispatch)) &&
        player.BoardZone.Count(card => card.Card == catalog.FromId(token)) == 3,
        "each enemy minion creates one token from the match catalog");

    while (player.BoardZone.FreeSpace > 1)
        Entity.FromCard(player, catalog.FromId(minion), zone: player.BoardZone);
    dispatch = Entity.FromCard(player, catalog.FromId(swarm), zone: player.HandZone);
    Check(game.Process(PlayCardTask.Spell(player, dispatch)) && player.BoardZone.IsFull &&
        player.BoardZone.Count(card => card.Card == catalog.FromId(token)) == 4,
        "repeated summon respects the remaining board space");

    Reject<InvalidDataException>(() => Read("fixture-bad", 1, 2,
        additionalCards: additionalCards.Replace("Spell Damage +2", "Spell Damage +3")), "incorrect printed spell damage");
    Reject<InvalidDataException>(() => Read("fixture-bad", 1, 2,
        additionalCards: additionalCards.Replace("\"fixture_runner\"", "\"fixture_hero\"")), "repeated summon requires a minion");
}

static void VerifyClientIdentities()
{
    const string hero = "client_fixture_hero", power = "client_fixture_power", coin = "client_fixture_coin";
    const string summon = "client_fixture_summon", nativeSummon = "client_fixture_native_spell", token = "client_fixture_token";
    const string package = """
        {"schemaVersion":1,"meta":"fixture-client","identity":"client","coin":"client_fixture_coin","cards":[
          {"id":"client_fixture_hero","tags":[[202,3],[199,4],[45,30]],"heroPower":"client_fixture_power","effect":"none"},
          {"id":"client_fixture_power","tags":[[202,10],[199,4],[48,2],[2,1]],"effect":"temporary-mana"},
          {"id":"client_fixture_coin","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
          {"id":"client_fixture_summon","clientId":"client_fixture_native_spell","tags":[[202,5],[199,4],[321,1],[48,1],[183,1]],"effect":"summon","entourage":["client_fixture_token"]},
          {"id":"client_fixture_token","tags":[[202,4],[199,12],[47,2],[45,1]],"effect":"none"}
        ]}
        """;
    var assets = new Dictionary<string, int> { [hero] = 9201, [power] = 9202, [coin] = 9203, [nativeSummon] = 9204, [token] = 9205 };
    int Resolve(string id, CardType type)
    {
        if (id == power) Check(type == CardType.HERO_POWER, "resolver receives the expected native definition type");
        return assets.GetValueOrDefault(id);
    }
    CampaignCardCatalog ReadClient(string json, Func<string, CardType, int> resolver)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return CampaignCardCatalog.Read("fixture-client", stream, resolver);
    }

    var catalog = ReadClient(package, Resolve);
    Check(catalog.UsesClientIdentity && catalog.FromAssetId(9205) == catalog.FromId(token),
        "client IDs supply the native assets for all definitions");
    Check(catalog.ClientIdFor(summon) == nativeSummon && catalog.FromAssetId(9204) == catalog.FromId(summon) &&
        catalog.FromId(nativeSummon) == null, "a native alias takes effect without changing the rules ID");
    Check(string.IsNullOrEmpty(catalog.FromId(summon).Name) && string.IsNullOrEmpty(catalog.FromId(summon).Text),
        "client definitions carry no display overrides");

    GameConfig MatchConfig(CampaignCardCatalog cards) => new()
    {
        CampaignCards = cards,
        Player1HeroClass = CardClass.MAGE,
        Player2HeroClass = CardClass.MAGE,
        Player1Deck = Enumerable.Repeat(cards.FromId(summon), 8).ToList(),
        Player2Deck = Enumerable.Repeat(cards.FromId(summon), 8).ToList(),
        StartPlayer = 1, RandomSeed = 17, Shuffle = false, SkipMulligan = true,
        History = true, Logging = false
    };

    var game = new Game(MatchConfig(catalog));
    game.StartGame();
    Check(game.Player1.Hero.HeroPower.Card == catalog.FromAssetId(9202), "hero power resolves through the client's identity map");
    Check(game.Player2.HandZone.Any(card => card.Card == catalog.FromAssetId(9203)), "coin resolves in the same catalog");
    Check(game.Process(PlayCardTask.Spell(game.Player1, game.Player1.HandZone.First(card => card.Card.Id == summon))),
        "ordinary play uses the campaign recipe with client identities");
    Check(game.Player1.BoardZone.Single().Card == catalog.FromAssetId(9205), "summoned token uses the native asset ID");
    byte[] snapshot = game.SaveSnapshot();
    var equivalent = ReadClient(package, Resolve);
    Check(Game.LoadSnapshot(snapshot, MatchConfig(equivalent)).Player1.BoardZone.Single().Card == equivalent.FromId(token),
        "a fresh lookup of the same client identities restores the snapshot");
    var changed = ReadClient(package, (id, type) => id == token ? 9305 : Resolve(id, type));
    Reject<SerializationException>(() => Game.LoadSnapshot(snapshot, MatchConfig(changed)), "a different native token asset invalidates the snapshot");

    Reject<InvalidDataException>(() => ReadClient(package, null), "client catalog without a resolver");
    Reject<InvalidDataException>(() => ReadClient(package, (id, type) => id == token ? 0 : Resolve(id, type)), "missing native token");
    Reject<InvalidDataException>(() => ReadClient(package, (id, type) => id == token ? assets[nativeSummon] : Resolve(id, type)), "duplicate native asset ID");
    Reject<InvalidDataException>(() => ReadClient(package.Replace("\"heroPower\":\"" + power, "\"heroPower\":\"" + token), Resolve),
        "client hero power must refer to a hero-power row");
    Reject<InvalidDataException>(() => ReadClient(package.Replace(",\"effect\":\"none\"", ""), Resolve), "implicit passive effect");
    Reject<InvalidDataException>(() => ReadClient(package.Replace("\"heroPower\":", "\"name\":\"Override\",\"heroPower\":"), Resolve),
        "client catalog cannot override native presentation");
}

static void VerifyHistoricalStats()
{
    const string package = """
        {"schemaVersion":1,"meta":"classic-2014","identity":"client","coin":"GAME_005","cards":[
          {"id":"HERO_08","tags":[[202,3],[199,4],[45,45],[292,10]],"heroPower":"CS2_034","effect":"none"},
          {"id":"CS2_034","tags":[[202,10],[199,4],[48,1],[2,1]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"GAME_005","tags":[[202,5],[199,12],[48,8],[2,1]],"effect":"temporary-mana"},
          {"id":"CS2_080","tags":[[202,7],[199,7],[321,1],[48,4],[47,2],[45,5],[183,1]],"effect":"none"}
        ]}
        """;
    int AssetId(string id, CardType type) => id switch
    {
        "HERO_08" => 9211,
        "CS2_034" => 9212,
        "GAME_005" => 9213,
        _ => 9214
    };
    CampaignCardCatalog ReadClassic(string json)
    {
        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        return CampaignCardCatalog.Read("classic-2014", stream, AssetId);
    }

    var catalog = ReadClassic(package);
    var blade = catalog.FromId("CS2_080");
    Check(blade.AssetId == 9214 && blade.Cost == 5 && blade.ATK == 3 && blade[GameTag.DURABILITY] == 4,
        "Classic takes weapon stats from 5834 while keeping the resolved asset ID");
    Check(catalog.FromId("GAME_005").Cost == 0 && catalog.FromId("CS2_034").Cost == 2,
        "zero-cost spells and hero-power costs use 5834");
    Check(catalog.FromId("HERO_08").Health == 30 && catalog.FromId("HERO_08")[GameTag.ARMOR] == 0,
        "starting hero health and armor use 5834");

    var game = new Game(new GameConfig
    {
        CampaignCards = catalog,
        Player1HeroClass = CardClass.MAGE,
        Player2HeroClass = CardClass.MAGE,
        Player1Deck = Enumerable.Repeat(blade, 8).ToList(),
        Player2Deck = Enumerable.Repeat(blade, 8).ToList(),
        StartPlayer = 1, RandomSeed = 17, Shuffle = false, SkipMulligan = true
    });
    game.StartGame();
    var player = game.Player1;
    player.BaseMana = 5;
    var held = player.HandZone.First(card => card.Card.Id == blade.Id);
    Check(held.Cost == 5 && game.Process(PlayCardTask.Any(player, held)), "equipping uses the historical cost");
    Check(player.RemainingMana == 0 && player.Hero.Weapon.AttackDamage == 3 && player.Hero.Weapon.Durability == 4,
        "equipped weapon uses the historical attack and durability");
    Reject<InvalidDataException>(() => ReadClassic(package.Replace("CS2_080", "absent_historical_stats")),
        "Classic refuses an ID outside the historical stats");
}

static void VerifyClassicSpellEffects()
{
    const string package = """
        {"schemaVersion":1,"meta":"classic-2014","identity":"client","coin":"GAME_005","cards":[
          {"id":"HERO_08","tags":[[202,3],[199,4]],"heroPower":"CS2_034","effect":"none"},
          {"id":"CS2_034","tags":[[202,10],[199,4],[2,1]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"GAME_005","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
          {"id":"CS2_032","tags":[[202,5],[199,4],[2,4]],"effect":"spell-damage-enemy-minions"},
          {"id":"CS2_029","tags":[[202,5],[199,4],[2,6]],"effect":"spell-damage-target","reqs":[[11,0]]},
          {"id":"EX1_145","tags":[[202,5],[199,7]],"effect":"apply-controller-enchantment","entourage":["EX1_145o"]},
          {"id":"EX1_145o","tags":[[202,6],[199,7],[2,3],[338,1]],"effect":"next-spell-discount"},
          {"id":"NEW1_003","tags":[[202,5],[199,9],[2,5]],"effect":"destroy-target-heal-hero","reqs":[[10,15],[11,0]]},
          {"id":"CS2_065","tags":[[202,4],[199,9],[200,15]],"effect":"none"},
          {"id":"EX1_563","tags":[[202,4],[199,12],[192,5]],"effect":"none"},
          {"id":"CS2_182","tags":[[202,4],[199,12],[321,1],[183,1]],"effect":"none"}
        ]}
        """;
    int assetId = 9300;
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(package));
    var cards = CampaignCardCatalog.Read("classic-2014", stream, (_, _) => ++assetId);
    GameConfig MatchConfig() => new()
    {
        CampaignCards = cards, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
        Player1Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 8).ToList(),
        Player2Deck = Enumerable.Repeat(cards.FromId("CS2_182"), 8).ToList(),
        StartPlayer = 1, RandomSeed = 17, Shuffle = false, SkipMulligan = true, History = true, Logging = false
    };

    var game = new Game(MatchConfig());
    game.StartGame();
    var player = game.Player1;
    var enemy = game.Player2;
    player.BaseMana = 10;
    IPlayable Add(Controller owner, string id) => Entity.FromCard(owner, cards.FromId(id), zone: owner.HandZone);
    var wave = Add(player, "CS2_032");
    var secondSpell = Add(player, "CS2_029");
    var opposingSpell = Add(enemy, "CS2_029");
    var ally = player.HandZone.First(card => card.Card.Id == "CS2_182");
    var enemyMinion = Entity.FromCard(enemy, cards.FromId("CS2_182"), zone: enemy.BoardZone);

    Check(game.Process(PlayCardTask.Spell(player, Add(player, "EX1_145"))), "Preparation resolves");
    Check(wave.Cost == 4 && secondSpell.Cost == 1 && opposingSpell.Cost == 4 && ally.Cost == 4,
        "Preparation discounts its owner's spells only, by three");
    var reloaded = Game.LoadSnapshot(game.SaveSnapshot(), MatchConfig());
    Check(((IPlayable)reloaded.IdEntityDic[wave.Id]).Cost == 4, "the active discount survives saving and loading");
    Check(game.Process(PlayCardTask.Minion(player, ally)) && wave.Cost == 4, "a minion cannot spend the discount");
    Check(game.Process(PlayCardTask.Spell(player, wave)) && enemyMinion[GameTag.DAMAGE] == 4 &&
        ally[GameTag.DAMAGE] == 0 && enemy.Hero.Damage == 0, "Flamestrike hits enemy minions only");
    Check(secondSpell.Cost == 4, "the first spell spends the discount");
    Check(game.Process(PlayCardTask.Spell(player, Add(player, "EX1_145"))) && secondSpell.Cost == 1, "second discount activates");
    Check(game.Process(EndTurnTask.Any(player)) && secondSpell.Cost == 4, "unused discount expires at turn end");
    Check(game.Process(EndTurnTask.Any(enemy)), "the opponent passes the turn");

    player.BaseMana = 10;
    Entity.FromCard(player, cards.FromId("EX1_563"), zone: player.BoardZone);
    var largeEnemy = Entity.FromCard(enemy, cards.FromId("EX1_563"), zone: enemy.BoardZone);
    Check(game.Process(PlayCardTask.Spell(player, Add(player, "CS2_032"))) &&
        largeEnemy[GameTag.DAMAGE] == 9 && player.Hero.Damage == 0, "Flamestrike scales with Spell Damage");

    var demon = Entity.FromCard(enemy, cards.FromId("CS2_065"), zone: enemy.BoardZone);
    player.Hero.Damage = 8;
    var pact = Add(player, "NEW1_003");
    Check(player.Options().Where(move => move.Source == pact).Select(move => move.ActionTarget).SequenceEqual(new[] { demon }),
        "Sacrificial Pact can target the opposing Demon and excludes other enemies");
    Check(game.Process(PlayCardTask.SpellTarget(player, pact, (Minion)demon)) &&
        demon.Zone.Type == Zone.GRAVEYARD && player.Hero.Damage == 3,
        "Sacrificial Pact destroys the target and restores five health");
}

static void VerifyClassicSummonTrigger()
{
    const string package = """
        {"schemaVersion":1,"meta":"classic-2014","identity":"client","coin":"GAME_005","cards":[
          {"id":"HERO_04","tags":[[202,3],[199,5]],"heroPower":"CS2_101","effect":"none"},
          {"id":"CS2_101","tags":[[202,10],[199,5]],"entourage":["CS2_101t"],"effect":"summon"},
          {"id":"CS2_101t","tags":[[202,4],[199,5]],"effect":"none"},
          {"id":"GAME_005","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
          {"id":"EX1_084","tags":[[202,4],[199,10],[2,3]],"entourage":["EX1_084e"],"effect":"grant-charge-on-friendly-summon"},
          {"id":"EX1_084e","tags":[[202,6],[199,10]],"effect":"grant-charge"},
          {"id":"CS2_172","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"CS2_182","tags":[[202,4],[199,12]],"effect":"none"}
        ]}
        """;
    int assetId = 9400;
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(package));
    var catalog = CampaignCardCatalog.Read("classic-2014", stream, (_, _) => ++assetId);
    var cards = Enumerable.Repeat(catalog.FromId("CS2_172"), 8).ToList();
    var game = new Game(new GameConfig
    {
        CampaignCards = catalog, Player1HeroClass = CardClass.PALADIN, Player2HeroClass = CardClass.PALADIN,
        Player1Deck = cards, Player2Deck = cards.ToList(), StartPlayer = 1, RandomSeed = 17,
        Shuffle = false, SkipMulligan = true, History = true, Logging = false
    });
    game.StartGame();
    var player = game.Player1;
    var enemy = game.Player2;
    player.BaseMana = 10;
    Minion Add(string id) => (Minion)Entity.FromCard(player, catalog.FromId(id), zone: player.HandZone);
    var commander = Add("EX1_084");
    var stronger = Add("CS2_182");
    var eligible = (Minion)player.HandZone.First(card => card.Card.Id == "CS2_172");
    Check(game.Process(PlayCardTask.Minion(player, commander)) && !commander.HasCharge,
        "Warsong Commander does not give itself Charge");
    Check(game.Process(PlayCardTask.Minion(player, eligible)) && eligible.HasCharge && !eligible.IsExhausted,
        "a friendly 3-Attack minion played from hand gains Charge");
    Check(game.Process(PlayCardTask.Minion(player, stronger)) && !stronger.HasCharge,
        "a 4-Attack minion does not gain Charge");
    Check(game.Process(EndTurnTask.Any(player)), "the commander passes the turn");
    enemy.BaseMana = 10;
    var opposing = (Minion)enemy.HandZone.First(card => card.Card.Id == "CS2_172");
    Check(game.Process(PlayCardTask.Minion(enemy, opposing)) && !opposing.HasCharge,
        "an opponent's summon does not gain Charge");
    Check(game.Process(EndTurnTask.Any(enemy)), "the opponent passes the turn");
    Check(game.Process(HeroPowerTask.Any(player)) && player.BoardZone.Last().HasCharge,
        "a friendly minion summoned by a hero power gains Charge");
}

static void VerifyClassicBattlecries()
{
    const string package = """
        {"schemaVersion":1,"meta":"classic-2014","identity":"client","coin":"GAME_005","cards":[
          {"id":"EX1_323h","tags":[[202,3],[199,9],[200,15]],"heroPower":"EX1_tk33","effect":"none"},
          {"id":"EX1_323w","tags":[[202,7],[199,9]],"effect":"none"},
          {"id":"EX1_tk33","tags":[[202,10],[199,9]],"entourage":["EX1_tk34"],"effect":"summon"},
          {"id":"EX1_tk34","tags":[[202,4],[199,9],[200,15]],"effect":"none"},
          {"id":"EX1_323","clientId":"VAN_EX1_323","tags":[[202,4],[199,9],[200,15],[218,1]],"entourage":["EX1_323h","EX1_323w"],"effect":"replace-hero-with-weapon"},
          {"id":"HERO_07","tags":[[202,3],[199,9]],"heroPower":"CS2_056","effect":"none"},
          {"id":"CS2_056","tags":[[202,10],[199,9],[2,2]],"effect":"damage-hero-draw"},
          {"id":"NEW1_003","tags":[[202,5],[199,9],[2,5]],"effect":"destroy-target-heal-hero","reqs":[[10,15],[11,0]]},
          {"id":"NEW1_016","tags":[[202,4],[199,12],[200,20],[218,1],[2,1],[3,23]],"effect":"draw-from-deck-by-race"},
          {"id":"CS2_146","tags":[[202,4],[199,12],[200,23]],"effect":"none"},
          {"id":"CS2_182","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"GAME_005","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"}
        ]}
        """;
    int assetId = 9500;
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(package));
    var catalog = CampaignCardCatalog.Read("classic-2014", stream, (id, _) => id == "VAN_EX1_323" ? 69925 : ++assetId);
    var cards = Enumerable.Repeat(catalog.FromId("CS2_182"), 8).ToList();
    var game = new Game(new GameConfig
    {
        CampaignCards = catalog, Player1HeroClass = CardClass.WARLOCK, Player2HeroClass = CardClass.WARLOCK,
        Player1Deck = cards, Player2Deck = cards.ToList(), StartPlayer = 1, RandomSeed = 17,
        Shuffle = false, SkipMulligan = true, History = true, Logging = false
    });
    game.StartGame();
    var player = game.Player1;
    player.BaseMana = 10;
    var oldHero = player.Hero;
    Check(oldHero.Card.Id == "HERO_07" && oldHero.HeroPower.Card.Id == "CS2_056", "replacement hero cannot start the match");
    var handCount = player.HandZone.Count;
    Check(game.Process(HeroPowerTask.Any(player)) && oldHero.Damage == 2 && player.HandZone.Count == handCount + 1,
        "the starting hero power deals two damage and draws one card");

    Minion Add(string id) => (Minion)Entity.FromCard(player, catalog.FromId(id), zone: player.HandZone);
    var pirate = Entity.FromCard(player, catalog.FromId("CS2_146"), zone: player.DeckZone);
    var opposingPirate = Entity.FromCard(game.Player2, catalog.FromId("CS2_146"), zone: game.Player2.DeckZone);
    Check(game.Process(PlayCardTask.Minion(player, Add("NEW1_016"))) && pirate.Zone == player.HandZone &&
        opposingPirate.Zone == game.Player2.DeckZone, "Captain's Parrot draws a pirate from its controller's deck");
    int deckCount = player.DeckZone.Count;
    Check(game.Process(PlayCardTask.Minion(player, Add("NEW1_016"))) && player.DeckZone.Count == deckCount,
        "Captain's Parrot does not draw a non-Pirate when there are no matching cards");

    Check(game.Process(EndTurnTask.Any(player)) && game.Process(EndTurnTask.Any(game.Player2)), "players pass the turn");
    player.BaseMana = 10;
    var jaraxxus = Add("EX1_323");
    Check(jaraxxus.Card.AssetId == 69925 && player.Hero == oldHero, "the native alias resolves a minion with its historic rule ID");
    Check(game.Process(PlayCardTask.Minion(player, jaraxxus)) && player.Hero.Card.Id == "EX1_323h" &&
        player.Hero.Health == 15 && player.Hero.Weapon?.Card.Id == "EX1_323w" &&
        player.Hero.Weapon.AttackDamage == 3 && player.Hero.Weapon.Durability == 8 &&
        !player.BoardZone.Any(minion => minion == jaraxxus), "Jaraxxus replaces the hero and equips a 3/8 weapon");
    Check(game.Process(EndTurnTask.Any(player)) && game.Process(EndTurnTask.Any(game.Player2)), "players pass to the new hero");
    Check(player.Hero.HeroPower.Card.Id == "EX1_tk33" && game.Process(HeroPowerTask.Any(player)) &&
        player.BoardZone.Any(minion => minion.Card.Id == "EX1_tk34" && minion.AttackDamage == 6 && minion.Health == 6),
        "Jaraxxus's hero power summons a 6/6 Infernal");
    Check(game.Process(EndTurnTask.Any(player)), "Jaraxxus passes the turn");
    var enemy = game.Player2;
    var pact = Entity.FromCard(enemy, catalog.FromId("NEW1_003"), zone: enemy.HandZone);
    Check(enemy.Options().Any(option => option.Source == pact && option.ActionTarget == player.Hero) &&
        game.Process(PlayCardTask.SpellTarget(enemy, pact, player.Hero)) && enemy.PlayState == PlayState.WON,
        "the historical Demon hero can be destroyed by Sacrificial Pact");
}

static void VerifyClassicCombo()
{
    const string package = """
        {"schemaVersion":1,"meta":"classic-2014","identity":"client","coin":"GAME_005","cards":[
          {"id":"HERO_08","tags":[[202,3],[199,4]],"heroPower":"CS2_034","effect":"none"},
          {"id":"CS2_034","tags":[[202,10],[199,4],[2,1]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"GAME_005","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
          {"id":"EX1_131","clientId":"VAN_EX1_131","tags":[[202,4],[199,7],[220,1],[47,3]],"effect":"combo-summon","entourage":["EX1_131t"]},
          {"id":"EX1_131t","tags":[[202,4],[199,7]],"effect":"none"},
          {"id":"EX1_134","tags":[[202,4],[199,7],[220,1],[2,2]],"effect":"combo-damage-target","reqs":[[24,0]]},
          {"id":"CS2_182","tags":[[202,4],[199,12]],"effect":"none"}
        ]}
        """;
    int assetId = 9600;
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(package));
    var catalog = CampaignCardCatalog.Read("classic-2014", stream, (_, _) => ++assetId);
    var cards = Enumerable.Repeat(catalog.FromId("CS2_182"), 8).ToList();
    var game = new Game(new GameConfig
    {
        CampaignCards = catalog, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
        Player1Deck = cards, Player2Deck = cards.ToList(), StartPlayer = 1, RandomSeed = 17,
        Shuffle = false, SkipMulligan = true, History = true, Logging = false
    });
    game.StartGame();
    var player = game.Player1;
    var enemy = game.Player2;
    player.BaseMana = 10;
    IPlayable Add(string id) => Entity.FromCard(player, catalog.FromId(id), zone: player.HandZone);
    var first = (Minion)Add("EX1_131");
    Check(first.AttackDamage == 2 && game.Process(PlayCardTask.Minion(player, first)) && player.BoardZone.Count == 1,
        "Defias Ringleader has two Attack and summons nothing as the first card played");
    var second = (Minion)Add("EX1_131");
    Check(game.Process(PlayCardTask.Minion(player, second)) && player.BoardZone.Last().Card.Id == "EX1_131t" &&
        player.BoardZone.Last().AttackDamage == 2 && player.BoardZone.Last().Health == 1,
        "Defias Ringleader summons a 2/1 to its right when Combo is active");
    var agent = Add("EX1_134");
    var shot = player.Options().First(option => option.Source == agent && option.ActionTarget == enemy.Hero);
    Check(game.Process(shot) && enemy.Hero.Damage == 2, "SI:7 Agent deals two to the chosen target when Combo is active");
    Check(game.Process(EndTurnTask.Any(player)) && game.Process(EndTurnTask.Any(enemy)), "players pass the turn");
    var inactiveAgent = Add("EX1_134");
    var play = player.Options().First(option => option.Source == inactiveAgent);
    Check(play.ActionTarget == null && game.Process(play) && enemy.Hero.Damage == 2,
        "SI:7 Agent can be played without a target and does no damage without Combo");
}

static void VerifyClassicTargetingAndForms()
{
    const string package = """
        {"schemaVersion":1,"meta":"classic-2014","identity":"client","coin":"GAME_005","cards":[
          {"id":"HERO_08","tags":[[202,3],[199,4]],"heroPower":"CS2_034","effect":"none"},
          {"id":"CS2_034","tags":[[202,10],[199,4],[2,1]],"effect":"damage-target","reqs":[[11,0]]},
          {"id":"GAME_005","tags":[[202,5],[199,12],[2,1]],"effect":"temporary-mana"},
          {"id":"EX1_091","tags":[[202,4],[199,6],[218,1]],"effect":"control-enemy-minion","reqs":[[1,0],[3,0],[8,2],[19,2],[22,0]]},
          {"id":"CS1_113","tags":[[202,5],[199,6]],"effect":"control-enemy-minion","reqs":[[1,0],[3,0],[11,0],[12,1]]},
          {"id":"EX1_059","tags":[[202,4],[199,12],[218,1]],"effect":"swap-target-attack-health","reqs":[[1,0],[22,0]],"entourage":["EX1_059e"]},
          {"id":"EX1_059e","tags":[[202,6],[199,12]],"effect":"set-stats-from-script"},
          {"id":"CS2_022","tags":[[202,5],[199,4]],"effect":"transform-target","reqs":[[1,0],[11,0]],"entourage":["CS2_tk1"]},
          {"id":"CS2_tk1","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"EX1_246","tags":[[202,5],[199,8]],"effect":"transform-target","reqs":[[1,0],[11,0]],"entourage":["hexfrog"]},
          {"id":"hexfrog","tags":[[202,4],[199,12],[200,20],[190,1]],"effect":"none"},
          {"id":"CS2_119","tags":[[202,4],[199,12],[200,20]],"effect":"none"},
          {"id":"CS2_182","tags":[[202,4],[199,12]],"effect":"none"},
          {"id":"EX1_405","tags":[[202,4],[199,12],[190,1]],"effect":"none"},
          {"id":"EX1_165","clientId":"VAN_EX1_165","tags":[[202,4],[199,2],[443,1]],"entourage":["EX1_165a","EX1_165b"],"effect":"choose-one-transform"},
          {"id":"EX1_165a","clientId":"VAN_EX1_165a","tags":[[202,5],[199,2]],"entourage":["EX1_165t1"],"effect":"transform-choice-source"},
          {"id":"EX1_165b","clientId":"VAN_EX1_165b","tags":[[202,5],[199,2]],"entourage":["EX1_165t2"],"effect":"transform-choice-source"},
          {"id":"EX1_165t1","clientId":"VAN_EX1_165t1","tags":[[202,4],[199,2],[197,1]],"effect":"none"},
          {"id":"EX1_165t2","clientId":"VAN_EX1_165t2","tags":[[202,4],[199,2],[190,1]],"effect":"none"}
        ]}
        """;
    var nativeForms = new Dictionary<string, int>
    {
        ["VAN_EX1_165"] = 69872, ["VAN_EX1_165a"] = 70463, ["VAN_EX1_165b"] = 70465,
        ["VAN_EX1_165t1"] = 70464, ["VAN_EX1_165t2"] = 70466
    };
    int assetId = 9700;
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(package));
    var catalog = CampaignCardCatalog.Read("classic-2014", stream,
        (id, _) => nativeForms.TryGetValue(id, out int native) ? native : ++assetId);
    GameConfig MatchConfig() => new()
    {
        CampaignCards = catalog, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
        Player1Deck = Enumerable.Repeat(catalog.FromId("CS2_182"), 8).ToList(),
        Player2Deck = Enumerable.Repeat(catalog.FromId("CS2_182"), 8).ToList(), StartPlayer = 1, RandomSeed = 17,
        Shuffle = false, SkipMulligan = true, History = true, Logging = false
    };
    Game Start()
    {
        var match = new Game(MatchConfig());
        match.StartGame();
        match.Player1.BaseMana = 10;
        return match;
    }
    IPlayable Add(Controller owner, string id) => Entity.FromCard(owner, catalog.FromId(id), zone: owner.HandZone);
    Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, catalog.FromId(id), zone: owner.BoardZone);

    var game = Start();
    var player = game.Player1;
    var enemy = game.Player2;
    var priest = Add(player, "EX1_091");
    var weak = Summon(enemy, "CS2_119");
    var strong = Summon(enemy, "CS2_182");
    for (int i = 0; i < 5; i++) Summon(player, "CS2_119");
    Check(player.Options().Where(move => move.Source == priest).Select(move => move.ActionTarget).Distinct().SequenceEqual(new[] { weak }),
        "Cabal Shadow Priest offers only enemy minions with up to two Attack");
    Check(game.Process(PlayCardTask.MinionTarget(player, priest, weak)) && weak.Controller == player &&
        weak.Zone == player.BoardZone && weak.IsExhausted && strong.Controller == enemy && player.BoardZone.IsFull,
        "Cabal Shadow Priest uses two slots and transfers control");

    var crowdedGame = Start();
    var crowded = crowdedGame.Player1;
    var crowdedEnemy = crowdedGame.Player2;
    var crowdedPriest = Add(crowded, "EX1_091");
    var crowdedTarget = Summon(crowdedEnemy, "CS2_119");
    for (int i = 0; i < 6; i++) Summon(crowded, "CS2_119");
    Check(!crowded.Options().Any(move => move.Source == crowdedPriest) &&
        !crowdedGame.Process(PlayCardTask.MinionTarget(crowded, crowdedPriest, crowdedTarget)),
        "Cabal Shadow Priest cannot be played with an eligible target and only one free slot");
    crowdedEnemy.GraveyardZone.Add(crowdedEnemy.BoardZone.Remove(crowdedTarget));
    Check(crowdedGame.Process(PlayCardTask.Minion(crowded, crowdedPriest)) && crowded.BoardZone.IsFull,
        "Cabal Shadow Priest can use the last slot when there is no eligible target");

    var spellGame = Start();
    var spellTarget = Summon(spellGame.Player2, "CS2_182");
    Check(spellGame.Process(PlayCardTask.SpellTarget(spellGame.Player1, Add(spellGame.Player1, "CS1_113"), spellTarget)) &&
        spellTarget.Controller == spellGame.Player1, "Mind Control can take a minion with four Attack");

    var swapGame = Start();
    var caster = swapGame.Player1;
    var wounded = Summon(caster, "CS2_119");
    wounded.Damage = 4;
    Check(swapGame.Process(PlayCardTask.MinionTarget(caster, Add(caster, "EX1_059"), wounded)) &&
        wounded.AttackDamage == 3 && wounded.Health == 2 && wounded.Damage == 0,
        "Crazed Alchemist swaps current health and attack on a wounded minion");
    var shield = Summon(swapGame.Player2, "EX1_405");
    Check(swapGame.Process(PlayCardTask.MinionTarget(caster, Add(caster, "EX1_059"), shield)) &&
        shield.Zone.Type == Zone.GRAVEYARD, "swapping a zero-Attack minion leaves it with zero health");

    var transformGame = Start();
    var transformer = transformGame.Player1;
    var original = Summon(transformGame.Player2, "CS2_119");
    original.Damage = 4;
    Check(transformGame.Process(PlayCardTask.SpellTarget(transformer, Add(transformer, "EX1_246"), original)) &&
        transformGame.Player2.BoardZone.Single() is { } frog && frog.Card.Id == "hexfrog" &&
        frog.AttackDamage == 0 && frog.Health == 1 && frog.HasTaunt,
        "Hex replaces a wounded enemy with a 0/1 Taunt minion");
    var ally = Summon(transformer, "EX1_405");
    Check(transformGame.Process(PlayCardTask.SpellTarget(transformer, Add(transformer, "CS2_022"), ally)) &&
        transformer.BoardZone.Single() is { } sheep && sheep.Card.Id == "CS2_tk1" &&
        sheep.AttackDamage == 1 && sheep.Health == 1 && !sheep.HasTaunt,
        "Polymorph can replace a friendly Taunt minion with an ordinary 1/1");

    var druidGame = Start();
    var druidPlayer = druidGame.Player1;
    var druid = Add(druidPlayer, "EX1_165");
    Check(druid.Cost == 5 && druid.ChooseOnePlayables.Select(form => form.Card.AssetId).SequenceEqual(new[] { 70463, 70465 }),
        "Druid of the Claw offers both era-specific choice spells");
    Check(!druidGame.Process(PlayCardTask.Minion(druidPlayer, druid)) &&
        !druidGame.Process(PlayCardTask.Minion(druidPlayer, druid, chooseOne: 3)), "a valid form is required");
    var bearGame = Game.LoadSnapshot(druidGame.SaveSnapshot(), MatchConfig());
    var bearChoice = bearGame.Player1.Options().OfType<PlayCardTask>().First(move => move.Source?.Id == druid.Id && move.ChooseOne == 2);
    Check(bearGame.Process(bearChoice) && bearGame.Player1.BoardZone.Last() is { } bear && bear.Card.Id == "EX1_165t2" &&
        bear.Card.AssetId == 70466 && bear.AttackDamage == 4 && bear.Health == 6 && bear.HasTaunt,
        "the saved Bear form choice transforms into a 4/6 with Taunt");
    var catChoice = druidPlayer.Options().OfType<PlayCardTask>().First(move => move.Source == druid && move.ChooseOne == 1);
    Check(druidGame.Process(catChoice) && druidPlayer.BoardZone.Last() is { } cat && cat.Card.Id == "EX1_165t1" &&
        cat.Card.AssetId == 70464 && cat.AttackDamage == 4 && cat.Health == 4 && cat.HasCharge && !cat.IsExhausted,
        "Cat form transforms into a 4/4 that can immediately attack");
}

static GameConfig Config(CampaignCardCatalog catalog, CampaignCardCatalog submitted) => new()
{
    CampaignCards = catalog,
    Player1HeroClass = CardClass.MAGE,
    Player2HeroClass = CardClass.MAGE,
    Player1Deck = new[] { submitted.FromId("fixture_copy"), submitted.FromId("fixture_transform") }
        .Concat(Enumerable.Repeat(submitted.FromId("fixture_summon"), 6)).ToList(),
    Player2Deck = Enumerable.Repeat(submitted.FromId("fixture_sentinel"), 8).ToList(),
    StartPlayer = 1,
    RandomSeed = 17,
    Shuffle = false,
    SkipMulligan = true,
    History = true,
    Logging = false
};

static CampaignCardCatalog Read(string id, int cost, int attack, string dependency = "fixture_runner", string extraTag = "",
    string extraText = "", string summonEffect = "summon", string additionalCards = "")
{
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes($$"""
        {"schemaVersion":1,"meta":"{{id}}","coin":"fixture_credit","cards":[
          {"id":"fixture_hero","dbf":90001,"name":"Survey Leader","tags":[[202,3],[199,4],[45,30],[380,90002]]},
          {"id":"fixture_power","dbf":90002,"name":"Radio Check","tags":[[202,10],[199,4],[48,2],[2,1]],"effect":"temporary-mana"},
          {"id":"fixture_credit","dbf":90003,"name":"Field Voucher","tags":[[202,5],[199,12],[2,2]],"effect":"temporary-mana"},
          {"id":"fixture_summon","dbf":90004,"name":"Send a Runner","tags":[[202,5],[199,4],[321,1],[48,{{cost}}],[183,1]],"effect":"{{summonEffect}}","entourage":["{{dependency}}"]},
          {"id":"fixture_sentinel","dbf":90005,"name":"Camp Sentinel","text":"{{extraText}}","tags":[[202,4],[199,12],[321,1],[48,2],[47,2],[45,2],[183,1]{{extraTag}}]},
          {"id":"fixture_runner","dbf":90006,"name":"Trail Runner","text":"<b>Taunt</b>","tags":[[202,4],[199,12],[47,{{attack}}],[45,1],[190,1],[183,1]]},
          {"id":"fixture_copy","dbf":90007,"name":"Recruit a Double","tags":[[202,5],[199,4],[321,1],[183,1]],"effect":"copy-target-to-hand","reqs":[[1,0],[11,0]]},
          {"id":"fixture_transform","dbf":90008,"name":"Change Assignments","tags":[[202,5],[199,4],[321,1],[183,1]],"effect":"transform-target","entourage":["fixture_sentinel"],"reqs":[[1,0],[11,0]]}
          {{additionalCards}}
        ]}
        """));
    return CampaignCardCatalog.Read(id, stream);
}

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

static void Reject<TException>(Action action, string name) where TException : Exception
{
    try { action(); }
    catch (TException) { return; }
    throw new InvalidOperationException("Accepted " + name);
}
