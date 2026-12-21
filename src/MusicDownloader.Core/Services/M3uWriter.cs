using System.Text;

namespace MusicDownloader.Core.Services;

/// <summary>Generowanie plików playlist .m3u dla pobranych playlist, kanałów i wyników wyszukiwania.</summary>
public static class M3uWriter
{
    public static void Write(string m3uPath, string playlistTitle, IEnumerable<(string FilePath, string Title, double DurationSeconds)> entries)
    {
        var sb = new StringBuilder();
        sb.AppendLine("#EXTM3U");
        if (!string.IsNullOrWhiteSpace(playlistTitle))
            sb.AppendLine("#PLAYLIST:" + playlistTitle.Replace('\r', ' ').Replace('\n', ' '));

        var dir = Path.GetDirectoryName(m3uPath) ?? "";
        foreach (var e in entries)
        {
            var relative = string.IsNullOrEmpty(dir) ? e.FilePath : Path.GetRelativePath(dir, e.FilePath);
            sb.AppendLine($"#EXTINF:{(int)Math.Round(Math.Max(0, e.DurationSeconds))},{SingleLine(e.Title)}");
            sb.AppendLine(relative.Replace('\\', '/'));
        }

        var full = Path.GetFullPath(m3uPath);
        var parent = Path.GetDirectoryName(full);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);
        File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false));
    }

    /// <summary>
    /// Dopisuje nowe wpisy do istniejącego pliku .m3u (bez duplikowania ścieżek) — dzięki temu
    /// pobranie kolejnej partii tej samej playlisty nie kasuje poprzednich pozycji.
    /// </summary>
    public static void MergeWrite(string m3uPath, string playlistTitle, IEnumerable<(string FilePath, string Title, double DurationSeconds)> entries)
    {
        var existingPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var lines = new List<string>();
        if (File.Exists(m3uPath))
        {
            try
            {
                lines.AddRange(File.ReadAllLines(m3uPath, Encoding.UTF8));
                foreach (var line in lines)
                {
                    var t = line.Trim();
                    if (t.Length > 0 && !t.StartsWith('#'))
                        existingPaths.Add(t);
                }
            }
            catch
            {
                lines.Clear();
            }
        }

        var dir = Path.GetDirectoryName(Path.GetFullPath(m3uPath)) ?? "";
        var sb = new StringBuilder();
        if (lines.Count == 0)
        {
            sb.AppendLine("#EXTM3U");
            if (!string.IsNullOrWhiteSpace(playlistTitle))
                sb.AppendLine("#PLAYLIST:" + SingleLine(playlistTitle));
        }
        else
        {
            foreach (var line in lines)
                sb.AppendLine(line);
        }

        var added = 0;
        foreach (var e in entries)
        {
            if (string.IsNullOrWhiteSpace(e.FilePath))
                continue;
            var relative = (string.IsNullOrEmpty(dir) ? e.FilePath : Path.GetRelativePath(dir, e.FilePath)).Replace('\\', '/');
            if (!existingPaths.Add(relative))
                continue;
            sb.AppendLine($"#EXTINF:{(int)Math.Round(Math.Max(0, e.DurationSeconds))},{SingleLine(e.Title)}");
            sb.AppendLine(relative);
            added++;
        }

        if (lines.Count == 0 || added > 0)
        {
            var full = Path.GetFullPath(m3uPath);
            var parent = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(parent))
                Directory.CreateDirectory(parent);
            File.WriteAllText(full, sb.ToString(), new UTF8Encoding(false));
        }
    }

    private static string SingleLine(string? text)
        => (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
}
