#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml;
using BepInEx.Logging;
using SabberStoneCore.Campaigns;

internal sealed class NativeCampaignMenu : IDisposable
{
    private enum Screen { Profiles, Hub, Campaign, Quests, Roadmaps, Roadmap, RoadmapThemes, Recipes, Recipe, Adventures, AdventureModes, Wings, Bosses, AdventureDecks }
    private const int PageSize = 5;
    private readonly CampaignRules startingRules;
    private readonly IReadOnlyDictionary<string, CampaignRules> installedRules;
    private readonly string folder;
    private readonly ManualLogSource log;
    private NativeCampaignProfile profile;
    private Screen screen;
    private int page;
    private string adventureId, roadmapEra;
    private int themeLevel;
    private CampaignMetaDeck recipe;
    private Screen wingsBack;
    private CampaignEncounterMode encounterMode;
    private CampaignEncounter deckEncounter;
    private IGrouping<(string AdventureId, string WingTitle), CampaignEncounter> wing;

    internal sealed class Row
    {
        internal readonly string Id, Label;
        internal readonly Action Action;
        internal readonly bool Selected, Refresh;
        internal Row(string id, string label, Action action, bool selected = false, bool refresh = true)
        { Id = id; Label = label; Action = action; Selected = selected; Refresh = refresh; }
    }

    internal NativeCampaignProfile Profile => profile;
    internal bool HasProfile => profile != null;
    internal bool AtHub => screen == Screen.Hub;
    internal bool AtProfiles => screen == Screen.Profiles;
    internal bool HasModes => HasProfile && (RoadmapEras().Any() || Rules.Encounters.Count != 0 || NextRules != null);
    internal int UnopenedPacks => profile?.UnopenedPacks ?? 0;
    internal bool Playing { get; private set; }
    private string status;
    internal string Status
    {
        get => status ?? (screen == Screen.RoadmapThemes ? NativeCampaignText.Local(
            "Одна случайная карта эпохи и до четырёх карт для выбранной колоды.",
            "One random era card and up to four cards targeted to your chosen deck per pack.") : null);
        private set => status = value;
    }
    internal string Title => screen switch
    {
        Screen.Profiles => NativeCampaignText.Profiles,
        Screen.Quests => NativeCampaignText.Quests,
        Screen.Roadmaps => NativeCampaignText.Roadmap,
        Screen.Roadmap => RoadmapTitle(),
        Screen.RoadmapThemes => NativeCampaignText.Local("Выберите направление комплектов", "Choose a pack theme"),
        Screen.Recipes => NativeCampaignText.Local("Рецепты колод", "Deck Recipes"),
        Screen.Recipe => NativeCampaignText.Local("Недостающие карты", "Missing Cards"),
        Screen.Adventures => NativeCampaignText.Adventures,
        Screen.Wings or Screen.AdventureModes => AdventureTitle(adventureId),
        Screen.Bosses => NativeCampaignText.Local(wing.Key.WingTitle, wing.First().EnglishWingTitle),
        Screen.AdventureDecks => NativeCampaignText.Local("Выберите колоду", "Choose a Deck"),
        _ => NativeCampaignText.Campaign
    };

    private string RoadmapTitle()
    {
        var track = profile.Roadmap(roadmapEra);
        int total = track.Rewards.Last().Scrolls;
        return NativeCampaignText.Local($"Свитки {track.Scrolls}/{total}", $"Scrolls {track.Scrolls}/{total}");
    }

    private CampaignRules Rules => profile.Rules;

    internal NativeCampaignMenu(IReadOnlyDictionary<string, CampaignRules> rules, string rootProfile, ManualLogSource logger)
    {
        installedRules = rules;
        startingRules = rules[CampaignEraCatalog.FirstEraId];
        folder = NativeCampaignProfile.Folder(rootProfile, startingRules);
        log = logger;
    }

    internal void ResumeLastProfile()
    {
        try
        {
            string id = NativeCampaignProfile.SelectedId(folder);
            if (id != null) Enter(NativeCampaignProfile.Open(folder, FindRules, id));
        }
        catch (Exception error) when (IsProfileError(error))
        {
            log.LogWarning("CAMPAIGN_PROFILE_RESUME " + error);
            Status = NativeCampaignText.ProfileUnavailable;
        }
    }

    internal void OpenProfiles() => Open(Screen.Profiles);
    internal void CloseToHub() { Status = null; Open(Screen.Hub); }
    internal void OpenModes() => Open(Screen.Campaign);

    private void OpenAdventures()
    {
        var adventures = Rules.Encounters.Select(encounter => encounter.AdventureId).Distinct().Take(2).ToArray();
        if (adventures.Length == 1) OpenAdventure(adventures[0], Screen.Campaign);
        else Open(Screen.Adventures);
    }

    internal bool Back()
    {
        if (screen == Screen.AdventureDecks) Open(Screen.Bosses);
        else if (screen == Screen.Bosses) Open(Screen.Wings);
        else if (screen == Screen.Wings) Open(WingParent);
        else if (screen == Screen.AdventureModes) Open(wingsBack);
        else if (screen == Screen.Roadmap) Open(Screen.Roadmaps);
        else if (screen == Screen.RoadmapThemes) OpenRoadmap(roadmapEra);
        else if (screen == Screen.Recipe) Open(Screen.Recipes);
        else if (screen is Screen.Quests or Screen.Roadmaps or Screen.Recipes or Screen.Adventures) Open(Screen.Campaign);
        else CloseToHub();
        return AtHub;
    }

    private CampaignRules FindRules(string id) => id != null && installedRules.TryGetValue(id, out var rules) ? rules : null;
    private CampaignRules NextRules => FindRules(CampaignEraCatalog.Installed.Next(Rules.EraId)?.Id);
    private IEnumerable<string> RoadmapEras() => CampaignEraCatalog.Installed.Eras.TakeWhile(era => era.Id != Rules.EraId)
        .Select(era => era.Id).Append(Rules.EraId).Reverse().Where(id => FindRules(id)?.Content.HasMissions == true);
    internal static string EraTitle(string id) => CampaignEraCatalog.Installed.Find(id)?.Title ?? id;

    private static string AdventureTitle(string id)
    {
        var adventure = CampaignEraCatalog.Installed.FindAdventure(id);
        return adventure == null ? id : NativeCampaignText.Local(adventure.Title, adventure.EnglishTitle ?? adventure.Title);
    }

    private void OpenAdventure(string id, Screen back)
    {
        adventureId = id;
        wingsBack = back;
        if (Rules.Encounters.Any(e => e.AdventureId == id && e.Mode != CampaignEncounterMode.Normal))
            Open(Screen.AdventureModes);
        else OpenAdventureMode(CampaignEncounterMode.Normal);
    }

    private void OpenAdventureMode(CampaignEncounterMode mode)
    {
        encounterMode = mode;
        if (NativeCampaignAdventure.TryOpen(profile, adventureId, StartAdventure, mode)) CloseToHub();
        else Open(Screen.Wings);
    }

    private Screen WingParent => Rules.Encounters.Any(e => e.AdventureId == adventureId &&
        e.Mode != CampaignEncounterMode.Normal) ? Screen.AdventureModes : wingsBack;

    private static string ModeTitle(CampaignEncounterMode mode) => mode switch
    {
        CampaignEncounterMode.ClassChallenge => NativeCampaignText.Local("Классовые испытания", "Class Challenges"),
        CampaignEncounterMode.Heroic => NativeCampaignText.Local("Героический режим", "Heroic"),
        _ => NativeCampaignText.Local("Обычный режим", "Normal")
    };

    private void OpenRoadmap(string era)
    {
        if (NativeCampaignQuests.TrackAvailable)
        {
            CloseToHub();
            NativeCampaignQuests.QueueRoadmap(profile, era);
            return;
        }
        roadmapEra = era;
        Open(Screen.Roadmap);
        var rewards = profile.Roadmap(era).Rewards;
        int first = Array.FindIndex(rewards.ToArray(), reward => !reward.Claimed);
        page = Math.Max(0, first) / PageSize;
        log.LogInfo("CAMPAIGN_NATIVE roadmap era=" + era);
    }

    internal void OpenRoadmapThemes(string era, int level)
    {
        roadmapEra = era;
        themeLevel = level;
        Open(Screen.RoadmapThemes);
    }

    private void ClaimRoadmapReward(int level, string themeId = null)
    {
        profile.ClaimRoadmapReward(roadmapEra, level, themeId);
        log.LogInfo("CAMPAIGN_NATIVE roadmap claimed era=" + roadmapEra + " level=" + (level + 1));
        if (themeId != null) OpenRoadmap(roadmapEra);
        try { NativeCampaignScreens.PublishBoosters(); }
        catch (Exception error) { log.LogWarning("CAMPAIGN_NATIVE saved reward pack display: " + error); }
    }

    private Row RewardRow(CampaignRoadmapReward reward, int level)
    {
        string title = reward.ChooseTheme
            ? $"{reward.Scrolls} → {NativeCampaignText.ThemeSummary(profile, roadmapEra, reward)} ×{reward.Packs}"
            : NativeCampaignText.Local($"{reward.Scrolls} → {reward.Packs} пак.", $"{reward.Scrolls} → {reward.Packs} pack(s)");
        string state = reward.Claimed ? NativeCampaignText.Local(" · Получено", " · Claimed")
            : reward.Unlocked ? NativeCampaignText.Local(" · Забрать", " · Claim") : NativeCampaignText.Local(" · Закрыто", " · Locked");
        return new Row("roadmap.reward." + (level + 1), title + state,
            reward.Unlocked && !reward.Claimed
                ? () => { if (reward.ChooseTheme) OpenRoadmapThemes(roadmapEra, level); else ClaimRoadmapReward(level); }
                : null);
    }

    private void ConfirmAdvance()
    {
        var target = NextRules;
        if (target == null || !profile.CanAdvanceTo(target)) return;
        var current = profile;
        string title = EraTitle(target.EraId);
        DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = "HS_CHRONICLES_ADVANCE_ERA",
            m_headerText = NativeCampaignText.Local("Следующая эпоха", "Next Era"),
            m_text = NativeCampaignText.Local($"Перейти в эпоху «{title}»? В новой эпохе рейтинг начнётся заново.",
                $"Advance to {title}? Your rank starts over in the new era."),
            m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
            m_confirmText = NativeCampaignText.Local("Перейти", "Advance"),
            m_cancelText = NativeCampaignText.Back, m_keyboardEscIsCancel = true,
            m_responseCallback = (response, _) => {
                if (response != AlertPopup.Response.CONFIRM || profile != current || NextRules != target || !profile.CanAdvanceTo(target)) return;
                try
                {
                    profile.AdvanceTo(target);
                    CloseToHub();
                    NativeProfileSelector.CloseCampaign();
                }
                catch (Exception error) when (IsProfileError(error))
                {
                    log.LogWarning("CAMPAIGN_ADVANCE_ERA " + error);
                    NativeCampaignText.Show("ERA_FAILED", NativeCampaignText.Campaign,
                        NativeCampaignText.Local("Не удалось перейти в новую эпоху. Попробуйте снова.",
                            "The next era could not open. Try again."), NativeCampaignText.Back);
                }
            }
        });
    }

    internal IEnumerable<Row> Rows()
    {
        switch (screen)
        {
            case Screen.Profiles:
                var slots = NativeCampaignProfile.List(folder);
                foreach (var row in Pages(slots.Select(slot => new Row("profile." + slot.Id, slot.Error == null ? slot.Name :
                    slot.Name + NativeCampaignText.Local(" · недоступен", " · unavailable"),
                    slot.Error == null ? () => { if (profile?.Id == slot.Id) CloseToHub(); else Enter(NativeCampaignProfile.Open(folder, FindRules, slot.Id)); }
                        : null, selected: profile?.Id == slot.Id)))) yield return row;
                if (slots.Count < ProfileCatalog.MaximumSlots)
                    yield return new Row("profile.new", NativeCampaignText.Local("Создать профиль", "Create Profile"),
                        () => Enter(NativeCampaignProfile.Create(folder, startingRules, NewName(slots), NewSeed())));
                yield return HasProfile
                    ? Navigate("back", NativeCampaignText.Back, Screen.Hub)
                    : new Row("quit", NativeStrings.Get("GLOBAL_QUIT", NativeCampaignText.Local("Выход", "Quit")), () => UnityEngine.Application.Quit());
                break;
            case Screen.Campaign:
                if (profile.HasMissions)
                    yield return Navigate("quests", NativeCampaignText.Quests, Screen.Quests);
                if (RoadmapEras().Any())
                    yield return Navigate("roadmaps", NativeCampaignText.Roadmap, Screen.Roadmaps);
                if (profile.SavedDecks.Any(deck => deck.Recipe != null))
                    yield return Navigate("recipes", NativeCampaignText.Local("Рецепты колод", "Deck Recipes"), Screen.Recipes);
                if (Rules.Encounters.Count != 0)
                    yield return new Row("adventures", NativeCampaignText.Adventures, OpenAdventures);
                var next = NextRules;
                if (next != null)
                {
                    bool canAdvance = profile.CanAdvanceTo(next);
                    yield return new Row("era.advance", NativeCampaignText.Local("Следующая эпоха · ", "Next Era · ")
                        + EraTitle(next.EraId) + State(false, canAdvance), canAdvance ? ConfirmAdvance : null, refresh: false);
                }
                yield return Navigate("back", NativeCampaignText.Back, Screen.Hub);
                break;
            case Screen.Quests:
                foreach (var row in Pages(profile.JournalMissions.Select(QuestRow))) yield return row;
                yield return Navigate("back", NativeCampaignText.Back, Screen.Campaign);
                break;
            case Screen.Roadmaps:
                foreach (string id in RoadmapEras())
                {
                    int ready = profile.Roadmap(id).Rewards.Count(reward => reward.Unlocked && !reward.Claimed);
                    string label = EraTitle(id) + (ready > 0 ? NativeCampaignText.Local($" · Награды ×{ready}", $" · Rewards ×{ready}") : "");
                    yield return new Row("roadmap." + id, label, () => OpenRoadmap(id));
                }
                yield return Navigate("back", NativeCampaignText.Back, Screen.Campaign);
                break;
            case Screen.Roadmap:
                foreach (var row in Pages(profile.Roadmap(roadmapEra).Rewards.Select(RewardRow))) yield return row;
                yield return Navigate("back", NativeCampaignText.Back, Screen.Roadmaps);
                break;
            case Screen.RoadmapThemes:
                foreach (var row in Pages(profile.RewardThemes(roadmapEra).Select(deck =>
                    new Row("theme." + deck.Id, NativeCampaignText.ThemeName(deck), () => ClaimRoadmapReward(themeLevel, deck.Id)))))
                    yield return row;
                yield return new Row("back", NativeCampaignText.Back, () => OpenRoadmap(roadmapEra));
                break;
            case Screen.Recipes:
                foreach (var row in Pages(PurchasedRecipes())) yield return row;
                yield return Navigate("back", NativeCampaignText.Back, Screen.Campaign);
                break;
            case Screen.Recipe:
                foreach (var row in Pages(MissingRecipeCards())) yield return row;
                yield return Navigate("back", NativeCampaignText.Back, Screen.Recipes);
                break;
            case Screen.Adventures:
                foreach (string id in Rules.Encounters.Select(encounter => encounter.AdventureId).Distinct())
                    yield return new Row("adventure." + id, AdventureTitle(id), () => OpenAdventure(id, Screen.Adventures));
                yield return Navigate("back", NativeCampaignText.Back, Screen.Campaign);
                break;
            case Screen.AdventureModes:
                foreach (var mode in Rules.Encounters.Where(e => e.AdventureId == adventureId).Select(e => e.Mode).Distinct())
                    yield return new Row("adventure.mode." + mode, ModeTitle(mode), () => OpenAdventureMode(mode));
                yield return Navigate("back", NativeCampaignText.Back, wingsBack);
                break;
            case Screen.Wings:
                foreach (var group in Rules.Encounters.Where(encounter => encounter.AdventureId == adventureId)
                    .GroupBy(encounter => (encounter.AdventureId, encounter.WingTitle)))
                {
                    var first = group.First();
                    var inMode = group.Where(e => e.Mode == encounterMode).ToArray();
                    if (inMode.Length == 0) continue;
                    bool unlocked = inMode.Any(profile.IsAdventureUnlocked);
                    bool forSale = first.WingGold > 0 && !profile.IsAdventureUnlocked(first) && encounterMode == CampaignEncounterMode.Normal;
                    string label = NativeCampaignText.Local(group.Key.WingTitle, first.EnglishWingTitle) + (forSale ? NativeCampaignText.Local($" · {first.WingGold} золота", $" · {first.WingGold} gold")
                        : State(inMode.All(profile.HasWonAdventure), unlocked));
                    yield return new Row("wing." + first.ScenarioId, label,
                        unlocked ? () => { wing = group; Open(Screen.Bosses); }
                        : forSale && profile.CanBuyWing(first) ? () => NativeCampaignAdventure.ConfirmWing(profile, first, () => Open(Screen.Wings)) : null);
                }
                yield return Navigate("back", NativeCampaignText.Back, WingParent);
                break;
            case Screen.Bosses:
                bool hasDeck = profile.HasCompleteAdventureDeck;
                foreach (var encounter in wing.Where(e => e.Mode == encounterMode))
                {
                    bool unlocked = profile.IsAdventureUnlocked(encounter);
                    string label = (encounter.Title == null ? CardName(encounter.HeroId) : NativeCampaignText.Local(encounter.Title, encounter.EnglishTitle)) +
                        State(profile.HasWonAdventure(encounter), unlocked);
                    yield return new Row("encounter." + encounter.ScenarioId, label,
                        unlocked && (hasDeck || encounter.PlayerHeroId != null) ? () => ChooseBoss(encounter) : null);
                }
                yield return Navigate("back", NativeCampaignText.Back, Screen.Wings);
                break;
            case Screen.AdventureDecks:
                foreach (var row in Pages(profile.AdventureDeckChoices().Select(deck => new Row("adventure.deck." + deck.Id,
                    deck.Name + " · " + CardName(deck.Hero), () => StartAdventure(deckEncounter, deck))))) yield return row;
                yield return Navigate("back", NativeCampaignText.Back, Screen.Bosses);
                break;
        }
    }

    private static Row QuestRow(CampaignMissionProgress progress)
    {
        var mission = progress.Mission;
        string title = NativeCampaignText.QuestTitle(mission);
        string count = $"{progress.Value}/{mission.Target}";
        string state = progress.Completed ? NativeCampaignText.Local("Выполнено", "Completed") : count;
        string detail = NativeCampaignText.QuestGoalWithReward(mission) + "\n" +
            NativeCampaignText.Local($"Прогресс {count}", $"Progress {count}");
        return new Row("quest." + mission.Key, $"{title} · {state}",
            () => NativeCampaignText.Show("QUEST_" + mission.Key, title, detail, NativeCampaignText.Back), refresh: false);
    }

    private IEnumerable<Row> PurchasedRecipes()
    {
        foreach (var saved in profile.SavedDecks.Where(deck => deck.Recipe != null))
        {
            var parts = saved.Recipe.Split('/');
            if (parts.Length != 2) continue;
            var offer = FindRules(parts[0])?.MetaDecks.SingleOrDefault(deck => deck.Id == parts[1]);
            if (offer != null)
                yield return new Row("recipe." + saved.Id, saved.Name, () => { recipe = offer; Open(Screen.Recipe); });
        }
    }

    private IEnumerable<Row> MissingRecipeCards()
    {
        var owned = recipe.OwnedCopies(profile.Collection);
        bool hasMissing = false;
        foreach (var card in recipe.Cards)
        {
            owned.TryGetValue(card.Key, out int count);
            if (count == card.Value) continue;
            hasMissing = true;
            string name = CardName(card.Key);
            string label = name == card.Key ? name : $"{name} ({card.Key})";
            yield return new Row("missing." + card.Key, $"{label} ×{card.Value - count}", null);
        }
        if (!hasMissing)
            yield return new Row("recipe.complete", NativeCampaignText.Local("Все карты собраны", "Recipe complete"), null);
    }

    private static string State(bool completed, bool unlocked) => completed
        ? NativeCampaignText.Local(" · Пройдено", " · Completed")
        : unlocked ? "" : NativeCampaignText.Local(" · Закрыто", " · Locked");

    private IEnumerable<Row> Pages(IEnumerable<Row> source)
    {
        var rows = source.ToArray();
        page = Math.Min(page, Math.Max(0, (rows.Length - 1) / PageSize));
        foreach (var row in rows.Skip(page * PageSize).Take(PageSize)) yield return row;
        if (page > 0) yield return new Row("previous", NativeCampaignText.Local("Предыдущая страница", "Previous Page"), () => page--);
        if ((page + 1) * PageSize < rows.Length)
            yield return new Row("next", NativeCampaignText.Local("Следующая страница", "Next Page"), () => page++);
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
        if (opened.MigratedAdventureProgress || opened.MigratedAdventureRewardCopies > 0)
            Status = NativeCampaignText.Local("Награды и задания за пройденные бои обновлены.",
                "Rewards and quests for completed encounters have been updated.");
    }

    private static int NewSeed() => Guid.NewGuid().GetHashCode() & int.MaxValue;

    private static string NewName(IReadOnlyList<NativeCampaignProfile.Slot> slots)
    {
        var names = new HashSet<string>(slots.Select(slot => slot.Name), StringComparer.OrdinalIgnoreCase);
        return Enumerable.Range(1, ProfileCatalog.MaximumSlots).Select(i => NativeCampaignText.Local("Профиль ", "Profile ") + i)
            .First(name => !names.Contains(name));
    }

    internal void StartSelectedMatch(NativeCampaignProfile.SavedDeck deck)
    {
        int seed = NewSeed();
        ClientBridge.StartCampaignMatch(profile, seed, ReturnFromMatch, deck);
        Playing = true;
    }

    private void ChooseBoss(CampaignEncounter encounter)
    {
        if (NativeCampaignAdventure.UsesDeckPicker(encounter))
        {
            deckEncounter = encounter;
            Open(Screen.AdventureDecks);
        }
        else StartAdventure(encounter, null);
    }

    private void StartAdventure(CampaignEncounter encounter, NativeCampaignProfile.SavedDeck deck)
    {
        if (encounter.PlayerHeroId == null && !NativeCampaignAdventure.UsesDeckPicker(encounter))
            deck = profile.ResolveAdventureDeck(Options.Get().GetLong(global::Option.LAST_CUSTOM_DECK_CHOSEN, 0));
        ClientBridge.StartCampaignAdventure(profile, encounter, CardName(encounter.HeroId), NewSeed(), ReturnFromMatch, deck);
        Playing = true;
    }

    private void ReturnFromMatch(string message, bool interrupted)
    {
        Playing = false;
        NativeCampaignHub.ReturnFromMatch(message, interrupted);
    }

    internal void Execute(Row row)
    {
        Status = null;
        try { row.Action?.Invoke(); }
        catch (Exception error) when (IsProfileError(error))
        {
            log.LogWarning("CAMPAIGN_MENU " + row.Id + " " + error);
            Status = screen == Screen.Profiles ? NativeCampaignText.ProfileUnavailable :
                screen is Screen.Roadmap or Screen.RoadmapThemes ? NativeCampaignText.Local("Не удалось забрать награду.", "The reward could not be claimed.")
                : NativeCampaignText.MatchInterrupted;
        }
    }

    private static bool IsProfileError(Exception error) => error is InvalidOperationException || error is IOException ||
        error is InvalidDataException || error is XmlException || error is UnauthorizedAccessException;

    public void Dispose() { profile?.Dispose(); profile = null; }
}
#endif
