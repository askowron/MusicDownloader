using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

namespace MusicDownloader.Core.Tests;

public class YtDlpArgumentBuilderTests
{
    private static readonly ToolPaths Tools = new(@"C:\tools\yt-dlp.exe", @"C:\tools\ffmpeg.exe", @"C:\tools\ffprobe.exe");

    private static DownloadJob CreateJob(AudioFormat format = AudioFormat.Mp3, int bitrate = 320, string? playlistGroup = null, int? playlistIndex = null)
        => new()
        {
            Kind = JobKind.Url,
            Source = "https://www.youtube.com/watch?v=abc",
            Title = "Test",
            Format = format,
            Bitrate = bitrate,
            OutputDirectory = @"C:\Muzyka",
            PlaylistGroupId = playlistGroup,
            PlaylistIndex = playlistIndex,
        };

    [Fact]
    public void Info_args_use_json_flat_playlist_and_network_settings()
    {
        var settings = new AppSettings
        {
            ProxyEnabled = true,
            ProxyHost = "127.0.0.1",
            ProxyPort = 8888,
            CookiesFromBrowser = "firefox",
        };
        var args = YtDlpArgumentBuilder.BuildInfoArgs("https://youtu.be/abc", settings);
        Assert.Contains("-J", args);
        Assert.Contains("--flat-playlist", args);
        Assert.DoesNotContain("--no-playlist", args);
        Assert.DoesNotContain("--yes-playlist", args);
        Assert.Contains("--proxy", args);
        Assert.Contains("http://127.0.0.1:8888", args);
        Assert.Contains("--cookies-from-browser", args);
        Assert.Contains("firefox", args);
        Assert.Equal("https://youtu.be/abc", args[^1]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Info_args_force_single_or_playlist(bool playlist)
    {
        var args = YtDlpArgumentBuilder.BuildInfoArgs("https://youtu.be/abc", new AppSettings(), playlist);
        Assert.Contains(playlist ? "--yes-playlist" : "--no-playlist", args);
    }

    [Fact]
    public void Download_args_for_mp3_320_include_free_premium_options()
    {
        var settings = new AppSettings { EmbedThumbnail = true, AddMetadata = true, HighIntensity = true };
        var job = CreateJob(AudioFormat.Mp3, 320);
        var args = YtDlpArgumentBuilder.BuildDownloadArgs(job, settings, Tools);

        Assert.Contains("--ignore-config", args);
        Assert.Contains("--newline", args);
        Assert.Contains("--no-playlist", args);
        Assert.Contains("--no-simulate", args);
        Assert.Equal("home:C:\\Muzyka", args[args.IndexOf("-P") + 1]);
        Assert.Equal("%(mdl_name)s.%(ext)s", args[args.IndexOf("-o") + 1]);
        Assert.Equal("mp3", args[args.IndexOf("--audio-format") + 1]);
        Assert.Equal("320K", args[args.IndexOf("--audio-quality") + 1]);
        Assert.Equal("bestaudio/best", args[args.IndexOf("-f") + 1]);
        Assert.Contains("-x", args);
        Assert.Contains("--embed-thumbnail", args);
        Assert.Contains("--add-metadata", args);
        Assert.Equal("4", args[args.IndexOf("--concurrent-fragments") + 1]);
        Assert.Equal(@"C:\tools", args[args.IndexOf("--ffmpeg-location") + 1]);
        Assert.Equal(ProgressParser.ProgressTemplate, args[args.IndexOf("--progress-template") + 1]);
        Assert.Contains("after_move:" + ProgressParser.FileMarker + "%(filepath)s", args);
        Assert.Equal(job.Source, args[^1]);
    }

    [Fact]
    public void Download_args_for_lossless_omit_audio_quality_and_optional_flags()
    {
        var settings = new AppSettings { EmbedThumbnail = false, AddMetadata = false };
        var args = YtDlpArgumentBuilder.BuildDownloadArgs(CreateJob(AudioFormat.Flac, 320), settings, Tools);
        Assert.Equal("flac", args[args.IndexOf("--audio-format") + 1]);
        Assert.DoesNotContain("--audio-quality", args);
        Assert.DoesNotContain("--embed-thumbnail", args);
        Assert.DoesNotContain("--add-metadata", args);
        Assert.DoesNotContain("--concurrent-fragments", args);
    }

    [Theory]
    [InlineData(AudioFormat.M4a, "m4a")]
    [InlineData(AudioFormat.Aac, "aac")]
    [InlineData(AudioFormat.Ogg, "vorbis")]
    [InlineData(AudioFormat.Opus, "opus")]
    [InlineData(AudioFormat.Wav, "wav")]
    public void Download_args_map_audio_format_names(AudioFormat format, string expected)
    {
        var args = YtDlpArgumentBuilder.BuildDownloadArgs(CreateJob(format, 192), new AppSettings(), Tools);
        Assert.Equal(expected, args[args.IndexOf("--audio-format") + 1]);
    }

    [Fact]
    public void Playlist_jobs_get_numerated_file_template_and_archive()
    {
        var settings = new AppSettings { NumeratePlaylistFiles = true, SkipDuplicates = true };
        var job = CreateJob(AudioFormat.Mp3, 256, "group1", 7);
        var args = YtDlpArgumentBuilder.BuildDownloadArgs(job, settings, Tools, @"C:\data\archive.txt");
        Assert.Equal("07 - %(mdl_name)s.%(ext)s", args[args.IndexOf("-o") + 1]);
        Assert.Equal(@"C:\data\archive.txt", args[args.IndexOf("--download-archive") + 1]);
        Assert.Equal("256K", args[args.IndexOf("--audio-quality") + 1]);
    }

    [Fact]
    public void Playlist_jobs_without_numeration_or_archive_have_clean_template()
    {
        var settings = new AppSettings { NumeratePlaylistFiles = false };
        var job = CreateJob(AudioFormat.Mp3, 128, "group1", 7);
        var args = YtDlpArgumentBuilder.BuildDownloadArgs(job, settings, Tools, null);
        Assert.Equal("%(mdl_name)s.%(ext)s", args[args.IndexOf("-o") + 1]);
        Assert.DoesNotContain("--download-archive", args);
    }

    [Fact]
    public void Mp3_download_disables_id3v1_written_as_raw_utf8()
    {
        var args = YtDlpArgumentBuilder.BuildDownloadArgs(CreateJob(), new AppSettings(), Tools);
        Assert.Contains("Metadata+ffmpeg_o:-write_id3v1 0", args);
        Assert.Contains("EmbedThumbnail+ffmpeg_o:-write_id3v1 0", args);

        var flac = YtDlpArgumentBuilder.BuildDownloadArgs(CreateJob(AudioFormat.Flac), new AppSettings(), Tools);
        Assert.DoesNotContain("--postprocessor-args", flac);
    }

    [Theory]
    [InlineData("Wieź mnie koniku | Polska Piosenka", "Wieź mnie koniku - Polska Piosenka")]
    [InlineData("\"Słoneczko już zaszło\"", "'Słoneczko już zaszło'")]
    [InlineData("AC/DC: Live 20:30?", "AC-DC - Live 20-30")]
    [InlineData("Zażółć <gęślą> *jaźń*", "Zażółć gęślą jaźń")]
    [InlineData("???", "audio")]
    public void File_name_replacements_use_plain_characters_and_keep_polish_letters(string title, string expected)
    {
        var args = YtDlpArgumentBuilder.BuildDownloadArgs(CreateJob(), new AppSettings(), Tools);
        Assert.Equal("title:%(mdl_name)s", args[args.IndexOf("--parse-metadata") + 1]);

        var name = title;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] != "--replace-in-metadata")
                continue;
            Assert.Equal("mdl_name", args[i + 1]); // tytuł w tagach ma pozostać oryginalny
            name = System.Text.RegularExpressions.Regex.Replace(name, args[i + 2], args[i + 3]);
        }
        Assert.Equal(expected, name);
    }

    [Fact]
    public void Cookies_file_takes_precedence_over_browser_cookies()
    {
        var cookieFile = Path.Combine(Path.GetTempPath(), $"musicdownloader-cookies-{Guid.NewGuid():N}.txt");
        File.WriteAllText(cookieFile, "# Netscape HTTP Cookie File");
        try
        {
            var settings = new AppSettings { CookiesFile = cookieFile, CookiesFromBrowser = "chrome" };
            var args = YtDlpArgumentBuilder.BuildInfoArgs("https://youtu.be/x", settings);
            Assert.Equal(cookieFile, args[args.IndexOf("--cookies") + 1]);
            Assert.DoesNotContain("--cookies-from-browser", args);
        }
        finally
        {
            File.Delete(cookieFile);
        }
    }
}

public class FfmpegArgumentTests
{
    [Theory]
    [InlineData(AudioFormat.Mp3, "libmp3lame", "320k")]
    [InlineData(AudioFormat.M4a, "aac", "192k")]
    [InlineData(AudioFormat.Aac, "aac", "192k")]
    [InlineData(AudioFormat.Ogg, "libvorbis", "128k")]
    [InlineData(AudioFormat.Opus, "libopus", "96k")]
    public void Lossy_formats_set_encoder_and_bitrate(AudioFormat format, string codec, string bitrate)
    {
        var args = FfmpegService.BuildConvertArgs("in.mp4", "out.audio", format, int.Parse(bitrate.TrimEnd('k')));
        Assert.Equal(codec, args[args.IndexOf("-c:a") + 1]);
        Assert.Equal(bitrate, args[args.IndexOf("-b:a") + 1]);
        Assert.Equal("out.audio", args[^1]);
        Assert.Contains("-progress", args);
        Assert.Contains("-vn", args);
        Assert.Contains("-y", args);
    }

    [Fact]
    public void Lossless_formats_do_not_set_bitrate()
    {
        var flac = FfmpegService.BuildConvertArgs("in.wav", "out.flac", AudioFormat.Flac, 320);
        Assert.Equal("flac", flac[flac.IndexOf("-c:a") + 1]);
        Assert.DoesNotContain("-b:a", flac);

        var wav = FfmpegService.BuildConvertArgs("in.mp3", "out.wav", AudioFormat.Wav, 320);
        Assert.Equal("pcm_s16le", wav[wav.IndexOf("-c:a") + 1]);
        Assert.DoesNotContain("-b:a", wav);
    }

    [Fact]
    public void Metadata_is_added_when_provided()
    {
        var args = FfmpegService.BuildConvertArgs("in.mp4", "out.mp3", AudioFormat.Mp3, 320, "Tytuł", "Wykonawca");
        Assert.Contains("title=Tytuł", args);
        Assert.Contains("artist=Wykonawca", args);
        Assert.Equal("out.mp3", args[^1]);
    }

    [Fact]
    public void Default_bitrate_is_320_when_invalid()
    {
        var args = FfmpegService.BuildConvertArgs("in.mp4", "out.mp3", AudioFormat.Mp3, 0);
        Assert.Equal("320k", args[args.IndexOf("-b:a") + 1]);
    }
}
