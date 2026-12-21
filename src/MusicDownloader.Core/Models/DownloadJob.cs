namespace MusicDownloader.Core.Models;

public enum JobStatus
{
    Queued,
    Downloading,
    Converting,
    Completed,
    Skipped,
    Failed,
    Canceled,
}

public enum JobKind
{
    Url,
    LocalFile,
}

/// <summary>Pojedyncze zadanie pobrania lub konwersji audio.</summary>
public sealed class DownloadJob : ObservableObject
{
    private JobStatus _status = JobStatus.Queued;
    private double _progressPercent;
    private string _speedText = "";
    private string _etaText = "";
    private long _downloadedBytes;
    private long? _totalBytes;
    private string? _outputPath;
    private string? _errorMessage;
    private string _title = "";
    private string? _thumbnailPath;

    public Guid Id { get; init; } = Guid.NewGuid();
    public JobKind Kind { get; init; } = JobKind.Url;

    /// <summary>Adres źródłowy (URL) lub ścieżka pliku lokalnego.</summary>
    public string Source { get; init; } = "";
    public string? Uploader { get; init; }
    public double? DurationSeconds { get; init; }
    public string? ThumbnailUrl { get; init; }
    public AudioFormat Format { get; init; } = AudioFormat.Mp3;
    public int Bitrate { get; init; } = 320;
    public string OutputDirectory { get; init; } = "";
    public string? PlaylistTitle { get; init; }
    public int? PlaylistIndex { get; init; }
    public int? PlaylistTotal { get; init; }
    public string? PlaylistGroupId { get; init; }
    public DateTime AddedAt { get; init; } = DateTime.Now;
    public int Attempt { get; internal set; }

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    public JobStatus Status
    {
        get => _status;
        internal set
        {
            if (SetField(ref _status, value))
            {
                OnPropertyChanged(nameof(IsActive));
                OnPropertyChanged(nameof(IsTerminal));
                OnPropertyChanged(nameof(CanCancel));
                OnPropertyChanged(nameof(CanRetry));
                OnPropertyChanged(nameof(CanOpen));
                OnPropertyChanged(nameof(CanPlay));
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(ShowProgress));
                OnPropertyChanged(nameof(IsIndeterminate));
            }
        }
    }

    public double ProgressPercent
    {
        get => _progressPercent;
        internal set
        {
            var v = Math.Clamp(value, 0, 100);
            if (SetField(ref _progressPercent, v))
            {
                OnPropertyChanged(nameof(PercentText));
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string SpeedText
    {
        get => _speedText;
        internal set => SetField(ref _speedText, value ?? "");
    }

    public string EtaText
    {
        get => _etaText;
        internal set => SetField(ref _etaText, value ?? "");
    }

    public long DownloadedBytes
    {
        get => _downloadedBytes;
        internal set => SetField(ref _downloadedBytes, value);
    }

    public long? TotalBytes
    {
        get => _totalBytes;
        internal set => SetField(ref _totalBytes, value);
    }

    public string? OutputPath
    {
        get => _outputPath;
        internal set
        {
            if (SetField(ref _outputPath, value))
            {
                OnPropertyChanged(nameof(CanOpen));
                OnPropertyChanged(nameof(CanPlay));
            }
        }
    }

    public string? ThumbnailPath
    {
        get => _thumbnailPath;
        internal set => SetField(ref _thumbnailPath, value);
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        internal set
        {
            if (SetField(ref _errorMessage, value))
                OnPropertyChanged(nameof(StatusText));
        }
    }

    public bool IsRemoved { get; internal set; }

    // --- Właściwości pomocnicze do UI ---

    public bool IsActive => Status is JobStatus.Downloading or JobStatus.Converting;
    public bool IsTerminal => Status is JobStatus.Completed or JobStatus.Skipped or JobStatus.Failed or JobStatus.Canceled;
    public bool CanCancel => Status is JobStatus.Queued or JobStatus.Downloading or JobStatus.Converting;
    public bool CanRetry => Status is JobStatus.Failed or JobStatus.Canceled or JobStatus.Skipped;
    public bool CanOpen => Status == JobStatus.Completed && !string.IsNullOrEmpty(OutputPath) && File.Exists(OutputPath);
    public bool CanPlay => CanOpen;
    public bool ShowProgress => IsActive;
    public bool IsIndeterminate => Status == JobStatus.Converting || (Status == JobStatus.Downloading && TotalBytes is null or <= 0);

    public string FormatBadge => Format.DisplayName();

    public string QualityBadge => AudioFormatInfo.QualityLabel(Format, Bitrate);

    public string SubtitleText
    {
        get
        {
            var parts = new List<string>();
            if (PlaylistIndex is int idx)
                parts.Add(PlaylistTotal is int total and > 0 ? $"{idx}/{total}" : $"#{idx}");
            if (!string.IsNullOrWhiteSpace(Uploader))
                parts.Add(Uploader!);
            var dur = FormatUtil.FormatDuration(DurationSeconds);
            if (!string.IsNullOrEmpty(dur))
                parts.Add(dur);
            if (Kind == JobKind.LocalFile)
                parts.Add("Plik lokalny");
            return string.Join("  •  ", parts);
        }
    }

    public string PercentText => $"{ProgressPercent:0}%";

    public string StatusText => Status switch
    {
        JobStatus.Queued => "W kolejce",
        JobStatus.Downloading => TotalBytes is > 0 ? $"Pobieranie {ProgressPercent:0}%" : "Pobieranie…",
        JobStatus.Converting => "Przetwarzanie audio…",
        JobStatus.Completed => "Gotowe",
        JobStatus.Skipped => "Pominięto (duplikat)",
        JobStatus.Failed => string.IsNullOrWhiteSpace(ErrorMessage) ? "Błąd" : ErrorMessage!,
        JobStatus.Canceled => "Anulowano",
        _ => Status.ToString(),
    };

    public string DetailText
    {
        get
        {
            if (Status == JobStatus.Downloading)
            {
                var parts = new List<string>();
                if (!string.IsNullOrWhiteSpace(SpeedText) && SpeedText != "NA")
                    parts.Add(SpeedText);
                if (DownloadedBytes > 0)
                    parts.Add(FormatUtil.FormatBytes(DownloadedBytes) + (TotalBytes is > 0 ? $" / {FormatUtil.FormatBytes(TotalBytes)}" : ""));
                if (!string.IsNullOrWhiteSpace(EtaText) && EtaText != "NA")
                    parts.Add("Pozostało " + EtaText);
                return string.Join("  •  ", parts);
            }
            if (Status == JobStatus.Failed)
                return ErrorMessage ?? "";
            if (Status == JobStatus.Skipped)
                return "Utwór był już wcześniej pobrany (archiwum)";
            if (Status == JobStatus.Completed && !string.IsNullOrWhiteSpace(OutputPath))
                return Path.GetFileName(OutputPath);
            return "";
        }
    }

    /// <summary>Resetuje stan zadania przed ponowną próbą.</summary>
    public void ResetForRetry()
    {
        ErrorMessage = null;
        ProgressPercent = 0;
        SpeedText = "";
        EtaText = "";
        DownloadedBytes = 0;
        TotalBytes = null;
        OutputPath = null;
        Status = JobStatus.Queued;
    }
}
