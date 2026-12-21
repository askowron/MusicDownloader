using System.IO.Compression;
using System.Text;
using MusicDownloader.Core.Models;

namespace MusicDownloader.Core.Services;

public sealed record ToolPaths(string? YtDlp, string? Ffmpeg, string? Ffprobe)
{
    public bool HasYtDlp => !string.IsNullOrWhiteSpace(YtDlp) && File.Exists(YtDlp);
    public bool HasFfmpeg => !string.IsNullOrWhiteSpace(Ffmpeg) && File.Exists(Ffmpeg);
    public bool HasFfprobe => !string.IsNullOrWhiteSpace(Ffprobe) && File.Exists(Ffprobe);
    public bool IsReady => HasYtDlp && HasFfmpeg;
}

public sealed record ToolDownloadProgress(string Tool, string Stage, long BytesReceived, long? TotalBytes)
{
    public double? Percent => TotalBytes is > 0
        ? Math.Clamp(100.0 * BytesReceived / TotalBytes.Value, 0, 100)
        : null;
}

public sealed class ToolException : Exception
{
    public ToolException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>
/// Lokalizowanie oraz automatyczne pobieranie/aktualizacja yt-dlp i ffmpeg (ffprobe).
/// Dzięki temu klon jest w pełni funkcjonalny także na czystym systemie.
/// </summary>
public sealed class ToolService
{
    public const string YtDlpLatestUrl = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/yt-dlp.exe";
    public const string YtDlpApiUrl = "https://api.github.com/repos/yt-dlp/yt-dlp/releases/latest";
    public const string FfmpegZipUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

    private const string YtDlpExe = "yt-dlp.exe";
    private const string FfmpegExe = "ffmpeg.exe";
    private const string FfprobeExe = "ffprobe.exe";

    private readonly HttpClient _http;
    private readonly AppSettings _settings;

    public string ToolsDirectory { get; }

    public ToolService(AppSettings settings, string? toolsDirectory = null, HttpClient? httpClient = null)
    {
        _settings = settings;
        ToolsDirectory = toolsDirectory ?? AppPaths.ToolsDirectory;
        _http = httpClient ?? CreateHttpClient();
    }

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("MusicDownloader/1.0 (+https://github.com/yt-dlp/yt-dlp)");
        return client;
    }

    /// <summary>Szuka yt-dlp, ffmpeg i ffprobe: ręczne wskazanie → katalog narzędzi → katalog aplikacji → PATH.</summary>
    public ToolPaths Locate()
    {
        var baseDir = AppContext.BaseDirectory;
        var currentDir = Environment.CurrentDirectory;
        var exeDir = Path.GetDirectoryName(Environment.ProcessPath ?? baseDir) ?? baseDir;
        var parentDir = Path.GetDirectoryName(baseDir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) ?? "";

        var candidates = new List<string>
        {
            ToolsDirectory,
            Path.Combine(baseDir, "tools"),
            baseDir,
            Path.Combine(exeDir, "tools"),
            exeDir,
            Path.Combine(currentDir, "tools"),
            currentDir,
        };
        // CLI leży w podkatalogu „cli” obok katalogu „tools” aplikacji.
        if (!string.IsNullOrEmpty(parentDir))
        {
            candidates.Add(Path.Combine(parentDir, "tools"));
            candidates.Add(parentDir);
        }
        var dirs = candidates.Where(d => !string.IsNullOrWhiteSpace(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        var ytDlp = FirstExisting(
            _settings.YtDlpPath,
            dirs.Select(d => Path.Combine(d, YtDlpExe)).ToArray(),
            FindOnPath(YtDlpExe));

        var ffmpeg = FirstExisting(
            _settings.FfmpegPath,
            dirs.Select(d => Path.Combine(d, FfmpegExe)).ToArray(),
            FindOnPath(FfmpegExe));

        var ffprobeCandidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(_settings.FfprobePath))
            ffprobeCandidates.Add(_settings.FfprobePath!);
        if (ffmpeg is not null)
            ffprobeCandidates.Add(Path.Combine(Path.GetDirectoryName(ffmpeg)!, FfprobeExe));
        ffprobeCandidates.AddRange(dirs.Select(d => Path.Combine(d, FfprobeExe)));
        var ffprobe = FirstExisting(null, ffprobeCandidates.ToArray(), FindOnPath(FfprobeExe));

        return new ToolPaths(ytDlp, ffmpeg, ffprobe);
    }

    /// <summary>Pobiera brakujące narzędzia (yt-dlp i/lub ffmpeg).</summary>
    public async Task<ToolPaths> EnsureToolsAsync(IProgress<ToolDownloadProgress>? progress = null, CancellationToken ct = default)
    {
        var tools = Locate();
        if (!tools.HasYtDlp)
            await UpdateYtDlpAsync(progress, ct).ConfigureAwait(false);
        if (!tools.HasFfmpeg)
            await DownloadFfmpegAsync(progress, ct).ConfigureAwait(false);
        return Locate();
    }

    /// <summary>Pobiera najnowszą wersję yt-dlp.exe z oficjalnych wydań GitHub i zapisuje w katalogu narzędzi.</summary>
    public async Task<string> UpdateYtDlpAsync(IProgress<ToolDownloadProgress>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(ToolsDirectory);
        var target = Path.Combine(ToolsDirectory, YtDlpExe);
        var temp = target + ".download";

        string url = YtDlpLatestUrl;
        try
        {
            url = await ResolveLatestYtDlpUrlAsync(ct).ConfigureAwait(false) ?? YtDlpLatestUrl;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // API GitHuba bywa limitowane — używamy stałego adresu „latest/download”.
        }

        try
        {
            await DownloadFileAsync(url, temp, "yt-dlp", progress, ct).ConfigureAwait(false);
            var info = new FileInfo(temp);
            if (info.Length < 1_000_000)
                throw new ToolException("Pobrany plik yt-dlp.exe jest nieprawidłowy (zbyt mały).");
            progress?.Report(new ToolDownloadProgress("yt-dlp", "Instalowanie…", info.Length, info.Length));
            File.Move(temp, target, overwrite: true);
            return target;
        }
        catch (IOException ex)
        {
            TryDelete(temp);
            throw new ToolException("Nie udało się zapisać yt-dlp.exe. Zamknij działające pobieranie i spróbuj ponownie.", ex);
        }
        catch
        {
            TryDelete(temp);
            throw;
        }
    }

    /// <summary>Pobiera ffmpeg (build essentials z gyan.dev) i rozpakowuje ffmpeg.exe oraz ffprobe.exe.</summary>
    public async Task DownloadFfmpegAsync(IProgress<ToolDownloadProgress>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(ToolsDirectory);
        var zipPath = Path.Combine(Path.GetTempPath(), $"musicdownloader-ffmpeg-{Guid.NewGuid():N}.zip");
        try
        {
            await DownloadFileAsync(FfmpegZipUrl, zipPath, "ffmpeg", progress, ct).ConfigureAwait(false);

            progress?.Report(new ToolDownloadProgress("ffmpeg", "Rozpakowywanie…", 0, null));
            using var zip = ZipFile.OpenRead(zipPath);
            foreach (var name in new[] { FfmpegExe, FfprobeExe })
            {
                var entry = zip.Entries.FirstOrDefault(e =>
                    e.FullName.EndsWith("/bin/" + name, StringComparison.OrdinalIgnoreCase) ||
                    e.FullName.EndsWith("\\bin\\" + name, StringComparison.OrdinalIgnoreCase));
                if (entry is null)
                    throw new ToolException($"W archiwum ffmpeg nie znaleziono pliku {name}.");

                var target = Path.Combine(ToolsDirectory, name);
                var temp = target + ".download";
                entry.ExtractToFile(temp, overwrite: true);
                File.Move(temp, target, overwrite: true);
            }
            progress?.Report(new ToolDownloadProgress("ffmpeg", "Gotowe", 1, 1));
        }
        catch (IOException ex)
        {
            throw new ToolException("Nie udało się zapisać plików ffmpeg. Zamknij programy korzystające z ffmpeg i spróbuj ponownie.", ex);
        }
        finally
        {
            TryDelete(zipPath);
        }
    }

    public async Task<string?> GetYtDlpVersionAsync(ToolPaths? tools = null, CancellationToken ct = default)
    {
        tools ??= Locate();
        if (!tools.HasYtDlp)
            return null;
        try
        {
            var res = await ProcessRunner.RunAsync(tools.YtDlp!, ["--version"], cancellationToken: ct).ConfigureAwait(false);
            return res.ExitCode == 0 ? res.StandardOutput.Trim().Split('\n')[0].Trim() : null;
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> GetFfmpegVersionAsync(ToolPaths? tools = null, CancellationToken ct = default)
    {
        tools ??= Locate();
        if (!tools.HasFfmpeg)
            return null;
        try
        {
            var res = await ProcessRunner.RunAsync(tools.Ffmpeg!, ["-version"], cancellationToken: ct).ConfigureAwait(false);
            var first = res.StandardOutput.Split('\n').FirstOrDefault()?.Trim() ?? "";
            // "ffmpeg version 9.1-essentials_build-www.gyan.dev Copyright..."
            var idx = first.IndexOf(" Copyright", StringComparison.OrdinalIgnoreCase);
            return idx > 0 ? first[..idx].Replace("ffmpeg version ", "", StringComparison.OrdinalIgnoreCase).Trim() : first;
        }
        catch
        {
            return null;
        }
    }

    private async Task<string?> ResolveLatestYtDlpUrlAsync(CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, YtDlpApiUrl);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            return null;
        var json = await resp.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        using var doc = System.Text.Json.JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == System.Text.Json.JsonValueKind.Array)
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() : null;
                if (string.Equals(name, YtDlpExe, StringComparison.OrdinalIgnoreCase))
                    return asset.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
            }
        }
        return null;
    }

    private async Task DownloadFileAsync(string url, string destination, string toolName, IProgress<ToolDownloadProgress>? progress, CancellationToken ct)
    {
        using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (!resp.IsSuccessStatusCode)
            throw new ToolException($"Nie udało się pobrać {toolName} (HTTP {(int)resp.StatusCode}).");
        var total = resp.Content.Headers.ContentLength;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);

        await using var source = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var target = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        var buffer = new byte[81920];
        long received = 0;
        var lastReport = DateTime.UtcNow;
        while (true)
        {
            var read = await source.ReadAsync(buffer, ct).ConfigureAwait(false);
            if (read <= 0)
                break;
            await target.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            received += read;
            var now = DateTime.UtcNow;
            if (now - lastReport > TimeSpan.FromMilliseconds(150))
            {
                lastReport = now;
                progress?.Report(new ToolDownloadProgress(toolName, "Pobieranie…", received, total));
            }
        }
        progress?.Report(new ToolDownloadProgress(toolName, "Pobieranie…", received, total ?? received));
    }

    private static string? FirstExisting(string? explicitPath, string[] candidates, string? onPath)
    {
        if (!string.IsNullOrWhiteSpace(explicitPath) && File.Exists(explicitPath))
            return explicitPath;
        foreach (var c in candidates)
        {
            if (!string.IsNullOrWhiteSpace(c) && File.Exists(c))
                return c;
        }
        return onPath;
    }

    private static string? FindOnPath(string exeName)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path))
            return null;
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim('"'), exeName);
                if (File.Exists(candidate))
                    return candidate;
            }
            catch
            {
                // nieprawidłowy wpis PATH
            }
        }
        return null;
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
