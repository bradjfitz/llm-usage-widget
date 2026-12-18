using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ChatGPTUsage.Windows;

internal sealed record ClaudeLimit(string Name, double Remaining, DateTimeOffset? Reset);
internal sealed record ClaudeUsageResult(List<ClaudeLimit> Limits, string? HistoryPath, string? Account);
internal sealed class ClaudeSignInRequiredException(string message) : InvalidOperationException(message);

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

    internal static string? FindLauncher(string home, string localData, string roamingData, string? path)
    {
        var candidates = new[]
        {
            Path.Combine(home, ".local", "bin", "claude.exe"),
            Path.Combine(localData, "Microsoft", "WinGet", "Links", "claude.exe"),
            Path.Combine(roamingData, "npm", "claude.cmd")
        };
        foreach (var candidate in candidates)
            if (File.Exists(candidate)) return candidate;

        foreach (var entry in (path ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = entry.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(directory)) continue;
            foreach (var name in new[] { "claude.exe", "claude.cmd" })
            {
                var candidate = Path.Combine(directory, name);
                if (File.Exists(candidate)) return candidate;
            }
        }
        return null;
    }

    internal static Task SignInAsync() => RunAuthAsync("auth login", TimeSpan.FromMinutes(5));
    internal static Task SignOutAsync() => RunAuthAsync("auth logout", TimeSpan.FromSeconds(30));

    private static Task RunAuthAsync(string command, TimeSpan timeout)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var executable = FindLauncher(home,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetEnvironmentVariable("PATH"));
        if (executable is null)
            throw new FileNotFoundException("Claude Code is missing.");
        return CliCommand.RunAsync(executable, command, captureOutput: false, limit: timeout, workingDirectory: home);
    }

    private static async Task RenewSessionAsync()
    {
        var executable = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ".local", "bin", "claude.exe");
        if (!File.Exists(executable)) return;

        // Let Claude Code handle renewal and credential rotation. Never submit a prompt.
        var start = new ProcessStartInfo(executable)
        {
            ArgumentList = { "-p", "--strict-mcp-config", "--setting-sources", "" },
            WorkingDirectory = Path.GetTempPath(),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        try
        {
            using var process = Process.Start(start);
            if (process is null) return;
            process.StandardInput.Close();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            try
            {
                await Task.WhenAll(process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, timeout.Token),
                    process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token),
                    process.WaitForExitAsync(timeout.Token));
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited) process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception error) when (error is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            // Fall back to the usual sign-in message if the native CLI cannot run.
        }
    }

    internal static async Task<string> ReadAccessTokenAsync(string path, Func<Task> renew)
    {
        for (var attempt = 0; attempt < 2; attempt++)
        {
            if (!File.Exists(path)) break;
            using var credentials = JsonDocument.Parse(await File.ReadAllTextAsync(path));
            if (!credentials.RootElement.TryGetProperty("claudeAiOauth", out var auth) ||
                !auth.TryGetProperty("accessToken", out var token) || string.IsNullOrWhiteSpace(token.GetString())) break;
            if (!auth.TryGetProperty("expiresAt", out var expiry) || expiry.ValueKind != JsonValueKind.Number ||
                !expiry.TryGetInt64(out var milliseconds) || milliseconds > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds())
                return token.GetString()!;

            // Empty input can yield a nonzero exit even after successful renewal. Re-read the file.
            if (attempt == 0) await renew();
        }
        throw new ClaudeSignInRequiredException("Open Settings and select Sign in with Claude.");
    }

    internal static async Task<ClaudeUsageResult> FetchAsync()
    {
        var (path, identityFile) = ProfilePaths(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR"));
        var profile = ClaudeAllowanceHistory.ReadProfile(identityFile);
        var token = await ReadAccessTokenAsync(path, RenewSessionAsync);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.anthropic.com/api/oauth/usage");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.Add("anthropic-beta", "oauth-2025-04-20");
        request.Headers.UserAgent.ParseAdd("claude-code/2.1.114");
        using var response = await Client.SendAsync(request);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            throw new ClaudeSignInRequiredException("Claude sign-in expired or lacks access. Reconnect in Settings.");
        if (response.StatusCode == HttpStatusCode.TooManyRequests)
            throw new InvalidOperationException("Claude is rate-limiting usage checks. Retrying later.");
        if ((int)response.StatusCode >= 500) throw new HttpRequestException("Claude service unavailable.");
        if (!response.IsSuccessStatusCode) throw new InvalidOperationException("Claude usage is temporarily unavailable.");
        var limits = Parse(await response.Content.ReadAsStringAsync());
        if (profile != ClaudeAllowanceHistory.ReadProfile(identityFile))
            throw new ClaudeSignInRequiredException("Claude account changed. Select Refresh Claude in Settings.");
        return new(limits, profile.HistoryPath, profile.Label);
    }
}
