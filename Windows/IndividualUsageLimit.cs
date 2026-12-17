namespace ChatGPTUsage.Windows;

internal sealed class IndividualUsageLimit
{
    public int? RemainingPercent { get; init; }
    public long? ResetsAt { get; init; }
    public int? Percentage => RemainingPercent is int value ? Math.Clamp(value, 0, 100) : null;
}
