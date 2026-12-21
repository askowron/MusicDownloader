namespace MusicDownloader.Core;

/// <summary>Standardowe ścieżki danych aplikacji.</summary>
public static class AppPaths
{
    public const string AppFolderName = "MusicDownloader";

    /// <summary>%AppData%\MusicDownloader — ustawienia, historia, archiwum duplikatów.</summary>
    public static string DataDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), AppFolderName);

    /// <summary>%LocalAppData%\MusicDownloader\tools — pobrane yt-dlp/ffmpeg/ffprobe.</summary>
    public static string ToolsDirectory { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName, "tools");

    /// <summary>Katalog tymczasowy używany przez aplikację.</summary>
    public static string TempDirectory => Path.Combine(Path.GetTempPath(), AppFolderName);

    public static string SettingsFile => Path.Combine(DataDirectory, "settings.json");
    public static string HistoryFile => Path.Combine(DataDirectory, "history.json");
    public static string ArchiveFile => Path.Combine(DataDirectory, "archive.txt");

    public static void EnsureDirectories()
    {
        Directory.CreateDirectory(DataDirectory);
        Directory.CreateDirectory(ToolsDirectory);
        Directory.CreateDirectory(TempDirectory);

        // Sprzątanie starych plików podglądu (WAV dekodowanych awaryjnie przez ffmpeg).
        try
        {
            var threshold = DateTime.UtcNow.AddHours(-2);
            foreach (var file in Directory.EnumerateFiles(TempDirectory, "preview-*.wav"))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < threshold)
                        File.Delete(file);
                }
                catch
                {
                    // Plik może być właśnie odtwarzany w innej instancji.
                }
            }
        }
        catch
        {
            // ignore
        }
    }
}
