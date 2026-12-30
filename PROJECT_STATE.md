# Nox V8.0 · Current project state (30 December 2026)

**Current version:** `0.8.0-connect-preview`, contract `1.10.0`, 18 projects. This is an unsigned Windows preview, not production-ready or a replacement for Windows.

- [Project overview](docs/PROJECT_OVERVIEW.md) and [public maintenance log](docs/MAINTENANCE_LOG.md)
- [Latest CI runs](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml): verified run [52742218576](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52742218576) passed 108 automated tests (86 unit and 22 integration), with 0 build errors and 49 warnings on its recorded commit.
- [Windows preview packaging](docs/PACKAGING.md): automatic ZIP preparation and checksum verification; a clean Windows profile launch and recovery test remain required before publishing a binary prerelease.
- [Known issues](KNOWN_ISSUES.md) and [next steps](NEXT_STEPS.md) distinguish unverified functions and future work.

## Historical V7 state (26 December 2026)

The record below is preserved as an archive and does not describe the current version.


| Merkmal | Stand |
|---|---|
| Hauptprojekt | `<repo>\nox.sln`, Branch `main` |
| Build und Vertrag | `0.7.0-evolution` und `1.9.0` |
| Ausgangspunkt | `7d2ad90` enthält die ersten V7-Quellen auf Basis von `v6.2-agents` (`320333c`) |
| Module | 15 Produktprojekte und 2 Testprojekte |
| Builds | Debug und Release für x64 jeweils 0 Fehler und 42 Analysewarnungen |
| Tests | Je 59 Unit- und 16 Integrationstests bestanden |
| Laufzeit | Zwei Release-Starts und `Nox.Recovery.exe --status` erfolgreich |

## Integriert

- MCP Studio, lokaler StdIO-Server, sieben lesende Werkzeuge, Health-Ressource und Eingabeprüfung vor der Ausführung.
- Gemeinsamer Notfall-Stopp für Agenten und verwaltete MCP-Verbindungen. Die Selbstanalyse ist abbrechbar und verändert keine Quellen.
- Prüfung lokaler Skills vor Aktivierung und beim Neuladen. Versionsprüfung von Plugin-Manifesten.
- Die V6.2-Funktionen und ihre Regressionstests bleiben erhalten. Die älteren Messwerte stehen separat im [Leistungsbericht](PERFORMANCE_REPORT.md).

## Ausstehend

Die [V7-Abnahme](FINAL_AUDIT.md) und die [Aufgabenliste](TASK_TRACKER.md) beschreiben den Umfang. Remote-MCP, signierte Erweiterungen und ein durchgängiger Update- und Wiederherstellungstest sind noch offen. V8 ist durch Schnittstellen vorbereitet.

**Frühere Checkpoints** `foundation-v0.1.0` (`6b66bfc`) · `advanced-v0.2.0` (`91c411f`) · `desktop-v0.4.0` (`4d7f011`) · `ecosystem-v0.5.1` (`b173858`) · `v5.2-final` (`19663d7`) · `v5.3-extended` (`4d0c600`) · `v6.0-intelligence` (`5da8690`) · `v6.1-personal-ai` (`bd24add`) · `v6.2-agents`
