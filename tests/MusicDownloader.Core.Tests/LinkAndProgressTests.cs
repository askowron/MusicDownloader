using MusicDownloader.Core.Services;

namespace MusicDownloader.Core.Tests;

public class LinkDetectorTests
{
    [Fact]
    public void Extracts_multiple_urls_and_ignores_duplicates()
    {
        var text = "Zobacz https://www.youtube.com/watch?v=abc123 oraz https://youtu.be/xyz?t=10, a także https://www.youtube.com/watch?v=abc123";
        var urls = LinkDetector.ExtractUrls(text);
        Assert.Equal(2, urls.Count);
        Assert.Equal("https://www.youtube.com/watch?v=abc123", urls[0]);
        Assert.Equal("https://youtu.be/xyz?t=10", urls[1]);
    }

    [Fact]
    public void Adds_scheme_to_www_links()
    {
        var urls = LinkDetector.ExtractUrls("link: www.youtube.com/watch?v=abc");
        Assert.Single(urls);
        Assert.Equal("https://www.youtube.com/watch?v=abc", urls[0]);
    }

    [Fact]
    public void Trims_trailing_punctuation_and_unbalanced_parenthesis()
    {
        Assert.Equal(["https://example.com/a"], LinkDetector.ExtractUrls("(https://example.com/a)."));
        Assert.Equal(["https://example.com/a"], LinkDetector.ExtractUrls("https://example.com/a…"));
    }

    [Fact]
    public void No_urls_in_plain_text()
    {
        Assert.Empty(LinkDetector.ExtractUrls("to nie jest link"));
        Assert.Empty(LinkDetector.ExtractUrls(null));
        Assert.False(LinkDetector.LooksLikeUrl("zwykły tekst"));
    }

    [Theory]
    [InlineData("https://www.youtube.com/watch?v=abc&list=PL123", true)]
    [InlineData("https://www.youtube.com/watch?v=abc", false)]
    [InlineData("https://www.youtube.com/playlist?list=PL123", false)]
    [InlineData("https://www.youtube.com/watch?list=PL123&v=abc", true)]
    [InlineData("https://www.youtube.com/watch?v=abc&list=", false)]
    [InlineData(null, false)]
    public void Detects_ambiguous_playlist_urls(string? url, bool expected)
        => Assert.Equal(expected, LinkDetector.IsAmbiguousPlaylistUrl(url));
}

public class ProgressParserTests
{
    [Fact]
    public void Parses_ytdlp_progress_line()
    {
        var line = "@@PROG@@  42.5%| 1.25MiB/s|00:12|1234567|10000000";
        Assert.True(ProgressParser.TryParseYtDlpProgress(line, out var info));
        Assert.Equal(42.5, info.Percent, 3);
        Assert.Equal("1.25MiB/s", info.Speed);
        Assert.Equal("00:12", info.Eta);
        Assert.Equal(1234567, info.DownloadedBytes);
        Assert.Equal(10000000, info.TotalBytes);
    }

    [Fact]
    public void Unknown_total_and_na_values_are_handled()
    {
        Assert.True(ProgressParser.TryParseYtDlpProgress("@@PROG@@NA|NA|NA|NA|NA", out var info));
        Assert.Equal(0, info.Percent);
        Assert.Null(info.TotalBytes);
        Assert.Equal(0, info.DownloadedBytes);
    }

    [Fact]
    public void Percent_is_clamped_to_0_100()
    {
        Assert.True(ProgressParser.TryParseYtDlpProgress("@@PROG@@150%|1MiB/s|00:01|10|10", out var info));
        Assert.Equal(100, info.Percent);
    }

    [Fact]
    public void Non_progress_lines_are_rejected()
    {
        Assert.False(ProgressParser.TryParseYtDlpProgress("[download] Destination: foo.mp3", out _));
        Assert.False(ProgressParser.TryParseYtDlpProgress("", out _));
        Assert.False(ProgressParser.TryParseYtDlpProgress("@@PROG@@only-one-field", out _));
    }

    [Fact]
    public void Parses_markers_and_errors()
    {
        Assert.Equal("Mój utwór", ProgressParser.ParseTitleMarker("@@TITLE@@Mój utwór"));
        Assert.Null(ProgressParser.ParseTitleMarker("coś innego"));
        Assert.Equal(@"C:\Muzyka\utwór.mp3", ProgressParser.ParseFileMarker(@"@@FILE@@C:\Muzyka\utwór.mp3"));
        Assert.Null(ProgressParser.ParseFileMarker(""));
        Assert.Equal("Video unavailable", ProgressParser.ExtractError("ERROR: Video unavailable"));
        Assert.Null(ProgressParser.ExtractError("WARNING: coś"));
    }

    [Theory]
    [InlineData("[ExtractAudio] Destination: a.mp3", true)]
    [InlineData("[EmbedThumbnail] ffmpeg: Adding thumbnail", true)]
    [InlineData("[Metadata] Adding metadata", true)]
    [InlineData("[download] 10% of 1MiB", false)]
    public void Detects_postprocessing_lines(string line, bool expected)
        => Assert.Equal(expected, ProgressParser.IsPostProcessingLine(line));
}
