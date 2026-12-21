using System.Diagnostics;
using System.Text;

namespace MusicDownloader.Core.Services;

public sealed record ProcessResult(int ExitCode, string StandardOutput, string StandardError, bool Canceled);

/// <summary>Uruchamianie procesów potomnych (yt-dlp, ffmpeg, ffprobe) z przechwytywaniem wyjścia UTF-8 i anulowaniem.</summary>
public static class ProcessRunner
{
    public static async Task<ProcessResult> RunAsync(
        string fileName,
        IEnumerable<string> arguments,
        Action<string>? onStdout = null,
        Action<string>? onStderr = null,
        CancellationToken cancellationToken = default,
        string? workingDirectory = null,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("Brak ścieżki do programu.", nameof(fileName));

        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = false,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
            WorkingDirectory = string.IsNullOrWhiteSpace(workingDirectory) ? Environment.CurrentDirectory : workingDirectory,
        };
        if (arguments is not null)
        {
            foreach (var arg in arguments)
                psi.ArgumentList.Add(arg);
        }
        if (environment is not null)
        {
            foreach (var kv in environment)
                psi.Environment[kv.Key] = kv.Value;
        }

        using var process = new Process { StartInfo = psi };
        if (!process.Start())
            throw new InvalidOperationException($"Nie udało się uruchomić programu: {fileName}");

        var stdout = new StringBuilder();
        var stderr = new StringBuilder();

        using var reg = cancellationToken.Register(() =>
        {
            try
            {
                if (!process.HasExited)
                    process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Proces mógł już zakończyć się w międzyczasie.
            }
        });

        var outTask = PumpAsync(process.StandardOutput, stdout, onStdout);
        var errTask = PumpAsync(process.StandardError, stderr, onStderr);

        try
        {
            await process.WaitForExitAsync().ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // Proces zakończył się, zanim zdążyliśmy poczekać.
        }

        await Task.WhenAll(outTask, errTask).ConfigureAwait(false);

        var exitCode = -1;
        try
        {
            exitCode = process.ExitCode;
        }
        catch
        {
            // ignore
        }

        return new ProcessResult(exitCode, stdout.ToString(), stderr.ToString(), cancellationToken.IsCancellationRequested);
    }

    private static async Task PumpAsync(StreamReader reader, StringBuilder buffer, Action<string>? handler)
    {
        try
        {
            while (true)
            {
                var line = await reader.ReadLineAsync().ConfigureAwait(false);
                if (line is null)
                    break;

                lock (buffer)
                    buffer.AppendLine(line);

                if (handler is not null)
                {
                    try
                    {
                        handler(line);
                    }
                    catch
                    {
                        // Wyjątki w callbacku nie mogą przerwać odczytu strumienia.
                    }
                }
            }
        }
        catch
        {
            // Strumień zamknięty (proces zabity) — kończymy odczyt.
        }
    }
}
