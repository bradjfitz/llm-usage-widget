using ChatGPTUsage.Windows;
using System.Windows;

internal static class ProviderTests
{
    public static async Task RunAsync()
    {
        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        var chatReads = 0;
        var claudeReads = 0;
        var snapshot = new UsageSnapshot(new RateLimitSnapshot
        {
            IndividualLimit = new() { RemainingPercent = 40 },
            Credits = new() { HasCredits = true, Balance = "10" }
        }, [], null, null, false);
        var model = new UsageViewModel(() =>
        {
            chatReads++;
            return Task.FromResult(snapshot);
        }, showChatGPT: false)
        {
            FetchClaude = () =>
            {
                claudeReads++;
                return Task.FromResult(new ClaudeUsageResult(
                    [new ClaudeLimit("Session (5h)", 85, null)], null, "test@example.com"));
            }
        };
        await model.RefreshDueAsync();
        await Task.WhenAll(model.RefreshAsync(), model.RefreshClaudeNowAsync(), model.CheckCodexUpdatesAsync());
        Check(chatReads == 0 && claudeReads == 2 && !model.CanCheckCodexUpdate, "Hidden Codex was contacted");
        Check(model.ChatGptVisibility == Visibility.Collapsed && model.ClaudeVisibility == Visibility.Visible &&
            model.OpenProviderText == "open Claude" && model.ProviderSpacing.Right == 0 &&
            model.TrayText.Contains("Claude:") && !model.WidgetToolTip.Contains("ChatGPT"),
            "Claude-only view included ChatGPT");
        model.SetProviders(true, false);
        await model.RefreshDueAsync();
        model.RequestWakeRefresh();
        await model.RefreshDueAsync();
        await model.RefreshClaudeNowAsync();
        Check(chatReads == 2 && claudeReads == 2 && !model.CanRefreshClaude, "Hidden Claude was contacted");
        Check(model.OpenProviderText == "open ChatGPT" && model.ClaudeVisibility == Visibility.Collapsed &&
            model.ClaudeChartVisibility == Visibility.Collapsed && model.TrayText.Contains("ChatGPT:") &&
            !model.WidgetToolTip.Contains("Claude"), "ChatGPT-only view included Claude");
        model.SetProviders(false, true);
        Check(model.CreditWarningVisibility == Visibility.Collapsed &&
            model.WidgetRemainingVisibility == Visibility.Collapsed && !model.WidgetToolTip.Contains("credits") &&
            model.HeaderFreshnessVisibility == Visibility.Collapsed, "Hidden credit warning or timestamps remained");
        model.SetProviders(true, true);
        await model.RefreshDueAsync();
        Check(chatReads == 3 && claudeReads == 3 && model.TrayText.Contains("Claude:") &&
            model.TrayText.Contains("ChatGPT:") && model.ProviderSpacing.Right > 0, "Failed to resume both providers");
        try { model.SetProviders(false, false); throw new Exception("All providers disabled"); }
        catch (ArgumentException) { }
        Check(model.ShowClaude && model.ShowChatGPT, "Invalid selection changed saved state");

        var pendingClaude = new TaskCompletionSource<ClaudeUsageResult>();
        var delayed = new UsageViewModel(null) { FetchClaude = () => pendingClaude.Task };
        var outstanding = delayed.RefreshClaudeNowAsync();
        delayed.SetProviders(true, false);
        pendingClaude.SetResult(new ClaudeUsageResult([new ClaudeLimit("Weekly", 50, null)], null, "old@example.com"));
        await outstanding;
        Check(delayed.ClaudeUsedLimits.Count == 0, "Late response populated disabled Claude account");
        var pendingChat = new TaskCompletionSource<UsageSnapshot>();
        var slowChat = new UsageViewModel(() => pendingChat.Task);
        var chatRequest = slowChat.RefreshAsync();
        slowChat.SetProviders(false, true);
        pendingChat.SetResult(snapshot);
        await chatRequest;
        Check(slowChat.ChatGptUsedLimits.Count == 0, "Late response populated disabled ChatGPT account");
        Console.WriteLine("PASS: provider selection, polling, taskbar, wake, reactivation and late responses");
    }
}
