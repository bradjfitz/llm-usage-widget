using System.Diagnostics;
using System.IO;

namespace ChatGPTUsage.Windows;

internal static class CliCommand
{
    internal static string? ExistingLauncher(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)) return null;
        var extension = Path.GetExtension(path);
        var isShim = extension.Equals(".cmd", StringComparison.OrdinalIgnoreCase);
        if (!isShim && !extension.Equals(".exe", StringComparison.OrdinalIgnoreCase)) return null;
        // Percent expansion and line breaks remain special inside cmd quotes.
        if (isShim && path.Any(value => char.IsControl(value) || value is '%' or '"' or '!'))
            return null;
        return File.Exists(path) ? path : null;
    }

    internal static string? FindOnPath(string name, string? path)
    {
        foreach (var entry in (path ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var directory = entry.Trim().Trim('"');
            if (!Path.IsPathFullyQualified(directory)) continue;
            if ((ExistingLauncher(Path.Combine(directory, name + ".exe")) ??
                 ExistingLauncher(Path.Combine(directory, name + ".cmd"))) is { } launcher) return launcher;
        }
        return null;
    }

    // Both interactive commands and Codex's stdio service must quote npm shims identically.
    internal static ProcessStartInfo StartInfo(string path, string arguments, string? workingDirectory = null)
    {
        if (ExistingLauncher(path) is null)
            throw new InvalidOperationException("The CLI launcher path cannot be used.");
        var isShim = Path.GetExtension(path).Equals(".cmd", StringComparison.OrdinalIgnoreCase);
        return new ProcessStartInfo
        {
            FileName = isShim ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : path,
            Arguments = isShim ? $"/d /s /v:off /c \"\"{path}\" {arguments}\"" : arguments,
            WorkingDirectory = workingDirectory ?? Environment.SystemDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true
        };
    }

    internal static async Task<string> RunAsync(string path, string arguments, bool captureOutput,
        TimeSpan? limit = null, string? workingDirectory = null)
    {
        var start = StartInfo(path, arguments, workingDirectory);
        start.RedirectStandardOutput = captureOutput || limit is not null;
        start.RedirectStandardError = limit is not null;
        using var process = Process.Start(start) ?? throw new IOException("CLI couldn’t start.");
        process.StandardInput.Close();
        using var timeout = new CancellationTokenSource();
        if (limit is { } duration) timeout.CancelAfter(duration);
        else if (captureOutput) timeout.CancelAfter(TimeSpan.FromSeconds(8));
        var output = "";
        // The login flow owns its browser URL and credentials. Drain its pipes without retaining either.
        var discardOutput = !captureOutput && start.RedirectStandardOutput
            ? process.StandardOutput.BaseStream.CopyToAsync(Stream.Null, timeout.Token) : Task.CompletedTask;
        var discardError = start.RedirectStandardError
            ? process.StandardError.BaseStream.CopyToAsync(Stream.Null, timeout.Token) : Task.CompletedTask;
        try
        {
            if (captureOutput)
            {
                var buffer = new char[8192];
                var count = await process.StandardOutput.ReadBlockAsync(buffer.AsMemory(), timeout.Token);
                output = new string(buffer, 0, count);
            }
            // Let the official installer finish its transaction after it starts.
            await process.WaitForExitAsync(timeout.Token);
            await Task.WhenAll(discardOutput, discardError);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            throw new TimeoutException("CLI didn’t respond.");
        }
        if (process.ExitCode != 0) throw new IOException("The CLI command failed.");
        return output;
    }
}
