using System.Text.Json.Serialization;

namespace MusicDownloader.Core.Models;

public enum PlaylistMode
{
    /// <summary>Zawsze pobieraj całą playlistę/kanał (bez limitu liczby pozycji).</summary>
    Always,
    /// <summary>Pytaj, gdy link wskazuje jednocześnie film i playlistę.</summary>
    Ask,
    /// <summary>Tylko pojedynczy utwór — ignoruj parametr listy.</summary>
    SingleOnly,
}

/// <summary>Ustawienia aplikacji. Wszystkie funkcje (w tym „premium”) są dostępne bez żadnych opłat.</summary>
public sealed class AppSettings : ObservableObject
{
    private string _outputFolder = DefaultOutputFolder();
    private AudioFormat _defaultFormat = AudioFormat.Mp3;
    private int _defaultBitrate = 320;
    private PlaylistMode _playlistMode = PlaylistMode.Always;
    private bool _createPlaylistSubfolders = true;
    private bool _numeratePlaylistFiles = true;
    private bool _generateM3u = true;
    private bool _skipDuplicates = true;
    private bool _embedThumbnail = true;
    private bool _addMetadata = true;
    private int _maxConcurrentDownloads = 4;
    private bool _highIntensity = false;
    private bool _autoPasteClipboard = true;
    private bool _proxyEnabled = false;
    private string _proxyHost = "";
    private int _proxyPort = 8080;
    private string _cookiesFromBrowser = "";
    private string _cookiesFile = "";
    private string? _ytDlpPath;
    private string? _ffmpegPath;
    private string? _ffprobePath;
    private bool _showCompletionToast = true;

    public static string DefaultOutputFolder()
    {
        var music = Environment.GetFolderPath(Environment.SpecialFolder.MyMusic);
        if (string.IsNullOrWhiteSpace(music))
            music = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return Path.Combine(music, "MusicDownloader");
    }

    public string OutputFolder
    {
        get => _outputFolder;
        set => SetField(ref _outputFolder, value);
    }

    public AudioFormat DefaultFormat
    {
        get => _defaultFormat;
        set => SetField(ref _defaultFormat, value);
    }

    public int DefaultBitrate
    {
        get => _defaultBitrate;
        set => SetField(ref _defaultBitrate, AudioFormatInfo.NormalizeBitrate(value));
    }

    public PlaylistMode PlaylistMode
    {
        get => _playlistMode;
        set => SetField(ref _playlistMode, value);
    }

    public bool CreatePlaylistSubfolders
    {
        get => _createPlaylistSubfolders;
        set => SetField(ref _createPlaylistSubfolders, value);
    }

    public bool NumeratePlaylistFiles
    {
        get => _numeratePlaylistFiles;
        set => SetField(ref _numeratePlaylistFiles, value);
    }

    public bool GenerateM3u
    {
        get => _generateM3u;
        set => SetField(ref _generateM3u, value);
    }

    public bool SkipDuplicates
    {
        get => _skipDuplicates;
        set => SetField(ref _skipDuplicates, value);
    }

    public bool EmbedThumbnail
    {
        get => _embedThumbnail;
        set => SetField(ref _embedThumbnail, value);
    }

    public bool AddMetadata
    {
        get => _addMetadata;
        set => SetField(ref _addMetadata, value);
    }

    /// <summary>Liczba równoczesnych pobrań. W klonie nie jest ograniczana licencją (1–16).</summary>
    public int MaxConcurrentDownloads
    {
        get => _maxConcurrentDownloads;
        set => SetField(ref _maxConcurrentDownloads, Math.Clamp(value, 1, 16));
    }

    /// <summary>„Wysoka intensywność” — więcej równoległych fragmentów pobierania (jak w oryginale).</summary>
    public bool HighIntensity
    {
        get => _highIntensity;
        set => SetField(ref _highIntensity, value);
    }

    public bool AutoPasteClipboard
    {
        get => _autoPasteClipboard;
        set => SetField(ref _autoPasteClipboard, value);
    }

    public bool ProxyEnabled
    {
        get => _proxyEnabled;
        set => SetField(ref _proxyEnabled, value);
    }

    public string ProxyHost
    {
        get => _proxyHost;
        set => SetField(ref _proxyHost, value);
    }

    public int ProxyPort
    {
        get => _proxyPort;
        set => SetField(ref _proxyPort, Math.Clamp(value, 1, 65535));
    }

    /// <summary>Pusta wartość = wyłączone. Dozwolone: chrome, edge, firefox, brave, opera, vivaldi, chromium.</summary>
    public string CookiesFromBrowser
    {
        get => _cookiesFromBrowser;
        set => SetField(ref _cookiesFromBrowser, value ?? "");
    }

    /// <summary>Ścieżka do pliku cookies.txt (alternatywa dla cookies z przeglądarki).</summary>
    public string CookiesFile
    {
        get => _cookiesFile;
        set => SetField(ref _cookiesFile, value ?? "");
    }

    public string? YtDlpPath
    {
        get => _ytDlpPath;
        set => SetField(ref _ytDlpPath, value);
    }

    public string? FfmpegPath
    {
        get => _ffmpegPath;
        set => SetField(ref _ffmpegPath, value);
    }

    public string? FfprobePath
    {
        get => _ffprobePath;
        set => SetField(ref _ffprobePath, value);
    }

    public bool ShowCompletionToast
    {
        get => _showCompletionToast;
        set => SetField(ref _showCompletionToast, value);
    }

    [JsonIgnore]
    public string? ProxyUrl
    {
        get
        {
            if (!ProxyEnabled || string.IsNullOrWhiteSpace(ProxyHost))
                return null;
            var host = ProxyHost.Trim();
            if (host.Contains("://", StringComparison.Ordinal))
                return host;
            if (host.Contains(':'))
                return "http://" + host; // port podany razem z hostem, np. proxy.local:3128
            return $"http://{host}:{ProxyPort}";
        }
    }

    /// <summary>Kopiuje wartości z innego obiektu (np. po wczytaniu z pliku).</summary>
    public void CopyFrom(AppSettings other)
    {
        OutputFolder = other.OutputFolder;
        DefaultFormat = other.DefaultFormat;
        DefaultBitrate = other.DefaultBitrate;
        PlaylistMode = other.PlaylistMode;
        CreatePlaylistSubfolders = other.CreatePlaylistSubfolders;
        NumeratePlaylistFiles = other.NumeratePlaylistFiles;
        GenerateM3u = other.GenerateM3u;
        SkipDuplicates = other.SkipDuplicates;
        EmbedThumbnail = other.EmbedThumbnail;
        AddMetadata = other.AddMetadata;
        MaxConcurrentDownloads = other.MaxConcurrentDownloads;
        HighIntensity = other.HighIntensity;
        AutoPasteClipboard = other.AutoPasteClipboard;
        ProxyEnabled = other.ProxyEnabled;
        ProxyHost = other.ProxyHost;
        ProxyPort = other.ProxyPort;
        CookiesFromBrowser = other.CookiesFromBrowser;
        CookiesFile = other.CookiesFile;
        YtDlpPath = other.YtDlpPath;
        FfmpegPath = other.FfmpegPath;
        FfprobePath = other.FfprobePath;
        ShowCompletionToast = other.ShowCompletionToast;
    }
}
