# Nox

**ONE INTELLIGENCE. EVERY DEVICE.**

*Englische Übersicht: [README.md](README.md).*

Nox ist eine modulare KI-native Desktop-Umgebung auf Basis von **Windows 11 Home und Pro** (`.NET 10` + `WinUI 3`).

> **Wichtig:** Nox ist kein Betriebssystem-Kernel, kein Windows-Klon, kein Electron-Prototyp und ersetzt niemals `explorer.exe`. Windows bleibt vollständig für Kernel, Treiber, Hardwareverwaltung, Microsoft Defender, Windows Update und UAC verantwortlich.

## Nox V8.0 · Connect-Vorschau

- **Entwicklungsstand:** `0.8.0-connect-preview`, Vertrag `1.10.0` — Details in [PROJECT_STATE.md](PROJECT_STATE.md) und [KNOWN_ISSUES.md](KNOWN_ISSUES.md).
- **Architektur:** Modulares .NET 10 (LTS) + WinUI 3 (`Microsoft.WindowsAppSDK 2.7.2`), Solution `Nox.sln` (18 Projekte).
- **Datenschutz:** Standardmäßig `LocalFirst` und `LocalNetwork`.
- **Autostart:** Standardmäßig **deaktiviert**.
- **Lizenz:** [MIT](LICENSE).
- **Anpassbarkeit (Name & Farben):** Produktname, Tagline, Anzeigename, Akzent-/Hintergrundfarben, Schriftgröße und Wallpaper sind direkt unter **Einstellungen → Erscheinungsbild** live änderbar. Details und Fork-Umbenennung (`scripts/rename-project.ps1`) stehen in [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md).

Unter **Einstellungen → Geräte → Nox Connect öffnen** kannst du zwei Windows-PCs im privaten IPv4-Netz koppeln und einzelne Texte übergeben. Der Empfang bleibt bis zum Start durch den Benutzer aus. Die [Anleitung](docs/NOX_CONNECT.md) erklärt QR-Einladung, Einmalcode, Freigaben und Widerruf.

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
