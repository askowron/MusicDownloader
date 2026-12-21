using MusicDownloader.App.Mvvm;
using MusicDownloader.Core.Models;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

public sealed record FormatOption(AudioFormat Value, string Label);
public sealed record BitrateOption(int Value, string Label);

/// <summary>Wspólne opcje audio (format, przepływność, folder) używane w widoku Pobieranie i Konwertuj.</summary>
public sealed class AudioOptionsViewModel : ObservableObject
{
    private readonly AppSettings _settings;
    private FormatOption _selectedFormat;
    private BitrateOption _selectedBitrate;
    private List<BitrateOption> _bitrates = new();

    public IReadOnlyList<FormatOption> Formats { get; }

    public AudioOptionsViewModel(AppSettings settings)
    {
        _settings = settings;
        Formats = AudioFormatInfo.All
            .Select(f => new FormatOption(f, f.IsLossless() ? $"{f.DisplayName()}  •  bezstratny" : f.DisplayName()))
            .ToList();
        _selectedFormat = Formats.FirstOrDefault(f => f.Value == _settings.DefaultFormat) ?? Formats[0];
        _selectedBitrate = new BitrateOption(_settings.DefaultBitrate, "");
        RebuildBitrates();

        _settings.PropertyChanged += (_, e) =>
        {
            switch (e.PropertyName)
            {
                case nameof(AppSettings.DefaultFormat):
                {
                    var opt = Formats.FirstOrDefault(f => f.Value == _settings.DefaultFormat);
                    if (opt is not null && !ReferenceEquals(opt, _selectedFormat))
                    {
                        _selectedFormat = opt;
                        OnPropertyChanged(nameof(SelectedFormat));
                        RebuildBitrates();
                    }
                    break;
                }
                case nameof(AppSettings.DefaultBitrate):
                {
                    var opt = _bitrates.FirstOrDefault(b => b.Value == _settings.DefaultBitrate);
                    if (opt is not null && !ReferenceEquals(opt, _selectedBitrate))
                    {
                        _selectedBitrate = opt;
                        OnPropertyChanged(nameof(SelectedBitrate));
                    }
                    OnPropertyChanged(nameof(QualityHint));
                    break;
                }
                case nameof(AppSettings.OutputFolder):
                    OnPropertyChanged(nameof(OutputFolder));
                    break;
            }
        };
    }

    public FormatOption SelectedFormat
    {
        get => _selectedFormat;
        set
        {
            if (value is null || ReferenceEquals(value, _selectedFormat))
                return;
            _selectedFormat = value;
            OnPropertyChanged();
            if (_settings.DefaultFormat != value.Value)
                _settings.DefaultFormat = value.Value;
        }
    }

    public IReadOnlyList<BitrateOption> Bitrates => _bitrates;

    public BitrateOption SelectedBitrate
    {
        get => _selectedBitrate;
        set
        {
            if (value is null || ReferenceEquals(value, _selectedBitrate))
                return;
            if (_selectedFormat.Value.IsLossless())
                return;
            _selectedBitrate = value;
            OnPropertyChanged();
            if (value.Value > 0 && _settings.DefaultBitrate != value.Value)
                _settings.DefaultBitrate = value.Value;
            OnPropertyChanged(nameof(QualityHint));
        }
    }

    public bool IsLossless => _selectedFormat.Value.IsLossless();
    public bool IsBitrateEnabled => !IsLossless;
    public string OutputFolder => _settings.OutputFolder;

    public string QualityHint => IsLossless
        ? "Format bezstratny — przepływność nie ma zastosowania."
        : $"Jakość {_settings.DefaultBitrate} kbps. W klonie 320 kbps i audio HQ są w pełni darmowe.";

    private void RebuildBitrates()
    {
        if (_selectedFormat.Value.IsLossless())
        {
            _bitrates = new List<BitrateOption> { new(0, "Bezstratna (jakość źródła)") };
            _selectedBitrate = _bitrates[0];
        }
        else
        {
            _bitrates = AudioFormatInfo.LossyBitrates
                .Select(b => new BitrateOption(b, b == 320 ? "320 kbps  •  maksymalna" : $"{b} kbps"))
                .ToList();
            _selectedBitrate = _bitrates.FirstOrDefault(b => b.Value == _settings.DefaultBitrate) ?? _bitrates[^1];
        }
        OnPropertyChanged(nameof(Bitrates));
        OnPropertyChanged(nameof(SelectedBitrate));
        OnPropertyChanged(nameof(IsLossless));
        OnPropertyChanged(nameof(IsBitrateEnabled));
        OnPropertyChanged(nameof(QualityHint));
    }
}
