using System.Text.Json;
using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

namespace MusicDownloader.Core.Tests;

public class YtDlpParsingTests
{
    [Fact]
    public void Parses_single_video_json()
    {
        const string json = """
        {
          "_type": "video",
          "id": "jNQXAC9IVRw",
          "title": "Me at the zoo",
          "uploader": "jawed",
          "duration": 19,
          "thumbnail": "https://i.ytimg.com/vi/jNQXAC9IVRw/hqdefault.jpg",
          "webpage_url": "https://www.youtube.com/watch?v=jNQXAC9IVRw",
          "extractor_key": "Youtube",
          "view_count": 123456789,
          "upload_date": "20050424",
          "description": "Opis"
        }
        """;
        using var doc = JsonDocument.Parse(json);
        var info = YtDlpService.ParseMediaInfo(doc.RootElement, "https://www.youtube.com/watch?v=jNQXAC9IVRw");
        Assert.False(info.IsPlaylist);
        Assert.Equal("Me at the zoo", info.Title);
        Assert.Equal("jawed", info.Uploader);
        Assert.Equal(19, info.DurationSeconds);
        Assert.Equal("https://www.youtube.com/watch?v=jNQXAC9IVRw", info.WebpageUrl);
        Assert.Equal("https://i.ytimg.com/vi/jNQXAC9IVRw/hqdefault.jpg", info.ThumbnailUrl);
        Assert.Equal("Youtube", info.Extractor);
        Assert.Equal(123456789, info.ViewCount);
        Assert.Equal("20050424", info.UploadDate);
        Assert.Empty(info.Entries);
    }

    [Fact]
    public void Parses_playlist_json_with_entries_and_thumbnails()
    {
        const string json = """
        {
          "_type": "playlist",
          "id": "PL123",
          "title": "Moja playlista",
          "webpage_url": "https://www.youtube.com/playlist?list=PL123",
          "playlist_count": 3,
          "entries": [
            { "id": "aaa", "title": "Pierwszy", "duration": 100, "url": "https://www.youtube.com/watch?v=aaa", "uploader": "Kanał A", "ie_key": "Youtube" },
            null,
            { "id": "bbb", "title": "Trzeci", "duration": 200.5, "url": "https://www.youtube.com/watch?v=bbb",
              "thumbnails": [ { "url": "https://img/1.jpg" }, { "url": "https://img/2.jpg" } ] }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        var info = YtDlpService.ParseMediaInfo(doc.RootElement, "https://www.youtube.com/playlist?list=PL123");
        Assert.True(info.IsPlaylist);
        Assert.Equal("Moja playlista", info.PlaylistTitle);
        Assert.Equal(3, info.PlaylistCount);
        Assert.Equal(2, info.Entries.Count);
        Assert.Equal(1, info.Entries[0].Index);
        Assert.Equal("Pierwszy", info.Entries[0].Title);
        Assert.Equal("aaa", info.Entries[0].Id);
        Assert.Equal(3, info.Entries[1].Index); // pozycja 3, bo pozycja 2 była niedostępna
        Assert.Equal("Trzeci", info.Entries[1].Title);
        Assert.Equal("https://img/2.jpg", info.Entries[1].ThumbnailUrl);
        Assert.Equal(200.5, info.Entries[1].DurationSeconds);
    }

    [Fact]
    public void Entry_without_url_is_rebuilt_from_youtube_id()
    {
        const string json = """
        {
          "_type": "playlist",
          "title": "Lista",
          "entries": [
            { "id": "xyz987", "title": "Film", "ie_key": "Youtube" }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        var info = YtDlpService.ParseMediaInfo(doc.RootElement, "https://www.youtube.com/playlist?list=PL1");
        Assert.Single(info.Entries);
        Assert.Equal("https://www.youtube.com/watch?v=xyz987", info.Entries[0].Url);
    }

    [Fact]
    public void Empty_playlist_is_still_marked_as_playlist()
    {
        const string json = """{ "_type": "playlist", "title": "Pusta", "entries": [] }""";
        using var doc = JsonDocument.Parse(json);
        var info = YtDlpService.ParseMediaInfo(doc.RootElement, "https://www.youtube.com/playlist?list=PL0");
        Assert.True(info.IsPlaylist);
        Assert.Empty(info.Entries);
    }

    [Fact]
    public void Detects_channel_tabs_and_prefers_videos_tab()
    {
        const string json = """
        {
          "_type": "playlist",
          "title": "Kanał",
          "entries": [
            { "_type": "playlist", "title": "Shorts", "url": "https://www.youtube.com/@kanal/shorts", "ie_key": "YoutubeTab" },
            { "_type": "playlist", "title": "Videos", "url": "https://www.youtube.com/@kanal/videos", "ie_key": "YoutubeTab" },
            { "_type": "playlist", "title": "Live", "url": "https://www.youtube.com/@kanal/streams", "ie_key": "YoutubeTab" }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        Assert.True(YtDlpService.TryGetChannelVideosTabUrl(doc.RootElement, out var url));
        Assert.Equal("https://www.youtube.com/@kanal/videos", url);
    }

    [Fact]
    public void Does_not_treat_regular_playlist_as_channel_tabs()
    {
        const string json = """
        {
          "_type": "playlist",
          "title": "Lista",
          "entries": [
            { "_type": "url", "id": "a", "title": "Film A", "url": "https://www.youtube.com/watch?v=a" },
            { "_type": "url", "id": "b", "title": "Film B", "url": "https://www.youtube.com/watch?v=b" }
          ]
        }
        """;
        using var doc = JsonDocument.Parse(json);
        Assert.False(YtDlpService.TryGetChannelVideosTabUrl(doc.RootElement, out _));
    }

    [Fact]
    public void Extracts_last_error_line_from_process_result()
    {
        var result = new ProcessResult(1, "", "WARNING: coś\nERROR: Video unavailable\nERROR: Something else\n", false);
        Assert.Equal("Something else", YtDlpService.ExtractYtDlpError(result));
        var plain = new ProcessResult(1, "", "jakaś linia błędu\n", false);
        Assert.Equal("jakaś linia błędu", YtDlpService.ExtractYtDlpError(plain));
    }
}

public class FormatUtilTests
{
    [Theory]
    [InlineData(null, "")]
    [InlineData(0.0, "0:00")]
    [InlineData(61.0, "1:01")]
    [InlineData(3599.0, "59:59")]
    [InlineData(3661.0, "1:01:01")]
    public void Formats_duration(double? seconds, string expected)
        => Assert.Equal(expected, FormatUtil.FormatDuration(seconds));

    [Theory]
    [InlineData(null, "")]
    [InlineData(512L, "512 B")]
    [InlineData(1536L, "1.5 KB")]
    [InlineData(1048576L, "1.0 MB")]
    public void Formats_bytes(long? bytes, string expected)
        => Assert.Equal(expected, FormatUtil.FormatBytes(bytes));
}
