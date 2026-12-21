using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using MusicDownloader.App.Mvvm;
using MusicDownloader.Core.Models;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

/// <summary>Widok „Konwertuj”: konwersja lokalnych plików audio/wideo do wybranego formatu.</summary>
public sealed class ConvertViewModel : ObservableObject
{
    private const string MediaFilter =
        "Pliki multimedialne|*.mp3;*.wav;*.flac;*.m4a;*.aac;*.ogg;*.opus;*.wma;*.aiff;*.mp4;*.mkv;*.webm;*.mov;*.avi;*.m4v;*.ts;*.3gp;*.flv;*.wmv|Wszystkie pliki|*.*";

    private readonly MainViewModel _main;

    public ConvertViewModel(MainViewModel main)
    {
        _main = main;
        PickFilesCommand = new RelayCommand(PickFiles);
        RemovePendingCommand = new RelayCommand(p => { if (p is PendingFileViewModel item) RemovePending(item); });
        ClearPendingCommand = new RelayCommand(ClearPending);
        ConvertCommand = new RelayCommand(ConvertPending);
        _main.Manager.Jobs.CollectionChanged += OnJobsChanged;
    }

    public AudioOptionsViewModel Options => _main.Options;
    public ObservableCollection<PendingFileViewModel> PendingFiles { get; } = new();

    public RelayCommand PickFilesCommand { get; }
    public RelayCommand RemovePendingCommand { get; }
    public RelayCommand ClearPendingCommand { get; }
    public RelayCommand ConvertCommand { get; }

    public bool HasPendingFiles => PendingFiles.Count > 0;
    public string PendingCountText => $"{PendingFiles.Count}";
    public string ConvertButtonText => $"Konwertuj ({PendingFiles.Count})";

    public IEnumerable<DownloadJob> LocalJobs => _main.Manager.Jobs.Where(j => j.Kind == JobKind.LocalFile).ToList();
    public bool HasLocalJobs => _main.Manager.Jobs.Any(j => j.Kind == JobKind.LocalFile);
    public string LocalJobsCountText => HasLocalJobs ? $"{_main.Manager.Jobs.Count(j => j.Kind == JobKind.LocalFile)}" : "";

    private void OnJobsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(LocalJobs));
        OnPropertyChanged(nameof(HasLocalJobs));
        OnPropertyChanged(nameof(LocalJobsCountText));
    }

    private void PickFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Wybierz pliki do konwersji",
            Multiselect = true,
            Filter = MediaFilter,
        };
        if (dialog.ShowDialog() == true)
            AddFiles(dialog.FileNames);
    }

    /// <summary>Dodaje pliki do listy oczekujących (również ze schowka „przeciągnij i upuść”).</summary>
    public async void AddFiles(IEnumerable<string> paths)
    {
        var added = new List<PendingFileViewModel>();
        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw) || !File.Exists(raw))
                continue;
            var full = Path.GetFullPath(raw);
            if (PendingFiles.Any(p => string.Equals(p.FilePath, full, StringComparison.OrdinalIgnoreCase)))
                continue;
            var item = new PendingFileViewModel(full);
            PendingFiles.Add(item);
            added.Add(item);
        }
        if (added.Count == 0)
        {
            if (paths.Any())
                _main.ShowToast("Nie dodano nowych plików (nie istnieją lub już są na liście).");
            return;
        }
        RaisePending();
        _main.ShowToast($"Dodano {added.Count} plików do konwersji.");

        // Odczyt czasu trwania w tle (do paska postępu konwersji).
        foreach (var item in added)
        {
            try
            {
                var duration = await _main.Ffmpeg.ProbeDurationAsync(item.FilePath);
                if (duration is > 0)
                    item.DurationSeconds = duration;
            }
            catch
            {
                // ignore
            }
        }
    }

    private void RemovePending(PendingFileViewModel item)
    {
        if (PendingFiles.Remove(item))
            RaisePending();
    }

    private void ClearPending()
    {
        if (PendingFiles.Count == 0)
            return;
        PendingFiles.Clear();
        RaisePending();
    }

    private void ConvertPending()
    {
        if (PendingFiles.Count == 0)
        {
            _main.ShowToast("Najpierw dodaj pliki do konwersji.");
            return;
        }

        var jobs = new List<DownloadJob>();
        foreach (var item in PendingFiles)
        {
            jobs.Add(_main.Manager.AddLocalJob(
                item.FilePath,
                _main.Settings.DefaultFormat,
                _main.Settings.DefaultBitrate,
                item.DurationSeconds));
        }
        PendingFiles.Clear();
        RaisePending();
        _main.Manager.EnqueueMany(jobs);
        _main.ShowToast($"Rozpoczęto konwersję {jobs.Count} plików do formatu {_main.Settings.DefaultFormat.DisplayName()}.");
    }

    private void RaisePending()
    {
        OnPropertyChanged(nameof(HasPendingFiles));
        OnPropertyChanged(nameof(PendingCountText));
        OnPropertyChanged(nameof(ConvertButtonText));
    }
}
