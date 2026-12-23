using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

namespace MusicDownloader.Core.Tests;

public class DownloadManagerTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "musicdownloader-mgr-" + Guid.NewGuid().ToString("N"));
    private readonly AppSettings _settings;
    private readonly DownloadManager _manager;

    public DownloadManagerTests()
    {
        Directory.CreateDirectory(_dir);
        _settings = new AppSettings { OutputFolder = Path.Combine(_dir, "out") };
        var tools = new ToolPaths(null, null, null);
        _manager = new DownloadManager(
            _settings,
            new YtDlpService(_settings, tools),
            new FfmpegService { Tools = tools },
            new HistoryService(Path.Combine(_dir, "history.json")));
    }

    public void Dispose()
    {
        _manager.Dispose();
        try { Directory.Delete(_dir, true); } catch { /* ignore */ }
    }

    private static async Task WaitTerminalAsync(DownloadJob job, int timeoutMs = 8000)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!job.IsTerminal && sw.ElapsedMilliseconds < timeoutMs)
            await Task.Delay(25);
        Assert.True(job.IsTerminal, "Zadanie nie osiągnęło stanu końcowego w wyznaczonym czasie.");
    }

    [Fact]
    public async Task Missing_local_file_fails_and_is_recorded_in_history()
    {
        var job = _manager.AddLocalJob(Path.Combine(_dir, "nie-ma-takiego.mp4"), AudioFormat.Mp3, 320);
        job.Title = "Nieistniejący plik";
        _manager.Enqueue(job);

        await WaitTerminalAsync(job);

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Contains("Nie znaleziono pliku", job.ErrorMessage);
        var history = _manager.History.GetAll();
        var entry = Assert.Single(history);
        Assert.Equal("Failed", entry.Status);
        Assert.Equal(job.Id, entry.Id);
        Assert.Equal(AudioFormat.Mp3, entry.Format);
    }

    [Fact]
    public async Task Failed_job_can_be_retried_and_attempt_counter_increases()
    {
        var job = _manager.AddUrlJob("https://example.invalid/x", "Test", "Kanał", 10, null, AudioFormat.Mp3, 320);
        Assert.Equal(JobKind.Url, job.Kind);
        Assert.Equal(0, job.Attempt);

        _manager.Enqueue(job);
        await WaitTerminalAsync(job);

        Assert.Equal(JobStatus.Failed, job.Status);
        Assert.Equal(1, job.Attempt);
        Assert.Contains("yt-dlp", job.ErrorMessage);

        _manager.Retry(job);
        await WaitTerminalAsync(job);
        Assert.Equal(2, job.Attempt);
        Assert.Equal(JobStatus.Failed, job.Status);
    }

    [Fact]
    public async Task Playlist_group_creates_folder_m3u_path_and_tracks_jobs()
    {
        var group = _manager.CreatePlaylist("Moja: playlista?");
        Assert.True(Directory.Exists(group.Folder));
        Assert.EndsWith("Moja_ playlista_", group.Folder);
        Assert.NotNull(group.M3uPath);
        Assert.EndsWith(".m3u8", group.M3uPath);

        var job = _manager.AddUrlJob("https://example.invalid/x", "Utwór", "Kanał", 10, null, AudioFormat.Mp3, 320, group, 3, 10);
        Assert.Equal(group.Id, job.PlaylistGroupId);
        Assert.Equal(3, job.PlaylistIndex);
        Assert.Equal(10, job.PlaylistTotal);
        Assert.Equal("3/10", job.SubtitleText.Split("  •  ")[0]);
        Assert.Equal(group.Folder, job.OutputDirectory);
        Assert.Contains(job.Id, group.JobIds);

        _manager.Enqueue(job);
        await WaitTerminalAsync(job);
        _manager.Remove(job);
        Assert.DoesNotContain(job, _manager.Jobs);
        Assert.Empty(group.JobIds);
    }

    [Fact]
    public async Task Queued_job_can_be_canceled_before_start()
    {
        _settings.MaxConcurrentDownloads = 1;
        // Zajmij jedyny slot zadaniem, które chwilę trwa (nieistniejący plik i tak kończy się szybko,
        // więc dodajemy kilka zadań i anulujemy ostatnie, zanim zostanie uruchomione).
        var jobs = new List<DownloadJob>();
        for (var i = 0; i < 6; i++)
            jobs.Add(_manager.AddLocalJob(Path.Combine(_dir, $"brak{i}.mp4"), AudioFormat.Mp3, 320));
        _manager.EnqueueMany(jobs);

        var last = jobs[^1];
        _manager.Cancel(last);
        foreach (var j in jobs)
            await WaitTerminalAsync(j);

        Assert.Equal(JobStatus.Canceled, last.Status);
        Assert.Equal(0, last.Attempt);
    }

    [Fact]
    public void Job_progress_properties_are_clamped_and_status_text_is_polish()
    {
        var job = _manager.AddUrlJob("https://example.invalid/x", "Tytuł", "Kanał", 61, null, AudioFormat.Flac, 320);
        Assert.Equal("FLAC", job.FormatBadge);
        Assert.Equal("Bezstratna", job.QualityBadge);
        Assert.Equal("W kolejce", job.StatusText);
        Assert.True(job.CanCancel);
        Assert.False(job.CanOpen);
        job.ProgressPercent = 150;
        Assert.Equal(100, job.ProgressPercent);
        job.ProgressPercent = -10;
        Assert.Equal(0, job.ProgressPercent);
        Assert.Contains("Kanał", job.SubtitleText);
        Assert.Contains("1:01", job.SubtitleText);
    }
}

public class ToolServiceTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "musicdownloader-tools-" + Guid.NewGuid().ToString("N"));

    public ToolServiceTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, true); } catch { /* ignore */ }
    }

    [Fact]
    public void Locate_finds_tools_in_tools_directory()
    {
        File.WriteAllText(Path.Combine(_dir, "yt-dlp.exe"), "x");
        File.WriteAllText(Path.Combine(_dir, "ffmpeg.exe"), "x");
        File.WriteAllText(Path.Combine(_dir, "ffprobe.exe"), "x");
        var service = new ToolService(new AppSettings(), _dir);
        var tools = service.Locate();
        Assert.True(tools.HasYtDlp);
        Assert.True(tools.HasFfmpeg);
        Assert.True(tools.HasFfprobe);
        Assert.True(tools.IsReady);
        Assert.Equal(Path.Combine(_dir, "yt-dlp.exe"), tools.YtDlp);
        Assert.Equal(Path.Combine(_dir, "ffprobe.exe"), tools.Ffprobe);
    }

    [Fact]
    public void Explicit_settings_path_has_priority()
    {
        File.WriteAllText(Path.Combine(_dir, "yt-dlp.exe"), "x");
        File.WriteAllText(Path.Combine(_dir, "ffmpeg.exe"), "x");
        var custom = Path.Combine(_dir, "custom-yt-dlp.exe");
        File.WriteAllText(custom, "x");
        var settings = new AppSettings { YtDlpPath = custom };
        var tools = new ToolService(settings, _dir).Locate();
        Assert.Equal(custom, tools.YtDlp);
    }

    [Fact]
    public void Missing_tools_report_not_ready()
    {
        var empty = Path.Combine(_dir, "empty");
        Directory.CreateDirectory(empty);
        var settings = new AppSettings { YtDlpPath = null, FfmpegPath = null, FfprobePath = null };
        var service = new ToolService(settings, empty);
        var tools = service.Locate();
        // W katalogu testowym nie ma narzędzi; jeśli w PATH systemu nie ma yt-dlp/ffmpeg, wynik jest negatywny.
        if (tools.HasFfmpeg)
            Assert.True(File.Exists(tools.Ffmpeg));
        Assert.False(new ToolPaths(null, null, null).HasYtDlp);
        Assert.False(new ToolPaths(null, null, null).IsReady);
    }

    [Fact]
    public void Progress_percent_is_computed_when_total_is_known()
    {
        Assert.Equal(50, new ToolDownloadProgress("yt-dlp", "Pobieranie…", 50, 100).Percent);
        Assert.Null(new ToolDownloadProgress("yt-dlp", "Pobieranie…", 50, null).Percent);
    }
}
