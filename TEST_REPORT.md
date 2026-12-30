# Current V8 verification — 30 December 2026

> **Additional verification:** The security-scan update at [b96ddba](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/b96ddba3aca639463ef33462701a731b48379954) passed [Windows CI run 52742218576](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52742218576): 86 unit tests, 22 integration tests, 0 build errors, 49 warnings, safety scan passed. See the [maintenance log](docs/MAINTENANCE_LOG.md) and current workflow runs for later commits.

**Version:** `0.8.0-connect-preview`  
**Verified commit:** [`78ed86f`](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/78ed86fc4a1e08ed9a6c8a53b77e9b8e27d5b09a)

| Check | Result | Evidence |
| --- | --- | --- |
| Windows Release x64 build | Passed (0 errors, 49 warnings) | [Windows CI](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52740978838) |
| Unit tests | 86 passed | Same CI run |
| Integration tests | 22 passed | Same CI run |
| Existing safety and secret scan | Passed | Same CI run (not a comprehensive security audit) |
| Portable ZIP build, required files, checksum and archive extraction | Passed | [Packaging CI](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52740978864) |
| Fresh Windows profile launch from packaged ZIP, recovery and UI smoke tests | Pending | Manual testing required |
| Signed installer and automatic updates | Not implemented / verified | Preview remains unsigned |

The checks above apply to the specified commit only. Subsequent commits require a new CI run. Passing tests do not establish that all workflows are bug-free. Historical reports below describe earlier versions.

---

# Nox V7.0 · Testergebnisse für `0.7.0-evolution`

Am 26. Dezember 2026 wurden alle 17 Projekte mit .NET SDK `11.0.101` für x64 neu gebaut. Das [Build-Dokument](BUILD.md) enthält die Befehle.

| Konfiguration | Fehler | Analysewarnungen | Unit | Integration | Übersprungen |
|---|---:|---:|---:|---:|---:|
| Debug | 0 | 42 | 59/59 | 16/16 | 0 |
| Release | 0 | 42 | 59/59 | 16/16 | 0 |

## Prüfumfang

- Der ursprüngliche Release-Build scheiterte mit `CS0234`. Die Referenz auf `Nox.Intelligence` fehlte. Das Serverprojekt war weder in der Solution noch als Abhängigkeit der Tests enthalten.
- Ein zwischenzeitlicher Debug-Lauf meldete den internen XAML-Fehler `WMC9999`. Der Neuaufbau mit `-t:Rebuild` lief anschließend in beiden Konfigurationen erfolgreich durch.
- `V70McpAndEvolutionTests` prüft Versionsmetadaten, Namespace-Schutz, Gateway, Ablehnungen, Redaktion, Plugin-Manifeste, lokale Skills, Bewertungslogik, Update-Kandidaten, Stopp und vorbereitete Geräteverträge.
- `V70McpServerIntegrationTests` startet die echte EXE. Geprüft werden der Verbindungsaufbau, der Katalog, die Health-Ressource, Projektauswahl, JSON-Antworten, Berechtigungsgrenzen, ungültige Argumente, unbekannte Werkzeuge und der Abbruch der Analyse.
- In einem zusätzlichen StdIO-Lauf über die Server-EXE im Desktop-Ausgabeordner antworteten alle sieben Werkzeuge mit lesbarem JSON. Der Projektstatus meldete 17 Projekte und 142 C#-Dateien. Die Selbstanalyse lieferte drei allgemeine Vorschläge.
- In einem zweiten Arbeitsverzeichnis bestanden 12 Unit- und 5 Integrationstests mit dem Filter `FullyQualifiedName~V70|FullyQualifiedName~V62`. Die Rücknahme des Patches wurde gegen `7d2ad90` geprüft.
- Zwei automatisierte Release-Starts mit `--smoke-exit-ms=9000` endeten mit Exitcode 0. Das Startprotokoll nennt `0.7.0-evolution`. Das bestehende Absturzprotokoll vom 25. Dezember blieb unverändert. [Messwerte](PERFORMANCE_REPORT.md)
- Recovery meldete nach beiden Läufen null laufende Nox-Instanzen, aktiven Explorer und deaktivierten Nox-Autostart.

Siehe [Abnahme](FINAL_AUDIT.md) für verbleibende manuelle Prüfungen.

---

# Archiv · V6.2 (`0.6.2-agents`)

- **Datum:** 2026-12-25
- **Builds (`x64`, 16 Projekte):** `Debug` **`0 Fehler`** · `Release` **`0 Fehler`** (`Nox.Desktop` Release nach Header-Fix: `0 Fehler`, `19` optionale `CA*`-Warnungen)
- **Automatisierte Tests (`Release`):** **`66 / 66` bestanden** (`53` Unit + `13` Integration)

## Neu in V6.1 (`V61PersonalIntelligenceTests.cs` — 7 Unit-Tests) — `PASSED`
- `IdentityCoreReportsHonestCapabilitiesAndModelTransparency`
- `PersonalityEnginePreservesSafetyAcrossAllProfiles` (7 Profile)
- `MemoryIntelligenceBlocksPoisoningSecretsAndSeparatesProjects`
- `TaskAndProactiveEnginesRespectRecurrenceQuietHoursAndCooldown`
- `VoiceRouterProtectsCriticalActionsAndWakeWordUsesCooldown`
- `VisionFoundationPreventsFakeImageAnalysis`
- `SqliteMemoryStoreSupportsV61MetadataTasksAndProjects`

## Neu in V6.2 (`V62AgentSystemTests.cs` 6 Unit + `V62PlatformIntegrationTests.cs` 2 Integration) — `PASSED`
- `AgentProfilesAndRoutingCoverAllTwelveSpecializations` — `PASSED`
- `MasterAgentExecutesMtpAndSupervisorEnforcesGlobalStopAndApprovals` (inkl. SQLite `Cancelled`-Persistenz!) — `PASSED`
- `SkillEngineLoadsValidDiskSkillsAndBlocksPoisonedOrHighPrivilegeSkills` (`5` echte Skills von Disk!) — `PASSED`
- `AutomationEngineEnforcesIdempotencyAndBlocksCriticalRules` — `PASSED`
- `KnowledgeAndLearningKeepTrustBoundariesAndToolMetadataGuards` — `PASSED`
- `VoiceRouterAndV70ReadinessContractsWork` — `PASSED`
- `SafeCodeExecutionGuardBlocksTraversalCommandsAndReadsRealGitStatus` (echtes `git status`!) — `PASSED`
- `McpStdioClientCompletesRealLocalHandshakeAndEnforcesPermissions` (echter lokaler JSON-RPC-2.0-StdIO-Prozess, `Level1` blockiert, `Level2 + bestätigt` erlaubt + gewrappt!) — `PASSED`

## Während V6.2 entdeckte & behobene echte Bugs
1. `NoxAgentProfiles.Route`: `"projekt"` / `"fehlerlog"` routet jetzt auf `agent.coding` (`Level2AuthorizedFileOrApp`) statt `agent.general`.
2. `NoxVoiceConversationRouter.Route`: Erkennt jetzt auch `"laufenden aufgaben"` (Dativ).
3. `McpStdioClient.ConnectAndDiscoverAsync`: Anführungszeichenbewusster Argument-Parser statt naivem `.Split(' ')`.
4. `McpStdioClient.CallToolAsync`: Setzt `IsUntrustedOrigin: !userConfirmed`, damit explizit bestätigte Level-2-Aufrufe durchgehen (Ergebnis bleibt weiterhin gewrappt).
5. `NoxMasterAgent.ExecuteSafePlanAsync`: Speichert bei aktivem globalem Stopp sauber `RunState = Cancelled` statt `TaskCanceledException`.
6. `IntelligenceView.xaml`: Zweizeiliger Header verhindert das Rechtsabschneiden von `LocalNetwork`.

## Live-Screenshots (`Release | x64`, 1920×1080)
- `v61-voice.png` (`181,8 MB`, `0 %` CPU, **`3` lokale OneCore-Stimmen** erkannt!)
- `v61-memory.png` (`1105 ms`, `187,8 MB`, `0 %` CPU, 4 Tabs)
- `v62-agents.png` (`186,6 MB`, `93,9 MB` Priv, `0 %` CPU, 8 Tabs + roter `Alle stoppen`-Button)
- `v62-intelligence-fixed.png` (`1082 ms`, `195,5 MB`, `0 %` CPU, Header ungekürzt!)
- `v62-diagnostics.png` (`1135 ms`, `192,9 MB`, `0 %` CPU, `0.6.2-agents · Vertrag 1.8.0 · Module: 20 · 8/8 Hotkeys True`)

## Sicherheit & Recovery
- `scripts/verify-safety.ps1`: **`ExitCode 0`**, `explorer.exe` aktiv (`PID 7748`), Autostart deaktiviert, `asInvoker`, **`0` API-Schlüssel im Quellcode**.
- `Nox.Recovery.exe --status`: **`ExitCode 0`**, `0` laufende Prozesse, `startup-crash.log` **`False`**.

## Ehrlich als `NOT TESTED` / `BLOCKED` klassifiziert
- Bezahlte Cloud-KI-APIs (OpenAI/Gemini/Anthropic) — `NOT TESTED` (nur Mock-HTTP).
- Lokales `ollama serve` — `NOT TESTED` (nicht gestartet/installiert).
- Remote-MCP mit OAuth — `BLOCKED` / geplant (V6.2 unterstützt lokale StdIO-Server).
- Live-Websuche-API — `NOT TESTED` / `Unavailable` (keine erfundenen Quellen).
- Kontinuierliche lokale Wake-Word-Engine (`Nox` / `Hey Nox`) — `BLOCKED` (`UnavailableNoLocalEngine`, Push-to-Talk aktiv).
- Interaktive Spracherkennung mit Mikrofon (inkl. `ms-settings:privacy-speech`), physische `Win`-Taste, `Win+L`, Herunterfahren/Neustart — manuelle Abnahme durch einen menschlichen Reviewer erforderlich.
