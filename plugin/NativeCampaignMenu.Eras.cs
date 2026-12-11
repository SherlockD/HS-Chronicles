#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Campaigns;

internal sealed partial class NativeCampaignMenu
{
    private CampaignEraOverview overview;

    internal void TryShowEraNotice()
    {
        if (profile == null) return;
        if (profile.OverviewFromEra.Length != 0)
        {
            ShowEraOverview(FindRules(profile.OverviewFromEra));
            return;
        }
        var target = NextRules;
        if (profile.ShouldOfferEra(target)) ShowAdvance(target, automatic: true);
    }

    private void ConfirmAdvance()
    {
        var target = NextRules;
        if (target != null && profile.CanAdvanceTo(target)) ShowAdvance(target, automatic: false);
    }

    private void ShowAdvance(CampaignRules target, bool automatic)
    {
        var current = profile;
        string title = EraTitle(target.EraId);
        DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = "HS_CHRONICLES_ADVANCE_ERA",
            m_headerText = NativeCampaignText.Local("Открыта следующая эпоха", "Next Era Unlocked"),
            m_text = NativeCampaignText.Local($"Перейти в эпоху «{title}»? Рейтинг начнётся с Бронзы 10. Коллекция и колоды сохранятся. Можно перейти позже через меню «Кампания».",
                $"Advance to {title}? Your rank will start at Bronze 10. You keep your collection and decks. You can also advance later from Campaign."),
            m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
            m_confirmText = NativeCampaignText.Local("Перейти", "Advance"),
            m_cancelText = NativeCampaignText.Local("Позже", "Later"), m_keyboardEscIsCancel = true,
            m_responseCallback = (response, _) => {
                if (profile != current || NextRules != target || !profile.CanAdvanceTo(target)) return;
                try
                {
                    if (response != AlertPopup.Response.CONFIRM)
                    {
                        profile.DeferEra(target);
                        return;
                    }
                    profile.AdvanceTo(target);
                    CloseToHub();
                    if (!automatic) NativeProfileSelector.CloseCampaign();
                }
                catch (Exception error) when (IsProfileError(error)) { ReportEraError(error); }
            }
        });
    }

    private void ShowEraOverview(CampaignRules previous)
    {
        if (previous == null) return;
        var current = profile;
        var rules = current.Rules;
        var details = new CampaignEraOverview(previous, rules, NativeLanguageOption.Running == "ruRU");
        int count = details.CardChanges.Count;
        string title = EraTitle(rules.EraId);
        DialogManager.Get()?.ShowUniquePopup(new AlertPopup.PopupInfo {
            m_id = "HS_CHRONICLES_ERA_OVERVIEW",
            m_headerText = NativeCampaignText.Local($"Что нового · {title}", $"What’s New · {title}"),
            m_text = details.Summary, m_showAlertIcon = false, m_iconSet = AlertPopup.PopupInfo.IconSet.None,
            m_responseDisplay = count == 0 ? AlertPopup.ResponseDisplay.OK : AlertPopup.ResponseDisplay.CONFIRM_CANCEL,
            m_okText = NativeCampaignText.Continue,
            m_confirmText = NativeCampaignText.Local($"Изменения карт ({count})", $"Card changes ({count})"),
            m_cancelText = NativeCampaignText.Local("Готово", "Done"), m_keyboardEscIsCancel = true,
            m_responseCallback = (response, _) => {
                if (profile != current || current.Rules != rules || current.OverviewFromEra != previous.EraId) return;
                try
                {
                    current.AcknowledgeEraOverview();
                    if (count > 0 && response == AlertPopup.Response.CONFIRM)
                    {
                        overview = details;
                        Open(Screen.EraChanges);
                        NativeProfileSelector.ShowCampaign(this);
                    }
                }
                catch (Exception error) when (IsProfileError(error)) { ReportEraError(error); }
            }
        });
    }

    private IEnumerable<Row> EraChangeRows()
    {
        foreach (var change in overview.CardChanges.Select(pair =>
            (Id: pair.Key, Name: CardName(pair.Key), Detail: pair.Value)).OrderBy(card => card.Name, StringComparer.CurrentCulture))
        {
            string title = change.Name == change.Id ? change.Id : $"{change.Name} ({change.Id})";
            yield return new Row("era.card." + change.Id, title, () =>
                NativeCampaignText.Show("ERA_CARD", title, change.Detail, NativeCampaignText.Back), refresh: false);
        }
    }

    private void ReportEraError(Exception error)
    {
        log.LogWarning("CAMPAIGN_ERA " + error);
        NativeCampaignText.Show("ERA_FAILED", NativeCampaignText.Campaign,
            NativeCampaignText.Local("Не удалось сохранить выбор. Попробуйте снова.", "Your choice could not be saved. Try again."),
            NativeCampaignText.Back);
    }
}
#endif
