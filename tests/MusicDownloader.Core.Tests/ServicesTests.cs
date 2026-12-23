using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

namespace MusicDownloader.Core.Tests;

public class SettingsServiceTests
{
    [Fact]
    public void Settings_roundtrip_preserves_values()
    {
        var file = Path.Combine(Path.GetTempPath(), $"musicdownloader-settings-{Guid.NewGuid():N}.json");
        try
        {
            var service = new SettingsService(file);
            var settings = new AppSettings
            {
                OutputFolder = @"D:\Muzyka\Test",
                DefaultFormat = AudioFormat.Flac,
                DefaultBitrate = 256,
                PlaylistMode = PlaylistMode.Ask,
                MaxConcurrentDownloads = 12,
                HighIntensity = true,
                ProxyEnabled = true,
                ProxyHost = "10.0.0.1",
                ProxyPort = 3128,
                CookiesFromBrowser = "edge",
                EmbedThumbnail = false,
                AddMetadata = false,
                AutoPasteClipboard = false,
                CreatePlaylistSubfolders = false,
                NumeratePlaylistFiles = false,
                GenerateM3u = false,
                SkipDuplicates = false,
            };
            service.Save(settings);

            var loaded = new SettingsService(file).Load();
            Assert.Equal(@"D:\Muzyka\Test", loaded.OutputFolder);
            Assert.Equal(AudioFormat.Flac, loaded.DefaultFormat);
            Assert.Equal(256, loaded.DefaultBitrate);
            Assert.Equal(PlaylistMode.Ask, loaded.PlaylistMode);
            Assert.Equal(12, loaded.MaxConcurrentDownloads);
            Assert.True(loaded.HighIntensity);
            Assert.True(loaded.ProxyEnabled);
            Assert.Equal("10.0.0.1", loaded.ProxyHost);
            Assert.Equal(3128, loaded.ProxyPort);
            Assert.Equal("edge", loaded.CookiesFromBrowser);
            Assert.False(loaded.EmbedThumbnail);
            Assert.False(loaded.AddMetadata);
            Assert.False(loaded.AutoPasteClipboard);
            Assert.False(loaded.CreatePlaylistSubfolders);
            Assert.False(loaded.NumeratePlaylistFiles);
            Assert.False(loaded.GenerateM3u);
            Assert.False(loaded.SkipDuplicates);
        }
        finally
        {
            if (File.Exists(file))
                File.Delete(file);
        }
    }

    [Fact]
    public void Missing_or_corrupt_file_returns_defaults()
    {
        var missing = Path.Combine(Path.GetTempPath(), $"musicdownloader-nope-{Guid.NewGuid():N}.json");
        var defaults = new SettingsService(missing).Load();
        Assert.Equal(320, defaults.DefaultBitrate);
        Assert.Equal(AudioFormat.Mp3, defaults.DefaultFormat);
        Assert.Equal(PlaylistMode.Always, defaults.PlaylistMode);
        Assert.Equal(4, defaults.MaxConcurrentDownloads);

        var corrupt = Path.Combine(Path.GetTempPath(), $"musicdownloader-corrupt-{Guid.NewGuid():N}.json");
        File.WriteAllText(corrupt, "{ to nie jest json");
        try
        {
            var loaded = new SettingsService(corrupt).Load();
            Assert.Equal(320, loaded.DefaultBitrate);
        }
        finally
        {
            File.Delete(corrupt);
        }
    }

    [Fact]
    public void Proxy_url_is_built_only_when_enabled()
    {
        var settings = new AppSettings { ProxyEnabled = false, ProxyHost = "127.0.0.1", ProxyPort = 8080 };
        Assert.Null(settings.ProxyUrl);
        settings.ProxyEnabled = true;
        Assert.Equal("http://127.0.0.1:8080", settings.ProxyUrl);
        settings.ProxyHost = "http://proxy.local";
        Assert.Equal("http://proxy.local", settings.ProxyUrl);
        settings.ProxyHost = "proxy.local:3128";
        Assert.Equal("http://proxy.local:3128", settings.ProxyUrl);
    }

    [Fact]
    public void Concurrent_downloads_are_clamped_but_not_limited_to_premium_value()
    {
        var settings = new AppSettings();
        settings.MaxConcurrentDownloads = 16;
        Assert.Equal(16, settings.MaxConcurrentDownloads);
        settings.MaxConcurrentDownloads = 100;
        Assert.Equal(16, settings.MaxConcurrentDownloads);
        settings.MaxConcurrentDownloads = 0;
        Assert.Equal(1, settings.MaxConcurrentDownloads);
    }

    [Fact]
    public void CopyFrom_copies_all_values()
    {
        var a = new AppSettings { OutputFolder = @"C:\A", DefaultFormat = AudioFormat.Ogg, DefaultBitrate = 128, PlaylistMode = PlaylistMode.SingleOnly };
        var b = new AppSettings();
        b.CopyFrom(a);
        Assert.Equal(@"C:\A", b.OutputFolder);
        Assert.Equal(AudioFormat.Ogg, b.DefaultFormat);
        Assert.Equal(128, b.DefaultBitrate);
        Assert.Equal(PlaylistMode.SingleOnly, b.PlaylistMode);
    }
}

public class HistoryServiceTests
{
    [Fact]
    public void Add_remove_clear_and_persist()
    {
        var file = Path.Combine(Path.GetTempPath(), $"musicdownloader-history-{Guid.NewGuid():N}.json");
        try
        {
            var service = new HistoryService(file);
            var changes = 0;
            service.Changed += () => changes++;

            var first = new HistoryEntry { Title = "Pierwszy", Source = "https://a", FilePath = @"C:\a.mp3" };
            var second = new HistoryEntry { Title = "Drugi", Source = "https://b", FilePath = @"C:\b.mp3", CompletedAt = DateTime.Now.AddMinutes(5) };
            service.Add(first);
            service.Add(second);
            Assert.Equal(2, changes);
            Assert.Equal(2, service.GetAll().Count);
            Assert.Equal("Drugi", service.GetAll()[0].Title); // najnowszy na górze

            // ponowne dodanie tego samego Id nie duplikuje
            service.Add(second);
            Assert.Equal(2, service.GetAll().Count);

            // odczyt z pliku
            var reloaded = new HistoryService(file);
            Assert.Equal(2, reloaded.GetAll().Count);

            reloaded.Remove(first.Id);
            Assert.Single(reloaded.GetAll());
            Assert.Equal("Drugi", reloaded.GetAll()[0].Title);

            reloaded.Clear();
            Assert.Empty(reloaded.GetAll());
            Assert.Empty(new HistoryService(file).GetAll());
        }
        finally
        {
            if (File.Exists(file))
                File.Delete(file);
        }
    }
}

public class M3uWriterTests
{
    [Fact]
    public void Write_creates_extm3u_with_relative_paths()
    {
        var dir = Path.Combine(Path.GetTempPath(), "musicdownloader-m3u-" + Guid.NewGuid().ToString("N"));
        var playlistDir = Path.Combine(dir, "Playlista");
        Directory.CreateDirectory(playlistDir);
        try
        {
            var m3u = Path.Combine(playlistDir, "Playlista.m3u");
            M3uWriter.Write(m3u, "Moja lista", new[]
            {
                (Path.Combine(playlistDir, "01 - Jeden.mp3"), "Jeden", 61.4),
                (Path.Combine(playlistDir, "02 - Dwa.mp3"), "Dwa", 125.0),
            });

            var lines = File.ReadAllLines(m3u);
            Assert.Equal("#EXTM3U", lines[0]);
            Assert.Equal("#PLAYLIST:Moja lista", lines[1]);
            Assert.Equal("#EXTINF:61,Jeden", lines[2]);
            Assert.Equal("01 - Jeden.mp3", lines[3]);
            Assert.Equal("#EXTINF:125,Dwa", lines[4]);
            Assert.Equal("02 - Dwa.mp3", lines[5]);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void MergeWrite_appends_only_new_entries()
    {
        var dir = Path.Combine(Path.GetTempPath(), "musicdownloader-m3u-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var m3u = Path.Combine(dir, "lista.m3u");
            M3uWriter.MergeWrite(m3u, "Lista", new[] { (Path.Combine(dir, "01 - A.mp3"), "A", 10.0) });
            M3uWriter.MergeWrite(m3u, "Lista", new[]
            {
                (Path.Combine(dir, "01 - A.mp3"), "A", 10.0),
                (Path.Combine(dir, "02 - B.mp3"), "B", 20.0),
            });

            var text = File.ReadAllText(m3u);
            Assert.Equal(1, CountOccurrences(text, "#EXTM3U"));
            Assert.Equal(1, CountOccurrences(text, "01 - A.mp3"));
            Assert.Equal(1, CountOccurrences(text, "02 - B.mp3"));
            Assert.Equal(2, CountOccurrences(text, "#EXTINF:"));
            Assert.Contains("#EXTINF:10,A\n01 - A.mp3\n#EXTINF:20,B\n02 - B.mp3", text.Replace("\r\n", "\n"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void MergeWrite_takes_over_entries_from_legacy_m3u()
    {
        var dir = Path.Combine(Path.GetTempPath(), "musicdownloader-m3u-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var legacy = Path.Combine(dir, "lista.m3u");
            var current = Path.Combine(dir, "lista.m3u8");
            M3uWriter.MergeWrite(legacy, "Lista", new[] { (Path.Combine(dir, "01 - Żółć.mp3"), "Żółć", 10.0) });
            M3uWriter.MergeWrite(current, "Lista", new[] { (Path.Combine(dir, "02 - B.mp3"), "B", 20.0) });

            var text = File.ReadAllText(current);
            Assert.Equal(1, CountOccurrences(text, "#EXTM3U"));
            Assert.Contains("01 - Żółć.mp3", text);
            Assert.Contains("02 - B.mp3", text);
            Assert.True(File.Exists(legacy));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Playlists_start_with_single_utf8_bom_required_by_winamp()
    {
        var dir = Path.Combine(Path.GetTempPath(), "musicdownloader-m3u-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var written = Path.Combine(dir, "a.m3u8");
            var merged = Path.Combine(dir, "b.m3u8");
            M3uWriter.Write(written, "Żółć", new[] { (Path.Combine(dir, "01 - Żółć.mp3"), "Żółć", 1.0) });
            M3uWriter.MergeWrite(merged, "Żółć", new[] { (Path.Combine(dir, "01 - Żółć.mp3"), "Żółć", 1.0) });
            M3uWriter.MergeWrite(merged, "Żółć", new[] { (Path.Combine(dir, "02 - B.mp3"), "B", 1.0) });

            foreach (var file in new[] { written, merged })
            {
                var bytes = File.ReadAllBytes(file);
                Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF, (byte)'#' }, bytes[..4]);
            }
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var index = 0;
        while ((index = text.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }
        return count;
    }
}

public class ErrorTranslatorTests
{
    [Theory]
    [InlineData("ERROR: Unsupported URL: https://x", "Nieobsługiwany adres URL")]
    [InlineData("Video unavailable", "niedostępny")]
    [InlineData("Private video. Sign in if you've been granted access", "prywatny")]
    [InlineData("Sign in to confirm you're not a bot", "zalogowania")]
    [InlineData("HTTP Error 403: Forbidden", "403")]
    [InlineData("Requested format is not available", "format audio")]
    [InlineData("getaddrinfo failed", "internetem")]
    public void Maps_common_messages_to_polish(string input, string expectedFragment)
    {
        var result = ErrorTranslator.ToPolish(input);
        Assert.Contains(expectedFragment, result, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Unknown_messages_are_passed_through_and_empty_is_friendly()
    {
        Assert.Equal("Coś zupełnie nowego", ErrorTranslator.ToPolish("Coś zupełnie nowego"));
        Assert.Equal("Nieznany błąd", ErrorTranslator.ToPolish(null));
    }
}
