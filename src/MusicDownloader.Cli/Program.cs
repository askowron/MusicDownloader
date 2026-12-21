using System.Text;
using MusicDownloader.Core;
using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

namespace MusicDownloader.Cli;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);

        if (args.Length == 0 || args.Contains("--help") || args.Contains("-h") || args.Contains("/?"))
        {
            PrintHelp();
            return 0;
        }
        if (args.Contains("--version"))
        {
            Console.WriteLine($"MusicDownloader CLI {typeof(Program).Assembly.GetName().Version?.ToString(3) ?? "1.0.1"} (klon 4K YouTube to MP3 — wszystkie funkcje bez limitów)");
            return 0;
        }

        var settings = new SettingsService().Load();
        var urls = new List<string>();
        var localFiles = new List<string>();
        var listOnly = false;
        var convertMode = false;
        var rawArgs = args.ToList();

        for (var i = 0; i < rawArgs.Count; i++)
        {
            var arg = rawArgs[i];
            string? Next() => i + 1 < rawArgs.Count ? rawArgs[++i] : null;

            switch (arg)
            {
                case "-f":
                case "--format":
                    var fmt = Next();
                    if (fmt is null) return Fail("Brak wartości dla --format.");
                    settings.DefaultFormat = AudioFormatInfo.Parse(fmt);
                    break;
                case "-b":
                case "--bitrate":
                    var br = Next();
                    if (br is null || !int.TryParse(br, out var bitrate)) return Fail("Nieprawidłowa wartość --bitrate.");
                    settings.DefaultBitrate = bitrate;
                    break;
                case "-o":
                case "--output":
                    var dir = Next();
                    if (dir is null) return Fail("Brak wartości dla --output.");
                    settings.OutputFolder = Path.GetFullPath(dir);
                    break;
                case "--single":
                    settings.PlaylistMode = PlaylistMode.SingleOnly;
                    break;
                case "--playlist":
                    settings.PlaylistMode = PlaylistMode.Always;
                    break;
                case "--no-subfolders":
                    settings.CreatePlaylistSubfolders = false;
                    break;
                case "--no-m3u":
                    settings.GenerateM3u = false;
                    break;
                case "--no-archive":
                    settings.SkipDuplicates = false;
                    break;
                case "--no-thumbnail":
                    settings.EmbedThumbnail = false;
                    break;
                case "--no-metadata":
                    settings.AddMetadata = false;
                    break;
                case "--concurrency":
                    var c = Next();
                    if (c is null || !int.TryParse(c, out var concurrency)) return Fail("Nieprawidłowa wartość --concurrency.");
                    settings.MaxConcurrentDownloads = concurrency;
                    break;
                case "--cookies-from-browser":
                    settings.CookiesFromBrowser = Next() ?? "";
                    break;
                case "--cookies":
                    settings.CookiesFile = Next() ?? "";
                    break;
                case "--proxy":
                    var proxy = Next();
                    if (proxy is null) return Fail("Brak wartości dla --proxy.");
                    settings.ProxyEnabled = true;
                    settings.ProxyHost = proxy;
                    break;
                case "--list":
                    listOnly = true;
                    break;
                case "--convert":
                    convertMode = true;
                    break;
                default:
                    if (arg.StartsWith('-'))
                        return Fail($"Nieznana opcja: {arg}");
                    if (convertMode || File.Exists(arg))
                        localFiles.Add(arg);
                    else
                        urls.AddRange(LinkDetector.ExtractUrls(arg));
                    if (!convertMode && !File.Exists(arg) && LinkDetector.ExtractUrls(arg).Count == 0)
                        return Fail($"To nie wygląda na adres URL ani istniejący plik: {arg}");
                    break;
            }
        }

        Directory.CreateDirectory(settings.OutputFolder);
        var toolService = new ToolService(settings);
        var tools = toolService.Locate();
        if (!tools.IsReady && !listOnly)
        {
            Console.WriteLine("Brakuje yt-dlp lub ffmpeg — pobieram narzędzia (jednorazowo)…");
            try
            {
                var progress = new Progress<ToolDownloadProgress>(p => { });
                tools = await toolService.EnsureToolsAsync(progress);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Nie udało się pobrać narzędzi: " + ex.Message);
                return 1;
            }
        }

        var ytDlp = new YtDlpService(settings, tools);
        var ffmpeg = new FfmpegService { Tools = tools };
        using var manager = new DownloadManager(settings, ytDlp, ffmpeg, new HistoryService());
        manager.JobFinished += OnJobFinished;

        if (urls.Count == 0 && localFiles.Count == 0)
        {
            Console.WriteLine("Nie podano żadnego adresu URL ani pliku. Użyj --help, aby zobaczyć pomoc.");
            return 0;
        }

        var exitCode = 0;

        foreach (var url in urls)
        {
            Console.WriteLine($"Rozpoznawanie: {url}");
            MediaInfo media;
            try
            {
                bool? playlist = settings.PlaylistMode switch
                {
                    PlaylistMode.SingleOnly => false,
                    PlaylistMode.Always => null,
                    _ => null,
                };
                media = await ytDlp.ResolveAsync(url, playlist);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Błąd: " + ex.Message);
                exitCode = 1;
                continue;
            }

            if (media.IsPlaylist)
            {
                Console.WriteLine($"Playlista: {media.DisplayTitle} ({media.Entries.Count} pozycji, bez limitu)");
                if (listOnly)
                {
                    foreach (var e in media.Entries)
                        Console.WriteLine($"{e.Index,4}. {FormatUtil.FormatDuration(e.DurationSeconds),8}  {e.Title}");
                    continue;
                }

                var group = manager.CreatePlaylist(media.DisplayTitle);
                Console.WriteLine($"Katalog: {group.Folder}" + (group.M3uPath is null ? "" : $"  (playlista .m3u)"));
                var total = media.Entries.Count;
                var jobs = new List<DownloadJob>();
                foreach (var entry in media.Entries)
                {
                    jobs.Add(manager.AddUrlJob(entry.Url, entry.Title, entry.Uploader ?? media.Uploader, entry.DurationSeconds, entry.ThumbnailUrl,
                        settings.DefaultFormat, settings.DefaultBitrate, group, entry.Index, total));
                }
                manager.EnqueueMany(jobs);
            }
            else
            {
                Console.WriteLine($"Utwór: {media.DisplayTitle} ({media.Uploader})");
                if (listOnly)
                    continue;
                var job = manager.AddUrlJob(media.WebpageUrl.Length > 0 ? media.WebpageUrl : url, media.DisplayTitle, media.Uploader, media.DurationSeconds,
                    media.ThumbnailUrl, settings.DefaultFormat, settings.DefaultBitrate);
                manager.Enqueue(job);
            }
        }

        if (!listOnly && localFiles.Count > 0)
        {
            var jobs = new List<DownloadJob>();
            foreach (var file in localFiles)
            {
                Console.WriteLine($"Konwersja: {Path.GetFileName(file)}");
                jobs.Add(manager.AddLocalJob(file, settings.DefaultFormat, settings.DefaultBitrate));
            }
            manager.EnqueueMany(jobs);
        }

        if (listOnly)
            return exitCode;

        while (manager.Jobs.Any(j => !j.IsTerminal))
            await Task.Delay(150);

        // Daj chwilę na wypisanie komunikatów z wątków roboczych.
        await Task.Delay(150);

        foreach (var job in manager.Jobs.ToList())
        {
            if (job.Status is JobStatus.Failed or JobStatus.Canceled)
                exitCode = 1;
        }

        Console.WriteLine(exitCode == 0 ? "Zakończono pomyślnie." : "Zakończono z błędami.");
        return exitCode;
    }

    private static void OnJobFinished(DownloadJob job)
    {
        switch (job.Status)
        {
            case JobStatus.Completed:
                Console.WriteLine($"[OK] {job.Title} → {job.OutputPath}");
                break;
            case JobStatus.Skipped:
                Console.WriteLine($"[--] {job.Title} — pominięto (już pobrane)");
                break;
            case JobStatus.Canceled:
                Console.WriteLine($"[ANULOWANO] {job.Title}");
                break;
            case JobStatus.Failed:
                Console.WriteLine($"[BŁĄD] {job.Title}: {job.ErrorMessage}");
                break;
        }
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine(message);
        return 2;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("""
            MusicDownloader — klon 4K YouTube to MP3 dla .NET 10 (wszystkie funkcje bez limitów i opłat)

            Użycie:
              musicdownloader <url>... [opcje]              pobierz audio z filmów / playlist / kanałów
              musicdownloader --convert <plik>... [opcje]   przekonwertuj lokalne pliki audio/wideo
              musicdownloader --list <url>                  wypisz pozycje playlisty bez pobierania

            Opcje:
              -f, --format <mp3|m4a|aac|ogg|opus|flac|wav>   format wyjściowy (domyślnie mp3)
              -b, --bitrate <64|96|128|160|192|256|320>      przepływność w kbps (domyślnie 320)
              -o, --output <katalog>                         katalog docelowy
                  --single                                   tylko pojedynczy utwór (bez playlisty)
                  --playlist                                 zawsze cała playlista / kanał (bez limitu)
                  --no-subfolders                            nie twórz podkatalogów dla playlist
                  --no-m3u                                   nie generuj plików .m3u
                  --no-archive                               nie pomijaj duplikatów w playlistach
                  --no-thumbnail                             nie osadzaj okładek
                  --no-metadata                              nie dodawaj metadanych
                  --concurrency <1-16>                       liczba równoczesnych pobrań (domyślnie 4)
                  --cookies-from-browser <przeglądarka>      chrome, edge, firefox, brave, opera, vivaldi
                  --cookies <plik>                           plik cookies.txt (treści prywatne / wiek)
                  --proxy <http://host:port>                 serwer proxy
                  --list                                     tylko lista pozycji playlisty
                  --version, --help

            Przykłady:
              musicdownloader "https://www.youtube.com/watch?v=dQw4w9WgXcQ" -f mp3 -b 320
              musicdownloader "https://www.youtube.com/playlist?list=..." -f flac -o D:\Muzyka
              musicdownloader --convert film.mp4 -f m4a -b 256
            """);
    }
}
