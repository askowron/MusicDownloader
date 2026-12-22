; =====================================================================
;  MusicDownloader — instalator NSIS 3 (MUI2, x64, język polski)
;  Budowany przez build-installer.ps1:  makensis /DVERSION=x.y.z /DAPP_SIZE_KB=...
; =====================================================================
Unicode true

!ifndef VERSION
  !define VERSION "1.0.5"
!endif
!ifndef APP_SIZE_KB
  !define APP_SIZE_KB "239500"
!endif

!define APP_NAME "MusicDownloader"
!define APP_PUBLISHER "APPIT Adam Skowroński"
!define APP_EXE "MusicDownloader.exe"
!define APP_REG_KEY "Software\MusicDownloader"
!define APP_UNINST_KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\MusicDownloader"
!define APP_SRC "..\publish\MusicDownloader"

!include "MUI2.nsh"
!include "LogicLib.nsh"
!include "x64.nsh"

Name "${APP_NAME} ${VERSION}"
BrandingText "${APP_NAME} ${VERSION}  •  pobieranie audio bez limitów"
OutFile "..\publish\${APP_NAME}-${VERSION}-setup.exe"
InstallDir "$PROGRAMFILES64\${APP_NAME}"
InstallDirRegKey HKLM "${APP_REG_KEY}" "InstallDir"
RequestExecutionLevel admin
SetCompressor /SOLID lzma
SetCompressorDictSize 32
ShowInstDetails show
ShowUninstDetails show
AutoCloseWindow false

; ---------- informacje o pliku instalatora ----------
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "${APP_NAME}"
VIAddVersionKey "ProductVersion" "${VERSION}"
VIAddVersionKey "FileVersion" "${VERSION}.0"
VIAddVersionKey "FileDescription" "Instalator ${APP_NAME}"
VIAddVersionKey "CompanyName" "${APP_PUBLISHER}"
VIAddVersionKey "LegalCopyright" "Copyright © 2026 APPIT Adam Skowroński"

; ---------- wygląd MUI2 ----------
!define MUI_ABORTWARNING
!define MUI_ICON "..\src\MusicDownloader.App\Assets\app.ico"
!define MUI_UNICON "..\src\MusicDownloader.App\Assets\app.ico"
!define MUI_HEADERIMAGE
!define MUI_HEADERIMAGE_BITMAP "assets\header.bmp"
!define MUI_HEADERIMAGE_RIGHT
!define MUI_WELCOMEFINISHPAGE_BITMAP "assets\welcome.bmp"
!define MUI_UNWELCOMEFINISHPAGE_BITMAP "assets\welcome.bmp"

!define MUI_WELCOMEPAGE_TITLE "Witaj w instalatorze ${APP_NAME} ${VERSION}"
!define MUI_WELCOMEPAGE_TEXT "Ten kreator zainstaluje ${APP_NAME} — darmowy program do pobierania i konwertowania audio z YouTube i ponad 1000 innych serwisów.$\r$\n$\r$\nWszystkie funkcje są odblokowane bezpłatnie: playlisty i kanały bez limitu, równoległe pobieranie, 320 kbps i audio HQ.$\r$\n$\r$\nKliknij Dalej, aby kontynuować."

!define MUI_FINISHPAGE_TITLE "Instalacja ${APP_NAME} zakończona"
!define MUI_FINISHPAGE_TEXT "${APP_NAME} ${VERSION} został zainstalowany na Twoim komputerze.$\r$\n$\r$\nSkróty znajdziesz w menu Start oraz (opcjonalnie) na pulpicie. Wiersz poleceń: $\"$INSTDIR\cli\musicdownloader.exe$\"$\r$\n$\r$\nKliknij Zakończ, aby zamknąć kreator."
!define MUI_FINISHPAGE_RUN "$INSTDIR\${APP_EXE}"
!define MUI_FINISHPAGE_RUN_TEXT "Uruchom ${APP_NAME}"
!define MUI_FINISHPAGE_NOREBOOTSUPPORT

!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_LICENSE "LICENSE.txt"
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_DIRECTORY
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH

!insertmacro MUI_UNPAGE_WELCOME
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_UNPAGE_FINISH

!insertmacro MUI_LANGUAGE "Polish"

; ---------- inicjalizacja instalatora ----------
Function un.onInit
  SetRegView 64
FunctionEnd

Function .onInit
  SetRegView 64
  ${IfNot} ${RunningX64}
    MessageBox MB_OK|MB_ICONSTOP "Ten instalator wymaga 64-bitowej wersji Windows."
    Abort
  ${EndIf}

  ; Wykrywanie .NET 10 Desktop Runtime (x64) — wymagany przez aplikację WPF.
  FindFirst $0 $1 "$PROGRAMFILES64\dotnet\shared\Microsoft.WindowsDesktop.App\10.*"
  FindClose $0
  StrCmp $1 "" dotnet_missing dotnet_ok

dotnet_missing:
  IfSilent dotnet_ok
  MessageBox MB_YESNO|MB_ICONEXCLAMATION "Do działania programu ${APP_NAME} wymagany jest .NET 10 Desktop Runtime (x64).$\r$\n$\r$\nKliknij TAK, aby otworzyć stronę pobierania i przerwać instalację.$\r$\nKliknij NIE, aby zainstalować mimo to (program będzie wtedy wymagał doinstalowania runtime)." IDNO dotnet_ok
  ExecShell "open" "https://dotnet.microsoft.com/download/dotnet/10.0"
  Abort

dotnet_ok:
FunctionEnd

; =====================================================================
;  SEKCJE INSTALACJI
; =====================================================================
Section "Aplikacja ${APP_NAME} (wymagane)" SecMain
  SectionIn RO
  SetOutPath "$INSTDIR"
  SetOverwrite on

  ; Pliki programu: GUI (MusicDownloader.exe), CLI (cli\musicdownloader.exe) oraz tools\ (yt-dlp, ffmpeg, ffprobe)
  File /r "${APP_SRC}\*.*"
  WriteUninstaller "$INSTDIR\Uninstall.exe"

  ; Rejestr — katalog instalacji
  WriteRegStr HKLM "${APP_REG_KEY}" "InstallDir" "$INSTDIR"
  WriteRegStr HKLM "${APP_REG_KEY}" "Version" "${VERSION}"

  ; Menu Start
  CreateDirectory "$SMPROGRAMS\${APP_NAME}"
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
  CreateShortCut "$SMPROGRAMS\${APP_NAME}\Odinstaluj ${APP_NAME}.lnk" "$INSTDIR\Uninstall.exe" "" "$INSTDIR\Uninstall.exe" 0

  ; Panel sterowania — Dodaj lub usuń programy
  WriteRegStr HKLM "${APP_UNINST_KEY}" "DisplayName" "${APP_NAME} ${VERSION}"
  WriteRegStr HKLM "${APP_UNINST_KEY}" "DisplayVersion" "${VERSION}"
  WriteRegStr HKLM "${APP_UNINST_KEY}" "DisplayIcon" "$INSTDIR\${APP_EXE},0"
  WriteRegStr HKLM "${APP_UNINST_KEY}" "Publisher" "${APP_PUBLISHER}"
  WriteRegStr HKLM "${APP_UNINST_KEY}" "InstallLocation" "$INSTDIR"
  WriteRegStr HKLM "${APP_UNINST_KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
  WriteRegStr HKLM "${APP_UNINST_KEY}" "QuietUninstallString" '"$INSTDIR\Uninstall.exe" /S'
  WriteRegDWORD HKLM "${APP_UNINST_KEY}" "NoModify" 1
  WriteRegDWORD HKLM "${APP_UNINST_KEY}" "NoRepair" 1
  WriteRegDWORD HKLM "${APP_UNINST_KEY}" "EstimatedSize" ${APP_SIZE_KB}
SectionEnd

Section "Skrót na pulpicie" SecDesktop
  CreateShortCut "$DESKTOP\${APP_NAME}.lnk" "$INSTDIR\${APP_EXE}" "" "$INSTDIR\${APP_EXE}" 0
SectionEnd

; ---------- opisy sekcji (strona wyboru komponentów) ----------
!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
  !insertmacro MUI_DESCRIPTION_TEXT ${SecMain} "Program ${APP_NAME} (GUI + CLI w podkatalogu cli) wraz z wymaganymi narzędziami yt-dlp, ffmpeg i ffprobe."
  !insertmacro MUI_DESCRIPTION_TEXT ${SecDesktop} "Utwórz skrót do ${APP_NAME} na pulpicie."
!insertmacro MUI_FUNCTION_DESCRIPTION_END

; =====================================================================
;  DEINSTALACJA
; =====================================================================
Section "Uninstall"
  Delete "$SMPROGRAMS\${APP_NAME}\${APP_NAME}.lnk"
  Delete "$SMPROGRAMS\${APP_NAME}\Odinstaluj ${APP_NAME}.lnk"
  RMDir "$SMPROGRAMS\${APP_NAME}"
  Delete "$DESKTOP\${APP_NAME}.lnk"

  RMDir /r "$INSTDIR"
  DeleteRegKey HKLM "${APP_UNINST_KEY}"
  DeleteRegKey HKLM "${APP_REG_KEY}"

  ; Dane użytkownika usuwamy tylko po potwierdzeniu (w trybie cichym zostają).
  IfSilent userdata_done
  MessageBox MB_YESNO|MB_ICONQUESTION "Czy usunąć również ustawienia, historię pobrań i pobrane narzędzia ${APP_NAME}?$\r$\n$\r$\nPobrane pliki audio (np. w folderze Muzyka) pozostaną nietknięte." IDNO userdata_done
  RMDir /r "$APPDATA\${APP_NAME}"
  RMDir /r "$LOCALAPPDATA\${APP_NAME}"
userdata_done:
SectionEnd
