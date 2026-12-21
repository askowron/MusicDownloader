using System.Text;

namespace MusicDownloader.Core.Services;

/// <summary>Bezpieczne nazwy plików i katalogów w systemie Windows.</summary>
public static class FilenameSanitizer
{
    private static readonly char[] InvalidChars = ['<', '>', ':', '"', '/', '\\', '|', '?', '*'];

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
    };

    public static string Sanitize(string? name, int maxLength = 150)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "audio";
        if (maxLength < 1)
            maxLength = 1;

        var sb = new StringBuilder(name.Length);
        foreach (var ch in name.Trim())
        {
            if (ch < 32 || Array.IndexOf(InvalidChars, ch) >= 0)
                sb.Append('_');
            else
                sb.Append(ch);
        }

        var result = sb.ToString();
        while (result.Contains("__", StringComparison.Ordinal))
            result = result.Replace("__", "_", StringComparison.Ordinal);
        result = result.Trim().TrimEnd('.', ' ');

        if (result.Length > maxLength)
            result = result[..maxLength].TrimEnd('.', ' ');

        if (result.Length == 0 || result.Trim('_', '.', ' ').Length == 0)
            return "audio";

        var stem = result.Split('.')[0].Trim();
        if (ReservedNames.Contains(stem))
            result = "_" + result;

        return result;
    }

    /// <summary>Zwraca ścieżkę, która nie istnieje — w razie potrzeby dodaje „ (1)”, „ (2)”…</summary>
    public static string EnsureUniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path))
            return path;

        var dir = Path.GetDirectoryName(path) ?? "";
        var stem = Path.GetFileNameWithoutExtension(path);
        var ext = Path.GetExtension(path);
        for (var i = 1; i < 10_000; i++)
        {
            var candidate = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
                return candidate;
        }
        return Path.Combine(dir, $"{stem} ({Guid.NewGuid():N}){ext}");
    }

    /// <summary>Buduje unikalną nazwę katalogu w folderze nadrzędnym (bez tworzenia go).</summary>
    public static string UniqueDirectory(string parent, string name)
    {
        var sanitized = Sanitize(name, 100);
        var candidate = Path.Combine(parent, sanitized);
        if (!Directory.Exists(candidate) && !File.Exists(candidate))
            return candidate;
        for (var i = 1; i < 10_000; i++)
        {
            candidate = Path.Combine(parent, $"{sanitized} ({i})");
            if (!Directory.Exists(candidate) && !File.Exists(candidate))
                return candidate;
        }
        return Path.Combine(parent, $"{sanitized} ({Guid.NewGuid():N})");
    }
}
