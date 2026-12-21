# Informacje o zewnętrznych komponentach

MusicDownloader korzysta z następujących narzędzi open source (umieszczonych w katalogu `tools/`):

| Narzędzie | Wersja | Licencja | Źródło |
|-----------|--------|----------|--------|
| **yt-dlp** | 2026.12.12 | Unlicense (public domain) | https://github.com/yt-dlp/yt-dlp |
| **FFmpeg / ffprobe** | 9.1 „essentials” (gyan.dev) | GPL v3 (build zawiera komponenty GPL, m.in. x264/x265) | https://ffmpeg.org · https://www.gyan.dev/ffmpeg/builds/ |
| **.NET 10 / WPF** | 10.0 | MIT | https://dotnet.microsoft.com |

## Uwagi

- **yt-dlp** pobiera treści z serwisów internetowych. Użytkownik jest odpowiedzialny za przestrzeganie regulaminów serwisów
  oraz prawa autorskiego (pobieranie wyłącznie treści, do których ma prawo).
- **FFmpeg** jest rozpowszechniany na licencji GPL v3 — pełny tekst licencji znajduje się na stronie projektu FFmpeg.
  Kod źródłowy buildów FFmpeg jest dostępny pod adresem https://github.com/GyanD/codexffmpeg oraz https://ffmpeg.org/download.html.
- Aplikacja może również pobrać najnowsze wersje tych narzędzi samodzielnie (przycisk „Zaktualizuj yt-dlp” / „Zainstaluj
  narzędzia” w Ustawieniach) z oficjalnych źródeł: GitHub Releases (yt-dlp) i gyan.dev (FFmpeg).
- MusicDownloader nie jest powiązany z 4K Download / InterPromo GMBH ani przez nich wspierany. Nazwy „4K YouTube to MP3”
  i „4K Video Downloader” należą do ich właścicieli.
