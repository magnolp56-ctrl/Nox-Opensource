# ARCHITECTURE.md — Nox Systemarchitektur

## Architekturprinzipien
- **Modulare Monolith-Basis** mit klaren Projektgrenzen statt verfrühter Microservices.
- **Plattformtrennung:** Alle Fach-, Sicherheits-, Speicher- und KI-Bibliotheken zielen auf reines `net10.0` ab und sind frei von Windows-UI-Abhängigkeiten (Wiederverwendbarkeit für SDK, CLI, Tests und spätere Mobile-/Watch-Schnittstellen).
- **Least Privilege & Defense in Depth:** Deterministischer `PermissionBroker` (Level 0–4), `PathGuard`, `InputValidator`, `SecretRedactor`, `PromptInjectionGuard`.
- **Unabhängige Wiederherstellung:** `Nox.Recovery.exe` hat **keine** Abhängigkeit zu WinUI 3 oder Windows App SDK.

## Abhängigkeitsgraph

```mermaid
flowchart TD
  Desktop["Nox.Desktop (WinUI 3, unpackaged)"] --> Design["Nox.Design"]
  Desktop --> Platform["Nox.Platform.Windows"]
  Desktop --> Intel["Nox.Intelligence"]
  Desktop --> Memory["Nox.Memory (SQLite)"]
  Desktop --> Security["Nox.Security"]
  Desktop --> Core["Nox.Core"]
  Desktop --> Contracts["Nox.Contracts"]

  Desktop --> Connect["Nox.Connect"]
  Connect --> Security
  Connect --> Contracts
  Desktop -. StdIO .-> MCP["Nox.McpServer"]
  MCP --> Intel
  MCP --> Core
  MCP --> Security
  MCP --> Contracts
  Design --> Core
  Design --> Contracts
  Platform --> Core
  Platform --> Security
  Platform --> Contracts
  Intel --> ApiHub["Nox.ApiHub"]
  Intel --> Security
  Intel --> Core
  Intel --> Contracts
  ApiHub --> Security
  ApiHub --> Core
  ApiHub --> Contracts
  Memory --> Security
  Memory --> Contracts
  Core --> Security
  Core --> Contracts
  Security --> Contracts

  Recovery["Nox.Recovery (Standalone, kein WinUI)"] --> Platform
  Recovery --> Core
```

## Schlüsselschnittstellen (`Nox.Contracts`)
- **Sicherheit:** `IPermissionBroker`, `IAuditSink`, `ICredentialStore`, `ISecretProtector`
- **KI / API Hub:** `IAiProviderAdapter`, `INoxTool`, `AiProviderConfig`, `ChatRequest`, `ChatChunk`, `ProviderValidationResult`
- **Plattform:** `IHardwareMonitor`, `IAppCatalogService`, `IAudioControlService`, `INetworkStatusService`, `IProcessLauncher`, `IAutostartService`
- **Gedächtnis:** `IMemoryStore`
- **SDK / Einstellungen:** `NoxAppManifest`, `NoxDesignTokenPalette`, `NoxSettingsModel`

## Lokaler Gerätekanal

Der Desktop verbindet `INoxDeviceSyncChannel` mit dem Berechtigungsdienst und der Windows-Implementierung für CNG und DPAPI. Die WinUI-Ansicht startet und beendet die Sitzung. `Nox.Connect` verarbeitet Einladungen und verschlüsselte Verbindungen ohne Abhängigkeit von WinUI, KI oder MCP. Der [Ablauf](docs/NOX_CONNECT.md) beschreibt die Grenzen und den Speicherort der Geräteliste.

## Lokale Datenpfade (benutzerbezogen)
- Stammverzeichnis: `%LocalAppData%\Nox`
  - `config\settings.json` (+ `.bak` Sicherung)
  - `data\nox-memory.db` (SQLite, WAL-Modus)
  - `logs\nox-YYYYMMDD.jsonl` (automatisch secret-bereinigt, 2 MB Rotation)
  - `backups\` (JSON-Exporte & Einstellungs-Backups)
- API-Schlüssel: Ausschließlich **Windows Credential Manager** unter `Nox/AI/<provider-id>`.

## V7.0 und Erweiterungspunkte

- Der Desktop und der lokale MCP-Prozess verwenden denselben Katalog aus `NoxMcpRouter`. Der Prozess verwaltet seine Sitzung und seine Prüfungen selbst. Details liefert die [MCP-Dokumentation](docs/MCP_ARCHITECTURE.md).
- `NoxControlPlane` koordiniert Supervisor und Gateway. `NoxAppHost` trennt beim Stopp die von ihm verwalteten Verbindungen. Die [Selbstanalyse](docs/EVOLUTION_ARCHITECTURE.md) nutzt das Abbruchsignal des Supervisors.
- `Nox.Browser` verwaltet Browsersitzungen. `Nox.Gaming` beobachtet Prozesse. `Nox.SDK` wird von `Nox.Apps.Notes` verwendet. Der [SDK-Leitfaden](docs/SDK.md) beschreibt die Grenzen.
