# MusicDownloader

**Program do pobierania i konwertowania audio dla .NET 10 (C# / WPF) — wszystkie funkcje odblokowane, bez limitów i bez opłat.**

Aplikacja desktopowa dla Windows do pobierania audio z YouTube i ponad 1000 innych serwisów (przez `yt-dlp`)
oraz konwertowania lokalnych plików audio/wideo (przez `ffmpeg`). Interfejs w języku polskim, ciemny motyw,
wbudowany odtwarzacz podglądu, historia pobrań i CLI.

> Wersja: **1.0.7** · Platforma: Windows 10/11 x64 · .NET 10 (`net10.0-windows`) · WPF

---

## Funkcje

### Pobieranie
- **Filmy, playlisty, kanały, wyniki wyszukiwania** — playlisty i kanały **bez limitu liczby pozycji** (w oryginale limit premium).
- **Formaty wyjściowe:** MP3, M4A, AAC, OGG (Vorbis), OPUS, FLAC, WAV.
- **Przepływności:** 64, 96, 128, 160, 192, 256, **320 kbps** — wszystkie darmowe (320 kbps to w oryginale funkcja premium).
- **Audio HQ** — pobieranie najlepszego dostępnego strumienia (z cookies YouTube Premium: 256 kbps AAC).
- **Równoległe pobieranie** 1–16 plików jednocześnie (funkcja premium w oryginale).
- **Wysoka intensywność** — więcej równoległych fragmentów pobierania.
- **Panel playlisty** z zaznaczaniem pozycji: „Zaznacz wszystkie”, „Odznacz wszystkie”, „Pobierz zaznaczone (N)”, „Pobierz wszystkie (N)”.
- **Okładka i metadane** — osadzanie miniatury oraz tagów (tytuł, wykonawca, album, data).
- **Playlisty `.m3u8`** — automatycznie generowane (i scala­ne przy kolejnych partiach) dla pobranych playlist.
- **Numeracja plików** w playlistach (`01 - Tytuł.mp3`), podkatalogi dla playlist/kanałów, pomijanie duplikatów (archiwum).
- **Treści prywatne / wiek-restricted** — przez cookies z przeglądarki (Chrome, Edge, Firefox, Brave, Opera, Vivaldi) lub plik `cookies.txt` — bez licencji premium.
- **Proxy** (host, port) i automatyczne wklejanie linku ze schowka.
- Kolejka z paskiem postępu, prędkością, ETA, etapem „Przetwarzanie audio…”, anulowaniem, ponawianiem i usuwaniem.
- Powiadomienia (toast) o dodaniu do kolejki, zakończeniu, błędach i ukończeniu playlisty.

### Konwertuj (pliki lokalne)
- Drag & drop lub wybór plików (MP3, WAV, FLAC, M4A, AAC, OGG, OPUS, WMA, MP4, MKV, WEBM, MOV, AVI i inne).
- Konwersja do dowolnego z 7 formatów z wybraną przepływnością; nie nadpisuje istniejących plików (dodaje ` (1)`, ` (2)`…).

### Historia
- Wszystkie pobrania i konwersje z datą, formatem, ścieżką, statusem; otwieranie pliku/folderu, usuwanie wpisów, czyszczenie historii.
- Zapis w `%AppData%\MusicDownloader\history.json` (do 1000 wpisów).

### Odtwarzacz
- Pasek odtwarzacza na dole okna: play/pause, stop, suwak postępu, głośność; przycisk ▶ na karcie gotowego zadania.

### Ustawienia
- Folder docelowy, domyślny format i przepływność, okładka, metadane.
- Playlisty: tryb obsługi linków (zawsze playlista / pytaj / tylko pojedynczy), podkatalogi, numeracja, `.m3u8`, duplikaty.
- Wydajność: liczba równoczesnych pobrań (1–16), wysoka intensywność.
- Sieć: proxy, cookies z przeglądarki, plik cookies.
- Narzędzia: status i ścieżki `yt-dlp`, `ffmpeg`, `ffprobe`; instalacja/naprawa, aktualizacja `yt-dlp`, otwieranie katalogów.
- Automatyczny zapis ustawień w `%AppData%\MusicDownloader\settings.json`; przywracanie wartości domyślnych.

### Wbudowane narzędzia
- `tools/yt-dlp.exe` (2026.12.12) i `tools/ffmpeg.exe` + `tools/ffprobe.exe` (FFmpeg 9.1 essentials) są dołączone do publikacji.
- Gdyby ich brakowało, aplikacja szuka ich w: katalogu `tools` obok exe → `%LocalAppData%\MusicDownloader\tools` → PATH, a w razie potrzeby **pobiera automatycznie** z oficjalnych źródeł (GitHub Releases dla yt-dlp, gyan.dev dla FFmpeg).

### Wiersz poleceń (`musicdownloader.exe`)
```
musicdownloader <url>... [opcje]              pobierz audio z filmów / playlist / kanałów
musicdownloader --convert <plik>... [opcje]   przekonwertuj lokalne pliki audio/wideo
musicdownloader --list <url>                  wypisz pozycje playlisty bez pobierania

-f, --format <mp3|m4a|aac|ogg|opus|flac|wav>   format wyjściowy (domyślnie mp3)
-b, --bitrate <64|96|128|160|192|256|320>      przepływność w kbps (domyślnie 320)
-o, --output <katalog>                         katalog docelowy
    --single | --playlist                      tryb obsługi linków z playlistą
    --no-subfolders | --no-m3u | --no-archive | --no-thumbnail | --no-metadata
    --concurrency <1-16>                       liczba równoczesnych pobrań
    --cookies-from-browser <przeglądarka>      chrome, edge, firefox, brave, opera, vivaldi
    --cookies <plik>                           plik cookies.txt
    --proxy <http://host:port>
    --list                                     tylko lista pozycji playlisty
    --version, --help
```
CLI korzysta z tych samych ustawień (`settings.json`) i historii co GUI.

---

## Zrzuty ekranu

Po uruchomieniu aplikacji zobaczysz:
- **Pobieranie** — pole linku, opcje formatu/jakości, panel playlisty, kolejka zadań.
- **Konwertuj** — strefa drag & drop, lista plików, kolejka konwersji.
- **Historia** — lista pobrań i konwersji.
- **Ustawienia** — wszystkie opcje z opisami.

---

## Szybki start

### Instalator NSIS (zalecane)
```
publish\MusicDownloader-1.0.7-setup.exe
```
- Instaluje program dla wszystkich użytkowników w `C:\Program Files\MusicDownloader` (wymaga uprawnień administratora).
- Tworzy skróty w menu Start i (opcjonalnie) na pulpicie oraz wpis w „Aplikacje i funkcje” z deinstalatorem `Uninstall.exe`.
- Sprawdza obecność .NET 10 Desktop Runtime (x64); w razie braku proponuje otwarcie strony pobierania.
- Instalacja cicha: `MusicDownloader-1.0.7-setup.exe /S` (opcjonalnie `/D=C:\Ścieżka`), deinstalacja cicha: `"C:\Program Files\MusicDownloader\Uninstall.exe" /S`
  (dane w `%AppData%\MusicDownloader` zostają; deinstalacja z okna pyta, czy je usunąć).
- Ikony i bitmapy kreatora (ekran powitalny, nagłówek) są w stylu aplikacji — generuje je `installer\make-assets.ps1`.

### Gotowa publikacja (bez instalatora)
```
publish\MusicDownloader\MusicDownloader.exe          # GUI (wymaga .NET 10 Desktop Runtime)
publish\MusicDownloader\cli\musicdownloader.exe      # CLI (narzędzia znajdzie w ..\tools)
```

### Budowanie ze źródeł
Wymagania: .NET SDK 10.0.4xx (lub nowszy), Windows 10/11 x64; do instalatora: NSIS 3.x (`makensis.exe`).
Pliki `src\MusicDownloader.App\tools\*.exe` (yt-dlp, ffmpeg, ffprobe) są przechowywane w Git LFS — po sklonowaniu repozytorium uruchom `git lfs install` i `git lfs pull`.

```powershell
dotnet build MusicDownloader.sln -c Release
dotnet test tests\MusicDownloader.Core.Tests\MusicDownloader.Core.Tests.csproj -c Release
.\build.ps1                # testy + publikacja do publish\MusicDownloader (framework-dependent)
.\build.ps1 -SelfContained # publikacja samodzielna (z runtime .NET 10)
.\build.ps1 -SkipTests     # sama publikacja
.\build-installer.ps1      # testy + publikacja + instalator publish\MusicDownloader-<wersja>-setup.exe
.\build-installer.ps1 -SkipPublish   # tylko instalator NSIS z istniejącej publikacji
```

### Uruchomienie bez publikacji
```powershell
dotnet run --project src\MusicDownloader.App -c Release
dotnet run --project src\MusicDownloader.Cli -c Release -- "https://www.youtube.com/watch?v=..." -f mp3 -b 320
```

Opcjonalne argumenty startowe GUI: `--settings`, `--convert`, `--history` (otwiera wybraną stronę).

---

## Struktura projektu

```
MusicDownloader/
├─ LICENSE.md                   # licencja programu (APPIT Adam Skowroński, info@appit.pl)
├─ Directory.Build.props        # wspólna wersja (1.0.7) i ustawienia kompilacji
├─ MusicDownloader.sln
├─ build.ps1                    # testy + publikacja aplikacji
├─ build-installer.ps1          # publikacja + instalator NSIS (publish\MusicDownloader-<wersja>-setup.exe)
├─ installer/
│  ├─ MusicDownloader.nsi       # skrypt instalatora (MUI2, x64, język polski, deinstalator, rejestr)
│  ├─ LICENSE.txt               # wersja ASCII licencji wyświetlana w kreatorze instalatora
│  ├─ make-assets.ps1           # generator bitmap: welcome.bmp 164x314 i header.bmp 150x57
│  └─ assets/                   # wygenerowane bitmapy instalatora
├─ src/
│  ├─ MusicDownloader.Core/             # net10.0 — logika bez UI
│  │  ├─ Models/                # AppSettings, DownloadJob, MediaInfo, AudioFormat, HistoryEntry
│  │  └─ Services/              # YtDlpService, YtDlpArgumentBuilder, FfmpegService, DownloadManager,
│  │                            # ToolService, ProcessRunner, ProgressParser, LinkDetector, M3uWriter,
│  │                            # SettingsService, HistoryService, FilenameSanitizer, ErrorTranslator
│  ├─ MusicDownloader.App/              # net10.0-windows, WPF (MVVM) + tools/ (yt-dlp, ffmpeg, ffprobe)
│  │  ├─ ViewModels/            # MainViewModel, DownloadViewModel, ConvertViewModel, HistoryViewModel,
│  │  │                         # SettingsViewModel, PlayerViewModel, AudioOptionsViewModel…
│  │  ├─ Views/                 # DownloadView, ConvertView, HistoryView, SettingsView (XAML)
│  │  ├─ Themes/                # Theme.xaml (kolory, style), Controls.xaml, Templates.xaml
│  │  ├─ Converters/, Mvvm/, Helpers/, Assets/
│  └─ MusicDownloader.Cli/              # net10.0 — musicdownloader.exe
└─ tests/
   └─ MusicDownloader.Core.Tests/       # xUnit: 114 testów (jednostkowe + integracyjne z ffmpeg)
```

## Jak to działa

1. **Rozpoznawanie linku** — `yt-dlp -J --flat-playlist` zwraca metadane w JSON. Playlista/kanał → lista pozycji (kanał jest automatycznie kierowany do zakładki „Videos”). Dla linków `watch?v=…&list=…` w trybie „Pytaj” użytkownik wybiera film lub playlistę.
2. **Pobieranie** — dla każdej pozycji `yt-dlp` pobiera najlepszy strumień audio (`-f bestaudio/best`), konwertuje przez `ffmpeg` (`-x --audio-format … --audio-quality 320K`), osadza okładkę i metadane, a postęp jest raportowany znacznikami `@@PROG@@`, `@@TITLE@@`, `@@FILE@@`.
3. **Kolejka** — `DownloadManager` uruchamia zadania asynchronicznie z konfigurowalną równoległością, obsługuje anulowanie (kill drzewa procesów), ponawianie, usuwa pliki częściowe po błędzie konwersji, zapisuje historię i generuje `.m3u8` po ukończeniu playlisty.
4. **Konwersja lokalna** — `ffmpeg -progress pipe:1` z mapowaniem metadanych; postęp liczony z `out_time_us` względem długości z `ffprobe`.
5. **Ustawienia** — JSON w `%AppData%\MusicDownloader\settings.json`; każde okno widoku wiąże się z tym samym obiektem `AppSettings` (INotifyPropertyChanged) i zapisuje zmiany z opóźnieniem 700 ms.

## Porównanie z 4K YouTube to MP3 (26.4)

| Funkcja | Oryginał | MusicDownloader 1.0.7 |
|---|---|---|
| Pobieranie z YouTube i innych serwisów | ✔ | ✔ (yt-dlp: 1000+ serwisów) |
| Playlisty i kanały w całości | limit / premium | **bez limitu** |
| Równoległe pobieranie wielu plików | premium | **1–16, darmowe** |
| 320 kbps / 256 kbps | premium | **darmowe** |
| Audio HQ (najlepszy strumień) | premium + YT Premium | **darmowe** (z cookies YT Premium) |
| Treści prywatne / wiek-restricted | logowanie w aplikacji | **cookies z przeglądarki / cookies.txt** |
| Formaty | MP3, M4A, AAC, OGG, FLAC, WAV | MP3, M4A, AAC, OGG, OPUS, FLAC, WAV |
| Konwersja plików lokalnych | ✔ | ✔ |
| Odtwarzacz podglądu | ✔ | ✔ |
| Historia, ustawienia, proxy, .m3u8, numeracja, duplikaty | ✔ | ✔ |
| Licencja / konto / opłaty | wymagane dla premium | **brak** |

## Ustawienia i pliki danych

| Plik | Lokalizacja |
|---|---|
| Ustawienia | `%AppData%\MusicDownloader\settings.json` |
| Historia | `%AppData%\MusicDownloader\history.json` |
| Archiwum duplikatów | `%AppData%\MusicDownloader\archive.txt` |
| Narzędzia (auto-instalacja) | `%LocalAppData%\MusicDownloader\tools\` |
| Domyślny folder wynikowy | `%UserProfile%\Music\MusicDownloader` |

## Licencja i uwagi prawne

**Autor:** APPIT Adam Skowroński · **Kontakt:** info@appit.pl · **Wsparcie:** https://buycoffee.to/rico

Pełna treść licencji znajduje się w [LICENSE.md](LICENSE.md). Program jest darmowy, ale nie jest open source —
wszelkie prawa do programu i kodu źródłowego zastrzega autor. Program jest dostarczany „tak jak jest”, bez jakichkolwiek
gwarancji, a autor nie ponosi odpowiedzialności za sposób korzystania z programu ani za treści pobierane z internetu.
Użytkownik ponosi wyłączną odpowiedzialność za legalność pobieranych i przetwarzanych treści.

MusicDownloader nie jest powiązany z 4K Download / InterPromo GMBH. „4K YouTube to MP3” jest znakiem towarowym jego właściciela.
Aplikacja służy do pobierania treści, do których użytkownik ma prawo (m.in. własnych, na wolnej licencji, za zgodą uprawnionego).
Szczegóły dotyczące zewnętrznych komponentów (yt-dlp — Unlicense, FFmpeg — GPL v3) znajdują się w [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
