using System.Text.Json.Serialization;

namespace MusicDownloader.Core.Models;

/// <summary>Wpis historii pobrań/konwersji.</summary>
public sealed class HistoryEntry
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string? Uploader { get; set; }
    public string Source { get; set; } = "";
    public string? FilePath { get; set; }
    public AudioFormat Format { get; set; } = AudioFormat.Mp3;
    public int Bitrate { get; set; } = 320;
    public DateTime CompletedAt { get; set; } = DateTime.Now;
    /// <summary>Completed, Failed, Skipped</summary>
    public string Status { get; set; } = "Completed";
    public string? Error { get; set; }
    public string? PlaylistTitle { get; set; }
    public long? FileSizeBytes { get; set; }

    [JsonIgnore]
    public string FormatText => AudioFormatInfo.QualityLabel(Format, Bitrate);

    [JsonIgnore]
    public string StatusText => Status switch
    {
        "Failed" => "Błąd",
        "Skipped" => "Pominięto",
        "Canceled" => "Anulowano",
        _ => "Gotowe",
    };

    [JsonIgnore]
    public string DateText => CompletedAt.ToString("yyyy-MM-dd HH:mm");
}
