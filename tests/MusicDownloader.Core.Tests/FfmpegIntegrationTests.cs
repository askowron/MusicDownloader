using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

namespace MusicDownloader.Core.Tests;

/// <summary>
/// Testy integracyjne z prawdziwym ffmpeg/ffprobe z katalogu tools repozytorium.
/// Są pomijane (bez błędu), gdy narzędzia nie są dostępne.
/// </summary>
public class FfmpegIntegrationTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "musicdownloader-ffmpeg-" + Guid.NewGuid().ToString("N"));
    private readonly ToolPaths _tools;
    private readonly FfmpegService _service;

    public FfmpegIntegrationTests()
    {
        Directory.CreateDirectory(_dir);
        _tools = LocateRepoTools();
        _service = new FfmpegService { Tools = _tools };
    }

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* ignore */ }
    }

    private static ToolPaths LocateRepoTools()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "src", "MusicDownloader.App", "tools");
            if (File.Exists(Path.Combine(candidate, "ffmpeg.exe")))
            {
                return new ToolPaths(
                    Path.Combine(candidate, "yt-dlp.exe"),
                    Path.Combine(candidate, "ffmpeg.exe"),
                    Path.Combine(candidate, "ffprobe.exe"));
            }
            dir = dir.Parent;
        }
        return new ToolPaths(null, null, null);
    }

    private async Task<string> CreateSineWavAsync()
    {
        var wav = Path.Combine(_dir, "sine.wav");
        var result = await ProcessRunner.RunAsync(_tools.Ffmpeg!, new[]
        {
            "-y", "-hide_banner", "-loglevel", "error",
            "-f", "lavfi", "-i", "sine=frequency=440:duration=1",
            "-c:a", "pcm_s16le", wav,
        });
        Assert.True(result.ExitCode == 0, "Nie udało się wygenerować pliku testowego: " + result.StandardError);
        return wav;
    }

    [Fact]
    public async Task ProbeDuration_reads_wav_length()
    {
        if (!_tools.HasFfmpeg || !_tools.HasFfprobe)
            return;
        var wav = await CreateSineWavAsync();
        var duration = await _service.ProbeDurationAsync(wav);
        Assert.NotNull(duration);
        Assert.InRange(duration!.Value, 0.9, 1.2);
    }

    [Fact]
    public async Task Converts_wav_to_mp3_320_with_metadata()
    {
        if (!_tools.HasFfmpeg || !_tools.HasFfprobe)
            return;
        var wav = await CreateSineWavAsync();
        var outDir = Path.Combine(_dir, "out");
        var job = new DownloadJob
        {
            Kind = JobKind.LocalFile,
            Source = wav,
            Title = "Sygnał testowy",
            Uploader = "MusicDownloader",
            Format = AudioFormat.Mp3,
            Bitrate = 320,
            OutputDirectory = outDir,
            DurationSeconds = 1.0,
        };

        var updates = new List<JobProgressSnapshot>();
        var outcome = await _service.ConvertAsync(job, s => updates.Add(s));

        Assert.True(outcome.Success, outcome.Error);
        Assert.NotNull(outcome.FilePath);
        Assert.True(File.Exists(outcome.FilePath));
        Assert.Equal(Path.Combine(outDir, "sine.mp3"), outcome.FilePath);
        Assert.Contains(updates, u => u.Percent == 100);

        var probe = await ProcessRunner.RunAsync(_tools.Ffprobe!, new[]
        {
            "-v", "error", "-show_entries", "format=format_name:format_tags=title,artist:stream=codec_name,bit_rate",
            "-of", "default=noprint_wrappers=1", outcome.FilePath!,
        });
        Assert.Contains("codec_name=mp3", probe.StandardOutput);
        Assert.Contains("bit_rate=320000", probe.StandardOutput);
        Assert.Contains("TAG:title=Sygnał testowy", probe.StandardOutput);
        Assert.Contains("TAG:artist=MusicDownloader", probe.StandardOutput);
    }

    [Fact]
    public async Task Lossless_flac_conversion_works()
    {
        if (!_tools.HasFfmpeg)
            return;
        var wav = await CreateSineWavAsync();
        var job = new DownloadJob
        {
            Kind = JobKind.LocalFile,
            Source = wav,
            Title = "Flac test",
            Format = AudioFormat.Flac,
            Bitrate = 320,
            OutputDirectory = Path.Combine(_dir, "flac"),
        };
        var outcome = await _service.ConvertAsync(job);
        Assert.True(outcome.Success, outcome.Error);
        Assert.NotNull(outcome.FilePath);
        Assert.True(new FileInfo(outcome.FilePath!).Length > 1000);
        Assert.EndsWith(".flac", outcome.FilePath);
    }

    [Fact]
    public async Task Second_conversion_does_not_overwrite_first_file()
    {
        if (!_tools.HasFfmpeg)
            return;
        var wav = await CreateSineWavAsync();
        var outDir = Path.Combine(_dir, "dupe");
        var job = new DownloadJob
        {
            Kind = JobKind.LocalFile, Source = wav, Title = "x", Format = AudioFormat.Ogg, Bitrate = 128, OutputDirectory = outDir,
        };
        var first = await _service.ConvertAsync(job);
        var second = await _service.ConvertAsync(job);
        Assert.True(first.Success, first.Error);
        Assert.True(second.Success, second.Error);
        Assert.NotEqual(first.FilePath, second.FilePath);
        Assert.EndsWith("sine.ogg", first.FilePath);
        Assert.EndsWith("sine (1).ogg", second.FilePath);
        Assert.True(File.Exists(first.FilePath));
        Assert.True(File.Exists(second.FilePath));
    }

    [Fact]
    public async Task All_lossless_and_lossy_formats_convert_successfully()
    {
        if (!_tools.HasFfmpeg)
            return;
        var wav = await CreateSineWavAsync();
        foreach (var format in AudioFormatInfo.All)
        {
            var job = new DownloadJob
            {
                Kind = JobKind.LocalFile,
                Source = wav,
                Title = "Format " + format,
                Format = format,
                Bitrate = 192,
                OutputDirectory = Path.Combine(_dir, "all-" + format),
            };
            var outcome = await _service.ConvertAsync(job);
            Assert.True(outcome.Success, $"{format}: {outcome.Error}");
            Assert.True(File.Exists(outcome.FilePath), $"{format}: brak pliku");
        }
    }

    [Fact]
    public async Task DecodeToWav_produces_pcm_wav_from_mp3()
    {
        if (!_tools.HasFfmpeg)
            return;
        var wav = await CreateSineWavAsync();
        var job = new DownloadJob
        {
            Kind = JobKind.LocalFile, Source = wav, Title = "x", Format = AudioFormat.Mp3, Bitrate = 320,
            OutputDirectory = Path.Combine(_dir, "decode-src"),
        };
        var mp3 = await _service.ConvertAsync(job);
        Assert.True(mp3.Success, mp3.Error);

        var previewWav = Path.Combine(_dir, "preview.wav");
        var ok = await _service.DecodeToWavAsync(mp3.FilePath!, previewWav);
        Assert.True(ok);
        Assert.True(File.Exists(previewWav));
        var duration = await _service.ProbeDurationAsync(previewWav);
        Assert.InRange(duration ?? 0, 0.9, 1.2);

        Assert.False(await _service.DecodeToWavAsync(Path.Combine(_dir, "brak.mp3"), Path.Combine(_dir, "brak.wav")));
    }

    [Fact]
    public async Task Missing_input_returns_polish_error()
    {
        var job = new DownloadJob
        {
            Kind = JobKind.LocalFile,
            Source = Path.Combine(_dir, "nieistnieje.mp4"),
            Title = "x",
            Format = AudioFormat.Mp3,
            Bitrate = 320,
            OutputDirectory = Path.Combine(_dir, "out"),
        };
        var outcome = await _service.ConvertAsync(job);
        Assert.False(outcome.Success);
        Assert.Contains("Nie znaleziono pliku", outcome.Error);
    }
}
