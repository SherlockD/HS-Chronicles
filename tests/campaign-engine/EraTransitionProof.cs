using SabberStoneCore.Campaigns;
using SabberStoneCore.Enums;
using SabberStoneCore.Tasks.PlayerTasks;

internal static class EraTransitionProof
{
    internal static void Run()
    {
        var assets = new Dictionary<string, int>();
        int Resolve(string id, CardType _) => assets.TryGetValue(id, out int value) ? value : assets[id] = assets.Count + 1;
        var rules = CampaignEraCatalog.Installed.Eras.Where(CampaignRules.IsInstalled)
            .Select(era => CampaignRules.Load(era, Resolve)).ToArray();
        Check(rules.Length >= 4, "Expected the three released transitions");
        var folder = Path.Combine(Path.GetTempPath(), "hs-era-notices-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (bool later in new[] { false, true }) CheckRoute(folder, rules, later);
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
    }

    private static void CheckRoute(string folder, CampaignRules[] rules, bool later)
    {
        string slot;
        using (var fresh = NativeCampaignProfile.Create(folder, rules[0], later ? "Later" : "Advance", 42))
            slot = fresh.Id;
        var installed = rules.ToDictionary(r => r.EraId);
        CampaignRules Find(string id) => installed.GetValueOrDefault(id);
        NativeLanguageOption.Running = later ? "enUS" : "ruRU";
        for (int i = 1; i < rules.Length; i++)
        {
            var old = rules[i - 1];
            var target = rules[i];
            var menu = new NativeCampaignMenu(Find);
            using (var before = NativeCampaignProfile.Open(folder, Find, slot))
            {
                menu.Use(before);
                menu.TryShowEraNotice();
                Check(DialogManager.Current == null, "No invitation before Legend");
                for (int seed = 0; seed < 80 && !before.CanAdvanceTo(target); seed++)
                {
                    var game = before.StartMatch(old.OpponentIds[0], seed);
                    Check(game.Process(ConcedeTask.Any(game.Player2)), "Settle ranked win");
                    before.CompleteMatch(game);
                }
                installed.Remove(target.EraId);
                menu.TryShowEraNotice();
                Check(DialogManager.Current == null, "Uninstalled next era cannot be offered");
            }
            installed.Add(target.EraId, target);
            using (var upgraded = NativeCampaignProfile.Open(folder, Find, slot))
            {
                menu.Use(upgraded);
                menu.TryShowEraNotice();
                var offer = DialogManager.Take("HS_CHRONICLES_ADVANCE_ERA");
                Check(offer.m_text.Contains(menu.TitleOf(target.EraId)) &&
                    offer.m_cancelText == (later ? "Later" : "Позже"), "Correct target and language");
                offer.m_responseCallback(later ? AlertPopup.Response.CANCEL : AlertPopup.Response.CONFIRM, null);
            }
            if (later)
            {
                using var deferred = NativeCampaignProfile.Open(folder, Find, slot);
                menu.Use(deferred);
                menu.TryShowEraNotice();
                Check(DialogManager.Current == null && deferred.Rules == old && deferred.CanAdvanceTo(target),
                    "Later survives restart and keeps the manual transition unlocked");
                menu.ManualAdvance();
                DialogManager.Take("HS_CHRONICLES_ADVANCE_ERA").m_responseCallback(AlertPopup.Response.CONFIRM, null);
            }
            using (var after = NativeCampaignProfile.Open(folder, Find, slot))
            {
                menu.Use(after);
                Check(after.Rules == target && after.RankLabel == "Bronze 10", "Advance uses the same slot and resets the rank");
                menu.TryShowEraNotice();
                var welcome = DialogManager.Take("HS_CHRONICLES_ERA_OVERVIEW");
                var overview = new CampaignEraOverview(old, target, !later);
                Check(welcome.m_text == overview.Summary && welcome.m_headerText.Contains(menu.TitleOf(target.EraId)),
                    "Pending overview survives restarting immediately after the advance");
                CheckOverview(target.EraId, overview, later);
                bool openCards = overview.CardChanges.Count > 0 && !later;
                welcome.m_responseCallback(openCards ? AlertPopup.Response.CONFIRM : AlertPopup.Response.CANCEL, null);
                Check(menu.OpenedChanges == openCards, "The overview can be closed or opened for detail");
                if (openCards)
                {
                    var rows = menu.ChangeList.ToArray();
                    Check(rows.Length == overview.CardChanges.Count, "Display every changed card");
                    foreach (var row in rows)
                    {
                        row.Action();
                        string id = row.Id.Substring("era.card.".Length);
                        Check(NativeCampaignText.LastBody == overview.CardChanges[id], "Card detail matches the two catalogs");
                    }
                }
            }
            using var reopened = NativeCampaignProfile.Open(folder, Find, slot);
            menu.Use(reopened);
            menu.TryShowEraNotice();
            Check(DialogManager.Current == null && reopened.OverviewFromEra == "", "Acknowledged overview stays closed");
            Console.WriteLine($"Passed {old.EraId} -> {target.EraId}, {(later ? "defer/restart/manual" : "automatic acceptance")}, {NativeLanguageOption.Running}.");
        }
    }

    private static void CheckOverview(string target, CampaignEraOverview view, bool english)
    {
        string id;
        switch (target)
        {
            case "curse-of-naxxramas":
                Check(view.AddedCards == 30 && view.Summary.Contains("5") && view.CardChanges["CS2_237"].Contains("2 → 5")
                    && view.CardChanges["EX1_116"].Contains("4 → 5"), "Naxxramas cards, wings and stat changes");
                id = "EX1_536";
                break;
            case "goblins-vs-gnomes":
                Check(view.AddedCards == 123 && view.Summary.Contains("100") && view.CardChanges["EX1_308"].Contains("0 → 1")
                    && view.CardChanges["EX1_006"].Contains(english ? "Mech" : "механизм"), "GvG pack, tribe and mana changes");
                id = "EX1_112";
                break;
            case "blackrock-mountain":
                Check(view.AddedCards == 31 && view.Summary.Contains("5") && view.CardChanges.Count == 1, "Blackrock cards and wings");
                id = "FP1_028";
                break;
            default: return;
        }
        string note = view.CardChanges[id];
        Check(english ? note.All(c => c < 'А' || c > 'я') : note.Any(c => c >= 'А' && c <= 'я'),
            "Effect changes use the chosen language");
    }

    private static void Check(bool success, string message)
    {
        if (!success) throw new InvalidOperationException(message);
    }
}
