namespace MusicDownloader.Core.Services;

/// <summary>Tłumaczenie najczęstszych komunikatów błędów yt-dlp/ffmpeg na zrozumiały polski.</summary>
public static class ErrorTranslator
{
    public static string ToPolish(string? message)
    {
        if (string.IsNullOrWhiteSpace(message))
            return "Nieznany błąd";

        var msg = message.Trim();
        if (msg.Length > 600)
            msg = msg[..600] + "…";

        if (Contains(msg, "Unsupported URL"))
            return "Nieobsługiwany adres URL — sprawdź link lub zaktualizuj yt-dlp.";
        if (Contains(msg, "is not a valid URL"))
            return "To nie jest prawidłowy adres URL.";
        if (Contains(msg, "Private video") || Contains(msg, "This video is private"))
            return "Film jest prywatny — dodaj cookies w Ustawieniach.";
        if (Contains(msg, "Video unavailable") || Contains(msg, "This video is unavailable") || Contains(msg, "This video has been removed"))
            return "Film jest niedostępny.";
        if (Contains(msg, "members-only") || Contains(msg, "Join this channel"))
            return "Film jest dostępny tylko dla członków kanału.";
        if (Contains(msg, "Sign in to confirm") || Contains(msg, "Please sign in") || Contains(msg, "login required") || Contains(msg, "cookies"))
            return "Serwis wymaga zalogowania — skonfiguruj cookies w Ustawieniach.";
        if (Contains(msg, "age-restricted") || Contains(msg, "confirm your age"))
            return "Film z ograniczeniem wieku — skonfiguruj cookies w Ustawieniach.";
        if (Contains(msg, "Requested format is not available"))
            return "Żądany format audio nie jest dostępny dla tego utworu.";
        if (Contains(msg, "HTTP Error 403") || Contains(msg, "403: Forbidden"))
            return "Serwer odrzucił żądanie (HTTP 403) — spróbuj ponownie lub zmień adres IP.";
        if (Contains(msg, "HTTP Error 404") || Contains(msg, "404: Not Found"))
            return "Nie znaleziono zasobu (HTTP 404).";
        if (Contains(msg, "HTTP Error 429") || Contains(msg, "Too Many Requests"))
            return "Zbyt wiele żądań (HTTP 429) — odczekaj chwilę i spróbuj ponownie.";
        if (Contains(msg, "Unable to download webpage") || Contains(msg, "Failed to resolve") || Contains(msg, "getaddrinfo failed")
            || Contains(msg, "NameResolutionError") || Contains(msg, "Temporary failure in name resolution") || Contains(msg, "nodename nor servname"))
            return "Brak połączenia z internetem lub serwer jest nieosiągalny.";
        if (Contains(msg, "timed out") || Contains(msg, "Timeout"))
            return "Przekroczono czas połączenia — spróbuj ponownie.";
        if (Contains(msg, "Unable to extract") || Contains(msg, "Failed to parse"))
            return "Nie udało się odczytać danych utworu — zaktualizuj yt-dlp w Ustawieniach.";
        if (Contains(msg, "ffmpeg") && (Contains(msg, "not found") || Contains(msg, "not installed") || Contains(msg, "not found in PATH")))
            return "Nie znaleziono ffmpeg — pobierz narzędzia w Ustawieniach.";
        if (Contains(msg, "No space left") || Contains(msg, "disk full"))
            return "Brak miejsca na dysku.";
        if (Contains(msg, "Permission denied") || Contains(msg, "Access is denied") || Contains(msg, "Brak dostępu"))
            return "Brak uprawnień do zapisu w folderze docelowym.";
        if (Contains(msg, "The system cannot find the file") || Contains(msg, "No such file"))
            return "Nie znaleziono pliku.";
        return msg;
    }

    private static bool Contains(string haystack, string needle)
        => haystack.Contains(needle, StringComparison.OrdinalIgnoreCase);
}
