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

    public static string? CycleUsed(IndividualUsageLimit? limit, DateTimeOffset now, CultureInfo? culture = null)
    {
        // Older Codex versions omit the unit for credits. Never interpret a USD limit as credits.
        if (limit is not { Unit: null or "credit", Used: { } raw } ||
            DashboardUsage.LocalResetTime(limit.ResetsAt) is not { } end || end <= now ||
            !decimal.TryParse(raw, Amount, CultureInfo.InvariantCulture, out var used) || used < 0)
            return null;
        return used.ToString("N2", culture);
    }
}
