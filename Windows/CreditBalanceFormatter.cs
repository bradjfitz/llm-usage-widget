using System.Globalization;

namespace ChatGPTUsage.Windows;

internal static class CreditBalanceFormatter
{
    private const NumberStyles Amount = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;

    public static string? Format(string raw, CultureInfo? culture = null, bool showFraction = false)
    {
        if (!decimal.TryParse(raw, Amount, CultureInfo.InvariantCulture, out var balance)) return null;
        balance = Math.Max(0m, balance);
        return showFraction ? balance.ToString("N2", culture) : Math.Ceiling(balance).ToString("N0", culture);
    }

    public static string? CycleUsed(IndividualUsageLimit? limit, DateTimeOffset now, CultureInfo? culture = null) =>
        CurrentCredits(limit, limit?.Used, now)?.ToString("N2", culture);

    public static string? CycleTotal(IndividualUsageLimit? limit, DateTimeOffset now, CultureInfo? culture = null)
    {
        // The account cap can differ from the credit balance. Never infer it from a rounded percentage.
        if (CurrentCredits(limit, limit?.Limit, now) is not { } total) return null;
        return total.ToString(total == decimal.Truncate(total) ? "N0" : "N2", culture);
    }

    private static decimal? CurrentCredits(IndividualUsageLimit? limit, string? raw, DateTimeOffset now)
    {
        // Older Codex versions omit the unit for credits. Never interpret a USD limit as credits.
        if (limit is not { Unit: null or "credit" } ||
            DashboardUsage.LocalResetTime(limit.ResetsAt) is not { } end || end <= now ||
            !decimal.TryParse(raw, Amount, CultureInfo.InvariantCulture, out var amount) || amount < 0)
            return null;
        return amount;
    }
}
