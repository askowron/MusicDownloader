using System.IO;
using System.Windows;
using System.Windows.Input;
using Microsoft.Win32;
using MusicDownloader.App.Helpers;
using MusicDownloader.App.Mvvm;
using MusicDownloader.Core;
using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

/// <summary>Widok „Ustawienia”: wygląd, pliki wyjściowe, playlisty, wydajność, sieć, narzędzia.</summary>
public sealed class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _main;
    private string _ytDlpStatusText = "yt-dlp — sprawdzanie…";
    private string _ytDlpPathText = "";
    private string _ffmpegStatusText = "ffmpeg — sprawdzanie…";
    private string _ffmpegPathText = "";
    private string _ffprobePathText = "";
    private bool _toolsReady;
    private bool _isToolsBusy;
    private string _toolsBusyText = "";
    private bool _showToolsProgress;
    private double _toolsProgress;

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        BrowseOutputFolderCommand = new RelayCommand(BrowseOutputFolder);
        OpenOutputFolderCommand = new RelayCommand(() => ShellHelper.OpenFolder(Settings.OutputFolder));
        BrowseCookiesFileCommand = new RelayCommand(BrowseCookiesFile);
        EnsureToolsCommand = new AsyncRelayCommand(EnsureToolsAsync, () => !IsToolsBusy, ex => _main.ShowToast("Błąd narzędzi: " + ex.Message, 6));
        UpdateYtDlpCommand = new AsyncRelayCommand(UpdateYtDlpAsync, () => !IsToolsBusy, ex => _main.ShowToast("Błąd aktualizacji yt-dlp: " + ex.Message, 6));
        RefreshToolsCommand = new AsyncRelayCommand(async () => await _main.RefreshToolsAsync(), () => !IsToolsBusy);
        OpenToolsFolderCommand = new RelayCommand(() => ShellHelper.OpenFolder(_main.ToolService.ToolsDirectory));
        OpenDataFolderCommand = new RelayCommand(() => ShellHelper.OpenFolder(AppPaths.DataDirectory));
        ResetSettingsCommand = new RelayCommand(ResetSettings);
    }

    public AppSettings Settings => _main.Settings;
    public IReadOnlyList<FormatOption> Formats => _main.Options.Formats;
    public IReadOnlyList<BitrateOption> AllBitrates { get; } = AudioFormatInfo.LossyBitrates
        .Select(b => new BitrateOption(b, b == 320 ? "320 kbps  •  maksymalna" : $"{b} kbps"))
        .ToList();

    public string AppVersion => _main.AppVersion;
    public string DataFolderText => AppPaths.DataDirectory;
    public string ArchiveFileText => AppPaths.ArchiveFile;
    public string ToolsFolderText => _main.ToolService.ToolsDirectory;

    public RelayCommand BrowseOutputFolderCommand { get; }
    public RelayCommand OpenOutputFolderCommand { get; }
    public RelayCommand BrowseCookiesFileCommand { get; }
    public AsyncRelayCommand EnsureToolsCommand { get; }
    public AsyncRelayCommand UpdateYtDlpCommand { get; }
    public AsyncRelayCommand RefreshToolsCommand { get; }
    public RelayCommand OpenToolsFolderCommand { get; }
    public RelayCommand OpenDataFolderCommand { get; }
    public RelayCommand ResetSettingsCommand { get; }

    public string YtDlpStatusText { get => _ytDlpStatusText; private set => SetField(ref _ytDlpStatusText, value); }
    public string YtDlpPathText { get => _ytDlpPathText; private set => SetField(ref _ytDlpPathText, value); }
    public string FfmpegStatusText { get => _ffmpegStatusText; private set => SetField(ref _ffmpegStatusText, value); }
    public string FfmpegPathText { get => _ffmpegPathText; private set => SetField(ref _ffmpegPathText, value); }
    public string FfprobePathText { get => _ffprobePathText; private set => SetField(ref _ffprobePathText, value); }
    public bool ToolsReady { get => _toolsReady; private set => SetField(ref _toolsReady, value); }

    public bool IsToolsBusy
    {
        get => _isToolsBusy;
        private set
        {
            if (SetField(ref _isToolsBusy, value))
                CommandManager.InvalidateRequerySuggested();
        }
    }

    public string ToolsBusyText { get => _toolsBusyText; private set => SetField(ref _toolsBusyText, value); }
    public bool ShowToolsProgress { get => _showToolsProgress; private set => SetField(ref _showToolsProgress, value); }
    public double ToolsProgress { get => _toolsProgress; private set => SetField(ref _toolsProgress, value); }

    public void UpdateToolInfo(ToolPaths tools, string? ytDlpVersion, string? ffmpegVersion)
    {
        ToolsReady = tools.IsReady;
        YtDlpStatusText = tools.HasYtDlp ? $"✔ yt-dlp {ytDlpVersion ?? "(nieznana wersja)"}" : "✖ Nie znaleziono yt-dlp";
        YtDlpPathText = tools.YtDlp ?? "—";
        FfmpegStatusText = tools.HasFfmpeg ? $"✔ ffmpeg {ffmpegVersion ?? "(nieznana wersja)"}" : "✖ Nie znaleziono ffmpeg";
        FfmpegPathText = tools.Ffmpeg ?? "—";
        FfprobePathText = tools.Ffprobe ?? "Nie znaleziono (opcjonalnie — tylko pasek postępu konwersji)";
    }

    private void BrowseOutputFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Wybierz folder docelowy dla pobranych plików",
            InitialDirectory = Directory.Exists(Settings.OutputFolder) ? Settings.OutputFolder : null,
        };
        if (dialog.ShowDialog() == true)
            Settings.OutputFolder = dialog.FolderName;
    }

    private void BrowseCookiesFile()
    {
        var initial = string.IsNullOrWhiteSpace(Settings.CookiesFile) ? null : Path.GetDirectoryName(Settings.CookiesFile);
        var dialog = new OpenFileDialog
        {
            Title = "Wybierz plik cookies.txt (format Netscape)",
            Filter = "Pliki cookies|*.txt;cookies*|Wszystkie pliki|*.*",
            CheckFileExists = true,
            InitialDirectory = !string.IsNullOrEmpty(initial) && Directory.Exists(initial) ? initial : null,
        };
        if (dialog.ShowDialog() == true)
            Settings.CookiesFile = dialog.FileName;
    }

    private async Task EnsureToolsAsync()
    {
        IsToolsBusy = true;
        ShowToolsProgress = false;
        ToolsBusyText = "Sprawdzanie narzędzi…";
        try
        {
            var progress = new Progress<ToolDownloadProgress>(OnToolProgress);
            var tools = await _main.ToolService.EnsureToolsAsync(progress);
            await _main.RefreshToolsAsync();
            _main.ShowToast(tools.IsReady
                ? "Narzędzia yt-dlp i ffmpeg są gotowe."
                : "Nie udało się pobrać wszystkich narzędzi — sprawdź połączenie z internetem.", 5);
        }
        catch (Exception ex)
        {
            _main.ShowToast("Nie udało się pobrać narzędzi: " + ex.Message, 6);
        }
        finally
        {
            IsToolsBusy = false;
            ToolsBusyText = "";
            ShowToolsProgress = false;
        }
    }

    private async Task UpdateYtDlpAsync()
    {
        IsToolsBusy = true;
        ShowToolsProgress = false;
        ToolsBusyText = "Aktualizowanie yt-dlp…";
        try
        {
            var progress = new Progress<ToolDownloadProgress>(OnToolProgress);
            await _main.ToolService.UpdateYtDlpAsync(progress);
            await _main.RefreshToolsAsync();
            _main.ShowToast("Zaktualizowano yt-dlp do najnowszej wersji.", 4);
        }
        catch (Exception ex)
        {
            _main.ShowToast("Nie udało się zaktualizować yt-dlp: " + ex.Message, 6);
        }
        finally
        {
            IsToolsBusy = false;
            ToolsBusyText = "";
            ShowToolsProgress = false;
        }
    }

    private void OnToolProgress(ToolDownloadProgress p)
    {
        ToolsBusyText = $"({p.Tool}) {p.Stage}" + (p.Percent is double pc ? $"  {pc:0}%" : "");
        ShowToolsProgress = p.Percent.HasValue;
        ToolsProgress = p.Percent ?? 0;
    }

    private void ResetSettings()
    {
        var answer = MessageBox.Show("Przywrócić wszystkie ustawienia do wartości domyślnych?",
            "MusicDownloader — ustawienia", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer != MessageBoxResult.Yes)
            return;
        Settings.CopyFrom(new AppSettings());
        _main.ShowToast("Przywrócono ustawienia domyślne.");
    }
}
