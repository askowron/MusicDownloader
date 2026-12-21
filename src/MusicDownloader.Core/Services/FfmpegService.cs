using System.Globalization;
using MusicDownloader.Core.Models;

namespace MusicDownloader.Core.Services;

public sealed record DownloadOutcome(bool Success, bool Canceled, bool SkippedDuplicate, string? FilePath, string? Error)
{
    public static DownloadOutcome CreateCanceled() => new(false, true, false, null, null);
    public static DownloadOutcome CreateFailed(string? error) => new(false, false, false, null, error);
}

/// <summary>Konwersja lokalnych plików audio/wideo oraz plików pośrednich do wybranego formatu przy pomocy ffmpeg.</summary>
public sealed class FfmpegService
{
    public ToolPaths Tools { get; set; } = new(null, null, null);

    /// <summary>Argumenty ffmpeg dla konwersji pliku lokalnego (bez nazw wyjściowych zależnych od systemu).</summary>
    public static List<string> BuildConvertArgs(string input, string output, AudioFormat format, int bitrate, string? title = null, string? artist = null)
    {
        var kbps = AudioFormatInfo.NormalizeBitrate(bitrate);
        var args = new List<string>
        {
            "-y",
            "-hide_banner",
            "-loglevel", "error",
            "-nostats",
            "-i", input,
            "-vn", "-sn", "-dn",
            "-map_metadata", "0",
            "-progress", "pipe:1",
        };

        switch (format)
        {
            case AudioFormat.Mp3:
                args.AddRange(["-c:a", "libmp3lame", "-b:a", $"{kbps}k", "-id3v2_version", "3"]);
                break;
            case AudioFormat.M4a:
                args.AddRange(["-c:a", "aac", "-b:a", $"{kbps}k", "-movflags", "+faststart"]);
                break;
            case AudioFormat.Aac:
                args.AddRange(["-c:a", "aac", "-b:a", $"{kbps}k"]);
                break;
            case AudioFormat.Ogg:
                args.AddRange(["-c:a", "libvorbis", "-b:a", $"{kbps}k"]);
                break;
            case AudioFormat.Opus:
                args.AddRange(["-c:a", "libopus", "-b:a", $"{kbps}k"]);
                break;
            case AudioFormat.Flac:
                args.AddRange(["-c:a", "flac", "-compression_level", "8"]);
                break;
            case AudioFormat.Wav:
                args.AddRange(["-c:a", "pcm_s16le"]);
                break;
        }

        if (!string.IsNullOrWhiteSpace(title))
            args.AddRange(["-metadata", "title=" + title]);
        if (!string.IsNullOrWhiteSpace(artist))
            args.AddRange(["-metadata", "artist=" + artist]);

        args.Add(output);
        return args;
    }

    /// <summary>Odczytuje długość pliku multimedialnego przez ffprobe (sekundy) lub null, gdy się nie da.</summary>
    public async Task<double?> ProbeDurationAsync(string filePath, CancellationToken ct = default)
    {
        if (!Tools.HasFfprobe)
            return null;
        try
        {
            var res = await ProcessRunner.RunAsync(
                Tools.Ffprobe!,
                ["-v", "error", "-show_entries", "format=duration", "-of", "default=noprint_wrappers=1:nokey=1", filePath],
                cancellationToken: ct).ConfigureAwait(false);
            if (res.ExitCode != 0)
                return null;
            var text = res.StandardOutput.Trim().Split('\n').LastOrDefault()?.Trim();
            if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var seconds) && seconds > 0)
                return seconds;
            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Dekoduje dowolny plik multimedialny do tymczasowego WAV (PCM 16-bit stereo 44.1 kHz).
    /// Używane przez awaryjny odtwarzacz podglądu (MCI waveOut), gdy WPF MediaPlayer nie może odtworzyć pliku.
    /// </summary>
    public async Task<bool> DecodeToWavAsync(string input, string outputWav, CancellationToken ct = default)
    {
        if (!Tools.HasFfmpeg || !File.Exists(input))
            return false;
        try
        {
            var dir = Path.GetDirectoryName(outputWav);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var args = new[]
            {
                "-y", "-hide_banner", "-loglevel", "error", "-nostats",
                "-i", input, "-vn", "-sn", "-dn", "-ac", "2", "-ar", "44100", "-c:a", "pcm_s16le", outputWav,
            };
            var res = await ProcessRunner.RunAsync(Tools.Ffmpeg!, args, cancellationToken: ct).ConfigureAwait(false);
            return !res.Canceled && res.ExitCode == 0 && File.Exists(outputWav) && new FileInfo(outputWav).Length > 44;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    public async Task<DownloadOutcome> ConvertAsync(DownloadJob job, Action<JobProgressSnapshot>? onUpdate = null, CancellationToken ct = default)
    {
        var input = job.Source;
        if (!File.Exists(input))
            return DownloadOutcome.CreateFailed("Nie znaleziono pliku źródłowego.");

        if (!Tools.HasFfmpeg)
            return DownloadOutcome.CreateFailed("Nie znaleziono ffmpeg — pobierz narzędzia w Ustawieniach.");

        var outputDir = string.IsNullOrWhiteSpace(job.OutputDirectory) ? Path.GetDirectoryName(input)! : job.OutputDirectory;
        Directory.CreateDirectory(outputDir);

        var baseName = FilenameSanitizer.Sanitize(Path.GetFileNameWithoutExtension(input), 150);
        var outputPath = FilenameSanitizer.EnsureUniquePath(Path.Combine(outputDir, baseName + job.Format.Extension()));

        var duration = job.DurationSeconds ?? await ProbeDurationAsync(input, ct).ConfigureAwait(false);
        var args = BuildConvertArgs(input, outputPath, job.Format, job.Bitrate, job.Title, job.Uploader);

        var lastError = "";
        void HandleStdout(string line)
        {
            // -progress pipe:1 wypisuje pary klucz=wartość, m.in. out_time_us=…
            if (line.StartsWith("out_time_us=", StringComparison.Ordinal) || line.StartsWith("out_time_ms=", StringComparison.Ordinal))
            {
                var value = line[(line.IndexOf('=') + 1)..].Trim();
                if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var micros) && micros >= 0)
                {
                    double percent = 0;
                    if (duration is > 0)
                        percent = Math.Clamp(micros / 1_000_000.0 / duration.Value * 100.0, 0, 99.5);
                    onUpdate?.Invoke(new JobProgressSnapshot(JobStage.Converting, percent, "", "", 0, null));
                }
            }
        }
        void HandleStderr(string line)
        {
            if (!string.IsNullOrWhiteSpace(line))
                lastError = line.Trim();
        }

        ProcessResult result;
        try
        {
            result = await ProcessRunner.RunAsync(Tools.Ffmpeg!, args, HandleStdout, HandleStderr, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = new ProcessResult(-1, "", "", true);
        }

        if (result.Canceled || ct.IsCancellationRequested)
        {
            TryDelete(outputPath);
            return DownloadOutcome.CreateCanceled();
        }
        if (result.ExitCode != 0)
        {
            TryDelete(outputPath);
            var err = string.IsNullOrWhiteSpace(lastError) ? result.StandardError.Trim() : lastError;
            return DownloadOutcome.CreateFailed(ErrorTranslator.ToPolish(err.Length > 0 ? err : $"ffmpeg zakończył się kodem {result.ExitCode}."));
        }
        if (!File.Exists(outputPath))
            return DownloadOutcome.CreateFailed("ffmpeg nie utworzył pliku wyjściowego.");

        onUpdate?.Invoke(new JobProgressSnapshot(JobStage.Converting, 100, "", "", 0, null));
        return new DownloadOutcome(true, false, false, outputPath, null);
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // ignore
        }
    }
}
