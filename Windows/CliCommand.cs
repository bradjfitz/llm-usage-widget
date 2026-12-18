using System.Diagnostics;
using System.IO;

namespace ChatGPTUsage.Windows;

internal static class CliCommand
{
    internal static async Task<string> RunAsync(string path, string arguments, bool captureOutput,
        TimeSpan? limit = null, string? workingDirectory = null)
    {
        var isShim = Path.GetExtension(path).Equals(".cmd", StringComparison.OrdinalIgnoreCase);
        // Percent expansion and line breaks remain special inside cmd quotes.
        if (isShim && path.Any(value => char.IsControl(value) || value is '%' or '"' or '!'))
            throw new InvalidOperationException("The CLI launcher path cannot be used.");
        var start = new ProcessStartInfo
        {
            FileName = isShim ? Path.Combine(Environment.SystemDirectory, "cmd.exe") : path,
            Arguments = isShim ? $"/d /s /v:off /c \"\"{path}\" {arguments}\"" : arguments,
            WorkingDirectory = workingDirectory ?? Environment.SystemDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = captureOutput || limit is not null,
            RedirectStandardError = limit is not null
        };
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
