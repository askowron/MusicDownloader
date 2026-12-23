using System.Collections.ObjectModel;
using MusicDownloader.Core.Models;

namespace MusicDownloader.Core.Services;

/// <summary>Grupa zadań należących do jednej playlisty/kanału (do generowania pliku .m3u8).</summary>
public sealed class PlaylistGroup
{
    private readonly object _gate = new();
    private readonly List<Guid> _jobIds = new();

    public string Id { get; init; } = Guid.NewGuid().ToString("N");
    public string Title { get; init; } = "";
    public string Folder { get; init; } = "";
    public string? M3uPath { get; init; }

    public IReadOnlyList<Guid> JobIds
    {
        get { lock (_gate) return _jobIds.ToList(); }
    }

    internal void AddJob(Guid id)
    {
        lock (_gate)
        {
            if (!_jobIds.Contains(id))
                _jobIds.Add(id);
        }
    }

    internal void RemoveJob(Guid id)
    {
        lock (_gate) _jobIds.Remove(id);
    }
}

/// <summary>
/// Kolejka pobrań i konwersji: równoległość bez limitu licencji, anulowanie, ponawianie,
/// historia oraz automatyczne generowanie playlist .m3u8.
/// </summary>
public sealed class DownloadManager : IDisposable
{
    private readonly object _gate = new();
    private readonly List<DownloadJob> _all = new();
    private readonly Dictionary<Guid, CancellationTokenSource> _cts = new();
    private readonly Dictionary<string, PlaylistGroup> _playlists = new();
    private readonly SynchronizationContext? _sync;
    private int _running;
    private bool _disposed;

    public ObservableCollection<DownloadJob> Jobs { get; } = new();
    public AppSettings Settings { get; }
    public YtDlpService YtDlp { get; }
    public FfmpegService Ffmpeg { get; }
    public HistoryService History { get; }

    /// <summary>Zadanie zakończone (sukces, błąd, anulowanie, duplikat) — wywoływane w kontekście UI.</summary>
    public event Action<DownloadJob>? JobFinished;

    /// <summary>Wszystkie zadania playlisty osiągnęły stan końcowy — wywoływane w kontekście UI.</summary>
    public event Action<PlaylistGroup>? PlaylistCompleted;

    public DownloadManager(AppSettings settings, YtDlpService ytDlp, FfmpegService ffmpeg, HistoryService? history = null)
    {
        Settings = settings;
        YtDlp = ytDlp;
        Ffmpeg = ffmpeg;
        History = history ?? new HistoryService();
        _sync = SynchronizationContext.Current;
    }

    public int RunningCount
    {
        get { lock (_gate) return _running; }
    }

    public int QueuedCount
    {
        get { lock (_gate) return _all.Count(j => j.Status == JobStatus.Queued && !j.IsRemoved); }
    }

    /// <summary>Tworzy grupę playlisty (katalog + ścieżka .m3u8) na podstawie bieżących ustawień.</summary>
    public PlaylistGroup CreatePlaylist(string title)
    {
        var safeTitle = FilenameSanitizer.Sanitize(title, 100);
        var root = string.IsNullOrWhiteSpace(Settings.OutputFolder) ? AppSettings.DefaultOutputFolder() : Settings.OutputFolder;
        var folder = Settings.CreatePlaylistSubfolders ? Path.Combine(root, safeTitle) : root;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch
        {
            // Katalog zostanie utworzony ponownie przy starcie pobierania.
        }
        var m3uPath = Settings.GenerateM3u ? Path.Combine(folder, safeTitle + ".m3u8") : null;
        var group = new PlaylistGroup { Title = title, Folder = folder, M3uPath = m3uPath };
        lock (_gate)
            _playlists[group.Id] = group;
        return group;
    }

    /// <summary>Dodaje zadanie pobrania z URL. Musi być wywoływane z wątku UI.</summary>
    public DownloadJob AddUrlJob(
        string url,
        string title,
        string? uploader,
        double? durationSeconds,
        string? thumbnailUrl,
        AudioFormat format,
        int bitrate,
        PlaylistGroup? group = null,
        int? playlistIndex = null,
        int? playlistTotal = null)
    {
        var job = new DownloadJob
        {
            Kind = JobKind.Url,
            Source = url,
            Title = string.IsNullOrWhiteSpace(title) ? "(bez tytułu)" : title,
            Uploader = uploader,
            DurationSeconds = durationSeconds,
            ThumbnailUrl = thumbnailUrl,
            Format = format,
            Bitrate = AudioFormatInfo.NormalizeBitrate(bitrate),
            OutputDirectory = group?.Folder ?? (string.IsNullOrWhiteSpace(Settings.OutputFolder) ? AppSettings.DefaultOutputFolder() : Settings.OutputFolder),
            PlaylistTitle = group?.Title,
            PlaylistIndex = playlistIndex,
            PlaylistTotal = playlistTotal,
            PlaylistGroupId = group?.Id,
        };
        lock (_gate)
        {
            _all.Add(job);
            if (group is not null)
                group.AddJob(job.Id);
        }
        Jobs.Add(job);
        return job;
    }

    /// <summary>Dodaje zadanie konwersji pliku lokalnego. Musi być wywoływane z wątku UI.</summary>
    public DownloadJob AddLocalJob(string filePath, AudioFormat format, int bitrate, double? durationSeconds = null)
    {
        var title = Path.GetFileNameWithoutExtension(filePath);
        var job = new DownloadJob
        {
            Kind = JobKind.LocalFile,
            Source = filePath,
            Title = title,
            Uploader = "Plik lokalny",
            DurationSeconds = durationSeconds,
            Format = format,
            Bitrate = AudioFormatInfo.NormalizeBitrate(bitrate),
            OutputDirectory = string.IsNullOrWhiteSpace(Settings.OutputFolder) ? AppSettings.DefaultOutputFolder() : Settings.OutputFolder,
        };
        lock (_gate)
            _all.Add(job);
        Jobs.Add(job);
        return job;
    }

    public void Enqueue(DownloadJob job)
    {
        if (job.Status != JobStatus.Queued)
            return;
        Pump();
    }

    public void EnqueueMany(IEnumerable<DownloadJob> jobs)
    {
        Pump();
    }

    /// <summary>Wywoływane po zmianie ustawienia liczby równoczesnych pobrań.</summary>
    public void NotifyConcurrencyChanged() => Pump();

    public void Cancel(DownloadJob job)
    {
        CancellationTokenSource? cts = null;
        var wasQueued = false;
        lock (_gate)
        {
            if (!_cts.TryGetValue(job.Id, out cts) && job.Status == JobStatus.Queued)
                wasQueued = true;
        }

        if (cts is not null)
        {
            try { cts.Cancel(); } catch { /* ignore */ }
            return;
        }

        if (wasQueued)
        {
            job.Status = JobStatus.Canceled;
            job.SpeedText = "";
            job.EtaText = "";
            CheckPlaylistCompletion(job);
            RaiseOnUi(() => JobFinished?.Invoke(job));
            Pump();
        }
    }

    public void Retry(DownloadJob job)
    {
        lock (_gate)
        {
            if (_cts.ContainsKey(job.Id))
                return;
            if (job.Status is not (JobStatus.Failed or JobStatus.Canceled or JobStatus.Skipped))
                return;
        }
        job.ResetForRetry();
        Pump();
    }

    public void Remove(DownloadJob job)
    {
        CancellationTokenSource? cts = null;
        lock (_gate)
        {
            job.IsRemoved = true;
            _cts.TryGetValue(job.Id, out cts);
            _all.Remove(job);
            foreach (var group in _playlists.Values)
                group.RemoveJob(job.Id);
        }
        if (cts is not null)
        {
            try { cts.Cancel(); } catch { /* ignore */ }
        }
        if (_sync is not null && SynchronizationContext.Current != _sync)
            _sync.Post(_ => Jobs.Remove(job), null);
        else
            Jobs.Remove(job);
    }

    public void Dispose()
    {
        List<CancellationTokenSource> toCancel;
        lock (_gate)
        {
            _disposed = true;
            toCancel = _cts.Values.ToList();
            _cts.Clear();
        }
        foreach (var cts in toCancel)
        {
            try { cts.Cancel(); } catch { /* ignore */ }
            try { cts.Dispose(); } catch { /* ignore */ }
        }
    }

    private void Pump()
    {
        var toStart = new List<DownloadJob>();
        lock (_gate)
        {
            if (_disposed)
                return;
            var max = Math.Clamp(Settings.MaxConcurrentDownloads, 1, 16);
            while (_running < max)
            {
                DownloadJob? next = null;
                foreach (var candidate in _all)
                {
                    if (candidate.Status == JobStatus.Queued && !candidate.IsRemoved && !_cts.ContainsKey(candidate.Id))
                    {
                        next = candidate;
                        break;
                    }
                }
                if (next is null)
                    break;

                var cts = new CancellationTokenSource();
                _cts[next.Id] = cts;
                _running++;
                next.Attempt++;
                next.Status = next.Kind == JobKind.LocalFile ? JobStatus.Converting : JobStatus.Downloading;
                toStart.Add(next);
            }
        }

        foreach (var job in toStart)
            _ = Task.Run(() => RunJobAsync(job));
    }

    private async Task RunJobAsync(DownloadJob job)
    {
        CancellationToken ct;
        lock (_gate)
            ct = _cts[job.Id].Token;

        DownloadOutcome outcome;
        try
        {
            if (job.Kind == JobKind.LocalFile)
                outcome = await Ffmpeg.ConvertAsync(job, snapshot => ApplySnapshot(job, snapshot), ct).ConfigureAwait(false);
            else
                outcome = await YtDlp.DownloadAsync(job, snapshot => ApplySnapshot(job, snapshot), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            outcome = DownloadOutcome.CreateCanceled();
        }
        catch (Exception ex)
        {
            outcome = DownloadOutcome.CreateFailed(ErrorTranslator.ToPolish(ex.Message));
        }

        lock (_gate)
        {
            _running--;
            if (_cts.Remove(job.Id, out var cts))
                cts.Dispose();
        }

        if (job.IsRemoved)
        {
            Pump();
            return;
        }

        if (outcome.Success)
        {
            if (outcome.SkippedDuplicate)
            {
                job.ProgressPercent = 100;
                job.SpeedText = "";
                job.EtaText = "";
                job.Status = JobStatus.Skipped;
            }
            else
            {
                job.OutputPath = outcome.FilePath;
                job.ProgressPercent = 100;
                job.SpeedText = "";
                job.EtaText = "";
                job.Status = JobStatus.Completed;
            }
        }
        else if (outcome.Canceled || ct.IsCancellationRequested)
        {
            job.SpeedText = "";
            job.EtaText = "";
            job.Status = JobStatus.Canceled;
        }
        else
        {
            job.ErrorMessage = outcome.Error ?? "Nieznany błąd";
            job.SpeedText = "";
            job.EtaText = "";
            job.Status = JobStatus.Failed;
        }

        TryAddHistory(job);
        CheckPlaylistCompletion(job);
        RaiseOnUi(() => JobFinished?.Invoke(job));
        Pump();
    }

    private static void ApplySnapshot(DownloadJob job, JobProgressSnapshot snapshot)
    {
        if (!string.IsNullOrWhiteSpace(snapshot.Title) && job.Title != snapshot.Title)
            job.Title = snapshot.Title!;

        if (snapshot.Stage == JobStage.Converting)
        {
            if (job.Status != JobStatus.Converting)
            {
                job.Status = JobStatus.Converting;
                job.ProgressPercent = 100;
            }
            else if (snapshot.Percent > 0 && snapshot.Percent < 100)
            {
                // Konwersja pliku lokalnego — pokazujemy rzeczywisty postęp.
                job.ProgressPercent = snapshot.Percent;
            }
            job.SpeedText = "";
            job.EtaText = "";
            return;
        }

        if (job.Status != JobStatus.Downloading)
            job.Status = JobStatus.Downloading;
        job.ProgressPercent = snapshot.Percent;
        job.SpeedText = snapshot.Speed;
        job.EtaText = snapshot.Eta;
        job.DownloadedBytes = snapshot.DownloadedBytes;
        job.TotalBytes = snapshot.TotalBytes;
    }

    private void TryAddHistory(DownloadJob job)
    {
        if (job.Status is not (JobStatus.Completed or JobStatus.Failed or JobStatus.Skipped))
            return;
        try
        {
            long? size = null;
            if (job.Status == JobStatus.Completed && !string.IsNullOrEmpty(job.OutputPath) && File.Exists(job.OutputPath))
                size = new FileInfo(job.OutputPath).Length;

            History.Add(new HistoryEntry
            {
                Id = job.Id,
                Title = job.Title,
                Uploader = job.Uploader,
                Source = job.Source,
                FilePath = job.OutputPath,
                Format = job.Format,
                Bitrate = job.Bitrate,
                CompletedAt = DateTime.Now,
                Status = job.Status switch
                {
                    JobStatus.Completed => "Completed",
                    JobStatus.Skipped => "Skipped",
                    _ => "Failed",
                },
                Error = job.ErrorMessage,
                PlaylistTitle = job.PlaylistTitle,
                FileSizeBytes = size,
            });
        }
        catch
        {
            // Historia nie może przerwać kolejki pobrań.
        }
    }

    private void CheckPlaylistCompletion(DownloadJob job)
    {
        if (job.PlaylistGroupId is not string groupId)
            return;

        PlaylistGroup? group;
        List<DownloadJob> members;
        lock (_gate)
        {
            if (!_playlists.TryGetValue(groupId, out group))
                return;
            members = _all.Where(j => j.PlaylistGroupId == groupId).ToList();
        }

        if (members.Count == 0 || members.Any(j => !j.IsTerminal))
            return;

        if (group.M3uPath is not null && Settings.GenerateM3u)
        {
            try
            {
                var entries = members
                    .Where(j => j.Status == JobStatus.Completed && !string.IsNullOrEmpty(j.OutputPath) && File.Exists(j.OutputPath))
                    .OrderBy(j => j.PlaylistIndex ?? int.MaxValue)
                    .ThenBy(j => j.AddedAt)
                    .Select(j => (File: j.OutputPath!, Title: j.Title, Duration: j.DurationSeconds ?? 0))
                    .ToList();
                if (entries.Count > 0)
                    M3uWriter.MergeWrite(group.M3uPath, group.Title, entries);
            }
            catch
            {
                // Brak miejsca / uprawnień — ignorujemy, pobrania są ważniejsze.
            }
        }

        RaiseOnUi(() => PlaylistCompleted?.Invoke(group));
    }

    private void RaiseOnUi(Action action)
    {
        if (_sync is not null && SynchronizationContext.Current != _sync)
            _sync.Post(_ => action(), null);
        else
            action();
    }
}
