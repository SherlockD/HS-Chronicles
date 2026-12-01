#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using EngineCard = SabberStoneCore.Model.Card;

internal sealed class NativeCampaignMenu : IDisposable
{
    private enum Screen { Profiles, Home, Heroes, Deck, Collection, Shop, Pack, Craft, Card, Advance, Adventure, Wing }
    private const int PageSize = 5;
    private readonly CampaignRules startingRules;
    private readonly IReadOnlyDictionary<string, CampaignRules> installedRules;
    private readonly string folder;
    private NativeCampaignProfile profile;
    private Screen screen, cardBack;
    private int page, cardBackPage;
    private EngineCard card;
    private IReadOnlyList<string> revealedPack;
    private IGrouping<(string AdventureId, string WingTitle), CampaignEncounter> wing;

    internal sealed class Row
    {
        internal readonly string Id, Label;
        internal readonly Action Action;
        internal Row(string id, string label, Action action) { Id = id; Label = label; Action = action; }
    }

    internal bool Playing { get; private set; }
    internal string Status { get; private set; }
    internal string Title => screen switch
    {
        Screen.Profiles => "Историческая кампания · Профили",
        Screen.Home => profile.Name + " · " + EraTitle(Rules.EraId),
        Screen.Heroes => "Выбор класса",
        Screen.Deck => CardName(profile.HeroId) + " · " + DeckCount,
        Screen.Collection => "Коллекция · " + profile.Collection.Count,
        Screen.Shop => "Бустеры · " + profile.UnopenedPacks,
        Screen.Pack => "Карты из бустера",
        Screen.Craft => "Крафт · " + profile.Dust + " пыли",
        Screen.Card => CardName(card.Id),
        Screen.Advance => "Переход в следующую эпоху",
        Screen.Adventure => "Приключение · " + EraTitle(Rules.EraId),
        Screen.Wing => wing.Key.WingTitle,
        _ => "Историческая кампания"
    };

    private CampaignRules Rules => profile.Rules;
    private string DeckCount => profile.Deck.Values.Sum() + "/" + Rules.DeckSize;

    internal NativeCampaignMenu(IReadOnlyDictionary<string, CampaignRules> rules, string rootProfile)
    {
        installedRules = rules;
        startingRules = rules[CampaignEraCatalog.FirstEraId];
        folder = NativeCampaignProfile.Folder(rootProfile, startingRules);
    }

    private CampaignRules FindRules(string id) => id != null && installedRules.TryGetValue(id, out var rules) ? rules : null;
    private CampaignRules NextRules => FindRules(CampaignEraCatalog.Installed.Next(Rules.EraId)?.Id);
    private static string EraTitle(string id) => CampaignEraCatalog.Installed.Find(id)?.Title ?? id;

    internal IEnumerable<Row> Rows()
    {
        switch (screen)
        {
            case Screen.Profiles:
                var slots = NativeCampaignProfile.List(folder);
                foreach (var row in Pages(slots.Select(slot => new Row("profile." + slot.Id, slot.Error == null ? slot.Name : slot.Name + " · недоступен",
                    slot.Error == null ? () => Enter(NativeCampaignProfile.Open(folder, FindRules, slot.Id)) : null)))) yield return row;
                if (slots.Count < ProfileCatalog.MaximumSlots)
                    yield return new Row("profile.new", "Создать профиль", () => Enter(NativeCampaignProfile.Create(folder, startingRules, NewName(slots), NewSeed())));
                yield return new Row("quit", "Выход", () => UnityEngine.Application.Quit());
                break;
            case Screen.Home:
                yield return new Row("play", "Рейтинговый матч · " + profile.RankLabel, profile.HasCompleteDeck ? StartMatch : null);
                if (Rules.Encounters.Count != 0) yield return Navigate("adventure", "Приключение", Screen.Adventure);
                var next = NextRules;
                if (next != null && profile.CanAdvanceTo(next))
                    yield return Navigate("era.advance", "Следующая эпоха · " + EraTitle(next.EraId), Screen.Advance);
                yield return Navigate("deck", "Колода · " + DeckCount, Screen.Deck);
                yield return Navigate("collection", "Коллекция", Screen.Collection);
                yield return Navigate("shop", "Бустеры · " + profile.Gold + " золота", Screen.Shop);
                yield return Navigate("craft", "Крафт · " + profile.Dust + " пыли", Screen.Craft);
                yield return new Row("profile.change", "Сменить профиль", () => { Dispose(); Open(Screen.Profiles); });
                break;
            case Screen.Advance:
                var target = NextRules;
                if (target != null && profile.CanAdvanceTo(target))
                    yield return new Row("era.confirm", "Перейти · " + EraTitle(target.EraId), () =>
                    {
                        profile.AdvanceTo(target);
                        Open(Screen.Home);
                        Status = "Открыта эпоха «" + EraTitle(target.EraId) + "». Начат новый рейтинг.";
                    });
                yield return Navigate("back", "В профиль", Screen.Home);
                break;
            case Screen.Adventure:
                foreach (var group in Rules.Encounters.GroupBy(encounter => (encounter.AdventureId, encounter.WingTitle)))
                {
                    var first = group.First();
                    bool unlocked = profile.IsAdventureUnlocked(first);
                    string label = group.Key.WingTitle + (group.All(profile.HasWonAdventure) ? " · Пройдено"
                        : unlocked ? "" : " · Закрыто");
                    yield return new Row("wing." + first.ScenarioId, label,
                        unlocked ? () => { wing = group; Open(Screen.Wing); } : null);
                }
                yield return Navigate("back", "В профиль", Screen.Home);
                break;
            case Screen.Wing:
                foreach (var encounter in wing)
                {
                    bool unlocked = profile.IsAdventureUnlocked(encounter);
                    string label = (encounter.Title ?? CardName(encounter.HeroId)) + (profile.HasWonAdventure(encounter) ? " · Пройдено"
                        : unlocked ? "" : " · Закрыто");
                    yield return new Row("encounter." + encounter.ScenarioId, label,
                        unlocked && profile.HasCompleteDeck ? () => StartAdventure(encounter) : null);
                }
                yield return Navigate("back", "К крыльям", Screen.Adventure);
                break;
            case Screen.Heroes:
                foreach (var row in Pages(Rules.HeroIds.Select(id => new Row("hero." + id, CardName(id),
                    () => { profile.UseStarterDeck(id); Open(Screen.Deck); })))) yield return row;
                yield return Navigate("back", "Назад", Screen.Deck);
                break;
            case Screen.Collection:
            case Screen.Deck:
            case Screen.Craft:
                var owned = profile.Collection;
                var deck = profile.Deck;
                var available = Rules.Cards.All.Where(item => item.Collectible && item.Type is CardType.MINION or CardType.SPELL or CardType.WEAPON);
                if (screen == Screen.Collection) available = available.Where(item => owned.ContainsKey(item.Id));
                if (screen == Screen.Craft) available = available.Where(item => Rules.TryGetCraftCost(item.Id, out _));
                if (screen == Screen.Deck) available = available.Where(item => owned.ContainsKey(item.Id) &&
                    (item.Class == CardClass.NEUTRAL || item.Class == Rules.Cards.FromId(profile.HeroId).Class));
                foreach (var row in Pages(available.OrderBy(item => item.Cost).ThenBy(item => CardName(item.Id), StringComparer.CurrentCulture)
                    .Select(item => new Row("card." + item.Id, CardRow(item, owned, deck), () => SelectCard(item))))) yield return row;
                if (screen == Screen.Deck) yield return Navigate("hero", "Выбрать класс и стартовую колоду", Screen.Heroes);
                yield return Navigate("back", "В профиль", Screen.Home);
                break;
            case Screen.Card:
                if (cardBack == Screen.Deck)
                {
                    int count = Count(profile.Deck, card.Id);
                    int maximum = card.Rarity == Rarity.LEGENDARY ? 1 : 2;
                    bool canAdd = !profile.HasCompleteDeck && count < Math.Min(maximum, Count(profile.Collection, card.Id));
                    yield return new Row("deck.add", "Добавить в колоду", canAdd ? () => profile.ChangeDeck(card.Id, 1) : null);
                    yield return new Row("deck.remove", "Убрать из колоды", count > 0 ? () => profile.ChangeDeck(card.Id, -1) : null);
                }
                if (cardBack == Screen.Craft && Rules.TryGetCraftCost(card.Id, out int cost))
                    yield return new Row("craft.create", "Создать за " + cost + " пыли", profile.Dust >= cost ? () =>
                    {
                        profile.Craft(card.Id);
                        Status = "В коллекции: " + Count(profile.Collection, card.Id);
                    } : null);
                if (cardBack == Screen.Collection && Rules.TryGetDisenchantValue(card.Id, out int refund))
                    yield return new Row("card.disenchant", "Распылить за " + refund + " пыли",
                        Count(profile.Collection, card.Id) > Count(profile.Deck, card.Id) ? () =>
                        {
                            profile.Disenchant(card.Id);
                            Status = "Пыль: " + profile.Dust;
                        } : null);
                yield return new Row("back", "Назад", () => { screen = cardBack; page = cardBackPage; });
                break;
            case Screen.Shop:
                foreach (var offer in Rules.PackOffers)
                {
                    string label = offer.Name == null ? "Купить" : offer.Name;
                    string key = offer.Id == null ? "pack.buy" : "pack.buy." + offer.Id;
                    yield return new Row(key, label + " за " + offer.Gold + " золота",
                        profile.Gold >= offer.Gold ? () => profile.BuyPack(offer.Id) : null);
                }
                yield return new Row("pack.open", "Открыть бустер", profile.UnopenedPacks > 0 ? () =>
                {
                    revealedPack = profile.OpenPack();
                    Open(Screen.Pack);
                } : null);
                yield return Navigate("back", "В профиль", Screen.Home);
                break;
            case Screen.Pack:
                for (int i = 0; i < revealedPack.Count; i++)
                    yield return new Row("pack.card." + i, CardName(revealedPack[i]), null);
                yield return Navigate("back", "К бустерам", Screen.Shop);
                break;
        }
    }

    private IEnumerable<Row> Pages(IEnumerable<Row> source)
    {
        var rows = source.ToArray();
        page = Math.Min(page, Math.Max(0, (rows.Length - 1) / PageSize));
        foreach (var row in rows.Skip(page * PageSize).Take(PageSize)) yield return row;
        if (page > 0) yield return new Row("previous", "Предыдущая страница", () => page--);
        if ((page + 1) * PageSize < rows.Length) yield return new Row("next", "Следующая страница", () => page++);
    }

    private void SelectCard(EngineCard selection)
    {
        card = selection;
        cardBack = screen;
        cardBackPage = page;
        screen = Screen.Card;
        Status = CardRow(card, profile.Collection, profile.Deck);
    }

    private string CardRow(EngineCard item, IReadOnlyDictionary<string, int> owned, IReadOnlyDictionary<string, int> deck)
    {
        string count = " ×" + Count(owned, item.Id);
        if (screen == Screen.Deck || cardBack == Screen.Deck && screen == Screen.Card)
            count = " · " + Count(deck, item.Id) + "/" + Count(owned, item.Id);
        return item.Cost + " · " + CardName(item.Id) + count;
    }

    private static int Count(IReadOnlyDictionary<string, int> values, string id) => values.TryGetValue(id, out int count) ? count : 0;

    private string CardName(string id) => CardName(Rules, id);

    internal static string CardName(CampaignRules rules, string id)
    {
        var definition = DefLoader.Get()?.GetEntityDef(NativeMatch.TransportCardId(rules.Cards.ClientIdFor(id) ?? id));
        return definition == null ? id : CardTextBuilder.GetDefaultCardName(definition) ?? id;
    }

    private Row Navigate(string id, string label, Screen destination) => new Row(id, label, () => Open(destination));
    private void Open(Screen destination) { screen = destination; page = 0; }

    private void Enter(NativeCampaignProfile opened)
    {
        profile = opened;
        Open(Screen.Home);
        if (opened.MigratedAdventureRewardCopies > 0)
            Status = "Выданы награды за пройденные бои · Карт добавлено " + opened.MigratedAdventureRewardCopies;
    }

    private static int NewSeed() => Guid.NewGuid().GetHashCode() & int.MaxValue;

    private static string NewName(IReadOnlyList<NativeCampaignProfile.Slot> slots)
    {
        var names = new HashSet<string>(slots.Select(slot => slot.Name), StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(1, ProfileCatalog.MaximumSlots).Select(i => "Профиль " + i).First(name => !names.Contains(name));
    }

    private void StartMatch()
    {
        int seed = NewSeed();
        ClientBridge.StartCampaignMatch(profile, Rules.OpponentIds[seed % Rules.OpponentIds.Count], seed, ReturnFromMatch);
        Playing = true;
    }

    private void StartAdventure(CampaignEncounter encounter)
    {
        ClientBridge.StartCampaignAdventure(profile, encounter, CardName(encounter.HeroId), NewSeed(), ReturnFromMatch);
        Playing = true;
    }

    private void ReturnFromMatch(string message)
    {
        Playing = false;
        Status = message;
        NativeProfileSelector.ResumeCampaign(this);
    }

    internal void Execute(Row row)
    {
        Status = null;
        try { row.Action?.Invoke(); }
        catch (Exception error) when (error is InvalidOperationException || error is IOException || error is InvalidDataException ||
            error is XmlException || error is UnauthorizedAccessException)
        { Status = error.Message; }
    }

    public void Dispose() { profile?.Dispose(); profile = null; }
}
#endif
