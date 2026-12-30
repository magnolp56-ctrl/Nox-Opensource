# CHANGELOG.md

## Unreleased — public repository maintenance (30 December 2026)

- Clarified download and quick-start instructions, added automatic Windows portable preview builds and a manually gated prerelease process.
- Hardened repository secret scanning to omit matching secret values from CI logs; documented matching test results.
- Added a concise project overview, contributor entry points and a separate [maintenance log](docs/MAINTENANCE_LOG.md).
- Aligned current-state documentation with V8. The runtime package version is unchanged; signed setup, automatic in-app updates and fresh-profile release validation remain open.

## [0.8.0-connect-preview] — 2026-12-26 · V8.0 Windows-Vorschau

- [Nox Connect](docs/NOX_CONNECT.md) ist als 18. Projekt eingebunden. Die Geräteansicht öffnet sich über Einstellungen, App-Launcher und Suche.
- Zwei Windows-PCs können eine Einladung als Text oder QR-Bild übernehmen, sich per Einmalcode koppeln und die Verbindung testen. Die Freigabe einzelner Texte und der Widerruf sind getrennt bedienbar.
- Die Windows-Identität liegt im CNG-Schlüsselspeicher. DPAPI schützt die Geräteliste. Der Offline-Modus und der gemeinsame Notfall-Stopp beenden den Empfang.
- Die Vertragsversion steigt auf `1.10.0`. Der [Testbericht](TEST_REPORT.md) grenzt die automatisierten Nachweise von der ausstehenden Geräteabnahme ab.

## [0.7.0-evolution] — 2026-12-26 · V7.0 in Entwicklung

- Die V7-Quellen aus `7d2ad90` sind jetzt in der Solution integriert. Der Build enthält den lokalen MCP-Server, die Integrationstests referenzieren auch `Nox.Intelligence`.
- Diagnose, Einstellungen und Evolution zeigen Nox V7.0 und die technische Version. Die Vertragsversion bleibt `1.9.0`.
- MCP-Server und Studio teilen sich den Katalog. Der Server prüft Sitzungszustand und Eingaben, verwendet das Gateway und unterstützt `resources/read` für die Diagnose. Der Client behandelt Protokollfehler als Fehlschläge.
- Die Selbstanalyse läuft auf Anforderung und lässt sich abbrechen. Die Ansichten für Agenten und Evolution nutzen denselben Notfall-Stopp. Lokale Skills werden vor der Aktivierung geprüft.
- [Abnahmestand](FINAL_AUDIT.md) und [Testbericht](TEST_REPORT.md) führen die verbleibenden Einschränkungen auf.

## [0.6.2-agents] — 2026-12-25 (Gemini Helium — Runde 9: Master Agent, MTP, Skills, MCP Hub & Supervisor)

### Hinzugefügt / Behoben
- **Verträge (`Nox.Contracts`, `Directory.Build.props`):** Bump auf `0.6.2-agents` / Vertrag `1.8.0`; `AgentSystemContracts.cs` (MTP-Phasen, 12 Spezialisierungen, Supervisor-Limits, Skills, MCP, Tool-Metadaten, Approvals, Automation, Workflows, Knowledge, Learning + **V7.0-Readiness** `NoxEvolutionProposal` / `INoxEvolutionAnalyzer`).
- **Agent Intelligence (`Nox.Intelligence`):**
  - `NoxAgentProfiles.cs`: Alle 12 spezialisierten Agentenprofile + `Route` (einzelner Agent bevorzugt, Multi-Agent-Team nur bei komplexer Architektur/Entwicklung).
  - `NoxMasterAgent.cs`: 10-Phasen-MTP (schlank bei einfachen Aufgaben), persistiert bei globalem Stopp sauber `RunState = Cancelled`.
  - `NoxAgentSupervisor.cs`: Harte Laufzeit-, Tool-, Token- & Kostenlimits, `StopAllAgents()` / `ResetGlobalStop()`, **Approval Center** (`DecideApproval` blockiert `userTriggered = false`).
  - `NoxSkillEngine.cs`: Lädt echte `manifest.json` + `SKILL.md`, blockiert Prompt-Injection, gefährliche Befehle & `Level4+`-Rechtewünsche. **`5` reale Standard-Skills** unter `skills/` (`master-task-protocol`, `advanced-coding`, `security`, `research`, `system-engineering`) + automatischer Copy nach `bin\...\skills\`.
  - `NoxToolRegistryV2.cs`: `NoxToolMetadataCatalog` (Herkunft, Risikoklasse, Timeout, Rekursions-Call-Limit).
  - `NoxAutomationAndWorkflowEngine.cs`: Idempotenz-Schutz gegen Doppelausführung + 2 Read-Only-Workflow-Vorlagen.
  - `NoxKnowledgeAndLearningEngine.cs`: Poisoning-Schutz + explizite Trennung von Erfahrungsspeicherung und Modelltraining.
- **Plattform & Isolation (`Nox.Platform.Windows`):**
  - `SafeCodeExecutionGuard.cs`: Path-Traversal- & Reparse-Point-/Symlink-Schutz, Befehlsrisikoprüfung, `RunGitReadOnlyAsync` mit strukturierter `ArgumentList`.
  - `McpStdioClient.cs`: StdIO-JSON-RPC-2.0-MCP-Client (Spez. `2025-03-26`), anführungszeichenbewusster Argument-Parser, `PermissionBroker`-Vermittlung (`IsUntrustedOrigin: !userConfirmed`), Output-Redaktion & `PromptInjectionGuard`-Wrapping.
- **Persistenz (`SqliteMemoryStore.cs`):** Neue Tabellen `agent_tasks`, `knowledge_entries`, `learning_notes`.
- **UI & Routing (`Nox.Desktop`, `Nox.Core`):** Neue **`AgentsView`** (8 Tabs: `Master / MTP`, `Agenten (12)`, `Coding & Git`, `Skills`, `MCP Hub`, `Workflows`, `Approvals`, `Wissen & Status` + roter `Alle stoppen`-Button), `NoxAppRouter`-Einträge (`agents`/`skills`/`mcp`/`workflow`/`coding`), Voice-to-Agent-Befehle (`stoppe alle laufenden Agenten`, `laufenden Aufgaben`, `analysiere mein Entwicklungsprojekt`), Layout-Fix in `IntelligenceView.xaml` (ungekürztes `LocalNetwork`!).
- **Tests:** **`V62AgentSystemTests.cs`** (6 Unit-Tests) + **`V62PlatformIntegrationTests.cs`** (2 Integrationstests inkl. **echtem lokalem MCP-StdIO-Handshake** & **realem Git-Read-Only-Test**) → **`66 / 66` bestanden**!

## [0.6.1-personal-ai] — 2026-12-25 (`v6.1-personal-ai`, `bd24add`)
- `NoxIdentityCore`, `NoxCapabilityRegistry`, `NoxPersonalityEngine` (7 Profile), `WindowsSpeechSynthesizer` (3 lokale OneCore-Stimmen: `Hedda`, `Katja`, `Stefan`), `WindowsSpeechRecognizer` (Push-to-Talk), `LocalWakeWordEngine` (ehrlich aus), `WakeWordMatcher`, `NoxVoiceConversationRouter`, `NoxMemoryIntelligence` (Poisoning-/Secret-Schutz & Projekttrennung), `NoxTaskEngine` (DST-sichere Wiederkehr & Snooze), `NoxProactiveEngine`, `NoxVisionFoundation`, `AgentPrepContracts.cs`, SQLite-Tabellen `tasks`/`projects` + Metadaten-Migration, `VoiceOverlay`, 4-Tab-`MemoryView`, `SettingsView → Assistenz & Sprache`, `58 / 58` Tests, `4/4` Live-Screenshots (`0%` CPU).

## [0.6.0-intelligence] — 2026-12-25 (Gemini Helium — Runde 7: Browser 2.0 & Unified AI Core)

### Hinzugefügt / Behoben
- **Verträge & Einstellungen (`Nox.Contracts`, `Directory.Build.props`):** Bump auf `0.6.0-intelligence` / Vertrag `1.6.0`; neu: `PermissionLevel.Level5Restricted`, `NoxModelProfile` (`NoxFast`, `NoxBalanced`, `NoxAdvanced`, `NoxMax`, `NoxLocal`, `NoxResearch`), `NoxBrowserWorkspace` (`Personal`, `Development`, `Research`, `Gaming`, `School`, `Business`, `Custom`) sowie Browser-/KI-Konfigurationsfelder (`BrowserVerticalTabs`, `BrowserTrackingProtection`, `BrowserAutoSleepTabs`, `BrowserActiveWorkspace`, `AiModelProfile`, `AiAutoRoutingEnabled`, `AiDailyTokenLimit = 100_000`, `AiDailyCostLimitUsd`).
- **Nox Browser 2.0 (`Nox.Browser`, `BrowserView`):**
  - Arbeitsbereiche (`WorkspaceCombo`), umschaltbare horizontale/vertikale Tabs, `+ Tab`, `+ Privat`, geschlossene Tabs wiederherstellen (`↺`, `Strg+Umschalt+T`, `Strg+T`, `Strg+L`).
  - Reine **Offline-Startseite** (`BuildOfflineStartPageHtml`) ohne Werbung, externe Skripte oder Tracker; **Adressleisten-Fix:** `about:blank`/synthetische Seiten werden weder als `about:blank` angezeigt noch im Verlauf protokolliert (verifiziert in `v60-browser-fixed.png`).
  - **Tracking-Filter** (`utm_*`, `fbclid`, `gclid`, `msclkid`, `mc_cid`, `mc_eid`), **Tab-Ruhezustand** (`TrySuspendAsync`, schützt angeheftete Tabs und laufende Downloads), **Split View** (unabhängiges zweites WebView2 ohne Host-Objekte/WebMessage), **Lese-Modus**, CSS-Zoom (`ExecuteScriptAsync`), `→ Notes`, `Daten löschen` (`ClearBrowsingDataAsync`).
  - **Datenschutz-KI-Sperre:** Private Tabs werden weder im Verlauf protokolliert noch für KI-Zusammenfassungen erfasst (`CanCaptureForAi`).
- **Unified AI Core (`Nox.Intelligence`, `Nox.ApiHub`, `IntelligenceView`, `SettingsView`):**
  - **`NoxModelEngine.cs`:** 6 interne Routing-Profile, `ClassifyTask`, `SelectProvider` (kein stilles Senden sensibler Daten an bezahlte Cloud-Provider im LocalFirst-/Offline-Modus), `RecommendLocalModelForHardware`.
  - **`NoxContextEngine.cs`:** Explizite, entfernbare Kontextquellen mit `SecretRedactor`, Token-Schätzung, Budget-Abwurf und `PromptInjectionGuard`-Wrapping.
  - **`NoxResearchEngine.cs`:** `ResearchConfidence`-Klassifikation und `BuildHonestOfflineReport` (erfindet niemals Suchergebnisse oder Quellen).
  - **`UsageTracker.cs` & `AiProviderHub.cs`:** Tägliche Anfrage-, Token- und Kostensummen inkl. globaler Cloud-Tageslimits (lokale Modelle bleiben stets nutzbar).
  - **`IntelligenceView` & `SettingsView → KI`:** Modellprofil-Auswahl, `Intelligentes Routing aktiv`, Verbrauchsanzeige und Hardware-Empfehlung (`7,78 GB RAM`).
- **Sicherheit (`Nox.Security/PermissionBroker.cs`):** Striktes `Level5Restricted` (stets verweigert, selbst mit `userConfirmed = true`) sowie Session-Grants (`GrantForSession`, `RevokeSessionGrant`, `GetSessionGrants`).
- **Tests & Verifikation:** 6 neue Unit-Tests (`V60BrowserAndIntelligenceTests.cs`, dummy-API-Key-Pattern bereinigt damit `verify-safety.ps1` `0` Warnungen meldet) → **`51 / 51` bestanden** (`40` Unit + `11` Integration), `verify-safety.ps1` `ExitCode 0`, `Nox.Recovery.exe --status` `ExitCode 0`.

## [0.5.3-extended] — 2026-12-25 (Gemini Helium — Runde 6: Start Menu, Power Center, Mode Center & Windows-Taste)

### Hinzugefügt / Behoben
- **P0 — Fix physische Windows-Taste (`WinKeyTapStateMachine` + `WindowsWinKeyInterceptor`):**
  - Erkent Solo-`Win`-Taps ausschließlich wenn Nox im Vordergrund ist (oder das Nox Start Menu offen ist) und der Gaming-Modus AUS ist.
  - Injiziert vor dem `VK_LWIN`-Keyup den unbelegten Dummy-Code `0xE8` (AutoHotkey-Mask-Key-Verfahren), sodass das Windows-Startmenü geschlossen bleibt und sich das **Nox Start Menu** öffnet/schließt.
  - Blockiert niemals `VK_LWIN`-Keydown → **`Win+L`, `Win+Shift+S`, `Win+Tab`, `Strg+Alt+Entf`, `Strg+Umschalt+Esc`** bleiben 100 % nativ! Speichert keinerlei Zeichen-Eingaben (kein Keylogger). Bei Beenden oder Absturz entfernt Windows den Hook automatisch.
- **P1 — `Nox Start Menu` (`StartMenuOverlay`):** Benutzerprofil (konfigurierbar), Live-Suche, `Angeheftet`-Raster (12 Icons), `Alle Apps`-Ansicht (15 Nox-Apps + reale Windows-Apps inkl. Pin/Unpin), Arbeitsbereichs-Wechsel, Footer mit `Nox Settings`, `Modi`, `Zurück zu Windows`, `Energie`.
- **P1 — `Nox Power Center` (`WindowsPowerActionsService`):** Klare Trennung von **Nox-Aktionen** (`Zurück zu Windows`, `Nox neu starten`, `Nox beenden`) und **Windows-Systemaktionen** (`Bildschirm sperren`, `Energiesparmodus`, `Ruhezustand` via `GetPwrCapabilities`, `Bildschirm aus`, `Abmelden …`, `Windows neu starten …`, `Computer herunterfahren …` — regulär, ohne `/f`, abbrechbar per `shutdown /a`, Bestätigungsdialoge!).
- **P3 — `Nox Mode Center` (`NoxModeCenter.cs`):** Kombinierbare Modi (`Night Mode` mit dezentem Wärmefilter + Windows-Nachtlicht-Fallback, `Focus Mode`, `Battery Saver`, `Gaming Mode`, `Windows-Taste → Nox Start Menu`) + regelbasierte Automatisierung mit **Hysterese** (`25 %` → `32 %`) und manueller Übersteuerung.
- **P3 — Windows Update & Sicherheits-Delegation (`WindowsSystemStatusService.cs`):** Schreibgeschützte Anzeige von Edition, Version/Build, ausstehendem Neustart, Defender- & Firewall-Status in `Nox Settings → Updates` + offizielle Fallbacks (`ms-settings:windowsupdate`, `windowsdefender:`).
- **P4 — Upgraded Top Bar & Kalender-Popover:** Klickbares Nox-Logo → Start Menu, `Modi`-Button → Mode Center, klickbare Uhr → Monatskalender (`Dezember 2026`), Power-Icon → Power Center.
- **Tests:** `4` neue Tests (`V53SystemExperienceTests` + `V53PlatformIntegrationTests`) → **`45 / 45` bestanden** (`Release`-Build: **`0` Fehler, `0` Warnungen**!).

## [0.5.2-final] — 2026-12-25 (`v5.2-final`, `19663d7`)
- Signature Design Language, Settings-Suche, DND, Sound, Explorer-Hotkeys, Terminal-Split, Monitor-Raster, F12-Exit, `41 / 41` Tests.
## [0.5.1-ecosystem] — 2026-12-25 (`ecosystem-v0.5.1`, `b173858`)
- Application Router, Explorer, Terminal, System Monitor, Settings (20 Kat.), App-Manager, Notes, Rechner, Galerie, Diagnose, Run.
## [0.4.0-desktop] — 2026-12-25 (`desktop-v0.4.0`, `4d7f011`)
- 10-Layer Liquid Glass Desktop, Wallpaper Engine, Dock 2.0, WMI-Helligkeit.
## [0.2.0-advanced] — 2026-12-25 (`advanced-v0.2.0`, `91c411f`)
## [0.1.0-foundation] — 2026-12-25 (`foundation-v0.1.0`, `6b66bfc`)
