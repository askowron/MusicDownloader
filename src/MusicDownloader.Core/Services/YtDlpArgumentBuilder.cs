using System.Globalization;
using MusicDownloader.Core.Models;

namespace MusicDownloader.Core.Services;

/// <summary>Budowanie listy argumentów dla yt-dlp (czyste funkcje — łatwe do testowania).</summary>
public static class YtDlpArgumentBuilder
{
    /// <summary>Pole pomocnicze yt-dlp z tytułem przygotowanym do nazwy pliku (tytuł w tagach pozostaje oryginalny).</summary>
    private const string FileNameField = "mdl_name";

    /// <summary>
    /// Zamiany znaków niedozwolonych w Windows. Bez nich yt-dlp wstawia odpowiedniki pełnej szerokości
    /// (｜ ＂ ： ⧸), których wiele odtwarzaczy nie obsługuje.
    /// </summary>
    private static readonly (string Pattern, string Replacement)[] FileNameReplacements =
    [
        (@"\s*\|\s*", " - "),
        (@"\s*:\s+", " - "),
        (@"[:/\\]", "-"),
        ("\"", "'"),
        (@"[<>?*]", ""),
        (@"^\s+|\s+$", ""),
        (@"^$", "audio"),
    ];

    /// <summary>Argumenty zapytania o metadane (-J). <paramref name="playlist"/>: null = domyślnie, false = tylko pojedynczy utwór, true = cała playlista.</summary>
    public static List<string> BuildInfoArgs(string url, AppSettings settings, bool? playlist = null)
    {
        var args = new List<string>
        {
            "--ignore-config",
            "--no-color",
            "--no-warnings",
            "--encoding", "utf-8",
            "-J",
            "--flat-playlist",
        };
        if (playlist == false)
            args.Add("--no-playlist");
        else if (playlist == true)
            args.Add("--yes-playlist");

        AddNetworkArgs(args, settings);
        args.Add(url);
        return args;
    }

    public static List<string> BuildDownloadArgs(DownloadJob job, AppSettings settings, ToolPaths tools, string? archiveFile = null)
    {
        var bitrate = AudioFormatInfo.NormalizeBitrate(job.Bitrate);
        var args = new List<string>
        {
            "--ignore-config",
            "--no-color",
            "--newline",
            "--encoding", "utf-8",
            "--no-warnings",
            "--no-playlist",
            "--no-simulate",
            "--retries", "10",
            "--fragment-retries", "10",
            "--windows-filenames",
            "--trim-filenames", "150",
            "-P", "home:" + job.OutputDirectory,
            "--parse-metadata", $"title:%({FileNameField})s",
            "-o", BuildOutputTemplate(job, settings),
            "--progress-template", ProgressParser.ProgressTemplate,
            "--print", "before_dl:" + ProgressParser.TitleMarker + "%(title)s",
            "--print", "after_move:" + ProgressParser.FileMarker + "%(filepath)s",
            "-f", "bestaudio/best",
            "-x",
            "--audio-format", job.Format.ToYtDlpName(),
        };

        foreach (var (pattern, replacement) in FileNameReplacements)
            args.AddRange(["--replace-in-metadata", FileNameField, pattern, replacement]);

        if (job.Format == AudioFormat.Mp3)
        {
            // yt-dlp wymusza znacznik ID3v1, a ffmpeg zapisuje w nim surowe UTF-8, które odtwarzacze
            // (np. Winamp) czytają jako ANSI („SĹ‚onecko”). Pełne dane są w ID3v2.3 (UTF-16).
            args.AddRange(["--postprocessor-args", "Metadata+ffmpeg_o:-write_id3v1 0"]);
            args.AddRange(["--postprocessor-args", "EmbedThumbnail+ffmpeg_o:-write_id3v1 0"]);
        }

        if (!job.Format.IsLossless())
        {
            args.Add("--audio-quality");
            args.Add($"{bitrate}K");
        }

        if (settings.EmbedThumbnail)
            args.Add("--embed-thumbnail");
        if (settings.AddMetadata)
            args.Add("--add-metadata");
        if (settings.HighIntensity)
        {
            args.Add("--concurrent-fragments");
            args.Add("4");
        }
        if (!string.IsNullOrWhiteSpace(tools.Ffmpeg))
        {
            args.Add("--ffmpeg-location");
            args.Add(Path.GetDirectoryName(tools.Ffmpeg)!);
        }
        if (!string.IsNullOrWhiteSpace(archiveFile))
        {
            args.Add("--download-archive");
            args.Add(archiveFile);
        }

        AddNetworkArgs(args, settings);
        args.Add(job.Source);
        return args;
    }

    /// <summary>Szablon nazwy pliku dla yt-dlp (bez ścieżki katalogu — tę ustawia -P home:…).</summary>
    public static string BuildOutputTemplate(DownloadJob job, AppSettings settings)
    {
        var prefix = "";
        if (job.PlaylistIndex is int idx && settings.NumeratePlaylistFiles)
            prefix = idx.ToString("00", CultureInfo.InvariantCulture) + " - ";
        return prefix + $"%({FileNameField})s.%(ext)s";
    }

    public static void AddNetworkArgs(List<string> args, AppSettings settings)
    {
        if (settings.ProxyUrl is { Length: > 0 } proxy)
        {
            args.Add("--proxy");
            args.Add(proxy);
        }

        if (!string.IsNullOrWhiteSpace(settings.CookiesFile) && File.Exists(settings.CookiesFile))
        {
            args.Add("--cookies");
            args.Add(settings.CookiesFile.Trim());
        }
        else if (!string.IsNullOrWhiteSpace(settings.CookiesFromBrowser))
        {
            args.Add("--cookies-from-browser");
            args.Add(settings.CookiesFromBrowser.Trim());
        }
    }
}
