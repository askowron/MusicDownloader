using System.Globalization;

namespace MusicDownloader.Core.Services;

public readonly record struct DownloadProgressInfo(
    double Percent,
    string Speed,
    string Eta,
    long DownloadedBytes,
    long? TotalBytes);

public enum JobStage
{
    Downloading,
    Converting,
}

public sealed record JobProgressSnapshot(
    JobStage Stage,
    double Percent,
    string Speed,
    string Eta,
    long DownloadedBytes,
    long? TotalBytes,
    string? Title = null);

/// <summary>Parsowanie znaczników postępu wypisywanych przez yt-dlp oraz komunikatów ffmpeg.</summary>
public static class ProgressParser
{
    public const string ProgressMarker = "@@PROG@@";
    public const string FileMarker = "@@FILE@@";
    public const string TitleMarker = "@@TITLE@@";

    public const string ProgressTemplate =
        "download:" + ProgressMarker +
        "%(progress._percent_str)s|%(progress._speed_str)s|%(progress._eta_str)s|%(progress.downloaded_bytes)s|%(progress.total_bytes)s";

    private static readonly string[] PostProcessingTokens =
    [
        "[ExtractAudio]", "[Merger]", "[Metadata]", "[EmbedThumbnail]", "[FixupM4a]", "[FixupStretched]",
        "[VideoConvertor]", "[VideoRemuxer]", "[SplitChapters]", "[MoveFiles]", "[ThumbnailsConvertor]",
        "[ModifyChapters]", "[SubtitlesConvertor]", "[EmbedSubtitle]",
    ];

    public static bool TryParseYtDlpProgress(string line, out DownloadProgressInfo info)
    {
        info = default;
        if (string.IsNullOrEmpty(line))
            return false;
        var trimmed = line.Trim();
        if (!trimmed.StartsWith(ProgressMarker, StringComparison.Ordinal))
            return false;

        var payload = trimmed[ProgressMarker.Length..];
        var parts = payload.Split('|');
        if (parts.Length < 5)
            return false;

        var percent = ParsePercent(parts[0]);
        var speed = parts[1].Trim();
        var eta = parts[2].Trim();
        var downloaded = ParseLong(parts[3]);
        var total = ParseNullableLong(parts[4]);

        info = new DownloadProgressInfo(percent, speed, eta, downloaded, total);
        return true;
    }

    /// <summary>Zwraca tytuł z linii „@@TITLE@@…”.</summary>
    public static string? ParseTitleMarker(string line)
    {
        if (string.IsNullOrEmpty(line))
            return null;
        var trimmed = line.Trim();
        if (!trimmed.StartsWith(TitleMarker, StringComparison.Ordinal))
            return null;
        var title = trimmed[TitleMarker.Length..].Trim();
        return title.Length == 0 ? null : title;
    }

    /// <summary>Zwraca ścieżkę pliku z linii „@@FILE@@…”.</summary>
    public static string? ParseFileMarker(string line)
    {
        if (string.IsNullOrEmpty(line))
            return null;
        var trimmed = line.Trim();
        if (!trimmed.StartsWith(FileMarker, StringComparison.Ordinal))
            return null;
        var path = trimmed[FileMarker.Length..].Trim();
        return path.Length == 0 ? null : path;
    }

    /// <summary>Czy linia oznacza etap przetwarzania po pobraniu (konwersja, tagowanie, osadzanie okładki)?</summary>
    public static bool IsPostProcessingLine(string line)
    {
        if (string.IsNullOrEmpty(line))
            return false;
        foreach (var token in PostProcessingTokens)
        {
            if (line.Contains(token, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    public static bool IsDuplicateSkipLine(string line)
        => !string.IsNullOrEmpty(line) &&
           line.Contains("has already been recorded in the archive", StringComparison.OrdinalIgnoreCase);

    /// <summary>Wyciąga treść błędu z linii „ERROR: …”.</summary>
    public static string? ExtractError(string line)
    {
        if (string.IsNullOrEmpty(line))
            return null;
        var trimmed = line.Trim();
        if (trimmed.StartsWith("ERROR:", StringComparison.OrdinalIgnoreCase))
        {
            var msg = trimmed[6..].Trim();
            return msg.Length == 0 ? "Nieznany błąd" : msg;
        }
        return null;
    }

    private static double ParsePercent(string value)
    {
        var s = value.Trim().TrimEnd('%').Trim();
        return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d)
            ? Math.Clamp(d, 0, 100)
            : 0;
    }

    private static long ParseLong(string value)
    {
        var s = value.Trim();
        if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l))
            return l;
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && !double.IsNaN(d) && d >= 0)
            return (long)d;
        return 0;
    }

    private static long? ParseNullableLong(string value)
    {
        var s = value.Trim();
        if (s.Length == 0 || s.Equals("NA", StringComparison.OrdinalIgnoreCase) || s.Equals("None", StringComparison.OrdinalIgnoreCase) || s.Equals("N/A", StringComparison.OrdinalIgnoreCase))
            return null;
        if (long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var l))
            return l > 0 ? l : null;
        if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) && !double.IsNaN(d) && d > 0)
            return (long)d;
        return null;
    }
}
