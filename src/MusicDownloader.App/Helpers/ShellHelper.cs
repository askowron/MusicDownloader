using System.Diagnostics;
using System.IO;

namespace MusicDownloader.App.Helpers;

/// <summary>Otwieranie plików i folderów w Eksploratorze Windows.</summary>
public static class ShellHelper
{
    public static void OpenFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            return;
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }
        catch
        {
            // ignore
        }
    }

    public static void OpenFolder(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder))
            return;
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
        }
        catch
        {
            // ignore
        }
    }

    /// <summary>Otwiera folder i zaznacza w nim plik (jeśli istnieje).</summary>
    public static void RevealFile(string? filePath, string? fallbackFolder = null)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(filePath) && File.Exists(filePath))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"") { UseShellExecute = true });
                return;
            }
        }
        catch
        {
            // ignore
        }
        OpenFolder(string.IsNullOrWhiteSpace(filePath) ? fallbackFolder : Path.GetDirectoryName(filePath));
    }
}
