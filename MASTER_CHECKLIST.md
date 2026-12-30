# Nox V7.0 · Checkliste (`0.7.0-evolution`)

> **Historical V7 record.** The measurements, checkmarks and conclusions below apply to the originally documented version only. For the current V8 preview, see [PROJECT_STATE.md](PROJECT_STATE.md), [TEST_REPORT.md](TEST_REPORT.md) and [docs/MAINTENANCE_LOG.md](docs/MAINTENANCE_LOG.md).

**Status-Legende:** `VERIFIED` = implementiert + real ausgeführt/getestet · `IMPLEMENTED` = Code + Build vorhanden, interaktiver Live-Test offen · `PARTIAL` = funktionsfähige Teilumsetzung (Einschränkung dokumentiert) · `PLANNED` = Roadmap (noch nicht implementiert) · `BLOCKED` = durch OS-/Plattformgrenze blockiert · `FAILED` = fehlerhaft.

## Core & Architektur
| ID | Komponente | Anforderung | Prio | Phase | Status | Nachweis | Test / Ergebnis | Einschränkungen | Nächste Aktion |
|---|---|---|---|---|---|---|---|---|---|
| COR-01 | `Nox.Core` | Zentrale Config (`settings.json` + `.bak`) | P0 | V2.0 | VERIFIED | `NoxSettingsStore.cs` | `CoreTests` bestanden | — | — |
| COR-02 | `Nox.Desktop` | 10-Layer Liquid-Glass-Desktop | P0 | V4.0 | VERIFIED | `MainWindow.xaml/.cs` | Live-Screenshots `v40`/`v51`/`v52` | Hybrid In-Shell-Fenster | Pop-out-Option in V5.3 |
| COR-03 | `Nox.SDK` | Gemeinsames SDK & Beispiel-App | P1 | V3.0 | VERIFIED | `NoxSdkClient.cs`, `Nox.Apps.Notes` | Unit-Test + `Nox.Notes.exe` gestartet | Doppelte Self-Contained-Runtime (~157 MB) | Shared Runtime (V9.0) |
| COR-04 | `Nox.Security` | Permission Broker (L0–L5 inkl. `Level5Restricted` + Session-Grants), PathGuard, SecretRedactor | P0 | V2.0/V6.0 | VERIFIED | `PermissionBroker.cs` | `SecurityTests` + `V60BrowserAndIntelligenceTests` bestanden | L2/L3-Bestätigungsdialoge in UI noch ausbaubar | Interaktiver Broker-Dialog (V6.1) |
| COR-05 | `Nox.Memory` | SQLite-Speicher + DPAPI + Audit-Log | P1 | V2.0 | VERIFIED | `SqliteMemoryStore.cs` | `MemoryTests` bestanden | — | Erweiterte UI-Suche (V6.1) |
| COR-06 | `Nox.Recovery` | Unabhängiges Recovery-Tool (ohne WinUI 3) | P0 | V2.0 | VERIFIED | `Nox.Recovery.exe` | `--status` `ExitCode 0` | — | Automatisierter Restore-Test |
| COR-07 | `Nox.Core` | `NoxAppRouter` (Native Experience Policy) | P0 | V5.1 | VERIFIED | `NoxAppRouter.cs` | `EcosystemV51Tests` bestanden | — | Mehrfachinstanz-Regeln (V5.3) |
| COR-08 | `Nox.Platform.Windows` | Input Engine (globale Win32-Hotkeys via RegisterHotKey + separater Win-Key-WH_KEYBOARD_LL-Interceptor) | P1 | V5.1–5.2 | VERIFIED | `WindowsShellIntegrationHost.cs` | Live-Status in `Nox Diagnose` (`True`) | `Win+E/I/S/A/N/D/Tab/R` OS-reserviert | Profil-Editor erweitern (V5.3) |
| COR-09 | `Nox.Core` | Datei-Zuordnungssystem (intern, ohne Registry-Hacks) | P2 | V5.1 | VERIFIED | `NoxFileAssociationRegistry.cs` | `EcosystemV51Tests` bestanden | Keine systemweite Windows-Standardänderung | — |

## Native Anwendungen
| ID | Komponente | Anforderung | Prio | Phase | Status | Nachweis | Test / Ergebnis | Einschränkungen | Nächste Aktion |
|---|---|---|---|---|---|---|---|---|---|
| APP-01 | `Nox Settings` | Eigene Einstellungen (20 Kategorien + Suche + Themes + DND + Sound) | P1 | V5.1–5.2 | VERIFIED | `SettingsView.xaml/.cs` | Build + Live-Screenshots | Einige Windows-Einstellungen verlinken explizit als Fallback | Erweiterte Audio-/WLAN-Auswahl (V5.3) |
| APP-02 | `Nox Explorer` | Multi-Tab, Favoriten, Laufwerke, Vorschau, CRUD, ZIP, Papierkorb, Hotkeys | P1 | V5.1–5.2 | VERIFIED | `ExplorerView.xaml/.cs`, `NoxFileOperationsService.cs`, `WindowsRecycleBinService.cs` | Unit-Tests + Live-Screenshot `<user-profile>` | Drag-and-Drop manuell offen; Undo (`Strg+Z`) fehlt | Multi-Select + Undo (V5.3) |
| APP-03 | `Nox Terminal` | Multi-Tab, PS/CMD/Git Bash/WSL, Verlauf, Split-Panel, KI-Erklären | P1 | V5.1–5.2 | VERIFIED | `TerminalView.xaml/.cs`, `WindowsTerminalSession.cs` | Live-Integrationstest `NOX_V52_OK` + Screenshot | StdIO-Pipe statt vollem ConPTY-Renderer (TUIs wie `vim`) | ConPTY-Integration (V5.3) |
| APP-04 | `Nox System Monitor` | CPU/RAM/GPU/Netz/Akku/SSD, Raster-Sparklines, Prozess-Schutz | P1 | V5.1–5.2 | VERIFIED | `SystemMonitorView.xaml/.cs`, `WindowsProcessSafetyService.cs` | Unit/Integrationstest + Live-Screenshot | Temperaturen/VRAM auf UHD-Hardware n. v. (ehrlich als `n. v.`) | Optionaler Sensor-Adapter (V5.3) |
| APP-05 | `Nox Browser 2.0` | WebView2 Workspaces, Vertikal-Tabs, Privat, Offline-Startseite, Tracking-Filter, Tab-Ruhezustand, Split View, Lese-Modus, KI-Sperre | P2 | V3.0/V6.0 | VERIFIED | `BrowserView.xaml/.cs`, `BrowserSessionManager.cs` | `V60BrowserAndIntelligenceTests` + Live-Screenshot `v60-browser-fixed.png` (`200,3 MB`, `0 %` CPU, ohne `about:blank`) | Berechtigungen pauschal `Deny`; Split-View-/Zoom-Klicktest auf Live-Webseite manuell offen | Einzelfall-Dialog + Lesezeichenordner (V6.1) |
| APP-06 | `Nox Notes` | Intern (Autosave Markdown) + Standalone SDK-App | P2 | V3.0/V5.1 | VERIFIED | `NotesView.xaml/.cs`, `Nox.Apps.Notes` | Live-Screenshot + `Nox.Notes.exe` | Tabs in interner View noch nicht aktiv | Multi-Tab-Notes (V5.3) |
| APP-07 | `Nox Calculator` | Standard, Wissenschaftl., Einheiten + Inline-Suche | P3 | V5.1 | VERIFIED | `CalculatorView.xaml/.cs`, `NoxCalculatorEngine.cs` | Unit-Test + `v51-calculator-fixed.png` | — | Verlauf persistieren (V5.3) |
| APP-08 | `Nox Gallery` | Bilder, Ordner, Zoom, Als Wallpaper | P3 | V5.1 | VERIFIED | `GalleryView.xaml/.cs` | Live-Screenshot `nox-aurora.png` | Diashow & Bildbearbeitung offen | Diashow/Crop (V5.3) |
| APP-09 | `Nox App-Manager` | 15 Nox-Apps + erkannte Windows-Programme | P2 | V5.1 | VERIFIED | `AppManagerView.xaml/.cs` | Live-Screenshot (`15` + `93` Programme) | Deinstallation nutzt Windows-Apps-Fallback | Eigener Uninstall-Aufruf (V5.3) |
| APP-10 | `Nox Diagnostics` | Logs, Hotkey-Status, Netzwerktest, Recovery-Start | P2 | V5.1–5.2 | VERIFIED | `DiagnosticsView.xaml/.cs` | Live-Screenshot (`Crash-Log: Sauber`) | — | Crash-Export-ZIP (V5.3) |
| APP-11 | `Nox Media` | Musik-/Videowiedergabe & Playlists | P4 | V5.3 | PLANNED | — | — | — | Implementierung in V5.3 |
| APP-12 | `Nox Calendar` | Kalender, Termine, Erinnerungen | P4 | V5.3 | PLANNED | — | — | — | Implementierung in V5.3 |
| APP-13 | `Nox Capture` | Screenshots, Bereichsauswahl, Markierungen | P4 | V5.3 | PLANNED | — | — | — | Implementierung in V5.3 |
| APP-14 | `Nox Clipboard` | Optionaler Zwischenablageverlauf mit Schutz | P4 | V5.3 | PLANNED | — | — | — | Implementierung in V5.3 |

## Desktop Experience & Design System
| ID | Komponente | Anforderung | Prio | Phase | Status | Nachweis | Test / Ergebnis | Einschränkungen | Nächste Aktion |
|---|---|---|---|---|---|---|---|---|---|
| DSK-01 | `Nox.Design` | V5.2 Signature Palette (`#08090C` → `#8B75FF`) | P1 | V5.2 | VERIFIED | `NoxDesignTokens.cs`, `NoxTheme.xaml` | `SignatureV52Tests` + `CoreTests` | — | Weitere Controls extrahieren |
| DSK-02 | `Nox Wallpaper Engine` | 6× 1080p Presets + Custom Picker | P1 | V4.0 | VERIFIED | `assets/wallpapers/`, `NoxMaterialSystem.cs` | Live-Screenshots | Statische Bilder (Parallax offen) | Dezente Motion-Option (V5.3) |
| DSK-03 | `Floating Dock 2.0` | Position, Größe, Auto-Hide, Drag-Reorder, Badges | P1 | V4.0 | VERIFIED | `MainWindow.xaml/.cs`, `NoxIconFactory.cs` | Live-Screenshots | Manuelles Reorder noch offen | Live-Badge-Counts (V5.3) |
| DSK-04 | `Universal Search & Run` | Fuzzy DE/EN-Suche + `Nox Ausführen` (`Strg+Alt+R`) | P1 | V5.1–5.2 | VERIFIED | `NoxSearchEngine.cs`, `MainWindow.xaml.cs` | Unit-Tests + Live-Screenshots | — | Autorisierte Dateisuche direkt in Overlay |
| DSK-05 | `Control Center 2.0` | Audio, WMI-Helligkeit, Netzwerk, Gaming, Profile, DND | P1 | V4.0–5.2 | VERIFIED | `MainWindow.xaml/.cs`, `WindowsBrightnessService.cs` | Live-Screenshot (`58 %` / `93 %`) | — | Audio-Ausgabegeräte-Dropdown |
| DSK-06 | `Notification Center` | Verlauf, Badge, Nicht stören | P2 | V3.0–5.2 | VERIFIED | `NoxNotificationCenter.cs` | Unit-Test | Keine Windows-Toast-Spiegelung | Optionale Toast-API (V5.3) |
| DSK-07 | `Multitasking Overview` | Offene Fenster + 3 Arbeitsbereiche | P2 | V4.0 | VERIFIED | `MainWindow.xaml/.cs` | Live-Screenshot `v40-multitasking-r2.png` | Icon-Karten statt Live-Thumbnails | DWM-Thumbnails prüfen (V5.3) |
| DSK-08 | `Sound System` | Optional, lautlos-als-Standard, native Windows-Aliases | P3 | V5.2 | IMPLEMENTED | `WindowsSoundService.cs` | Build bestanden; Toggle in Settings | Noch kein eigener Audio-Soundset | Custom WAVs (optional) |
| DSK-09 | `Shortcut Manager` | 5 Profile, Konflikterkennung, JSON Export/Import | P2 | V5.1–5.2 | VERIFIED | `NoxShortcutRegistry.cs`, `SettingsView.xaml.cs` | Unit-Tests (`ExportImport` + Notfall-Schutz) | Import-UI-Dialog offen | Import-Dialog (V5.3) |
| DSK-10 | `Immersive Exit` | `Zurück zu Windows`, `Strg+Alt+Umschalt+X` + `F12`, Tray, Recovery | P0 | V4.0–5.3 | VERIFIED | `WindowsShellIntegrationHost.cs` | 8/8 Hotkeys `True` + Recovery OK | — | — |
| DSK-12 | `Windows-Taste → Start` | Solo-`Win`-Tap öffnet/schließt `Nox Start Menu` (`WH_KEYBOARD_LL` + Mask `0xE8`, kein Keylogger) | P0 | V5.3 | IMPLEMENTED | `WinKeyTapStateMachine.cs`, `WindowsWinKeyInterceptor.cs` | Unit-Tests 6 Szenarien + Live-Toggle | Physischen Hardware-Taste manuell testen | Interaktive Abnahme |
| DSK-13 | `Nox Start Menu` | Profil, Suche, Angeheftet, Alle Apps + Pin/Unpin, Workspaces, Power | P1 | V5.3 | VERIFIED | `MainWindow.xaml/.cs` | Live-Screenshot `v53-startmenu.png` (`178,8 MB`, `0 %` CPU) | Zuletzt verwendete Dateien offen | Recent-Files-Sektion |
| DSK-14 | `Nox Power Center` | Klare Trennung Nox vs. Windows, kein `/f` | P1 | V5.3 | VERIFIED | `WindowsPowerActionsService.cs` | `IsHibernateSupported` + `v53-powercenter.png` | Shutdown/Restart nicht automatisiert ausgelöst | Manueller Test |
| DSK-15 | `Nox Mode Center` | Kombinierbare Modi (`Night`, `Focus`, `Battery`, `Gaming`) + Hysterese | P3 | V5.3 | VERIFIED | `NoxModeCenter.cs` | Unit-Tests + `v53-modecenter.png` | System-Nachtlicht über Windows-Fallback | Zeitplan-UI in Settings |
| DSK-16 | `Top Bar & Kalender` | Nox-Startbutton, `Modi`, klickbare Uhr → Monatskalender, Power-Icon | P4 | V5.3 | VERIFIED | `MainWindow.xaml/.cs` | `v53-calendar.png` (`Dezember 2026`, Tag `25`) | — | — |
| DSK-17 | `Windows Update/Security` | Schreibgeschützte Delegation (Edition, Build, Reboot, Defender, Firewall) | P3 | V5.3 | VERIFIED | `WindowsSystemStatusService.cs`, `SettingsView` | Integrationstest bestanden | Drittanbieter-AV nur indirekt erkennbar | — |
| DSK-11 | `Gaming Engine` | Roblox-/Spiele-Erkennung, reversibler Gaming-Modus | P2 | V3.0 | IMPLEMENTED | `GamingMonitorService.cs`, `GamingView` | Unit-Test (Roblox-Erkennung) | Live-Roblox-Test & FPS offen | Echter Roblox-Lauf (V5.3) |

## Entwicklungsstände und Ausblick
| ID | Bereich | Status | Zielphase |
|---|---|---|---|
| FUT-01 | `Nox Intelligence V6.0` (`NoxModelEngine`, `NoxContextEngine`, `NoxResearchEngine`, `UsageTracker` Limits, Provider-Adapter) | PARTIAL (Architektur, Routing, Limits & UI verifiziert; Live-Cloud-API, Live-Ollama & Websuche-API offen) | V6.0 / V6.3 |
| FUT-02 | `Nox Voice, Memory & Personality (V6.1)` (Identity, 7 Profile, 3 reale OneCore-TTS-Stimmen, Push-to-Talk, Memory/Tasks/Projects SQLite, Voice Sphere) | VERIFIED (Unit-Tests + Live-Screenshots + reale OneCore-Erkennung; Wake Word = `UnavailableNoLocalEngine`, Mikrofon-Abnahme manuell) | V6.1 |
| FUT-03 | `Agents, Skills, MCP & Automation (V6.2)` (`NoxMasterAgent`, MTP, 12 Profile, 5 Disk-Skills, `McpStdioClient` JSON-RPC 2.0, Supervisor + Approvals, Workflows, `AgentsView`, `SafeCodeExecutionGuard`) | VERIFIED (`66/66` Tests inkl. echtem lokalem MCP-Handshake & Git-Read-Only + Live-Screenshots; Remote-MCP-OAuth offen) | V6.2 |
| FUT-04 | Lokaler MCP-Server, Gateway, MCP Studio, Selbstanalyse, Bewertungslogik, Notfall-Stopp | PARTIAL · [V7-Abnahme](FINAL_AUDIT.md) | V7.0 |
| FUT-05 | `Nox Connect` (WLAN/BLE) + Android + Galaxy Watch8 | PLANNED | V8.0 |
| FUT-06 | `Professional Release` (Installer/MSIX, Code-Signing, Win11 Pro) | PLANNED | V9.0 |
