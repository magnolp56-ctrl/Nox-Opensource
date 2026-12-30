<p align="center"><img src="src/Nox.Desktop/Assets/nox-logo-256.png" width="100" alt="Nox logo" /></p>

<h1 align="center">Nox</h1>
<p align="center"><strong>ONE INTELLIGENCE. EVERY DEVICE.</strong></p>
<p align="center">
  <a href="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml"><img src="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml/badge.svg" alt="Windows CI" /></a>
  <a href="LICENSE">MIT License</a> · Windows 11 x64 · .NET 10 · WinUI 3
</p>

<p align="center"><a href="https://github.com/magnolp56-ctrl/Nox-Opensource/releases">Windows-Downloads</a> · <a href="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml">Vorschau-Builds</a> · <a href="TEST_REPORT.md">Testnachweise</a> · <a href="CONTRIBUTING.md">Mitwirken</a></p>

*Englische Übersicht: [README.md](README.md).*

Nox ist eine modulare KI-native Desktop-Umgebung auf Basis von **Windows 11 Home und Pro** (`.NET 10` + `WinUI 3`).

> **Wichtig:** Nox ist kein Betriebssystem-Kernel, kein Windows-Klon, kein Electron-Prototyp und ersetzt niemals `explorer.exe`. Windows bleibt vollständig für Kernel, Treiber, Hardwareverwaltung, Microsoft Defender, Windows Update und UAC verantwortlich.

## Download & Schnellstart (Windows 11 x64)

[**Windows-Downloads auf GitHub**](https://github.com/magnolp56-ctrl/Nox-Opensource/releases)

Sobald dort eine portable Vorschau verfügbar ist:

1. `Nox-…-win-x64.zip` und `SHA256SUMS.txt` aus derselben Version laden.
2. Prüfsumme in PowerShell mit `Get-FileHash -Algorithm SHA256 <ZIP-Pfad>` vergleichen.
3. Das gesamte ZIP in einen eigenen Ordner entpacken; alle Dateien zusammenlassen.
4. `Nox/Nox.exe` direkt öffnen, nicht als Administrator. Fehlt die .NET-Laufzeit, die offizielle [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) installieren. Fehlt WebView2, die [offizielle WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) installieren.
5. Mit **Zurück zu Windows** beenden. Dies ist eine unsignierte Vorschau, kein Setup-Installer; Sicherheitshinweise nicht umgehen.

**Neuesten Entwicklungsstand ausprobieren?** Öffne die [Vorschau-Builds](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml), wähle einen erfolgreichen Lauf und lade unter Artifacts `nox-portable-windows-preview` herunter (GitHub-Anmeldung erforderlich). Aus dem äußeren ZIP erhältst du das Nox-ZIP und die Prüfsumme. Es handelt sich um temporäre, unsignierte Testpakete, nicht um veröffentlichte Releases.

Wenn kein Paket verfügbar ist, gilt die [Build-Anleitung](BUILD.md). Siehe [Release-Checkliste](docs/PACKAGING.md).

[Kompakte Projektübersicht (Englisch)](docs/PROJECT_OVERVIEW.md): Architektur, Quellcode-Einstiegspunkte und Testnachweise. Das [Änderungs- und Prüfprotokoll](docs/MAINTENANCE_LOG.md) dokumentiert die öffentlichen Verbesserungen separat.

## Nox V8.0 · Connect-Vorschau

- **Entwicklungsstand:** `0.8.0-connect-preview`, Vertrag `1.10.0` — Details in [PROJECT_STATE.md](PROJECT_STATE.md) und [KNOWN_ISSUES.md](KNOWN_ISSUES.md).
- **Architektur:** Modulares .NET 10 (LTS) + WinUI 3 (`Microsoft.WindowsAppSDK 2.7.2`), Solution `Nox.sln` (18 Projekte).
- **Datenschutz:** Standardmäßig `LocalFirst` und `LocalNetwork`.
- **Autostart:** Standardmäßig **deaktiviert**.
- **Lizenz:** [MIT](LICENSE).
- **Anpassbarkeit (Name & Farben):** Produktname, Tagline, Anzeigename, Akzent-/Hintergrundfarben, Schriftgröße und Wallpaper sind direkt unter **Einstellungen → Erscheinungsbild** live änderbar. Details und Fork-Umbenennung (`scripts/rename-project.ps1`) stehen in [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md).

Unter **Einstellungen → Geräte → Nox Connect öffnen** kannst du zwei Windows-PCs im privaten IPv4-Netz koppeln und einzelne Texte übergeben. Der Empfang bleibt bis zum Start durch den Benutzer aus. Die [Anleitung](docs/NOX_CONNECT.md) erklärt QR-Einladung, Einmalcode, Freigaben und Widerruf.

## Nox ausprobieren

- Desktop, Launcher und Systemmonitor öffnen; dafür wird kein KI-Konto benötigt.
- Unter Einstellungen → Erscheinungsbild die Oberfläche anpassen. Über „Zurück zu Windows“ jederzeit beenden.
- Für KI einen eigenen unterstützten lokalen oder externen Anbieter konfigurieren. Externe API-Nutzung ist nicht enthalten und kann separat kosten.

**Aktueller Umfang:** Windows-Vorschau. [Testnachweise](TEST_REPORT.md) und [Einschränkungen](KNOWN_ISSUES.md) sind dokumentiert. Mobile Clients, signierte Installer und automatische Updates sind noch nicht verfügbar.

## Rückkehr zu Windows (5 unabhängige Wege)

1. Sichtbarer Button **„Zurück zu Windows“** oben rechts.
2. Globale Notfall-Tastenkombination **`Strg+Alt+Umschalt+X`** (alternativ `Strg+Alt+Umschalt+F12`).
3. System-Tray-Menü neben der Windows-Uhr.
4. Normales Beenden (`Alt+F4`, Task-Manager oder „Vollständig beenden“).
5. Unabhängiges Werkzeug `Nox.Recovery.exe` (`--status`, `--terminate`, `--disable-autostart`, `--reset-ui`, `--restore-desktop`, `--open-logs`).

## Build, Test und Start

```powershell
# Build (Debug / Release)
.\scripts\build.ps1 -Configuration Debug
.\scripts\build.ps1 -Configuration Release

# Tests (Unit + Integration)
.\scripts\test.ps1 -Configuration Debug

# Nox starten
.\scripts\run.ps1

# Recovery-Status prüfen
.\scripts\run.ps1 -RecoveryStatus

# Sicherheits- & Secret-Check
.\scripts\verify-safety.ps1
```

## Weitere Dokumentation

- [Anpassung, Umbenennung & Farben](docs/CUSTOMIZATION.md)
- [Bekannte Bugs & Einschränkungen](KNOWN_ISSUES.md)
- [Sicherheitsmodell](SECURITY.md) · [Bedrohungsmodell](docs/THREAT_MODEL.md)
- [Build & Start](BUILD.md) · [Architektur](ARCHITECTURE.md) · [Änderungsliste](CHANGELOG.md)
- [MCP-Architektur](docs/MCP_ARCHITECTURE.md) · [Nox Connect](docs/NOX_CONNECT.md) · [SDK](docs/SDK.md)
