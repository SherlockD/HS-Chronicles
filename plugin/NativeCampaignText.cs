#if ENGINE_SOURCE
using System.Linq;
using SabberStoneCore.Campaigns;

internal static class NativeCampaignText
{
    internal static string Local(string ru, string en) => NativeLanguageOption.Running == "ruRU" ? ru : en;
    internal static string Shop => Local("Магазин", "Shop");
    internal static string Packs => Local("Комплекты", "Packs");
    internal static string Deck => Local("Колода", "Deck");
    internal static string Campaign => Local("Кампания", "Campaign");
    internal static string Roadmap => Local("Дорожка наград", "Rewards Track");
    internal static string Quests => Local("Задания эпохи", "Era Quests");
    internal static string QuestTitle(CampaignMission mission) => Local(mission.TitleRu, mission.TitleEn);
    internal static string QuestGoalWithReward(CampaignMission mission) => Local(mission.GoalRu, mission.GoalEn) + "\n" +
        Local($"Свитки ×{mission.Scrolls}", $"Scrolls ×{mission.Scrolls}");
    internal static string ThemeSummary(NativeCampaignProfile profile, string era, CampaignRoadmapReward reward)
    {
        var theme = profile.RewardThemes(era).FirstOrDefault(deck => deck.Id == reward.ClaimedTheme);
        if (reward.ClaimedTheme != null) return theme == null ? reward.ClaimedTheme : ThemeName(theme);
        return Local("Выберите направление", "Choose a deck theme");
    }

    internal static string ThemeName(CampaignMetaDeck deck) => Local(deck.Name, deck.Id switch
    {
        "classic-zoo" => "Zoo Warlock",
        "classic-neo-ramp" => "Neo-Ramp Druid",
        "classic-token" => "Token Druid",
        "classic-tempo-shaman" => "Tempo Shaman",
        "classic-face-hunter" => "Face Hunter",
        "classic-control-warrior" => "Control Warrior",
        "classic-shockadin" => "Aggro Paladin",
        "classic-miracle" => "Miracle Rogue",
        "classic-handlock" => "Handlock",
        "classic-freeze" => "Freeze Mage",
        "classic-backspace" => "Backspace Rogue",
        "classic-beast-hunter" => "Midrange Hunter",
        "classic-control-paladin" => "Control Paladin",
        "classic-control-priest" => "Control Priest",
        "classic-murloc" => "Murloc Warlock",
        "classic-freeze-group" => "Cycle Freeze Mage",
        "classic-handlock-realz" => "Jaraxxus Handlock",
        "classic-miracle-realz" => "Charge Miracle Rogue",
        "classic-shaman-rdu" => "Overload Shaman",
        "classic-token-reynad" => "Aggro Token Druid",
        "deathrattle-hunter" => "Deathrattle Hunter",
        "secret-mage" => "Secret Mage",
        "naxx-zoo" => "Zoo Warlock",
        "naxx-control-priest" => "Deathrattle Priest",
        "naxx-tempo-shaman" => "Tempo Shaman",
        "naxx-control-warrior" => "Control Warrior",
        "naxx-neo-ramp" => "Ramp Druid",
        "naxx-miracle" => "Miracle Rogue",
        "naxx-handlock" => "Handlock",
        "naxx-freeze" => "Freeze Mage",
        "gvg-control-warrior" => "Control Warrior",
        "gvg-mech-shaman" => "Mech Shaman",
        "gvg-oil-rogue" => "Oil Rogue",
        "gvg-mech-mage" => "Mech Mage",
        "gvg-recruit-paladin" => "Silver Hand Paladin",
        "gvg-deathrattle-hunter" => "Deathrattle Hunter",
        "gvg-face-hunter" => "Face Hunter",
        "gvg-combo-druid" => "Combo Druid",
        "gvg-demon-zoo" => "Demon Zoo Warlock",
        "gvg-control-priest" => "Control Priest",
        _ => deck.Name
    });
    internal static string Adventures => Local("Приключения", "Adventures");
    internal static string Profiles => Local("Профили кампании", "Campaign Profiles");
    internal static string Back => NativeStrings.Get("GLOBAL_BACK", Local("Назад", "Back"));
    internal static string Continue => NativeStrings.Get("GLOBAL_CONTINUE", Local("Продолжить", "Continue"));
    internal static string MatchInterrupted => Local("Бой прервался. Запустите его снова.", "The match was interrupted. Start it again.");
    internal static string ShopUnavailable => Local("Магазин не открылся. Попробуйте открыть его снова.",
        "The shop could not open. Try opening it again.");
    internal static string NotEnoughGold => Local("Не хватает золота.", "You need more gold.");
    internal static string PurchaseFailed => Local("Покупка не завершилась. Вернитесь в магазин и попробуйте снова.",
        "The purchase could not finish. Return to the shop and try again.");
    internal static string PurchaseRefresh => Local("Откройте магазин заново, чтобы увидеть результат покупки.",
        "Reopen the shop to see the result of your purchase.");
    internal static string PackFailed => Local("Комплект не открылся. Вернитесь к комплектам и попробуйте снова.",
        "The pack could not open. Return to your packs and try again.");
    internal static string PackRevealFailed => Local("Карты добавлены в коллекцию, но показ не загрузился.",
        "The cards were added to your collection, but the reveal failed to load.");
    internal static string DeckChangeFailed => Local("Не удалось изменить колоду. Откройте коллекцию и проверьте колоду.",
        "The deck could not be changed. Open your collection and check the deck.");
    internal static string ChooseCompleteDeck => Local("Выберите полную колоду и попробуйте снова.",
        "Choose a complete deck and try again.");
    internal static string ProfileUnavailable => Local("Профиль не открылся. Выберите другой или попробуйте снова.",
        "The profile could not open. Choose another profile or try again.");

    internal static bool Show(string id, string title, string body, string button) =>
        DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = "HS_CHRONICLES_" + id, m_headerText = title, m_text = body, m_showAlertIcon = false,
            m_iconSet = AlertPopup.PopupInfo.IconSet.None, m_responseDisplay = AlertPopup.ResponseDisplay.OK,
            m_okText = button
        }) == true;
}
#endif
