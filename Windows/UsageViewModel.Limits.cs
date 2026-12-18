using System.Collections.ObjectModel;
using System.ComponentModel;
namespace ChatGPTUsage.Windows;
public sealed class UsedLimitDisplay(string name, double? used, string reset, DateTimeOffset? countdownEnd = null)
    : INotifyPropertyChanged
{
    public string Name { get; } = name;
    public double? Used { get; } = used;
    public string Reset { get; private set; } = reset;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void UpdateCountdown(DateTimeOffset now)
    {
        if (countdownEnd is not { } end) return;
        // Recompute from the provider's deadline so a hidden popup or sleep cannot cause drift.
        var left = TimeSpan.FromSeconds(Math.Ceiling((end - now).TotalSeconds));
        var text = left > TimeSpan.Zero
            ? $"Resets {end.ToLocalTime():ddd, MMM d · h:mm tt} · {(int)left.TotalHours}h {left.Minutes:00}m {left.Seconds:00}s left"
            : Used == 0 ? "No active session" : "Session ended · awaiting refresh";
        if (text == Reset) return;
        Reset = text;
        PropertyChanged?.Invoke(this, new(nameof(Reset)));
    }

    public string Percentage => Used is { } value ? $"{value:0.#}" : "—";
    public IReadOnlyList<DashboardSlice> Slices => Used is { } value ? [new(Math.Clamp(value,0,100)/100d,1)] : [];
}
public sealed partial class UsageViewModel
{
    public ObservableCollection<UsedLimitDisplay> ChatGptUsedLimits { get; } = [];
    public ObservableCollection<UsedLimitDisplay> ClaudeUsedLimits { get; } = [];
    private void UpdateChatGptUsedLimits()
    {
        ChatGptUsedLimits.Clear();
        var limits = lastSnapshot?.CodexRateLimits;
        if(limits is null) return;
        foreach(var window in new[]{limits.Primary, limits.Secondary}.Where(w => w is not null))
        {
            var label = window!.WindowDurationMins switch {300 => "5-hour",10080 => "Weekly", >= 40320 and <= 44640 => "Monthly", _ => "Usage window"};
            ChatGptUsedLimits.Add(new(label, Math.Clamp(window.UsedPercent,0,100), ResetDetail(window.ResetsAt,true)));
        }
        if(limits.IndividualLimit is {} individual)
            ChatGptUsedLimits.Add(new("Account allowance", individual.Percentage is {} remaining ? 100-remaining : null, ResetDetail(individual.ResetsAt,true)));
    }
}
