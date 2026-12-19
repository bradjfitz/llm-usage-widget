using ChatGPTUsage.Windows;

internal static class LauncherTests
{
    internal static void Run()
    {
        var folder = Directory.CreateTempSubdirectory("llm-launchers-");
        var root = folder.FullName;
        string Touch(string relative)
        {
            var file = Path.Combine(root, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "");
            return file;
        }
        static void Check(bool condition, string message)
        {
            if (!condition) throw new Exception(message);
        }

        try
        {
            var tools = Path.Combine(root, "CLI tools & shims");
            var path = $".;relative;;\"{tools}\"";
            string? Codex(string? desktop = null, string? configured = null, string? selected = null) =>
                CodexUsageService.FindLauncher(selected, configured, root, root, () => desktop, path);
            string? Claude() => ClaudeUsageService.FindLauncher(root, root, root, path);
            Check(Codex() is null && Claude() is null, "Missing launchers reported as installed");
            var shim = Touch(@"CLI tools & shims\codex.cmd");
            Check(Codex() == shim, "Quoted PATH Codex shim missed");
            var start = CliCommand.StartInfo(shim, "app-server --stdio");
            Check(start.FileName == Path.Combine(Environment.SystemDirectory, "cmd.exe") &&
                start.Arguments == $"/d /s /v:off /c \"\"{shim}\" app-server --stdio\"" &&
                start.RedirectStandardInput && !start.UseShellExecute, "Unsafe command shim launch");
            var exe = Touch(@"CLI tools & shims\codex.exe");
            Check(Codex() == exe, "Native Codex did not precede a shim in the same directory");
            var relative = Path.GetRelativePath(Environment.CurrentDirectory, tools);
            if (!Path.IsPathFullyQualified(relative))
                Check(CliCommand.FindOnPath("codex", relative) is null, "Relative PATH entry accepted");
            var desktop = Touch(@"desktop\app\resources\codex.exe");
            Check(Codex(desktop) == desktop, "Registered desktop installation not reused");
            Check(Codex(desktop, Touch("unsupported.ps1"), Touch("unsafe%path.cmd")) == desktop,
                "Unsupported or unsafe configuration shadowed desktop installation");
            var npm = Touch(@"npm\codex.cmd");
            Check(Codex() == npm, "npm launcher missed");
            var link = Touch(@"Microsoft\WinGet\Links\codex.exe");
            Check(Codex() == link, "WinGet launcher missed");
            var standalone = Touch(@"Programs\OpenAI\Codex\bin\codex.exe");
            Check(Codex() == standalone, "Standalone launcher missed");
            Check(Codex(desktop, exe) == exe && Codex(desktop, exe, shim) == shim,
                "Explicit Codex selection order changed");
            var claude = Touch(@"CLI tools & shims\claude.exe");
            Check(Claude() == claude, "Native Claude Code on quoted PATH missed");
            var claudeLink = Touch(@"Microsoft\WinGet\Links\claude.exe");
            Check(Claude() == claudeLink, "WinGet Claude Code missed");
            var native = Touch(@".local\bin\claude.exe");
            Check(Claude() == native, "Native Claude Code priority changed");
            Console.WriteLine("PASS: Codex and Claude launcher discovery, precedence and safe command paths");
        }
        finally { folder.Delete(recursive: true); }
    }
}
