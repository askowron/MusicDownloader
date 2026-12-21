using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using MusicDownloader.App.Helpers;
using MusicDownloader.App.Mvvm;
using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

/// <summary>Widok „Pobieranie”: pole linku, opcje audio, panel playlisty i kolejka.</summary>
public sealed class DownloadViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private CancellationTokenSource? _resolveCts;
    private string _urlText = "";
    private bool _isResolving;
    private string _resolvingText = "";
    private string _resolveError = "";
    private bool _showPlaylist;
    private string _playlistTitle = "";
    private int _playlistTotal;
    private string _lastAutoPasted = "";

    public DownloadViewModel(MainViewModel main)
    {
        _main = main;
        DownloadCommand = new AsyncRelayCommand(StartDownloadAsync, onError: ex => ResolveError = "Nieoczekiwany błąd: " + ex.Message);
        PasteCommand = new RelayCommand(PasteFromClipboard);
        CancelResolveCommand = new RelayCommand(() => _resolveCts?.Cancel());
        SelectAllCommand = new RelayCommand(() => SetAllSelected(true));
        SelectNoneCommand = new RelayCommand(() => SetAllSelected(false));
        DownloadSelectedCommand = new RelayCommand(() => EnqueuePlaylist(false));
        DownloadAllCommand = new RelayCommand(() => EnqueuePlaylist(true));
        CancelPlaylistCommand = new RelayCommand(ClearPlaylistPanel);
        OpenOutputFolderCommand = new RelayCommand(() => ShellHelper.OpenFolder(_main.Settings.OutputFolder));
        _main.Manager.Jobs.CollectionChanged += OnJobsChanged;
    }

    public AudioOptionsViewModel Options => _main.Options;
    public ObservableCollection<PlaylistEntryViewModel> PlaylistEntries { get; } = new();

    public AsyncRelayCommand DownloadCommand { get; }
    public RelayCommand PasteCommand { get; }
    public RelayCommand CancelResolveCommand { get; }
    public RelayCommand SelectAllCommand { get; }
    public RelayCommand SelectNoneCommand { get; }
    public RelayCommand DownloadSelectedCommand { get; }
    public RelayCommand DownloadAllCommand { get; }
    public RelayCommand CancelPlaylistCommand { get; }
    public RelayCommand OpenOutputFolderCommand { get; }

    public string UrlText
    {
        get => _urlText;
        set
        {
            if (SetField(ref _urlText, value) && HasResolveError)
                ResolveError = "";
        }
    }

    public bool IsResolving
    {
        get => _isResolving;
        private set
        {
            if (SetField(ref _isResolving, value))
                OnPropertyChanged(nameof(HasResolvingText));
        }
    }

    public string ResolvingText
    {
        get => _resolvingText;
        private set
        {
            if (SetField(ref _resolvingText, value))
                OnPropertyChanged(nameof(HasResolvingText));
        }
    }

    public string ResolveError
    {
        get => _resolveError;
        private set
        {
            if (SetField(ref _resolveError, value))
                OnPropertyChanged(nameof(HasResolveError));
        }
    }

    public bool HasResolveError => !string.IsNullOrWhiteSpace(_resolveError);
    public bool HasResolvingText => !_isResolving && !string.IsNullOrWhiteSpace(_resolvingText);

    public bool ShowPlaylist
    {
        get => _showPlaylist;
        private set => SetField(ref _showPlaylist, value);
    }

    public string PlaylistTitle
    {
        get => _playlistTitle;
        private set => SetField(ref _playlistTitle, value);
    }

    public string PlaylistCountText => $"{PlaylistEntries.Count} pozycji  •  bez limitu";
    public string DownloadSelectedText => $"Pobierz zaznaczone ({PlaylistEntries.Count(e => e.IsSelected)})";
    public string DownloadAllText => $"Pobierz wszystkie ({PlaylistEntries.Count})";

    public bool HasJobs => _main.Manager.Jobs.Count > 0;
    public string JobsCountText => _main.Manager.Jobs.Count == 0 ? "" : $"{_main.Manager.Jobs.Count}";

    private void OnJobsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        OnPropertyChanged(nameof(HasJobs));
        OnPropertyChanged(nameof(JobsCountText));
    }

    private async Task StartDownloadAsync()
    {
        ResolveError = "";
        var urls = LinkDetector.ExtractUrls(UrlText);
        if (urls.Count == 0)
        {
            ResolveError = "Wklej prawidłowy link (np. https://www.youtube.com/watch?v=…).";
            return;
        }

        _resolveCts?.Cancel();
        _resolveCts?.Dispose();
        _resolveCts = new CancellationTokenSource();
        var ct = _resolveCts.Token;

        IsResolving = true;
        var added = 0;
        try
        {
            foreach (var url in urls)
            {
                ct.ThrowIfCancellationRequested();
                ResolvingText = "Rozpoznawanie linku…";

                bool? playlistArg = _main.Settings.PlaylistMode == PlaylistMode.SingleOnly ? false : null;
                if (_main.Settings.PlaylistMode == PlaylistMode.Ask && LinkDetector.IsAmbiguousPlaylistUrl(url))
                {
                    var answer = MessageBox.Show(
                        "Ten link zawiera jednocześnie film i playlistę.\n\nTAK — pobierz całą playlistę\nNIE — pobierz tylko ten film",
                        "MusicDownloader — wybór trybu", MessageBoxButton.YesNoCancel, MessageBoxImage.Question);
                    if (answer == MessageBoxResult.Cancel)
                        continue;
                    playlistArg = answer == MessageBoxResult.Yes;
                }

                MediaInfo media;
                try
                {
                    media = await _main.YtDlp.ResolveAsync(url, playlistArg, ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    ResolveError = ex.Message;
                    continue;
                }

                ct.ThrowIfCancellationRequested();

                if (media.IsPlaylist && media.Entries.Count > 0)
                {
                    ShowPlaylistPanel(media);
                    ResolvingText = $"Znaleziono playlistę „{media.DisplayTitle}” — {media.Entries.Count} pozycji (bez limitu). Zaznacz utwory i kliknij Pobierz.";
                }
                else if (media.IsPlaylist)
                {
                    ResolveError = "Playlista jest pusta lub niedostępna.";
                }
                else
                {
                    var job = _main.Manager.AddUrlJob(
                        media.WebpageUrl.Length > 0 ? media.WebpageUrl : url,
                        media.DisplayTitle,
                        media.Uploader,
                        media.DurationSeconds,
                        media.ThumbnailUrl,
                        _main.Settings.DefaultFormat,
                        _main.Settings.DefaultBitrate);
                    _main.Manager.Enqueue(job);
                    added++;
                    UrlText = "";
                    ResolvingText = $"Dodano do kolejki: {media.DisplayTitle}";
                }
            }
            if (added > 0)
                _main.ShowToast(added == 1 ? "Dodano utwór do kolejki." : $"Dodano {added} utworów do kolejki.");
        }
        finally
        {
            IsResolving = false;
        }
    }

    private void PasteFromClipboard()
    {
        try
        {
            if (!Clipboard.ContainsText())
            {
                _main.ShowToast("Schowek jest pusty.");
                return;
            }
            var text = Clipboard.GetText();
            var urls = LinkDetector.ExtractUrls(text);
            UrlText = urls.Count > 0 ? string.Join(Environment.NewLine, urls) : text.Trim();
            ResolveError = "";
        }
        catch
        {
            _main.ShowToast("Nie udało się odczytać schowka.");
        }
    }

    /// <summary>Automatyczne wklejenie nowego linku ze schowka (po powrocie do okna aplikacji).</summary>
    public void TryAutoPaste(string? clipboardText)
    {
        if (!_main.Settings.AutoPasteClipboard || IsResolving || ShowPlaylist || string.IsNullOrWhiteSpace(clipboardText))
            return;
        var urls = LinkDetector.ExtractUrls(clipboardText);
        if (urls.Count == 0)
            return;
        var url = urls[0];
        if (url == _lastAutoPasted)
            return;
        if (!string.IsNullOrWhiteSpace(UrlText) && UrlText != _lastAutoPasted)
            return;
        _lastAutoPasted = url;
        UrlText = url;
        ResolveError = "";
    }

    private void ShowPlaylistPanel(MediaInfo media)
    {
        foreach (var old in PlaylistEntries)
            old.PropertyChanged -= OnEntryPropertyChanged;
        PlaylistEntries.Clear();

        PlaylistTitle = media.DisplayTitle;
        _playlistTotal = media.PlaylistCount ?? media.Entries.Count;
        foreach (var entry in media.Entries)
        {
            var vm = new PlaylistEntryViewModel(entry);
            vm.PropertyChanged += OnEntryPropertyChanged;
            PlaylistEntries.Add(vm);
        }
        _playlistTotal = Math.Max(_playlistTotal, PlaylistEntries.Count);
        ShowPlaylist = PlaylistEntries.Count > 0;
        RaisePlaylistCounters();
    }

    private void OnEntryPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(PlaylistEntryViewModel.IsSelected))
            RaisePlaylistCounters();
    }

    private void RaisePlaylistCounters()
    {
        OnPropertyChanged(nameof(PlaylistCountText));
        OnPropertyChanged(nameof(DownloadSelectedText));
        OnPropertyChanged(nameof(DownloadAllText));
    }

    private void SetAllSelected(bool selected)
    {
        foreach (var entry in PlaylistEntries)
            entry.IsSelected = selected;
    }

    private void ClearPlaylistPanel()
    {
        foreach (var old in PlaylistEntries)
            old.PropertyChanged -= OnEntryPropertyChanged;
        PlaylistEntries.Clear();
        ShowPlaylist = false;
        PlaylistTitle = "";
        RaisePlaylistCounters();
    }

    private void EnqueuePlaylist(bool all)
    {
        var selected = PlaylistEntries.Where(e => all || e.IsSelected).ToList();
        if (selected.Count == 0)
        {
            _main.ShowToast("Zaznacz co najmniej jeden utwór.");
            return;
        }

        var group = _main.Manager.CreatePlaylist(PlaylistTitle);
        var total = Math.Max(_playlistTotal, PlaylistEntries.Count);
        var jobs = new List<DownloadJob>();
        foreach (var item in selected)
        {
            jobs.Add(_main.Manager.AddUrlJob(
                item.Entry.Url,
                item.Title,
                item.Entry.Uploader,
                item.Entry.DurationSeconds,
                item.Entry.ThumbnailUrl,
                _main.Settings.DefaultFormat,
                _main.Settings.DefaultBitrate,
                group,
                item.Index,
                total));
        }
        _main.Manager.EnqueueMany(jobs);
        ClearPlaylistPanel();
        UrlText = "";
        ResolvingText = "";
        _main.ShowToast($"Dodano {jobs.Count} utworów do kolejki. Pliki trafią do: {group.Folder}");
    }
}
