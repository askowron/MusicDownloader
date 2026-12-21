using System.Windows;
using MusicDownloader.App.ViewModels;
using MusicDownloader.Core;

namespace MusicDownloader.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        try
        {
            AppPaths.EnsureDirectories();
        }
        catch
        {
            // Katalogi zostaną utworzone przy pierwszym zapisie.
        }

        DispatcherUnhandledException += (_, args) =>
        {
            MessageBox.Show("Wystąpił nieoczekiwany błąd:\n\n" + args.Exception.Message,
                "MusicDownloader", MessageBoxButton.OK, MessageBoxImage.Error);
            args.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
                System.Diagnostics.Debug.WriteLine(ex);
        };
        TaskScheduler.UnobservedTaskException += (_, args) => args.SetObserved();

        var viewModel = new MainViewModel();
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;
        window.Show();
        _ = viewModel.InitializeAsync();

        // Opcjonalny start na wybranej stronie: MusicDownloader.exe --settings | --convert | --history
        var args = e.Args ?? [];
        if (args.Any(a => a.Equals("--settings", StringComparison.OrdinalIgnoreCase)))
            viewModel.IsSettingsSelected = true;
        else if (args.Any(a => a.Equals("--convert", StringComparison.OrdinalIgnoreCase)))
            viewModel.IsConvertSelected = true;
        else if (args.Any(a => a.Equals("--history", StringComparison.OrdinalIgnoreCase)))
            viewModel.IsHistorySelected = true;
    }
}
