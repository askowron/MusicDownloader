namespace MusicDownloader.Core.Models;

/// <summary>Informacje o pojedynczym utworze/filmie zwrócone przez yt-dlp.</summary>
public sealed class MediaInfo
{
    public string Url { get; set; } = "";
    public string WebpageUrl { get; set; } = "";
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Uploader { get; set; }
    public double? DurationSeconds { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? Extractor { get; set; }
    public string? Description { get; set; }
    public long? ViewCount { get; set; }
    public string? UploadDate { get; set; }

    public bool IsPlaylist { get; set; }
    public string? PlaylistTitle { get; set; }
    public int? PlaylistCount { get; set; }
    public List<MediaEntry> Entries { get; set; } = [];

    public string DisplayTitle => string.IsNullOrWhiteSpace(Title) ? "(bez tytułu)" : Title;
}

/// <summary>Pojedyncza pozycja playlisty/kanału/wyników wyszukiwania.</summary>
public sealed class MediaEntry
{
    public int Index { get; set; }
    public string Url { get; set; } = "";
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string? Uploader { get; set; }
    public double? DurationSeconds { get; set; }
    public string? ThumbnailUrl { get; set; }
    public string? Extractor { get; set; }
}

public static class FormatUtil
{
    public static string FormatDuration(double? seconds)
    {
        if (seconds is null || double.IsNaN(seconds.Value) || seconds.Value < 0)
            return "";
        var total = (long)Math.Round(seconds.Value);
        var ts = TimeSpan.FromSeconds(total);
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}"
            : $"{ts.Minutes}:{ts.Seconds:00}";
    }

    public static string FormatDuration(TimeSpan ts)
    {
        if (ts < TimeSpan.Zero)
            ts = TimeSpan.Zero;
        return ts.TotalHours >= 1
            ? $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}"
            : $"{ts.Minutes}:{ts.Seconds:00}";
    }

    public static string FormatBytes(long? bytes)
    {
        if (bytes is null || bytes.Value < 0)
            return "";
        double b = bytes.Value;
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        var i = 0;
        while (b >= 1024 && i < units.Length - 1)
        {
            b /= 1024;
            i++;
        }
        return i == 0
            ? $"{b.ToString("0", System.Globalization.CultureInfo.InvariantCulture)} {units[i]}"
            : $"{b.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} {units[i]}";
    }
}
