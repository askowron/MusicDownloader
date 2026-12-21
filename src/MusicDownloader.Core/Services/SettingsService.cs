using System.Text.Json;
using System.Text.Json.Serialization;
using MusicDownloader.Core.Models;

namespace MusicDownloader.Core.Services;

/// <summary>Zapis i odczyt ustawień w formacie JSON.</summary>
public sealed class SettingsService
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() },
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        PropertyNameCaseInsensitive = true,
    };

    public string FilePath { get; }

    public SettingsService(string? filePath = null)
    {
        FilePath = filePath ?? AppPaths.SettingsFile;
    }

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var json = File.ReadAllText(FilePath);
                var loaded = JsonSerializer.Deserialize<AppSettings>(json, Options);
                if (loaded is not null)
                {
                    if (string.IsNullOrWhiteSpace(loaded.OutputFolder))
                        loaded.OutputFolder = AppSettings.DefaultOutputFolder();
                    loaded.DefaultBitrate = AudioFormatInfo.NormalizeBitrate(loaded.DefaultBitrate);
                    return loaded;
                }
            }
        }
        catch
        {
            // Uszkodzony plik ustawień — wracamy do wartości domyślnych.
        }
        return new AppSettings();
    }

    public void Save(AppSettings settings)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            var json = JsonSerializer.Serialize(settings, Options);
            var tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, json);
            File.Move(tmp, FilePath, overwrite: true);
        }
        catch
        {
            // Zapis ustawień nie może wywalić aplikacji.
        }
    }
}
