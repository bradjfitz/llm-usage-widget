using System.Collections.ObjectModel;
namespace ChatGPTUsage.Windows;
public sealed record UsedLimitDisplay(string Name, double? Used, string Reset)
{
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
