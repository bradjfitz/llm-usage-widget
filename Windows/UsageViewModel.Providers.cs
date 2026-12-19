using System.Windows;

namespace ChatGPTUsage.Windows;

public sealed partial class UsageViewModel
{
    public bool ShowChatGPT { get; private set; }
    public bool ShowClaude { get; private set; }
    public Visibility ChatGptVisibility => VisibleWhen(ShowChatGPT);
    public Visibility ClaudeVisibility => VisibleWhen(ShowClaude);
    public Thickness ProviderSpacing => new(0, 0, ShowChatGPT ? 10 : 0, 0);
    public string OpenProviderText => ShowChatGPT ? "open ChatGPT" : "open Claude";
    private int claudeSelectionGeneration;

    internal void SetProviders(bool chatGpt, bool claude)
    {
        if (!chatGpt && !claude) throw new ArgumentException("Select at least one provider.");
        if (chatGpt == ShowChatGPT && claude == ShowClaude) return;

        // Invalidate late replies without deleting cached data, signing out or losing preferences.
        if (ShowChatGPT != chatGpt)
        {
            codexSelectionGeneration++;
            if (chatGpt) chatGptSchedule.RequestRefresh();
        }
        if (ShowClaude != claude)
        {
            claudeSelectionGeneration++;
            if (claude) claudeSchedule.RequestRefresh();
        }
        ShowChatGPT = chatGpt;
        ShowClaude = claude;
        NotifyDashboard(nameof(ShowChatGPT), nameof(ShowClaude), nameof(ChatGptVisibility),
            nameof(ClaudeVisibility), nameof(ProviderSpacing), nameof(OpenProviderText),
            nameof(HeaderFreshnessVisibility), nameof(RefreshVisibility), nameof(ClaudeChartVisibility),
            nameof(CreditWarningVisibility), nameof(WidgetRemainingVisibility), nameof(TrayText),
            nameof(WidgetToolTip), nameof(CanCheckCodexUpdate), nameof(CanInstallCodexUpdate));
        NotifyClaudeSignInState();
        NotifyCodexSignInState();
    }
}
