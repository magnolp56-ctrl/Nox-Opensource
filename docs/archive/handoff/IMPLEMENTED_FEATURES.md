# handoff/IMPLEMENTED_FEATURES.md — Ehrliche Feature-Statusliste

Legende: **Getestet** (automatisiert und/oder live verifiziert) | **Implementiert** (kompiliert & im Produkt vorhanden, manuelle UI-Prüfung teils offen) | **Vorbereitet** (Verträge/Doku vorhanden) | **Nicht implementiert** (zukünftige Phase)

| Modul / Funktion | Phase | Status | Nachweis / Bemerkung |
|---|---|---|---|
| Repository, `Nox.sln`, CPM, `.vscode/*` | Phase 1 | Getestet | Debug & Release `x64` Build erfolgreich (`0 Fehler`) |
| `Nox.Contracts` (Enums, Security, AI, Platform, Memory, SDK) | Phase 1 | Getestet | `Nox.UnitTests` + alle Projekte bauen darauf auf |
| `Nox.Core` (`NoxPaths`, `NoxSettingsStore` mit Backup-Recovery, `NoxDesignTokens`, `NoxLocalization`, `NoxFileLoggerProvider`) | Phase 1 | Getestet | Unit-Tests inkl. Backup-Recovery nach defekter JSON-Datei |
| `Nox.Security` (`PermissionBroker` Level 0–4, `PathGuard`, `InputValidator`, `SecretRedactor`, `PromptInjectionGuard`) | Phase 1 | Getestet | 5 Security-Unit-Tests bestanden |
| `Nox.Memory` (`SqliteMemoryStore` WAL, optional verschlüsselt, Export, Favoriten, Verlauf, Audit-Log) | Phase 1/5 | Getestet | CRUD/Encryption/Export/Audit-Unit-Test bestanden |
| `Nox.Platform.Windows` (Win32 Telemetrie, Core Audio COM, Netzwerk/WLAN, Startmenü-App-Katalog, Credential Manager, DPAPI, Autostart) | Phase 2/4 | Getestet | 6 Integrations-Tests auf echtem Windows 11 Home bestanden |
| `Nox.Platform.Windows` (`WindowsShellIntegrationHost`: Tray-Icon, `Strg+Alt+Umschalt+X`, `Strg+Alt+Leertaste`) | Phase 2 | Implementiert | Läuft beim Start von `Nox.exe`; manuelle Hotkey-/Tray-Klick-Prüfung offen |
| `Nox.Recovery.exe` (ohne WinUI-3-Abhängigkeit) | Phase 2 | Getestet | `--status` erfolgreich ausgeführt, liefert echte Prozess-/Explorer-/Pfad-Infos |
| `Nox.Design` (`NoxTheme.xaml`, `NoxGlassController` Acrylic/Mica/Fallback, `NoxMotion`, Icons) | Phase 3 | Implementiert | Kompiliert & lädt in `Nox.exe`; visuelle Feinprüfung offen |
| `Nox.Desktop` (`Nox.exe`, unpackaged self-contained WinUI 3, Single-Instance, `asInvoker`) | Phase 2–5 | Getestet | Live-Start, Fenstertitel, Telemetrie, Log & sauberer Exit (`0`) verifiziert |
| HomeView (Gruß, Uhr, Live-Widgets, Schnellaktionen, Favoriten, Verlauf, Wochenkalender) | Phase 4 | Implementiert | XAML + echte Datenbindung kompiliert & aktiviert |
| LauncherView (App-Indizierung, Echtzeit-Suche, Filter, Favoriten-Stern, Start-Protokollierung) | Phase 4 | Implementiert | Nutzt echten `WindowsAppCatalog` |
| ControlCenterView (Core Audio Lautstärke/Mute, Ausgabegeräte, Netzwerk, 5 Visual Modes, 3 Shell Modes, KI-Modi, `ms-settings:`) | Phase 4 | Implementiert | Nutzt echte `WindowsAudioControl` & `WindowsNetworkStatus` |
| IntelligenceView (Chat + Streaming + Stopp + Quick-Chips + API Hub + Credential-Manager-Speicherung + Token-Zähler) | Phase 5 | Implementiert | Offline-Diagnosemodus & Provider-Hub unit-getestet |
| MemoryView (CRUD, Suche, JSON-Export, Alle löschen, Aktiv-Schalter, Permission-Audit-Log) | Phase 5 | Implementiert | SQLite-Backend unit-getestet |
| SettingsView (DE/EN, Reduced Motion, Autostart-Schalter, 5 Rückkehrwege, Recovery-Start, Modulstatus-Matrix) | Phase 4 | Implementiert | Zeigt ehrlichen Status aller Module |
| `Nox.ApiHub` (8 Provider-Konfigs, `ProviderDetector`, `OpenAiCompatibleAdapter`, `OllamaAdapter`, `AnthropicAdapter`, `UsageTracker`, `AiProviderHub`) | Phase 5 | Getestet | SSE- & NDJSON-Streaming, Model Discovery & Privacy-Routing unit-getestet (Mock HTTP) |
| `Nox.Intelligence` (`NoxToolRegistry`, 5 Basis-Tools, `NoxAssistantService`, Offline-Diagnose) | Phase 5 | Getestet | Offline-Tool-Aufruf, Injection-Block & Level-2-Bestätigungspflicht unit-getestet |
| `Nox.Voice` (lokale Wakeword-Engine) | Später | Vorbereitet | Konfig-Flag `VoiceEnabled = false` in `NoxSettingsModel` |
| `Nox.Browser` (WebView2 Evergreen Tabs, Privat, Lesezeichen, Downloads, Isolation, KI-Übergabe) | Phase 6 | Implementiert | Core unit-getestet; WinUI-WebView2-Host kompiliert & bereit für Live-Web-Test |
| `Nox.Gaming` (Roblox/Custom-Erkennung, reversibler Gaming-Modus, echte Baseline/Live-Telemetrie) | Phase 7 | Getestet | Unit-getestet inkl. Roblox-Erkennung & exakter Wiederherstellung |
| `Nox.SDK` (Manifest, `PathGuard`-Storage, Diagnostics, Permissions, Event-Bus, Design Tokens) | Phase 8 | Getestet | Scoped-Storage & CRUD unit-getestet |
| `Nox.Apps.Notes` (eigenständige WinUI-3-SDK-Beispielanwendung) | Phase 8 | Getestet | Live gestartet (`ExitCode 0`, `126,3 MB` WS, `manifest.json` erzeugt) |
| `Nox.Voice` (lokale Wakeword-Engine) | Später | Vorbereitet | Konfigurationsschalter `VoiceEnabled = false` |
| MCP Studio, StdIO-Server und Client | V7.0 | Getestet | [Integrationstests](../TEST_REPORT.md) und [Grenzen](../docs/MCP_ARCHITECTURE.md) |
| Kontrollierte Evolution | V7.0 | Implementiert | Analyse und Bewertungslogik, automatisierte Auslieferung und Rollback offen |
| Installer / MSIX / Update-Signierung | Phase 10 | Vorbereitet | `installer/README.md` dokumentiert |
| Android (Nox Mobile) & Wear OS (Nox Watch) | Phase 11–12 | Vorbereitet | Plattformunabhängige Verträge angelegt |
| `Nox.Connect` (lokale Gerätevernetzung) | Phase 13 | Nicht implementiert | Geplant (WLAN/BLE, keine Pflicht-Cloud) |
