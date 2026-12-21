using System.IO;
using MusicDownloader.App.Mvvm;
using MusicDownloader.Core.Models;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

/// <summary>Pozycja playlisty w panelu wyboru.</summary>
public sealed class PlaylistEntryViewModel : ObservableObject
{
    private bool _isSelected = true;

    public PlaylistEntryViewModel(MediaEntry entry)
    {
        Entry = entry;
    }

    public MediaEntry Entry { get; }
    public int Index => Entry.Index;
    public string IndexText => Entry.Index.ToString("00");
    public string Title => Entry.Title;
    public string DurationText => FormatUtil.FormatDuration(Entry.DurationSeconds);
    public string UploaderText => string.IsNullOrWhiteSpace(Entry.Uploader) ? "" : Entry.Uploader!;
    public string Url => Entry.Url;

    public bool IsSelected
    {
        get => _isSelected;
        set => SetField(ref _isSelected, value);
    }
}

/// <summary>Plik oczekujący na konwersję w widoku „Konwertuj”.</summary>
public sealed class PendingFileViewModel : ObservableObject
{
    private double? _durationSeconds;
    private long? _sizeBytes;

    public PendingFileViewModel(string filePath)
    {
        FilePath = filePath;
        try
        {
            var info = new FileInfo(filePath);
            if (info.Exists)
                _sizeBytes = info.Length;
        }
        catch
        {
            // ignore
        }
    }

    public string FilePath { get; }
    public string FileName => Path.GetFileName(FilePath);
    public string ExtensionBadge => (Path.GetExtension(FilePath).TrimStart('.').ToUpperInvariant() is { Length: > 0 and <= 5 } ext ? ext : "FILE");

    public double? DurationSeconds
    {
        get => _durationSeconds;
        set
        {
            if (SetField(ref _durationSeconds, value))
            {
                OnPropertyChanged(nameof(DurationText));
                OnPropertyChanged(nameof(InfoText));
            }
        }
    }

    public string DurationText => _durationSeconds is null ? "" : FormatUtil.FormatDuration(_durationSeconds);

    public string InfoText
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(DurationText))
                parts.Add(DurationText);
            var size = FormatUtil.FormatBytes(_sizeBytes);
            if (!string.IsNullOrEmpty(size))
                parts.Add(size);
            return string.Join("  •  ", parts);
        }
    }
}
