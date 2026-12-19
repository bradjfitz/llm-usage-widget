using System.Collections.ObjectModel;

namespace ChatGPTUsage.Windows;

public sealed record ClaudeLimitDisplay(string Name, string Remaining, string Reset);
public sealed partial class UsageViewModel
{
    public ObservableCollection<ClaudeLimitDisplay> ClaudeLimits { get; } = [];
    private string claudeStatus = "Connecting to Claude…";
    private string claudeCompact = "—";
    private string claudeTrayText = "Claude: connecting...";
    private bool claudeStale;
    public string ClaudeTrayText => claudeStale ? claudeTrayText + " (stale)" : claudeTrayText;
    private DateTimeOffset? claudeUpdated;
    private bool claudeRefreshing;
    public IReadOnlyList<DashboardDay> ClaudeAllowanceDays { get; private set; } = [];
    public string ClaudeActivityStreak { get; private set; } = "Waiting for allowance history…";
    public string ClaudeAllowanceNote { get; private set; } = "History starts with the first successful reading.";
    private void RecordClaudeAllowance(List<ClaudeLimit> limits, string? path)
    {
        try
        {
            if (path is null) throw new InvalidOperationException();
            var history = ClaudeAllowanceHistory.Load(path);
            if (limits.FirstOrDefault(limit => limit.Name == "Weekly") is { } weekly)
            {
                history.Record(DateTimeOffset.Now, 100 - weekly.Remaining, weekly.Reset);
                history.Save(path);
            }
            ClaudeAllowanceDays = AllowanceChartDays(history);
            ClaudeActivityStreak = history.EstimatedStreak(DateTime.Today);
            ClaudeAllowanceNote = "Percentage points of weekly allowance · not tokens. Bars: 0–100 points. * Partial coverage. Gaps across midnight or resets are excluded. Tracking requires this app to run.";
        }
        catch { ClaudeActivityStreak = "Coverage unknown"; ClaudeAllowanceDays = []; ClaudeAllowanceNote = "Allowance history could not be saved or the Claude account identity is unavailable."; }
        NotifyDashboard(nameof(ClaudeAllowanceDays), nameof(ClaudeAllowanceNote));
    }

    internal Func<Task<ClaudeUsageResult>> FetchClaude { get; init; } = ClaudeUsageService.FetchAsync;
    internal Func<Task> SignInToClaude { get; init; } = ClaudeUsageService.SignInAsync;
    internal Func<Task> SignOutOfClaude { get; init; } = ClaudeUsageService.SignOutAsync;
    private string? claudeAccount;
    public string ClaudeAccount => claudeNeedsSignIn ? "Signed out" : claudeAccount ?? "Account unavailable";
    public System.Windows.Visibility ClaudeAccountVisibility => VisibleWhen(!claudeNeedsSignIn && claudeAccount is not null);
    private bool claudeNeedsSignIn;
    private bool isChangingClaudeAccount;
    public System.Windows.Visibility ClaudeSignInVisibility => claudeNeedsSignIn
        ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
    public bool CanRefreshClaude => ShowClaude && !claudeRefreshing && !isChangingClaudeAccount;
    public bool CanChangeClaudeAccount => CanRefreshClaude && !isInstallingUpdate;
    public bool CanSignInToClaude => claudeNeedsSignIn && CanChangeClaudeAccount;
    public string ClaudeStatus => claudeStatus;

    internal async Task SignOutOfClaudeAsync(bool switchAccount)
    {
        if (!CanChangeClaudeAccount || claudeAccount is null) return;
        isChangingClaudeAccount = true;
        claudeStatus = "Signing out…";
        NotifyClaudeSignInState();
        try
        {
            await SignOutOfClaude();
            ClearClaudeAccount();
            claudeStatus = "Select Sign in with Claude to reconnect.";
        }
        catch
        {
            claudeStatus = "Couldn’t sign out of Claude Code. Refresh and try again.";
            return;
        }
        finally
        {
            isChangingClaudeAccount = false;
            NotifyClaudeSignInState();
        }
        if (switchAccount) await SignInToClaudeAsync();
    }

    private void ClearClaudeAccount()
    {
        claudeNeedsSignIn = true;
        claudeAccount = null;
        claudeUpdated = null;
        claudeWeekly = null;
        ClaudeUsedLimits.Clear();
        ClaudeLimits.Clear();
        ClaudeAllowanceDays = [];
        ClaudeAllowanceNote = "Connect Claude to see allowance history.";
        ClaudeActivityStreak = "Coverage unknown";
        claudeCompact = "—";
        claudeStale = false;
        claudeTrayText = "Claude: signed out";
        NotifyDashboard(nameof(ClaudeAllowanceDays), nameof(ClaudeAllowanceNote), nameof(ClaudeActivityStreak),
            nameof(TrayText), nameof(WidgetToolTip), nameof(ClaudeTrayText), nameof(ClaudeCompact), nameof(ClaudeTooltip),
            nameof(ClaudeWeeklyPercentage), nameof(ClaudeWeeklyReset), nameof(ClaudeWeeklySlices));
    }

    internal async Task SignInToClaudeAsync()
    {
        if (!CanSignInToClaude) return;
        isChangingClaudeAccount = true;
        claudeStatus = "Finish signing in to Claude in your browser.";
        NotifyClaudeSignInState();
        try
        {
            await SignInToClaude();
            claudeStatus = "Refreshing Claude…";
        }
        catch (Exception error)
        {
            claudeStatus = error switch
            {
                System.IO.FileNotFoundException => "Run the LLM Usage installer and select Claude Code CLI, then try again.",
                TimeoutException => "Claude sign-in timed out. Select Sign in with Claude to retry.",
                _ => "Claude sign-in could not finish. Check your default browser and try again."
            };
            return;
        }
        finally
        {
            isChangingClaudeAccount = false;
            NotifyClaudeSignInState();
        }
        await RefreshClaudeNowAsync();
    }

    private void NotifyClaudeSignInState() =>
        NotifyDashboard(nameof(ClaudeStatus), nameof(ClaudeSignInVisibility), nameof(CanSignInToClaude),
            nameof(ClaudeAccount), nameof(ClaudeAccountVisibility), nameof(CanChangeClaudeAccount),
            nameof(CanRefreshClaude), nameof(CanInstallUpdate));

    public string ClaudeCompact => claudeStale ? claudeCompact + " !" : claudeCompact;
    public string ClaudeTooltip => "Claude percentage used (5-hour / weekly). " + ClaudeStatus;
    private ClaudeLimit? claudeWeekly;
    public string ClaudeWeeklyPercentage => claudeWeekly is { } weekly ? $"{weekly.Remaining:0.#}" : "—";
    public string ClaudeWeeklyReset => claudeWeekly?.Reset is { } reset
        ? $"Resets {reset.ToLocalTime():ddd, MMM d · h:mm tt}" : "Reset time unavailable";
    public IReadOnlyList<DashboardSlice> ClaudeWeeklySlices => claudeWeekly is { } weekly
        ? [new(weekly.Remaining / 100d, 1)] : [];
    internal void UpdateClaudeCountdown(DateTimeOffset now)
    {
        if (!ShowClaude) return;
        foreach (var row in ClaudeUsedLimits) row.UpdateCountdown(now);
    }

    public async Task RefreshClaudeNowAsync()
    {
        if (!CanRefreshClaude) return;
        var generation = claudeSelectionGeneration;
        claudeRefreshing = true;
        NotifyClaudeSignInState();
        claudeSchedule.Started(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(AppSettings.ClaudeRefreshMinutes));
        try
        {
            var (limits, historyPath, label) = await FetchClaude();
            if (generation != claudeSelectionGeneration) return;
            claudeAccount = label ?? "Signed in · email unavailable";
            claudeNeedsSignIn = false;
            claudeWeekly = limits.FirstOrDefault(limit => limit.Name == "Weekly");
            RecordClaudeAllowance(limits, historyPath);
            ClaudeUsedLimits.Clear();
            ClaudeLimits.Clear();
            var now = DateTimeOffset.UtcNow;
            foreach (var limit in limits)
            {
                var session = limit.Name == "Session (5h)";
                var reset = limit.Reset is { } end ? $"Resets {end.ToLocalTime():ddd, MMM d · h:mm tt}"
                    : session && limit.Remaining == 100 ? "No active session" : "Reset time unavailable";
                var row = new UsedLimitDisplay(limit.Name, 100 - limit.Remaining, reset, session ? limit.Reset : null);
                row.UpdateCountdown(now);
                ClaudeUsedLimits.Add(row);
                if (limit.Name != "Weekly")
                    ClaudeLimits.Add(new(limit.Name, $"{limit.Remaining:0.#}% left", row.Reset));
            }
            claudeTrayText = $"Claude: 5h {ClaudeUsageService.WindowUsage(limits, "Session (5h)", "0.#")}, weekly {ClaudeUsageService.WindowUsage(limits, "Weekly", "0.#")} used";
            claudeUpdated = DateTimeOffset.Now;
            claudeStatus = limits.Count == 0 ? "No Claude usage limits returned."
                : $"Updated {claudeUpdated:h:mm tt} · refreshes every {AppSettings.ClaudeRefreshMinutes} minutes";
            claudeCompact = ClaudeUsageService.Compact(limits);
            claudeStale = false;
            claudeSchedule.Succeeded();
        }
        catch (Exception error)
        {
            if (generation != claudeSelectionGeneration) return;
            if (error is ClaudeSignInRequiredException) ClearClaudeAccount();
            else if (error is System.Net.Http.HttpRequestException or TimeoutException or OperationCanceledException)
                claudeSchedule.RetryAfterFailure(DateTimeOffset.UtcNow);
            claudeStale = claudeUpdated is not null;
            if (!claudeStale && !claudeNeedsSignIn) claudeTrayText = "Claude: unavailable";
            claudeStatus = error is InvalidOperationException ? error.Message : "Could not read Claude usage. Retrying automatically.";
            if (claudeUpdated is { } updated) claudeStatus = $"Stale since {updated:h:mm tt}. " + claudeStatus;
        }
        finally
        {
            claudeRefreshing = false;
            NotifyClaudeSignInState();
            NotifyDashboard(nameof(ClaudeActivityStreak), nameof(TrayText), nameof(WidgetToolTip), nameof(ClaudeTrayText), nameof(ClaudeCompact), nameof(ClaudeTooltip),
                nameof(ClaudeWeeklyPercentage), nameof(ClaudeWeeklyReset), nameof(ClaudeWeeklySlices));
        }
    }
}
