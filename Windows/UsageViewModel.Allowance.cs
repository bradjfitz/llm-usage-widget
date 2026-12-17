using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ChatGPTUsage.Windows;

public sealed partial class UsageViewModel
{
    public IReadOnlyList<DashboardDay> ChatGptAllowanceDays { get; private set; } = [];
    public string ChatGptAllowanceNote { get; private set; } = "History starts with the first live reading.";

    private void RecordChatGptAllowance(UsageSnapshot snapshot, DateTimeOffset fetchedAt)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(snapshot.AccountId)) throw new InvalidDataException();
            var limit = snapshot.CodexRateLimits;
            var individual = limit.IndividualLimit;
            int? remaining = individual is not null ? individual.Percentage
                : limit.WeeklyWindow is { } weekly ? DashboardUsage.Remaining(weekly.UsedPercent) : null;
            var reset = DashboardUsage.LocalResetTime(individual is not null ? individual.ResetsAt : limit.WeeklyWindow?.ResetsAt);
            if (remaining is null || reset is null) throw new InvalidDataException();
            var identity = snapshot.AccountId + ":" + (individual is not null ? "individual" : "weekly");
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity)));
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "asetho", "ChatGPT Usage", "ChatGptHistory", hash + ".json");
            var history = ClaudeAllowanceHistory.Load(path);
            history.Record(fetchedAt, 100 - remaining.Value, reset);
            history.Save(path);
            ChatGptAllowanceDays = AllowanceChartDays(history);
            ChatGptAllowanceNote = "Percentage points of your ChatGPT allowance · not tokens. Bars: 0–100 points, matching Claude. * Partial coverage; gaps across midnight or resets are excluded.";
        }
        catch
        {
            ChatGptAllowanceDays = [];
            ChatGptAllowanceNote = "Daily allowance tracking unavailable: account, percentage, reset time, or local storage could not be read.";
        }
        NotifyDashboard(nameof(ChatGptAllowanceDays), nameof(ChatGptAllowanceNote));
    }

    private static IReadOnlyList<DashboardDay> AllowanceChartDays(ClaudeAllowanceHistory history)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        return Enumerable.Range(0, 7).Select(i => today.AddDays(i - 6)).Select(date => {
            history.Days.TryGetValue(date.ToString("yyyy-MM-dd"), out var day);
            var available = day is { Intervals: > 0 };
            return new DashboardDay(DashboardUsage.DayLabel(date.ToDateTime(TimeOnly.MinValue))[..1],
                available ? $"{day!.Consumed:0.#}{(day.Partial ? "*" : "")}" : "—",
                available ? $"{date:MMM d}: {day!.Consumed:0.##} percentage points observed{(day.Partial ? "; partial day, gap, or reset" : "")}" : $"{date:MMM d}: not enough observations",
                available && day!.Consumed > 0 ? Math.Clamp((int)Math.Round(32 * day.Consumed / 100), 1, 32) : 0, date == today);
        }).ToArray();
    }
}
