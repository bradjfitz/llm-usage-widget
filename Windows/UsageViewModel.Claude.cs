using System.Collections.ObjectModel;

namespace ChatGPTUsage.Windows;

public sealed record ClaudeLimitDisplay(string Name, string Remaining, string Reset);
public sealed partial class UsageViewModel
{
    public ObservableCollection<ClaudeLimitDisplay> ClaudeLimits { get; } = [];
    private string claudeStatus = "Connecting to Claude…";
    private string claudeCompact = "—";
    private string claudeTrayText = "Claude: connecting...";
    public string ClaudeTrayText => claudeTrayText;
    private DateTimeOffset nextClaudeRefresh;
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
    public string ClaudeStatus => claudeStatus;
    public string ClaudeCompact => claudeCompact;
    public string ClaudeTooltip => "Claude percentage used (5-hour / weekly). " + ClaudeStatus;
    private ClaudeLimit? claudeWeekly;
    public string ClaudeWeeklyPercentage => claudeWeekly is { } weekly ? $"{weekly.Remaining:0.#}" : "—";
    public string ClaudeWeeklyReset => claudeWeekly?.Reset is { } reset
        ? $"Resets {reset.ToLocalTime():ddd, MMM d · h:mm tt}" : "Reset time unavailable";
    public IReadOnlyList<DashboardSlice> ClaudeWeeklySlices => claudeWeekly is { } weekly
        ? [new(weekly.Remaining / 100d, 1)] : [];
    internal async Task RefreshClaudeAsync()
    {
        if (claudeRefreshing || DateTimeOffset.Now < nextClaudeRefresh) return;
        claudeRefreshing = true;
        nextClaudeRefresh = DateTimeOffset.Now.AddMinutes(AppSettings.ClaudeRefreshMinutes);
        try
        {
            var (limits, historyPath) = await ClaudeUsageService.FetchAsync();
            claudeWeekly = limits.FirstOrDefault(limit => limit.Name == "Weekly");
            RecordClaudeAllowance(limits, historyPath);
            ClaudeUsedLimits.Clear();
            foreach(var limit in limits)
                ClaudeUsedLimits.Add(new(limit.Name, 100-limit.Remaining,
                    limit.Reset is {} resetTime ? $"Resets {resetTime.ToLocalTime():ddd, MMM d · h:mm tt}" : "Reset time unavailable"));
            ClaudeLimits.Clear();
            foreach (var limit in limits.Where(limit => limit.Name != "Weekly"))
                ClaudeLimits.Add(new(limit.Name, $"{limit.Remaining:0.#}% left",
                    limit.Reset is { } reset ? $"Resets {reset.ToLocalTime():MMM d, h:mm tt}" : "Reset time unavailable"));
            claudeTrayText = $"Claude: 5h {ClaudeUsageService.WindowUsage(limits, "Session (5h)", "0.#")}, weekly {ClaudeUsageService.WindowUsage(limits, "Weekly", "0.#")} used";
            claudeUpdated = DateTimeOffset.Now;
            claudeStatus = limits.Count == 0 ? "No Claude usage limits returned."
                : $"Updated {claudeUpdated:h:mm tt} · refreshes every {AppSettings.ClaudeRefreshMinutes} minutes";
            claudeCompact = ClaudeUsageService.Compact(limits);
        }
        catch (Exception error)
        {
            ClaudeActivityStreak = "Coverage unknown";
            claudeTrayText = "Claude: unavailable" + (claudeUpdated is not null ? " (stale)" : "");
            claudeStatus = error is InvalidOperationException ? error.Message : "Could not read Claude usage. Retrying automatically.";
            if (claudeUpdated is { } updated) claudeStatus = $"Stale since {updated:h:mm tt}. " + claudeStatus;
            claudeCompact = "—" + (claudeUpdated is not null ? " !" : "");
        }
        finally
        {
            claudeRefreshing = false;
            NotifyDashboard(nameof(ClaudeActivityStreak), nameof(TrayText), nameof(WidgetToolTip), nameof(ClaudeTrayText), nameof(ClaudeStatus), nameof(ClaudeCompact), nameof(ClaudeTooltip),
                nameof(ClaudeWeeklyPercentage), nameof(ClaudeWeeklyReset), nameof(ClaudeWeeklySlices));
        }
    }
}
