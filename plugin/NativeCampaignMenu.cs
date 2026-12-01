#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using SabberStoneCore.Campaigns;

internal sealed class NativeCampaignMenu : IDisposable
{
    private enum Screen { Profiles, Hub, Advance, Adventure, Wing }
    private const int PageSize = 5;
    private readonly CampaignRules startingRules;
    private readonly IReadOnlyDictionary<string, CampaignRules> installedRules;
    private readonly string folder;
    private NativeCampaignProfile profile;
    private Screen screen;
    private int page;
    private IGrouping<(string AdventureId, string WingTitle), CampaignEncounter> wing;

    internal sealed class Row
    {
        internal readonly string Id, Label;
        internal readonly Action Action;
        internal Row(string id, string label, Action action) { Id = id; Label = label; Action = action; }
    }

    internal NativeCampaignProfile Profile => profile;
    internal bool HasProfile => profile != null;
    internal bool AtHub => screen == Screen.Hub;
    internal bool HasModes => HasProfile && (Rules.Encounters.Count != 0 || NextRules != null);
    internal int UnopenedPacks => profile?.UnopenedPacks ?? 0;
    internal bool Playing { get; private set; }
    internal string Status { get; private set; }
    internal string Title => screen switch
    {
        Screen.Profiles => "Историческая кампания · Профили",
        Screen.Advance => "Переход в следующую эпоху",
        Screen.Adventure => "Приключение · " + EraTitle(Rules.EraId),
        Screen.Wing => wing.Key.WingTitle,
        _ => "Историческая кампания"
    };

    private CampaignRules Rules => profile.Rules;

    internal NativeCampaignMenu(IReadOnlyDictionary<string, CampaignRules> rules, string rootProfile)
    {
        installedRules = rules;
        startingRules = rules[CampaignEraCatalog.FirstEraId];
        folder = NativeCampaignProfile.Folder(rootProfile, startingRules);
    }

    internal void ResumeLastProfile()
    {
        try
        {
            string id = NativeCampaignProfile.SelectedId(folder);
            if (id != null) Enter(NativeCampaignProfile.Open(folder, FindRules, id));
        }
        catch (Exception error) when (IsProfileError(error)) { Status = error.Message; }
    }

    internal void OpenProfiles() => Open(Screen.Profiles);
    internal void CloseToHub() { Status = null; Open(Screen.Hub); }
    internal void OpenModes() => Open(Screen.Adventure);

    private CampaignRules FindRules(string id) => id != null && installedRules.TryGetValue(id, out var rules) ? rules : null;
    private CampaignRules NextRules => FindRules(CampaignEraCatalog.Installed.Next(Rules.EraId)?.Id);
    internal static string EraTitle(string id) => CampaignEraCatalog.Installed.Find(id)?.Title ?? id;

    internal IEnumerable<Row> Rows()
    {
        switch (screen)
        {
            case Screen.Profiles:
                var slots = NativeCampaignProfile.List(folder);
                foreach (var row in Pages(slots.Select(slot => new Row("profile." + slot.Id, slot.Error == null ? slot.Name : slot.Name + " · недоступен",
                    slot.Error == null ? () => { if (profile?.Id == slot.Id) CloseToHub(); else Enter(NativeCampaignProfile.Open(folder, FindRules, slot.Id)); }
                        : null)))) yield return row;
                if (slots.Count < ProfileCatalog.MaximumSlots)
                    yield return new Row("profile.new", "Создать профиль", () => Enter(NativeCampaignProfile.Create(folder, startingRules, NewName(slots), NewSeed())));
                yield return HasProfile
                    ? Navigate("back", "Назад", Screen.Hub)
                    : new Row("quit", "Выход", () => UnityEngine.Application.Quit());
                break;
            case Screen.Advance:
                var target = NextRules;
                if (target != null && profile.CanAdvanceTo(target))
                    yield return new Row("era.confirm", "Перейти · " + EraTitle(target.EraId), () =>
                    {
                        profile.AdvanceTo(target);
                        Open(Screen.Adventure);
                        Status = "Открыта эпоха «" + EraTitle(target.EraId) + "». Начат новый рейтинг.";
                    });
                yield return Navigate("back", "Назад", Screen.Adventure);
                break;
            case Screen.Adventure:
                var next = NextRules;
                if (next != null && profile.CanAdvanceTo(next))
                    yield return Navigate("era.advance", "Следующая эпоха · " + EraTitle(next.EraId), Screen.Advance);
                foreach (var group in Rules.Encounters.GroupBy(encounter => (encounter.AdventureId, encounter.WingTitle)))
                {
                    var first = group.First();
                    bool unlocked = profile.IsAdventureUnlocked(first);
                    string label = group.Key.WingTitle + (group.All(profile.HasWonAdventure) ? " · Пройдено"
                        : unlocked ? "" : " · Закрыто");
                    yield return new Row("wing." + first.ScenarioId, label,
                        unlocked ? () => { wing = group; Open(Screen.Wing); } : null);
                }
                yield return Navigate("back", "Назад", Screen.Hub);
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
        try { NativeCampaignProfile.Select(folder, opened.Id); }
        catch { opened.Dispose(); throw; }
        profile?.Dispose();
        profile = opened;
        Open(Screen.Hub);
        if (opened.MigratedAdventureRewardCopies > 0)
            Status = "Выданы награды за пройденные бои · Карт добавлено " + opened.MigratedAdventureRewardCopies;
    }

    private static int NewSeed() => Guid.NewGuid().GetHashCode() & int.MaxValue;

    private static string NewName(IReadOnlyList<NativeCampaignProfile.Slot> slots)
    {
        var names = new HashSet<string>(slots.Select(slot => slot.Name), StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(1, ProfileCatalog.MaximumSlots).Select(i => "Профиль " + i).First(name => !names.Contains(name));
    }

    internal void StartSelectedMatch(NativeCampaignProfile.SavedDeck deck)
    {
        int seed = NewSeed();
        ClientBridge.StartCampaignMatch(profile, Rules.OpponentIds[seed % Rules.OpponentIds.Count], seed, ReturnFromMatch, deck);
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
        NativeCampaignHub.ReturnFromMatch(message);
    }

    internal void Execute(Row row)
    {
        Status = null;
        try { row.Action?.Invoke(); }
        catch (Exception error) when (IsProfileError(error)) { Status = error.Message; }
    }

    private static bool IsProfileError(Exception error) => error is InvalidOperationException || error is IOException ||
        error is InvalidDataException || error is XmlException || error is UnauthorizedAccessException;

    public void Dispose() { profile?.Dispose(); profile = null; }
}
#endif
