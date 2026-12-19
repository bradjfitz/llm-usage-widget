using Microsoft.Win32;
using System.IO;

namespace ChatGPTUsage.Windows;

internal static class AppSettings
{
    private const string SettingsPath = @"Software\asetho\ChatGPT Usage";
    private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string StartupApprovalPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
    private const string StartupName = "LLM Usage";

    public static bool ShowChatGPT { get => Read("ShowChatGPT") is not 0; set => Write("ShowChatGPT", value ? 1 : 0); }
    public static bool ShowClaude { get => Read("ShowClaude") is not 0; set => Write("ShowClaude", value ? 1 : 0); }

    public static bool AutoUpdateCodex
    {
        get => Read("AutoUpdateCodex") is 1;
        set => Write("AutoUpdateCodex", value ? 1 : 0);
    }

    public static bool AutoUpdateApp
    {
        get => false; // This fork never installs upstream releases.
        set => Write("AutoUpdateApp", 0);
    }

    public static int WidgetFontPoints { get => Read("WidgetFontPoints") is int n ? Math.Clamp(n, 8, 18) : 10; set => Write("WidgetFontPoints", Math.Clamp(value, 8, 18)); }
    public static int WidgetLogoSize { get => Read("WidgetLogoSize") is int n ? Math.Clamp(n, 12, 32) : 20; set => Write("WidgetLogoSize", Math.Clamp(value, 12, 32)); }
    public static bool ShowClaudeChart { get => Read("ShowClaudeChart") is not 0; set => Write("ShowClaudeChart", value ? 1 : 0); }
    public static int ClaudeRefreshMinutes { get => Read("ClaudeRefreshMinutes") is int n ? Math.Clamp(n, 5, 30) : 5; set => Write("ClaudeRefreshMinutes", Math.Clamp(value, 5, 30)); }

    public static bool Uses24HourTime
    {
        get => Read("Uses24HourTime") is int mode
            ? mode == 1
            : System.Globalization.CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H');
        set => Write("Uses24HourTime", value ? 1 : 0);
    }

    public static bool ShowsWeeklyUsageUsed
    {
        get => Read("ShowsWeeklyUsageUsed") is 1;
        set => Write("ShowsWeeklyUsageUsed", value ? 1 : 0);
    }

    public const int DefaultAccentRgb = 0x5ECCB8;

    public static int AccentRgb
    {
        get => Read("AccentRgb") is int rgb and >= 0 and <= 0xFFFFFF ? rgb : DefaultAccentRgb;
        set => Write("AccentRgb", value & 0xFFFFFF);
    }

    public static string? LastNotifiedCodexVersion
    {
        get => Read("LastNotifiedCodexVersion") as string;
        set { if (value is not null) Write("LastNotifiedCodexVersion", value); }
    }

    public static string? LastAutomaticAppUpdateVersion
    {
        get => Read("LastAutomaticAppUpdateVersion") as string;
        set { if (value is not null) Write("LastAutomaticAppUpdateVersion", value); }
    }

    private static object? Read(string name)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
            return key?.GetValue(name);
        }
        catch { return null; }
    }

    private static void Write(string name, object value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(SettingsPath);
        key.SetValue(name, value, value is int ? RegistryValueKind.DWord : RegistryValueKind.String);
    }

    public static string? CodexExecutablePath
    {
        get
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(SettingsPath);
                return key?.GetValue("CodexExecutablePath") as string;
            }
            catch { return null; }
        }
    }

    public static bool LaunchAtLogin
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunPath);
            return key?.GetValue(StartupName) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunPath);
            if (value)
            {
                var executable = Environment.ProcessPath ?? throw new InvalidOperationException("Could not locate this app.");
                key.SetValue(StartupName, $"\"{executable}\"", RegistryValueKind.String);
            }
            else key.DeleteValue(StartupName, throwOnMissingValue: false);
        }
    }

    public static bool StartupDisabledByWindows
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupApprovalPath);
            return key?.GetValue(StartupName) is byte[] { Length: > 0 } approval && (approval[0] & 1) != 0;
        }
    }

    public static void SelectExecutable(string? path)
    {
        if (path is not null && (!File.Exists(path) ||
            !(Path.GetExtension(path).Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
              Path.GetExtension(path).Equals(".cmd", StringComparison.OrdinalIgnoreCase))))
            throw new InvalidOperationException("Choose a Codex .exe or .cmd executable.");

        using var key = Registry.CurrentUser.CreateSubKey(SettingsPath);
        if (path is null) key.DeleteValue("CodexExecutablePath", throwOnMissingValue: false);
        else key.SetValue("CodexExecutablePath", path, RegistryValueKind.String);
    }
}
