using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using MusicDownloader.App.ViewModels;

namespace MusicDownloader.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        // Dopasuj rozmiar okna do obszaru roboczego ekranu (również przy skalowaniu 125%/150%).
        var workArea = SystemParameters.WorkArea;
        Width = Math.Min(1360, Math.Max(MinWidth, workArea.Width - 32));
        Height = Math.Min(860, Math.Max(MinHeight, workArea.Height - 32));
        WindowStartupLocation = WindowStartupLocation.CenterScreen;

        SourceInitialized += OnSourceInitialized;
        Activated += OnActivated;
        Closing += OnClosing;
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            var dark = 1;
            _ = DwmSetWindowAttribute(hwnd, 20, ref dark, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
            var corner = 2;
            _ = DwmSetWindowAttribute(hwnd, 33, ref corner, sizeof(int)); // DWMWA_WINDOW_CORNER_PREFERENCE = round
        }
        catch
        {
            // Starsze wersje Windows nie znają tych atrybutów — zostaje standardowy pasek tytułu.
        }
    }

    private void OnActivated(object? sender, EventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.HandleWindowActivated();
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (DataContext is MainViewModel vm)
            vm.Shutdown();
    }
}
