using System.Collections.ObjectModel;
using System.Windows;
using MusicDownloader.App.Helpers;
using MusicDownloader.App.Mvvm;
using MusicDownloader.Core.Models;

using ObservableObject = MusicDownloader.App.Mvvm.ObservableObject;

namespace MusicDownloader.App.ViewModels;

/// <summary>Widok „Historia” — lista pobrań i konwersji z możliwością otwierania plików.</summary>
public sealed class HistoryViewModel : ObservableObject
{
    private readonly MainViewModel _main;

    public HistoryViewModel(MainViewModel main)
    {
        _main = main;
        OpenFileCommand = new RelayCommand(p => { if (p is HistoryEntry e) ShellHelper.OpenFile(e.FilePath); });
        OpenFolderCommand = new RelayCommand(p =>
        {
            if (p is HistoryEntry e)
                ShellHelper.RevealFile(e.FilePath, _main.Settings.OutputFolder);
        });
        RemoveCommand = new RelayCommand(p => { if (p is HistoryEntry e) _main.History.Remove(e.Id); });
        ClearCommand = new RelayCommand(ClearHistory, () => Entries.Count > 0);
        RefreshCommand = new RelayCommand(Refresh);
    }

    public ObservableCollection<HistoryEntry> Entries { get; } = new();

    public RelayCommand OpenFileCommand { get; }
    public RelayCommand OpenFolderCommand { get; }
    public RelayCommand RemoveCommand { get; }
    public RelayCommand ClearCommand { get; }
    public RelayCommand RefreshCommand { get; }

    public bool HasEntries => Entries.Count > 0;
    public string CountText => Entries.Count == 0 ? "" : $"{Entries.Count} wpisów";

    public void Refresh()
    {
        var snapshot = _main.History.GetAll();
        Entries.Clear();
        foreach (var entry in snapshot)
            Entries.Add(entry);
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(CountText));
    }

    private void ClearHistory()
    {
        if (Entries.Count == 0)
            return;
        var answer = MessageBox.Show("Usunąć całą historię pobrań i konwersji?\nPliki na dysku pozostaną nietknięte.",
            "MusicDownloader — historia", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
            _main.History.Clear();
    }
}
