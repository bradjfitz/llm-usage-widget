using System.Globalization;

namespace ChatGPTUsage.Windows;

internal sealed class AccountTokenDay
{
    public string StartDate { get; init; } = "";
    public long? Tokens { get; init; }

    internal static Dictionary<DateOnly, long> Read(IEnumerable<AccountTokenDay>? buckets)
    {
        var result = new Dictionary<DateOnly, long>();
        foreach (var bucket in buckets ?? [])
            if (bucket is not null && bucket.Tokens is >= 0 &&
                DateOnly.TryParseExact(bucket.StartDate, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var date))
                result[date] = bucket.Tokens.Value;
        return result;
    }
}
