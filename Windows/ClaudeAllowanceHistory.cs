using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;

namespace ChatGPTUsage.Windows;

internal sealed class ClaudeAllowanceDay
{
    public double Consumed { get; set; }
    public bool Partial { get; set; }
    public int Intervals { get; set; }
}
internal sealed class ClaudeAllowanceHistory
{
    public Dictionary<string, ClaudeAllowanceDay> Days { get; set; } = [];
    public DateTimeOffset? LastAt { get; set; }
    public double LastUsed { get; set; }
    public DateTimeOffset? LastReset { get; set; }

    internal void Record(DateTimeOffset now, double used, DateTimeOffset? reset)
    {
        if (!double.IsFinite(used) || used < 0 || used > 100 || LastAt is { } previous && now <= previous) return;
        var key = now.ToLocalTime().ToString("yyyy-MM-dd");
        if (!Days.TryGetValue(key, out var day)) Days[key] = day = new();
        if (LastAt is not { } last) day.Partial = true;
        else
        {
            var lastKey = last.ToLocalTime().ToString("yyyy-MM-dd");
            var gap = now - last > TimeSpan.FromMinutes(15);
            var changedCycle = reset is null || LastReset is null || reset != LastReset || used < LastUsed;
            if (lastKey != key || changedCycle)
            {
                day.Partial = true;
                if (Days.TryGetValue(lastKey, out var prior)) prior.Partial = true;
            }
            else
            {
                day.Consumed += used - LastUsed;
                day.Intervals++;
                day.Partial |= gap;
            }
        }
        LastAt = now; LastUsed = used; LastReset = reset;
        foreach (var old in Days.Keys.Where(k => string.CompareOrdinal(k, now.ToLocalTime().AddDays(-90).ToString("yyyy-MM-dd")) < 0).ToArray()) Days.Remove(old);
    }

    internal string EstimatedStreak(DateTime today)
    {
        bool Observed(DateTime date) =>
            Days.TryGetValue(date.ToString("yyyy-MM-dd"), out var day) && day.Consumed > 0;

        var includesToday = Observed(today);
        var end = includesToday ? today : today.AddDays(-1);
        var count = 0;
        while (Observed(end.AddDays(-count))) count++;

        if (count == 0) return "No streak observed · coverage unknown";
        var unit = count == 1 ? "day" : "days";
        var period = includesToday ? "including today" : "through yesterday";
        return $"{count} {unit} · {period}";
    }

    internal static string? StoragePath(string config) => ReadProfile(config).HistoryPath;

    internal static (string? HistoryPath, string? Label) ReadProfile(string config)
    {
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(config));
            var account = doc.RootElement.GetProperty("oauthAccount");
            var id = account.GetProperty("accountUuid").GetString();
            var org = account.GetProperty("organizationUuid").GetString();
            if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(org)) return default;
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id + ":" + org)));
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "asetho", "ChatGPT Usage", "ClaudeHistory", hash + ".json");
            return (path, AccountLabel.Read(account, "emailAddress", "organizationName"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException
            or KeyNotFoundException or InvalidOperationException)
        {
            return default;
        }
    }
    internal static ClaudeAllowanceHistory Load(string path)
    {
        try { return JsonSerializer.Deserialize<ClaudeAllowanceHistory>(File.ReadAllText(path)) ?? new(); }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { return new(); }
    }
    internal void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(this));
        File.Move(temporary, path, true);
    }
}
