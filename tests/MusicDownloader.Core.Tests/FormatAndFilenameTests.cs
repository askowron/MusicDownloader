using MusicDownloader.Core.Models;
using MusicDownloader.Core.Services;

namespace MusicDownloader.Core.Tests;

public class AudioFormatTests
{
    [Theory]
    [InlineData(AudioFormat.Mp3, "mp3", ".mp3", false)]
    [InlineData(AudioFormat.M4a, "m4a", ".m4a", false)]
    [InlineData(AudioFormat.Aac, "aac", ".aac", false)]
    [InlineData(AudioFormat.Ogg, "vorbis", ".ogg", false)]
    [InlineData(AudioFormat.Opus, "opus", ".opus", false)]
    [InlineData(AudioFormat.Flac, "flac", ".flac", true)]
    [InlineData(AudioFormat.Wav, "wav", ".wav", true)]
    public void Format_mapping_is_consistent(AudioFormat format, string ytDlpName, string extension, bool lossless)
    {
        Assert.Equal(ytDlpName, format.ToYtDlpName());
        Assert.Equal(extension, format.Extension());
        Assert.Equal(lossless, format.IsLossless());
        Assert.Equal(format, AudioFormatInfo.Parse(extension));
        Assert.Equal(format, AudioFormatInfo.Parse(ytDlpName));
    }

    [Fact]
    public void Lossy_bitrates_include_free_320_and_256()
    {
        Assert.Contains(320, AudioFormatInfo.LossyBitrates);
        Assert.Contains(256, AudioFormatInfo.LossyBitrates);
        Assert.Contains(192, AudioFormatInfo.LossyBitrates);
        Assert.Contains(128, AudioFormatInfo.LossyBitrates);
    }

    [Theory]
    [InlineData(0, 320)]
    [InlineData(-5, 320)]
    [InlineData(128, 128)]
    [InlineData(300, 320)]
    [InlineData(250, 256)]
    [InlineData(100, 96)]
    public void Bitrate_is_normalized_to_supported_value(int input, int expected)
        => Assert.Equal(expected, AudioFormatInfo.NormalizeBitrate(input));

    [Fact]
    public void Quality_label_uses_lossless_name_for_flac_and_wav()
    {
        Assert.Equal("Bezstratna", AudioFormatInfo.QualityLabel(AudioFormat.Flac, 320));
        Assert.Equal("Bezstratna", AudioFormatInfo.QualityLabel(AudioFormat.Wav, 0));
        Assert.Equal("320 kbps", AudioFormatInfo.QualityLabel(AudioFormat.Mp3, 320));
    }

    [Fact]
    public void Parse_handles_unknown_values_with_default()
    {
        Assert.Equal(AudioFormat.Mp3, AudioFormatInfo.Parse(null));
        Assert.Equal(AudioFormat.Mp3, AudioFormatInfo.Parse(""));
        Assert.Equal(AudioFormat.Mp3, AudioFormatInfo.Parse("nieznany"));
        Assert.Equal(AudioFormat.Ogg, AudioFormatInfo.Parse(".OGG"));
    }
}

public class FilenameSanitizerTests
{
    [Fact]
    public void Replaces_invalid_characters()
    {
        var result = FilenameSanitizer.Sanitize("a<b>c:d\"e/f\\g|h?i*j");
        foreach (var ch in "<>:\"/\\|?*")
            Assert.DoesNotContain(ch, result);
        Assert.Equal("a_b_c_d_e_f_g_h_i_j", result);
    }

    [Fact]
    public void Empty_or_whitespace_becomes_audio()
    {
        Assert.Equal("audio", FilenameSanitizer.Sanitize(null));
        Assert.Equal("audio", FilenameSanitizer.Sanitize("   "));
        Assert.Equal("audio", FilenameSanitizer.Sanitize("..."));
    }

    [Theory]
    [InlineData("CON", "_CON")]
    [InlineData("nul", "_nul")]
    [InlineData("COM1", "_COM1")]
    [InlineData("LPT9.txt", "_LPT9.txt")]
    public void Reserved_names_are_prefixed(string input, string expected)
        => Assert.Equal(expected, FilenameSanitizer.Sanitize(input));

    [Fact]
    public void Trims_trailing_dots_and_spaces_and_limits_length()
    {
        Assert.Equal("Tytuł", FilenameSanitizer.Sanitize("  Tytuł...  "));
        var longName = new string('x', 300);
        Assert.Equal(150, FilenameSanitizer.Sanitize(longName, 150).Length);
        Assert.Equal(20, FilenameSanitizer.Sanitize(longName, 20).Length);
    }

    [Fact]
    public void Keeps_polish_characters()
        => Assert.Equal("Zażółć gęślą jaźń", FilenameSanitizer.Sanitize("Zażółć gęślą jaźń"));

    [Fact]
    public void EnsureUniquePath_adds_counter_when_file_exists()
    {
        var dir = Path.Combine(Path.GetTempPath(), "musicdownloader-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var path = Path.Combine(dir, "utwór.mp3");
            Assert.Equal(path, FilenameSanitizer.EnsureUniquePath(path));
            File.WriteAllText(path, "x");
            var second = FilenameSanitizer.EnsureUniquePath(path);
            Assert.Equal(Path.Combine(dir, "utwór (1).mp3"), second);
            File.WriteAllText(second, "x");
            Assert.Equal(Path.Combine(dir, "utwór (2).mp3"), FilenameSanitizer.EnsureUniquePath(path));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void UniqueDirectory_returns_fresh_name_when_directory_exists()
    {
        var dir = Path.Combine(Path.GetTempPath(), "musicdownloader-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var first = FilenameSanitizer.UniqueDirectory(dir, "Moja playlista");
            Assert.Equal(Path.Combine(dir, "Moja playlista"), first);
            Directory.CreateDirectory(first);
            Assert.Equal(Path.Combine(dir, "Moja playlista (1)"), FilenameSanitizer.UniqueDirectory(dir, "Moja playlista"));
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
