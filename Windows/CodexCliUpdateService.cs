using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ChatGPTUsage.Windows;

internal sealed record CodexCliRelease(Version Version)
{
    public string Url => $"https://github.com/openai/codex/releases/tag/rust-v{Version}";
}

internal static class CodexCliUpdateService
{
    internal const string Instructions = "https://developers.openai.com/codex/cli";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(8) };

    private sealed record Release(
        [property: JsonPropertyName("tag_name")] string Tag,
        [property: JsonPropertyName("draft")] bool Draft,
        [property: JsonPropertyName("prerelease")] bool Prerelease);

    public static async Task<CodexCliRelease?> LatestReleaseAsync()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://api.github.com/repos/openai/codex/releases/latest");
        request.Headers.UserAgent.ParseAdd("ChatGPT-Usage");
        using var response = await Client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return ParseRelease(await response.Content.ReadAsStringAsync());
    }

    internal static CodexCliRelease? ParseRelease(string json)
    {
        var release = JsonSerializer.Deserialize<Release>(json) ?? throw new InvalidDataException();
        if (release.Draft || release.Prerelease) return null;
        if (release.Tag?.StartsWith("rust-v", StringComparison.Ordinal) != true
            || !TryStableVersion(release.Tag[6..], out var version) || release.Tag != $"rust-v{version}")
            throw new InvalidDataException("Invalid Codex CLI release.");
        return new CodexCliRelease(version!);
    }

    internal static Version? ParseVersion(string output)
    {
        const string prefix = "codex-cli ";
        var line = output.Trim();
        return line.StartsWith(prefix, StringComparison.Ordinal) && TryStableVersion(line[prefix.Length..], out var version)
            ? version : null;
    }

    internal static string? ParseVersionText(string output)
    {
        const string prefix = "codex-cli ";
        const string format = @"\A[0-9]+\.[0-9]+\.[0-9]+(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?\z";
        var line = output.Trim();
        if (!line.StartsWith(prefix, StringComparison.Ordinal)) return null;
        var version = line[prefix.Length..];
        return version.Length <= 80 && Regex.IsMatch(version, format, RegexOptions.CultureInvariant) ? version : null;
    }

    private static bool TryStableVersion(string text, out Version? version)
    {
        version = null;
        if (text.Split('.').Length != 3 || text.Any(value => !char.IsAsciiDigit(value) && value != '.')) return false;
        return Version.TryParse(text, out version);
    }

    public static string? ResolveExecutable(string executable)
    {
        if (Path.IsPathFullyQualified(executable))
            return File.Exists(executable) ? Path.GetFullPath(executable) : null;
        if (!executable.Equals("codex.exe", StringComparison.OrdinalIgnoreCase)) return null;
        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        return path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(folder => folder.Trim('"'))
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, executable))
            .FirstOrDefault(File.Exists);
    }

    public static bool IsBundled(string path)
    {
        static bool DesktopPath(string item) =>
            item.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) ||
            item.Contains(@"\resources\codex.exe", StringComparison.OrdinalIgnoreCase);
        return DesktopPath(path) || DesktopPath(File.ResolveLinkTarget(path, returnFinalTarget: true)?.FullName ?? "");
    }

    public static async Task<Version?> InstalledVersionAsync(string path) =>
        ParseVersion(await CliCommand.RunAsync(path, "--version", captureOutput: true));

    public static async Task<string?> InstalledVersionTextAsync(string path) =>
        ParseVersionText(await CliCommand.RunAsync(path, "--version", captureOutput: true));

    public static async Task<bool> SupportsUpdateAsync(string path)
    {
        try
        {
            return !IsBundled(path) &&
                (await CliCommand.RunAsync(path, "update --help", captureOutput: true)).Contains("Usage: codex update", StringComparison.Ordinal);
        }
        catch { return false; }
    }

    public static async Task InstallAsync(string path)
    {
        if (IsBundled(path)) throw new InvalidOperationException("The desktop app manages this copy of Codex.");
        await CliCommand.RunAsync(path, "update", captureOutput: false);
    }
}
