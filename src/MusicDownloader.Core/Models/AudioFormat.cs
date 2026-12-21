namespace MusicDownloader.Core.Models;

/// <summary>Formaty wyjściowe audio obsługiwane przez klon (jak w 4K YouTube to MP3 + Opus).</summary>
public enum AudioFormat
{
    Mp3,
    M4a,
    Aac,
    Ogg,
    Opus,
    Flac,
    Wav,
}

public static class AudioFormatInfo
{
    /// <summary>Kolejność prezentacji w UI.</summary>
    public static IReadOnlyList<AudioFormat> All { get; } =
    [
        AudioFormat.Mp3,
        AudioFormat.M4a,
        AudioFormat.Aac,
        AudioFormat.Ogg,
        AudioFormat.Opus,
        AudioFormat.Flac,
        AudioFormat.Wav,
    ];

    /// <summary>Dostępne przepływności dla formatów stratnych (kbps). 320 kbps i 256 kbps są w klonie darmowe.</summary>
    public static IReadOnlyList<int> LossyBitrates { get; } = [64, 96, 128, 160, 192, 256, 320];

    public static string DisplayName(this AudioFormat format) => format switch
    {
        AudioFormat.Mp3 => "MP3",
        AudioFormat.M4a => "M4A",
        AudioFormat.Aac => "AAC",
        AudioFormat.Ogg => "OGG",
        AudioFormat.Opus => "OPUS",
        AudioFormat.Flac => "FLAC",
        AudioFormat.Wav => "WAV",
        _ => format.ToString().ToUpperInvariant(),
    };

    public static string Extension(this AudioFormat format) => format switch
    {
        AudioFormat.Mp3 => ".mp3",
        AudioFormat.M4a => ".m4a",
        AudioFormat.Aac => ".aac",
        AudioFormat.Ogg => ".ogg",
        AudioFormat.Opus => ".opus",
        AudioFormat.Flac => ".flac",
        AudioFormat.Wav => ".wav",
        _ => "." + format.ToString().ToLowerInvariant(),
    };

    public static bool IsLossless(this AudioFormat format)
        => format is AudioFormat.Flac or AudioFormat.Wav;

    /// <summary>Nazwa formatu dla yt-dlp (--audio-format).</summary>
    public static string ToYtDlpName(this AudioFormat format) => format switch
    {
        AudioFormat.Mp3 => "mp3",
        AudioFormat.M4a => "m4a",
        AudioFormat.Aac => "aac",
        AudioFormat.Ogg => "vorbis",
        AudioFormat.Opus => "opus",
        AudioFormat.Flac => "flac",
        AudioFormat.Wav => "wav",
        _ => "mp3",
    };

    public static AudioFormat Parse(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return AudioFormat.Mp3;
        return value.Trim().TrimStart('.').ToLowerInvariant() switch
        {
            "mp3" => AudioFormat.Mp3,
            "m4a" => AudioFormat.M4a,
            "aac" => AudioFormat.Aac,
            "ogg" or "vorbis" => AudioFormat.Ogg,
            "opus" => AudioFormat.Opus,
            "flac" => AudioFormat.Flac,
            "wav" or "wave" => AudioFormat.Wav,
            _ => Enum.TryParse<AudioFormat>(value, true, out var f) ? f : AudioFormat.Mp3,
        };
    }

    /// <summary>Najbliższa obsługiwana przepływność (dla formatów stratnych).</summary>
    public static int NormalizeBitrate(int bitrate)
    {
        if (bitrate <= 0)
            return 320;
        var best = LossyBitrates[0];
        foreach (var b in LossyBitrates)
        {
            if (Math.Abs(b - bitrate) < Math.Abs(best - bitrate))
                best = b;
        }
        return best;
    }

    public static string QualityLabel(AudioFormat format, int bitrate)
        => format.IsLossless() ? "Bezstratna" : $"{NormalizeBitrate(bitrate)} kbps";
}
