using System.Text.RegularExpressions;

namespace MusicDownloader.Core.Services;

/// <summary>Wykrywanie i wyodrębnianie adresów URL z tekstu (schowka, pola adresu).</summary>
public static partial class LinkDetector
{
    private const string TrailingPunctuation = ").,;:!?]}'\"»”>…";

    [GeneratedRegex(@"https?://[^\s<>""'`]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex HttpUrlRegex();

    [GeneratedRegex(@"(?<![\w@/.])(?:www\.)[^\s<>""'`]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WwwUrlRegex();

    /// <summary>Zwraca unikalne adresy URL w kolejności wystąpienia.</summary>
    public static List<string> ExtractUrls(string? text)
    {
        var result = new List<string>();
        if (string.IsNullOrWhiteSpace(text))
            return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (Match match in HttpUrlRegex().Matches(text))
        {
            var url = Trim(match.Value);
            if (url.Length > 0 && seen.Add(url))
                result.Add(url);
        }
        foreach (Match match in WwwUrlRegex().Matches(text))
        {
            var url = Trim("https://" + match.Value);
            if (url.Length > 0 && seen.Add(url))
                result.Add(url);
        }
        return result;
    }

    public static bool LooksLikeUrl(string? text) => ExtractUrls(text).Count > 0;

    private static string Trim(string value)
    {
        var url = value.Trim().TrimEnd(TrailingPunctuation.ToCharArray());
        // Usuń niedomknięte nawiasy na końcu (np. link w nawiasie w opisie).
        while (url.EndsWith(')') && url.Count(c => c == ')') > url.Count(c => c == '('))
            url = url[..^1];
        return url;
    }

    /// <summary>Czy adres wskazuje jednocześnie na film (v=) i listę (list=) — przypadek niejednoznaczny.</summary>
    public static bool IsAmbiguousPlaylistUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;
        var q = url.IndexOf('?');
        if (q < 0)
            return false;
        var query = url[(q + 1)..];
        var hash = query.IndexOf('#');
        if (hash >= 0)
            query = query[..hash];
        bool hasVideo = false, hasList = false;
        foreach (var part in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0)
                continue;
            var key = part[..eq];
            var value = part[(eq + 1)..];
            if (key.Equals("v", StringComparison.OrdinalIgnoreCase) && value.Length > 0)
                hasVideo = true;
            if (key.Equals("list", StringComparison.OrdinalIgnoreCase) && value.Length > 0)
                hasList = true;
        }
        return hasVideo && hasList;
    }
}
