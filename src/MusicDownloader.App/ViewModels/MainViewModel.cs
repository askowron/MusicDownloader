using System.IO;
using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using MusicDownloader.App.Helpers;
using MusicDownloader.App.Mvvm;
using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

/// <summary>Główny ViewModel aplikacji: nawigacja, kolejka, odtwarzacz, narzędzia, powiadomienia.</summary>
public sealed class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService = new();
    private readonly DispatcherTimer _saveTimer;
    private readonly DispatcherTimer _counterTimer;
    private readonly DispatcherTimer _toastTimer;

    private string _toastMessage = "";
    private bool _toastVisible;
    private object _currentView;
    private bool _isDownloadSelected = true;
    private bool _isConvertSelected;
    private bool _isHistorySelected;
    private bool _isSettingsSelected;
    private string _statusLeftText = "Inicjalizacja…";
    private string _activeSummary = "";
    private string _lastClipboardSeen = "";

    public MainViewModel()
    {
        Settings = _settingsService.Load();
        History = new HistoryService();
        ToolService = new ToolService(Settings);
        Tools = ToolService.Locate();
        YtDlp = new YtDlpService(Settings, Tools);
        Ffmpeg = new FfmpegService { Tools = Tools };
        Manager = new DownloadManager(Settings, YtDlp, Ffmpeg, History);
        Options = new AudioOptionsViewModel(Settings);
        Player = new PlayerViewModel(Ffmpeg);
        Download = new DownloadViewModel(this);
        Convert = new ConvertViewModel(this);
        HistoryVm = new HistoryViewModel(this);
        SettingsVm = new SettingsViewModel(this);
        _currentView = Download;

        PlayJobCommand = new RelayCommand(p =>
        {
            if (p is DownloadJob job && job.CanPlay)
                Player.Play(job.OutputPath!, job.Title);
        });
        OpenFileCommand = new RelayCommand(OpenFile);
        OpenFolderCommand = new RelayCommand(OpenFolder);
        CancelJobCommand = new RelayCommand(p =>
        {
            if (p is DownloadJob job)
            {
                Manager.Cancel(job);
                UpdateCounters();
            }
        });
        RetryJobCommand = new RelayCommand(p =>
        {
            if (p is DownloadJob job)
            {
                Manager.Retry(job);
                UpdateCounters();
            }
        });
        RemoveJobCommand = new RelayCommand(p =>
        {
            if (p is DownloadJob job)
            {
                Manager.Remove(job);
                UpdateCounters();
            }
        });
        ClearFinishedCommand = new RelayCommand(ClearFinished, () => Manager.Jobs.Any(j => j.IsTerminal));

        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _settingsService.Save(Settings);
        };

        _toastTimer = new DispatcherTimer();
        _toastTimer.Tick += (_, _) =>
        {
            _toastTimer.Stop();
            ToastVisible = false;
        };

        _counterTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        _counterTimer.Tick += (_, _) => UpdateCounters();
        _counterTimer.Start();

        Settings.PropertyChanged += OnSettingsChanged;
        Manager.JobFinished += OnJobFinished;
        Manager.PlaylistCompleted += OnPlaylistCompleted;
        History.Changed += () => Post(() => HistoryVm.Refresh());
        Player.PlaybackFailed += message => ShowToast(message, 5);
    }

    // --- Usługi ---
    public AppSettings Settings { get; }
    public HistoryService History { get; }
    public ToolService ToolService { get; }
    public ToolPaths Tools { get; private set; }
    public YtDlpService YtDlp { get; }
    public FfmpegService Ffmpeg { get; }
    public DownloadManager Manager { get; }
    public AudioOptionsViewModel Options { get; }
    public PlayerViewModel Player { get; }
    public DownloadViewModel Download { get; }
    public ConvertViewModel Convert { get; }
    public HistoryViewModel HistoryVm { get; }
    public SettingsViewModel SettingsVm { get; }

    // --- Polecenia zadań (używane przez wspólny szablon karty zadania) ---
    public RelayCommand PlayJobCommand { get; }
    public RelayCommand OpenFileCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand CancelJobCommand { get; }
    public RelayCommand RetryJobCommand { get; }
    public RelayCommand RemoveJobCommand { get; }
    public RelayCommand ClearFinishedCommand { get; }

    // --- Nawigacja ---
    public object CurrentView
    {
        get => _currentView;
        private set
        {
            if (SetField(ref _currentView, value) && ReferenceEquals(value, HistoryVm))
                HistoryVm.Refresh();
        }
    }

    public bool IsDownloadSelected
    {
        get => _isDownloadSelected;
        set
        {
            if (SetField(ref _isDownloadSelected, value) && value)
                CurrentView = Download;
        }
    }

    public bool IsConvertSelected
    {
        get => _isConvertSelected;
        set
        {
            if (SetField(ref _isConvertSelected, value) && value)
                CurrentView = Convert;
        }
    }

    public bool IsHistorySelected
    {
        get => _isHistorySelected;
        set
        {
            if (SetField(ref _isHistorySelected, value) && value)
                CurrentView = HistoryVm;
        }
    }

    public bool IsSettingsSelected
    {
        get => _isSettingsSelected;
        set
        {
            if (SetField(ref _isSettingsSelected, value) && value)
                CurrentView = SettingsVm;
        }
    }

    public string StatusLeftText
    {
        get => _statusLeftText;
        private set => SetField(ref _statusLeftText, value);
    }

    public string ActiveSummary
    {
        get => _activeSummary;
        private set => SetField(ref _activeSummary, value);
    }

    public string AppVersion => typeof(MainViewModel).Assembly.GetName().Version?.ToString(3) ?? "1.0.1";

    // --- Powiadomienia (toast) ---
    public string ToastMessage
    {
        get => _toastMessage;
        private set => SetField(ref _toastMessage, value);
    }

    public bool ToastVisible
    {
        get => _toastVisible;
        private set => SetField(ref _toastVisible, value);
    }

    public void ShowToast(string message, double seconds = 3.2)
    {
        ToastMessage = message;
        ToastVisible = true;
        _toastTimer.Stop();
        _toastTimer.Interval = TimeSpan.FromSeconds(seconds);
        _toastTimer.Start();
    }

    // --- Inicjalizacja ---
    public async Task InitializeAsync()
    {
        HistoryVm.Refresh();
        await RefreshToolsAsync();
        if (!Tools.IsReady)
        {
            ShowToast("Brakuje yt-dlp / ffmpeg — pobieram narzędzia automatycznie…", 4);
            if (SettingsVm.EnsureToolsCommand.CanExecute(null))
                SettingsVm.EnsureToolsCommand.Execute(null);
        }
    }

    public async Task RefreshToolsAsync()
    {
        Tools = ToolService.Locate();
        YtDlp.Tools = Tools;
        Ffmpeg.Tools = Tools;
        var ytVersion = await ToolService.GetYtDlpVersionAsync(Tools);
        var ffVersion = await ToolService.GetFfmpegVersionAsync(Tools);
        SettingsVm.UpdateToolInfo(Tools, ytVersion, ffVersion);
        StatusLeftText = Tools.IsReady
            ? $"yt-dlp {ytVersion ?? "?"}  •  ffmpeg {ffVersion ?? "?"}  •  wszystkie funkcje odblokowane"
            : "Brakuje narzędzi (yt-dlp / ffmpeg) — otwórz Ustawienia, aby je pobrać";
    }

    // --- Zdarzenia okna ---
    public void HandleWindowActivated()
    {
        if (!Settings.AutoPasteClipboard)
            return;
        try
        {
            if (!Clipboard.ContainsText())
                return;
            var text = Clipboard.GetText();
            if (string.IsNullOrWhiteSpace(text) || text == _lastClipboardSeen)
                return;
            _lastClipboardSeen = text;
            Download.TryAutoPaste(text);
        }
        catch
        {
            // Schowek może być chwilowo zablokowany przez inny program.
        }
    }

    public void Shutdown()
    {
        _saveTimer.Stop();
        _counterTimer.Stop();
        _toastTimer.Stop();
        _settingsService.Save(Settings);
        Manager.Dispose();
        Player.Stop();
    }

    // --- Wewnętrzne ---
    private void OnSettingsChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(AppSettings.MaxConcurrentDownloads))
            Manager.NotifyConcurrencyChanged();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private void OnJobFinished(DownloadJob job)
    {
        UpdateCounters();
        switch (job.Status)
        {
            case JobStatus.Completed:
                if (Settings.ShowCompletionToast)
                    ShowToast($"Pobrano: {job.Title}");
                break;
            case JobStatus.Failed:
                ShowToast($"Błąd: {job.Title} — {job.ErrorMessage}", 6);
                break;
            case JobStatus.Skipped:
                ShowToast($"Pominięto duplikat: {job.Title}");
                break;
        }
    }

    private void OnPlaylistCompleted(PlaylistGroup group)
    {
        var m3uInfo = group.M3uPath is not null && File.Exists(group.M3uPath) ? "  •  zapisano playlistę .m3u8" : "";
        ShowToast($"Playlista „{group.Title}” zakończona{m3uInfo}", 4.5);
    }

    private void OpenFile(object? parameter)
    {
        switch (parameter)
        {
            case DownloadJob job:
                ShellHelper.OpenFile(job.OutputPath);
                break;
            case HistoryEntry entry:
                ShellHelper.OpenFile(entry.FilePath);
                break;
        }
    }

    private void OpenFolder(object? parameter)
    {
        switch (parameter)
        {
            case DownloadJob job:
                ShellHelper.RevealFile(job.OutputPath, job.OutputDirectory);
                break;
            case HistoryEntry entry:
                ShellHelper.RevealFile(entry.FilePath, Settings.OutputFolder);
                break;
        }
    }

    private void ClearFinished()
    {
        foreach (var job in Manager.Jobs.Where(j => j.IsTerminal).ToList())
            Manager.Remove(job);
        UpdateCounters();
        CommandManager.InvalidateRequerySuggested();
    }

    private void UpdateCounters()
    {
        var running = Manager.RunningCount;
        var queued = Manager.QueuedCount;
        ActiveSummary = running > 0 || queued > 0
            ? $"W toku: {running}  •  W kolejce: {queued}"
            : "";
        CommandManager.InvalidateRequerySuggested();
    }

    private static void Post(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
            action();
        else
            dispatcher.BeginInvoke(action);
    }
}
