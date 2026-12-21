using System.IO;
using System.Windows.Media;
using System.Windows.Threading;
using MusicDownloader.App.Mvvm;
using MusicDownloader.App.Services;
using MusicDownloader.Core;
using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

/// <summary>
/// Wbudowany odtwarzacz podglądu.
/// Najpierw próbuje WPF MediaPlayer (obsługuje mp3/m4a/wav/aac i przewijanie).
/// Gdy Windows nie ma komponentów Media Playera (np. świeża instalacja Windows 11 24H2+),
/// automatycznie przechodzi na odtwarzanie awaryjne: ffmpeg dekoduje utwór do tymczasowego WAV,
/// a MCI (winmm) odtwarza go z obsługą pauzy, przewijania i pozycji.
/// </summary>
public sealed class PlayerViewModel : ObservableObject
{
    private readonly MediaPlayer _player = new();
    private readonly MciWavePlayer _mci = new();
    private readonly FfmpegService _ffmpeg;
    private readonly DispatcherTimer _timer;

    private string _title = "";
    private string _sourcePath = "";
    private string _pendingPrimaryPath = "";
    private string _tempWavPath = "";
    private CancellationTokenSource? _loadCts;
    private bool _hasTrack;
    private bool _isPlaying;
    private bool _usingFallback;
    private bool _mciPaused;
    private double _position;
    private double _duration;
    private double _volume = 0.85;
    private bool _updating;

    public event Action<string>? PlaybackFailed;

    public PlayerViewModel(FfmpegService ffmpeg)
    {
        _ffmpeg = ffmpeg;
        _player.Volume = _volume;

        _player.MediaOpened += (_, _) =>
        {
            if (_usingFallback)
                return;
            _pendingPrimaryPath = "";
            if (_player.NaturalDuration.HasTimeSpan)
                Duration = _player.NaturalDuration.TimeSpan.TotalSeconds;
        };
        _player.MediaEnded += (_, _) =>
        {
            if (!_usingFallback)
                StopInternal();
        };
        _player.MediaFailed += (_, _) =>
        {
            if (_usingFallback || !_hasTrack || string.IsNullOrEmpty(_pendingPrimaryPath))
                return;
            // WPF MediaPlayer nie ma kodeka / komponentów WMP — przechodzimy na awaryjny odtwarzacz WAV (MCI).
            var path = _pendingPrimaryPath;
            _pendingPrimaryPath = "";
            _ = StartFallbackAsync(path);
        };

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => OnTimerTick();

        TogglePlayCommand = new RelayCommand(TogglePlayPause);
        StopCommand = new RelayCommand(Stop);
    }

    public RelayCommand TogglePlayCommand { get; }
    public RelayCommand StopCommand { get; }

    public bool HasTrack => _hasTrack;
    public bool IsPlaying => _isPlaying;
    public string TitleText => _hasTrack ? _title : "Brak utworu — kliknij ▶ przy pobranym pliku, aby odsłuchać";
    public string PlayGlyph => _isPlaying ? "\uE769" : "\uE768";
    public string DurationText => Duration > 0 ? FormatUtil.FormatDuration(Duration) : "0:00";
    public string PositionText => FormatUtil.FormatDuration(Position);

    public double Duration
    {
        get => _duration;
        private set
        {
            if (SetField(ref _duration, Math.Max(0, value)))
                OnPropertyChanged(nameof(DurationText));
        }
    }

    public double Position
    {
        get => _position;
        set
        {
            if (!SetField(ref _position, Math.Max(0, value)))
                return;
            OnPropertyChanged(nameof(PositionText));
            if (_updating || !_hasTrack || _duration <= 0)
                return;
            var seconds = Math.Clamp(value, 0, _duration);
            if (_usingFallback)
            {
                if (!_mci.IsOpen)
                    return;
                var ms = (int)(seconds * 1000);
                if (_mciPaused)
                    _mciPausePositionMs = ms;
                else
                    _mci.PlayFrom(ms);
            }
            else
            {
                try
                {
                    _player.Position = TimeSpan.FromSeconds(seconds);
                }
                catch
                {
                    // ignore
                }
            }
        }
    }

    private int _mciPausePositionMs;

    public double Volume
    {
        get => _volume;
        set
        {
            var v = Math.Clamp(value, 0, 1);
            if (SetField(ref _volume, v))
            {
                _player.Volume = v;
                OnPropertyChanged(nameof(VolumeGlyph));
            }
        }
    }

    public string VolumeGlyph => _volume <= 0.001 ? "\uE74F" : "\uE767";

    public void Play(string path, string title)
    {
        StopInternal();
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            PlaybackFailed?.Invoke("Nie znaleziono pliku do odtworzenia.");
            return;
        }

        _title = string.IsNullOrWhiteSpace(title) ? Path.GetFileName(path) : title;
        _sourcePath = path;
        _hasTrack = true;
        _usingFallback = false;
        _pendingPrimaryPath = path;

        OnPropertyChanged(nameof(HasTrack));
        OnPropertyChanged(nameof(TitleText));

        try
        {
            _player.Open(new Uri(Path.GetFullPath(path)));
            _player.Volume = _volume;
            _player.Play();
            SetPlaying(true);
            _updating = true;
            try
            {
                Position = 0;
                Duration = 0;
            }
            finally
            {
                _updating = false;
            }
            _timer.Start();
        }
        catch
        {
            _pendingPrimaryPath = "";
            _ = StartFallbackAsync(path);
        }
    }

    private async Task StartFallbackAsync(string path)
    {
        _loadCts?.Cancel();
        _loadCts?.Dispose();
        _loadCts = new CancellationTokenSource();
        var ct = _loadCts.Token;

        try
        {
            _timer.Stop();
            try
            {
                _player.Stop();
                _player.Close();
            }
            catch
            {
                // ignore
            }

            var wav = Path.Combine(AppPaths.TempDirectory, $"preview-{Guid.NewGuid():N}.wav");
            var ok = await _ffmpeg.DecodeToWavAsync(path, wav, ct);

            if (ct.IsCancellationRequested || !_hasTrack || _sourcePath != path)
            {
                TryDelete(wav);
                return;
            }

            if (!ok)
            {
                TryDelete(wav);
                PlaybackFailed?.Invoke("Nie można odtworzyć tego pliku w podglądzie (ffmpeg nie poradził sobie z tym formatem).");
                StopInternal();
                return;
            }

            if (!_mci.Open(wav))
            {
                var mciError = _mci.LastError;
                TryDelete(wav);
                PlaybackFailed?.Invoke(mciError == MciWavePlayer.ErrorNoWaveDevice
                    ? "Brak urządzenia wyjściowego audio — podłącz głośniki lub słuchawki i spróbuj ponownie."
                    : "Nie można odtworzyć tego pliku w podglądzie (odtwarzacz systemowy zgłosił błąd).");
                StopInternal();
                return;
            }

            _tempWavPath = wav;
            _usingFallback = true;
            _mciPaused = false;
            _mciPausePositionMs = 0;

            var lengthMs = _mci.GetLengthMs();
            _updating = true;
            try
            {
                Duration = lengthMs > 0 ? lengthMs / 1000.0 : 0;
                Position = 0;
            }
            finally
            {
                _updating = false;
            }

            _mci.PlayFrom(0);
            SetPlaying(true);
            _timer.Start();
        }
        catch (OperationCanceledException)
        {
            // Przerwane przez Stop() lub odtworzenie innego pliku.
        }
        catch (Exception ex)
        {
            PlaybackFailed?.Invoke("Nie udało się odtworzyć podglądu: " + ex.Message);
            StopInternal();
        }
    }

    private void OnTimerTick()
    {
        if (!_hasTrack)
            return;
        _updating = true;
        try
        {
            if (_usingFallback)
            {
                if (!_mci.IsOpen)
                    return;
                var posMs = _mci.GetPositionMs();
                var lenMs = (int)(_duration * 1000);
                if (!_mciPaused && lenMs > 0 && posMs >= lenMs - 150)
                {
                    _updating = false;
                    StopInternal();
                    return;
                }
                if (!_mciPaused)
                    Position = posMs / 1000.0;
            }
            else if (_player.NaturalDuration.HasTimeSpan)
            {
                Duration = _player.NaturalDuration.TimeSpan.TotalSeconds;
                Position = _player.Position.TotalSeconds;
            }
            else
            {
                Position = _player.Position.TotalSeconds;
            }
        }
        catch
        {
            // ignore
        }
        finally
        {
            _updating = false;
        }
    }

    public void TogglePlayPause()
    {
        if (!_hasTrack)
            return;

        if (_usingFallback)
        {
            if (!_mci.IsOpen)
                return;
            if (_mciPaused)
            {
                _mci.PlayFrom(_mciPausePositionMs);
                _mciPaused = false;
                SetPlaying(true);
            }
            else
            {
                _mciPausePositionMs = _mci.GetPositionMs();
                _mci.Pause();
                _mciPaused = true;
                SetPlaying(false);
            }
            return;
        }

        if (_isPlaying)
        {
            _player.Pause();
            SetPlaying(false);
        }
        else
        {
            _player.Play();
            SetPlaying(true);
        }
    }

    public void Stop() => StopInternal();

    private void StopInternal()
    {
        _timer.Stop();

        try
        {
            _loadCts?.Cancel();
        }
        catch
        {
            // ignore
        }

        try
        {
            _player.Stop();
            _player.Close();
        }
        catch
        {
            // ignore
        }

        try
        {
            _mci.Close();
        }
        catch
        {
            // ignore
        }

        if (!string.IsNullOrEmpty(_tempWavPath))
        {
            TryDelete(_tempWavPath);
            _tempWavPath = "";
        }

        _usingFallback = false;
        _mciPaused = false;
        _mciPausePositionMs = 0;
        _pendingPrimaryPath = "";
        _sourcePath = "";
        _hasTrack = false;
        SetPlaying(false);

        _updating = true;
        try
        {
            Position = 0;
            Duration = 0;
        }
        finally
        {
            _updating = false;
        }
        OnPropertyChanged(nameof(HasTrack));
        OnPropertyChanged(nameof(TitleText));
    }

    private void SetPlaying(bool playing)
    {
        if (_isPlaying == playing)
            return;
        _isPlaying = playing;
        OnPropertyChanged(nameof(IsPlaying));
        OnPropertyChanged(nameof(PlayGlyph));
    }

    private static void TryDelete(string path)
    {
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch
        {
            // Plik tymczasowy — zostanie posprzątany przy następnym uruchomieniu.
        }
    }
}
