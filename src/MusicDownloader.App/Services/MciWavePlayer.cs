using System.Runtime.InteropServices;
using System.Text;

namespace MusicDownloader.App.Services;

/// <summary>
/// Awaryjny odtwarzacz WAV oparty o MCI (winmm.dll) — działa na każdej wersji Windows,
/// nawet gdy WPF MediaPlayer / Windows Media Player nie jest dostępny.
/// </summary>
internal sealed class MciWavePlayer : IDisposable
{
    private const string Alias = "musicdownloaderpreview";
    private bool _opened;

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern int mciSendString(string command, StringBuilder? returnString, int returnLength, IntPtr hwndCallback);

    /// <summary>Kod błędu MCI z ostatniej nieudanej operacji (0 = brak błędu).</summary>
    public int LastError { get; private set; }

    [DllImport("winmm.dll", CharSet = CharSet.Unicode)]
    private static extern bool mciGetErrorString(int errorCode, StringBuilder buffer, int bufferLength);

    public string LastErrorText
    {
        get
        {
            if (LastError == 0)
                return "";
            var buffer = new StringBuilder(256);
            return mciGetErrorString(LastError, buffer, buffer.Capacity) ? buffer.ToString() : $"MCI error {LastError}";
        }
    }

    /// <summary>Kod MCI „brak odpowiedniego urządzenia wyjściowego audio”.</summary>
    public const int ErrorNoWaveDevice = 326;

    public bool IsOpen => _opened;

    public bool Open(string wavPath)
    {
        Close();
        LastError = 0;
        var result = mciSendString($"open \"{wavPath}\" type waveaudio alias {Alias}", null, 0, IntPtr.Zero);
        if (result != 0)
        {
            LastError = result;
            return false;
        }
        _opened = true;
        Send($"set {Alias} time format milliseconds");
        return true;
    }

    public int GetLengthMs() => (int)QueryNumber($"status {Alias} length");

    public int GetPositionMs() => (int)QueryNumber($"status {Alias} position");

    /// <summary>Odtwarza od podanej pozycji (w milisekundach).</summary>
    public bool PlayFrom(int milliseconds) => Send($"play {Alias} from {Math.Max(0, milliseconds)}") == 0;

    public bool Pause() => Send($"pause {Alias}") == 0;

    public void Close()
    {
        if (!_opened)
            return;
        Send($"stop {Alias}");
        Send($"close {Alias}");
        _opened = false;
    }

    public void Dispose() => Close();

    private static int Send(string command) => mciSendString(command, null, 0, IntPtr.Zero);

    private static long QueryNumber(string command)
    {
        var buffer = new StringBuilder(64);
        var result = mciSendString(command, buffer, buffer.Capacity, IntPtr.Zero);
        if (result != 0)
            return 0;
        return long.TryParse(buffer.ToString().Trim(), out var value) ? value : 0;
    }
}
