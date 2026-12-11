using SabberStoneCore.Campaigns;

// Only the Unity dialog, labels and menu shell are replaced. The invitation, buttons,
// profile writes and overview callbacks run the same code as the installed plugin.
internal sealed partial class NativeCampaignMenu
{
    private readonly Func<string, CampaignRules> FindRules;
    private NativeCampaignProfile profile;
    private enum Screen { EraChanges }
    internal sealed record Row(string Id, string Label, Action Action, bool refresh);
    internal NativeCampaignMenu(Func<string, CampaignRules> find) => FindRules = find;
    internal void Use(NativeCampaignProfile value) => profile = value;
    private CampaignRules NextRules => FindRules(CampaignEraCatalog.Installed.Next(profile.Rules.EraId)?.Id ?? "");
    internal void ManualAdvance() => ConfirmAdvance();
    internal IEnumerable<Row> ChangeList => EraChangeRows();
    private static string CardName(string id) => id;
    internal string TitleOf(string id) => EraTitle(id);
    private static string EraTitle(string id)
    {
        var era = CampaignEraCatalog.Installed.Find(id);
        return NativeCampaignText.Local(era.Title, era.EnglishTitle);
    }
    private void CloseToHub() { }
    internal bool OpenedChanges { get; private set; }
    private void Open(Screen screen) => OpenedChanges = screen == Screen.EraChanges;
    private static bool IsProfileError(Exception e) => e is IOException or InvalidOperationException;
    private readonly TestLogger log = new();
    private sealed class TestLogger { internal void LogWarning(string message) => throw new Exception(message); }
}

internal static class NativeLanguageOption { internal static string Running; }
internal static class NativeProfileSelector
{
    internal static void CloseCampaign() { }
    internal static void ShowCampaign(NativeCampaignMenu _) { }
}
internal static class NativeCampaignText
{
    internal static string LastBody;
    internal static string Local(string ru, string en) => NativeLanguageOption.Running == "ruRU" ? ru : en;
    internal const string Continue = "Continue", Back = "Back", Campaign = "Campaign";
    internal static void Show(string id, string title, string body, string button) => LastBody = body;
}
internal static class AlertPopup
{
    internal enum Response { CANCEL, CONFIRM }
    internal enum ResponseDisplay { CONFIRM_CANCEL, OK }
    internal sealed class PopupInfo
    {
        internal enum IconSet { None }
        internal IconSet m_iconSet;
        internal string m_id, m_headerText, m_text, m_confirmText, m_cancelText, m_okText;
        internal bool m_keyboardEscIsCancel, m_showAlertIcon;
        internal ResponseDisplay m_responseDisplay;
        internal Action<Response, object> m_responseCallback;
    }
}
internal sealed class DialogManager
{
    internal static AlertPopup.PopupInfo Current { get; private set; }
    private static readonly DialogManager Instance = new();
    internal static DialogManager Get() => Instance;
    internal bool ShowUniquePopup(AlertPopup.PopupInfo popup)
    {
        if (Current != null) return false;
        Current = popup;
        return true;
    }
    internal static AlertPopup.PopupInfo Take(string id)
    {
        var popup = Current;
        if (popup?.m_id != id) throw new InvalidOperationException("Expected dialog " + id);
        Current = null;
        return popup;
    }
}
