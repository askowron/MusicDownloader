using System.Globalization;
using System.Text.Json;
using MusicDownloader.Core.Models;

namespace MusicDownloader.Core.Services;

/// <summary>Rozwiązywanie linków (film, playlista, kanał) i pobieranie audio przez yt-dlp.</summary>
public sealed class YtDlpService
{
    public AppSettings Settings { get; set; }
    public ToolPaths Tools { get; set; }

    public YtDlpService(AppSettings settings, ToolPaths tools)
    {
        Settings = settings;
        Tools = tools;
    }

    /// <summary>
    /// Pobiera metadane adresu. Dla playlisty/kanału zwraca listę pozycji (bez limitu długości).
    /// <paramref name="playlist"/>: null = domyślnie, false = tylko pojedynczy film, true = cała playlista.
    /// </summary>
    public async Task<MediaInfo> ResolveAsync(string url, bool? playlist = null, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(url))
            throw new ArgumentException("Podaj adres URL.", nameof(url));
        if (!Tools.HasYtDlp)
            throw new InvalidOperationException("Nie znaleziono yt-dlp — pobierz narzędzia w Ustawieniach.");

        url = url.Trim();
        var args = YtDlpArgumentBuilder.BuildInfoArgs(url, Settings, playlist);
        var res = await ProcessRunner.RunAsync(Tools.YtDlp!, args, cancellationToken: ct).ConfigureAwait(false);
        if (res.Canceled)
            throw new OperationCanceledException(ct);
        if (res.ExitCode != 0 || string.IsNullOrWhiteSpace(res.StandardOutput))
            throw new InvalidOperationException(ErrorTranslator.ToPolish(ExtractYtDlpError(res)));

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(ExtractJson(res.StandardOutput));
        }
        catch (JsonException)
        {
            throw new InvalidOperationException(ErrorTranslator.ToPolish(ExtractYtDlpError(res) ?? "Serwis zwrócił nieoczekiwane dane."));
        }

        using (doc)
        {
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("Serwis zwrócił nieoczekiwane dane.");

            // Kanał (np. youtube.com/@nazwa) zwraca listę zakładek (Videos, Shorts, Live…).
            // Automatycznie wchodzimy w zakładkę „Videos”, żeby użytkownik od razu dostał listę filmów.
            if (playlist != false && TryGetChannelVideosTabUrl(root, out var tabUrl))
                return await ResolveAsync(tabUrl, true, ct).ConfigureAwait(false);

            return ParseMediaInfo(root, url);
        }
    }

    /// <summary>Pobiera pojedynczy utwór i konwertuje go do wybranego formatu (yt-dlp + ffmpeg).</summary>
    public async Task<DownloadOutcome> DownloadAsync(DownloadJob job, Action<JobProgressSnapshot>? onUpdate = null, CancellationToken ct = default)
    {
        if (!Tools.HasYtDlp)
            return DownloadOutcome.CreateFailed("Nie znaleziono yt-dlp — pobierz narzędzia w Ustawieniach.");

        Directory.CreateDirectory(job.OutputDirectory);

        string? archive = null;
        if (Settings.SkipDuplicates && job.PlaylistIndex is not null && job.PlaylistGroupId is not null)
        {
            Directory.CreateDirectory(AppPaths.DataDirectory);
            archive = AppPaths.ArchiveFile;
        }

        var args = YtDlpArgumentBuilder.BuildDownloadArgs(job, Settings, Tools, archive);
        string? file = null;
        string? lastError = null;
        string? newTitle = null;
        var skipped = false;
        var startedUtc = DateTime.UtcNow;

        void HandleLine(string line)
        {
            if (ProgressParser.TryParseYtDlpProgress(line, out var progress))
            {
                onUpdate?.Invoke(new JobProgressSnapshot(JobStage.Downloading, progress.Percent, progress.Speed, progress.Eta, progress.DownloadedBytes, progress.TotalBytes));
                return;
            }
            var title = ProgressParser.ParseTitleMarker(line);
            if (title is not null)
            {
                newTitle = title;
                onUpdate?.Invoke(new JobProgressSnapshot(JobStage.Downloading, job.ProgressPercent, job.SpeedText, job.EtaText, job.DownloadedBytes, job.TotalBytes, title));
                return;
            }
            var path = ProgressParser.ParseFileMarker(line);
            if (path is not null)
            {
                file = path;
                return;
            }
            if (ProgressParser.IsPostProcessingLine(line))
            {
                onUpdate?.Invoke(new JobProgressSnapshot(JobStage.Converting, 100, "", "", 0, null));
                return;
            }
            if (ProgressParser.IsDuplicateSkipLine(line))
            {
                skipped = true;
                return;
            }
            var error = ProgressParser.ExtractError(line);
            if (error is not null)
                lastError = error;
        }

        ProcessResult result;
        try
        {
            result = await ProcessRunner.RunAsync(Tools.YtDlp!, args, HandleLine, HandleLine, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return DownloadOutcome.CreateCanceled();
        }

        if (result.Canceled || ct.IsCancellationRequested)
            return DownloadOutcome.CreateCanceled();

        if (result.ExitCode != 0)
        {
            var error = lastError ?? ExtractYtDlpError(result) ?? $"yt-dlp zakończył się kodem {result.ExitCode}.";
            return DownloadOutcome.CreateFailed(ErrorTranslator.ToPolish(error));
        }

        if (skipped && string.IsNullOrEmpty(file))
            return new DownloadOutcome(true, false, true, null, null);

        file ??= FindNewestOutputFile(job.OutputDirectory, job.Format.Extension(), startedUtc);
        if (string.IsNullOrEmpty(file) || !File.Exists(file))
        {
            // yt-dlp mógł zakończyć się sukcesem, ale bez znacznika pliku (np. nietypowy ekstraktor).
            file ??= FindNewestOutputFile(job.OutputDirectory, job.Format.Extension(), startedUtc);
            if (string.IsNullOrEmpty(file) || !File.Exists(file))
                return DownloadOutcome.CreateFailed("Pobieranie zakończyło się, ale nie odnaleziono pliku wyjściowego. Sprawdź komunikat w dzienniku.");
        }

        if (newTitle is not null && !string.IsNullOrWhiteSpace(newTitle))
            onUpdate?.Invoke(new JobProgressSnapshot(JobStage.Converting, 100, "", "", 0, null, newTitle));

        return new DownloadOutcome(true, false, false, file, null);
    }

    internal static string? FindNewestOutputFile(string directory, string extension, DateTime sinceUtc)
    {
        try
        {
            if (!Directory.Exists(directory))
                return null;
            var threshold = sinceUtc.AddSeconds(-3);
            return new DirectoryInfo(directory)
                .EnumerateFiles("*" + extension, SearchOption.TopDirectoryOnly)
                .Where(f => f.LastWriteTimeUtc >= threshold)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .Select(f => f.FullName)
                .FirstOrDefault();
        }
        catch
        {
            return null;
        }
    }

    internal static MediaInfo ParseMediaInfo(JsonElement root, string inputUrl)
    {
        var type = GetString(root, "_type") ?? "video";
        var title = GetString(root, "title") ?? GetString(root, "fulltitle") ?? GetString(root, "id") ?? "(bez tytułu)";
        var webpage = GetString(root, "webpage_url") ?? GetString(root, "original_url") ?? inputUrl;

        var info = new MediaInfo
        {
            Url = webpage,
            WebpageUrl = webpage,
            Id = GetString(root, "id") ?? "",
            Title = title,
            Uploader = GetString(root, "uploader") ?? GetString(root, "channel") ?? GetString(root, "creator"),
            DurationSeconds = GetDouble(root, "duration"),
            ThumbnailUrl = GetThumbnail(root),
            Extractor = GetString(root, "extractor_key") ?? GetString(root, "extractor"),
            Description = GetString(root, "description"),
            ViewCount = GetLong(root, "view_count"),
            UploadDate = GetString(root, "upload_date"),
        };

        if (root.TryGetProperty("entries", out var entries) && entries.ValueKind == JsonValueKind.Array)
        {
            var position = 0;
            foreach (var entryElement in entries.EnumerateArray())
            {
                position++;
                if (entryElement.ValueKind != JsonValueKind.Object)
                    continue;
                var entry = ParseEntry(entryElement, position);
                if (entry is not null)
                    info.Entries.Add(entry);
            }
            var isPlaylistType = type is "playlist" or "multi_video";
            info.IsPlaylist = isPlaylistType || info.Entries.Count > 0;
            if (info.IsPlaylist)
            {
                info.PlaylistTitle = title;
                var declared = GetInt(root, "playlist_count");
                info.PlaylistCount = Math.Max(declared ?? 0, info.Entries.Count);
                if (info.PlaylistCount == 0)
                    info.PlaylistCount = null;
            }
        }

        return info;
    }

    internal static bool TryGetChannelVideosTabUrl(JsonElement root, out string tabUrl)
    {
        tabUrl = "";
        if (!root.TryGetProperty("entries", out var entries) || entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() == 0)
            return false;

        string? firstUrl = null;
        string? videosUrl = null;
        foreach (var entry in entries.EnumerateArray())
        {
            if (entry.ValueKind != JsonValueKind.Object)
                return false;
            var entryType = GetString(entry, "_type") ?? "";
            var ieKey = GetString(entry, "ie_key") ?? GetString(entry, "extractor_key") ?? "";
            var isTab = entryType == "playlist" || ieKey.Equals("YoutubeTab", StringComparison.OrdinalIgnoreCase);
            if (!isTab)
                return false;
            var url = GetString(entry, "url") ?? GetString(entry, "webpage_url") ?? "";
            if (url.Length == 0)
                continue;
            firstUrl ??= url;
            var entryTitle = GetString(entry, "title") ?? "";
            if (entryTitle.Equals("Videos", StringComparison.OrdinalIgnoreCase) || entryTitle.Equals("Filmy", StringComparison.OrdinalIgnoreCase) || entryTitle.Equals("Wideo", StringComparison.OrdinalIgnoreCase))
                videosUrl ??= url;
        }

        var chosen = videosUrl ?? firstUrl;
        if (string.IsNullOrEmpty(chosen))
            return false;
        tabUrl = chosen;
        return true;
    }

    private static MediaEntry? ParseEntry(JsonElement element, int index)
    {
        var id = GetString(element, "id") ?? "";
        var url = GetString(element, "url") ?? GetString(element, "webpage_url") ?? "";
        if (string.IsNullOrEmpty(url) || !url.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            var ieKey = GetString(element, "ie_key") ?? GetString(element, "extractor_key") ?? "";
            if (!string.IsNullOrEmpty(id) && ieKey.StartsWith("Youtube", StringComparison.OrdinalIgnoreCase))
                url = "https://www.youtube.com/watch?v=" + id;
            else if (string.IsNullOrEmpty(url))
                return null;
        }

        return new MediaEntry
        {
            Index = index,
            Id = id,
            Url = url,
            Title = GetString(element, "title") ?? "(bez tytułu)",
            Uploader = GetString(element, "uploader") ?? GetString(element, "channel"),
            DurationSeconds = GetDouble(element, "duration"),
            ThumbnailUrl = GetUrlFromThumbnails(element),
            Extractor = GetString(element, "ie_key") ?? GetString(element, "extractor_key") ?? GetString(element, "extractor"),
        };
    }

    private static string ExtractJson(string stdout)
    {
        var start = stdout.IndexOf('{');
        if (start < 0)
            throw new JsonException("Brak danych JSON w odpowiedzi yt-dlp.");
        return stdout[start..].Trim();
    }

    internal static string? ExtractYtDlpError(ProcessResult result)
    {
        var candidates = new List<string>();
        foreach (var text in new[] { result.StandardError, result.StandardOutput })
        {
            if (string.IsNullOrEmpty(text))
                continue;
            foreach (var line in text.Split('\n'))
            {
                var error = ProgressParser.ExtractError(line);
                if (error is not null)
                    candidates.Add(error);
            }
        }
        if (candidates.Count > 0)
            return candidates[^1];
        var last = result.StandardError.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.Trim())
            .LastOrDefault(l => l.Length > 0);
        return last;
    }

    // --- pomocnicze odczyty JSON ---

    private static string? GetString(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v))
            return null;
        return v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null,
        };
    }

    private static double? GetDouble(JsonElement e, string name)
    {
        if (!e.TryGetProperty(name, out var v))
            return null;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d))
            return d;
        if (v.ValueKind == JsonValueKind.String && double.TryParse(v.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return null;
    }

    private static int? GetInt(JsonElement e, string name)
    {
        var d = GetDouble(e, name);
        return d is null ? null : (int)Math.Round(d.Value);
    }

    private static long? GetLong(JsonElement e, string name)
    {
        var d = GetDouble(e, name);
        return d is null ? null : (long)Math.Round(d.Value);
    }

    private static string? GetThumbnail(JsonElement e)
    {
        var single = GetString(e, "thumbnail");
        if (!string.IsNullOrWhiteSpace(single))
            return single;
        return GetUrlFromThumbnails(e);
    }

    private static string? GetUrlFromThumbnails(JsonElement e)
    {
        if (!e.TryGetProperty("thumbnails", out var thumbs) || thumbs.ValueKind != JsonValueKind.Array)
            return null;
        string? url = null;
        foreach (var t in thumbs.EnumerateArray())
        {
            if (t.ValueKind == JsonValueKind.Object)
            {
                var u = GetString(t, "url");
                if (!string.IsNullOrWhiteSpace(u))
                    url = u;
            }
        }
        return url;
    }
}
