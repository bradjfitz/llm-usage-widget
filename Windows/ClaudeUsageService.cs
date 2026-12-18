using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ChatGPTUsage.Windows;

internal sealed record ClaudeLimit(string Name, double Remaining, DateTimeOffset? Reset);
internal static class ClaudeUsageService
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(20) };

    internal static List<ClaudeLimit> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var result = new List<ClaudeLimit>();
        foreach (var (key, name) in new[] { ("five_hour", "Session (5h)"), ("seven_day", "Weekly"),
            ("seven_day_sonnet", "Sonnet weekly"), ("seven_day_opus", "Opus weekly") })
        {
            if (!doc.RootElement.TryGetProperty(key, out var window) || window.ValueKind != JsonValueKind.Object ||
                !window.TryGetProperty("utilization", out var used) || !used.TryGetDouble(out var percent) ||
                !double.IsFinite(percent)) continue;
            if (window.TryGetProperty("utilization_precise", out var precise) && precise.TryGetDouble(out var precisePercent)
                && double.IsFinite(precisePercent)) percent = precisePercent;
            DateTimeOffset? reset = window.TryGetProperty("resets_at", out var at) &&
                at.ValueKind == JsonValueKind.String && DateTimeOffset.TryParse(at.GetString(),
                    System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date)
                ? date : null;
            result.Add(new(name, Math.Clamp(100 - percent, 0, 100), reset));
        }
        return result;
    }

    internal static (string Credentials, string Identity) ProfilePaths(string userHome, string? configDirectory)
    {
        var custom = !string.IsNullOrWhiteSpace(configDirectory);
        var directory = custom ? Path.GetFullPath(configDirectory!) : Path.Combine(userHome, ".claude");
        return (Path.Combine(directory, ".credentials.json"),
            Path.Combine(custom ? directory : userHome, ".claude.json"));
    }

    internal static string WindowUsage(List<ClaudeLimit> limits, string name, string format)
    {
        var limit = limits.Find(item => item.Name == name);
        return limit is null ? "—" : (100 - limit.Remaining).ToString(format) + "%";
    }

    internal static string Compact(List<ClaudeLimit> limits) =>
        $"{WindowUsage(limits, "Session (5h)", "0")} / {WindowUsage(limits, "Weekly", "0")}";

    internal static async Task<(List<ClaudeLimit> Limits, string? HistoryPath)> FetchAsync()
    {
        var (path, identityFile) = ProfilePaths(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"));
        var historyPath = ClaudeAllowanceHistory.StoragePath(identityFile);
        if (!File.Exists(path)) throw new InvalidOperationException("Sign in to Claude Code to connect Claude.");
        using var credentials = JsonDocument.Parse(await File.ReadAllTextAsync(path));
        if (!credentials.RootElement.TryGetProperty("claudeAiOauth", out var auth) ||
            !auth.TryGetProperty("accessToken", out var token) || string.IsNullOrWhiteSpace(token.GetString()))
            throw new InvalidOperationException("Sign in to Claude Code to connect Claude.");
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.anthropic.com/api/oauth/usage");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.GetString());
        request.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        request.Headers.UserAgent.ParseAdd("claude-code/2.1.114");
        using var response = await Client.SendAsync(request);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new InvalidOperationException("Claude sign-in expired or lacks access. Run claude auth login, then wait for refresh.");
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Claude is rate-limiting usage checks. Retrying later.");
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Claude usage is temporarily unavailable.");
        var limits = Parse(await response.Content.ReadAsStringAsync());
        return (limits, historyPath == ClaudeAllowanceHistory.StoragePath(identityFile) ? historyPath : null);
    }
}
