# Nox V7.0 · Integrationsbericht vom 26. Dezember 2026

> **Historical V7 record.** The measurements, checkmarks and conclusions below apply to the originally documented version only. For the current V8 preview, see [PROJECT_STATE.md](PROJECT_STATE.md), [TEST_REPORT.md](TEST_REPORT.md) and [docs/MAINTENANCE_LOG.md](docs/MAINTENANCE_LOG.md).

**Gesamtstatus PARTIAL** · Das Hauptprojekt baut und startet als `0.7.0-evolution`. Die vollständige V7-Freigabe steht aus.

## Herkunft der Quellen

| Speicherort | Befund |
|---|---|
| `<repo>` | Maßgebliche Solution. `main` enthielt in `7d2ad90` bereits 19 geänderte Dateien gegenüber `320333c`, darunter V7-Verträge, MCP Core, Server, Evolution, WinUI-Ansicht und Tests. |
| [GitHub · Nox](`<remote-repository>` (commit `7d2ad90`)) | `main` zeigte bei der Prüfung auf denselben Commit. Kein Push oder Release. |
| `<previous-local-workspace>\Nox` | `0.2.0-advanced`, Commit `91c411f`. Git bestätigt ihn als Vorfahren von `7d2ad90`. Keine neueren Quellen zum Zusammenführen. |
| `<local-empty-directory>` und `Nox-Core` | Bei der Prüfung leer. |
| `<local-empty-directory>` | Leeres Git-Arbeitsverzeichnis ohne Commit. |
| `<repo>\nox` | Eigenständiges Repository `1e91b9b` mit ausschließlich `.gitattributes`. Unverändert und vom Integrationscommit ausgenommen. |

Die Prüfung umfasste Branches, Worktrees, Stashes, Reflog und unerreichbare Objekte im Hauptrepository. Die Dateisuche nach Nox-Solutions, Projektdateien, V7-Quellen und Archiven in den geprüften Entwicklungs-, Dokument-, Desktop-, Download-, lokalen  und Temp-Ordnern ergab keinen neueren V7-Quellbaum. Es wurden keine fremden Binärdateien gestartet oder alternative Projektordner ersetzt.

Der Git-Ausgangsstand und ein ZIP der versionierten Dateien liegen in `<local-backup-directory>`. Das Haupt-Bundle wurde mit `git bundle verify` geprüft. Es enthält die vollständige Git-Historie des Ausgangsstands. Ignorierte Build-Ausgaben und persönliche Laufzeitdaten sind nicht Teil dieser Quellsicherung.

## Integration

Die Ausgangsdokumentation nannte noch V6.2. Der erste Release-Build scheiterte am fehlenden Verweis auf `Nox.Intelligence`. Außerdem fehlte der Server in der Solution. Die [Änderungsliste](CHANGELOG.md) beschreibt die Reparaturen. Ein Abgleich divergierender V7-Zweige war nicht erforderlich.

Der [Testbericht](TEST_REPORT.md) enthält die Ergebnisse für alle 17 Projekte. In einem separaten Git-Worktree mit Leerzeichen und Umlaut im Pfad wurde der Code-Patch auf `7d2ad90` angewendet. Der Release-Build und alle 17 ausgewählten V6.2-/V7-Tests bestanden. Nach dem Rückwärtspatch meldeten `git diff` und `git status` keine Änderungen. Der temporäre Worktree wurde aus der Git-Verwaltung entfernt. Wegen langer Dateipfade verblieben Dateien im lokalen Testordner außerhalb des Projekts.

## Abnahmekriterien

| Nr. | Prüfung | Status | Nachweis oder Grenze |
|---|---|---|---|
| 1 | Nox startet | VERIFIED | Zwei Release-Starts, beide mit protokolliertem regulärem Ende und Exitcode 0. |
| 2 | Bestehende Funktionen | VERIFIED | Die automatisierten Regressionstests bestanden in beiden Konfigurationen. |
| 3 | MCP Client | VERIFIED | Lokale StdIO-Sitzungen mit Testserver und nativer EXE. |
| 4 | MCP Server | VERIFIED | Initialisierung, Katalog, Status und Diagnoseressource im lokalen Umfang. |
| 5 | Gateway | VERIFIED | Tests für Namespace, Sitzung, Richtlinien, Redaktion und Stopp. Der native Aufruf verwendet das Gateway. |
| 6 | Erlaubte Aufrufe | VERIFIED | Versions- und Projektabfragen mit Bestätigung. |
| 7 | Abgelehnte Aufrufe | VERIFIED | Fehlende Sitzung, unbekanntes Werkzeug und unzureichende Freigabe. |
| 8 | Eingabeprüfung | VERIFIED | Ungültiges JSON und unzulässige Argumente für die sieben parameterlosen Werkzeuge. |
| 9 | Skills | VERIFIED | Fünf mitgelieferte Skills, ungültige Inhalte und Deaktivierung beim Neuladen geprüft. |
| 10 | Plugins | PARTIAL | Manifestprüfungen und lokale Skills vorhanden. Keine vollständige Installation ausführbarer Fremdpakete. |
| 11 | Agentenabbruch | VERIFIED | Supervisor, Abbruchsignal, gesperrtes Gateway und Zurücksetzen automatisiert geprüft. |
| 12 | Isolierte Entwicklung | PARTIAL | Git-Worktree praktisch erprobt. Die autonome Einrichtung in der Anwendung fehlt. |
| 13 | Regression | VERIFIED | Je 75 erfolgreiche Tests in Debug und Release. |
| 14 | Rücknahme | PARTIAL | Quellpatch zurückgenommen. Kein Rollback eines installierten Updates. |
| 15 | Recovery | PARTIAL | Statuswerkzeug und Konfigurations-Backup geprüft. Datenbank- und Update-Wiederherstellung offen. |
| 16 | Sicherheitsgrenzen | PARTIAL | Lokale Prüfungen bestanden. Externe Authentifizierung und Signaturkette offen. |
| 17 | Ressourcen | VERIFIED | [Zwei Messungen](PERFORMANCE_REPORT.md) zu Startzeit, RAM und CPU. |
| 18 | Rückkehr zu Windows | PARTIAL | Explorer lief nach beiden Starts. Physische Hotkeys und Fehlerfälle stehen aus. |

## Prüfgrenzen

`scripts/verify-safety.ps1` endete mit Code 0. Der Musterscan meldete keine Treffer, die Windows-Shell war `explorer.exe`, das Manifest nutzte `asInvoker` und der Nox-Autostart war aus. Der Dienst `WinDefend` meldete `Stopped`. Das Windows-Sicherheitscenter führte auch ein Drittanbieter-Virenscanner. Die Prüfung änderte keine Dienste und bewertet nicht den Schutzstatus des Geräts.

`dotnet package list --project Nox.sln --include-transitive --vulnerable --no-restore --format json` meldete für 17 Projekte keine bekannten verwundbaren Pakete. Eine vollständige Lieferkettenprüfung steht aus.

Die Ergebnisse beziehen sich auf den lokal geprüften Quellstand. Die Versionsmetadaten der während der Prüfung gebauten Dateien nennen den Ausgangscommit `7d2ad90`. Der nach der Prüfung erstellte Integrationscommit enthält denselben Code und die aktualisierten Berichte.

Die [Aufgabenliste](TASK_TRACKER.md) führt fehlende oder gesperrte Funktionen auf. Externe MCP-Dienste, Cloud-Modelle, Mikrofon, reale Mobilgeräte, interaktive UI-Bedienung sowie Installation und Deinstallation waren nicht Gegenstand der automatisierten Prüfung.
