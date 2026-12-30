# TASKS.md — Aufgabenübersicht

Aktuell gelten der [V8-Projektstand](PROJECT_STATE.md), die [Aufgabenliste](TASK_TRACKER.md) und [Nächsten Schritte](NEXT_STEPS.md). Die [frühere V7-Abnahme](FINAL_AUDIT.md) bleibt ein historischer Nachweis.

## Erledigt (Phase 0–5 Foundation)
- [x] Hardware-, OS- und Toolchain-Analyse (`Phase 0`)
- [x] Architektur-Recherche (Apple HIG Liquid Glass, Microsoft Learn WinUI 3, KI-APIs)
- [x] Repository-Struktur, `Nox.sln`, `Directory.Build.props`, `Directory.Packages.props`, `.vscode/*` (`Phase 1`)
- [x] `Nox.Contracts`, `Nox.Core`, `Nox.Security`, `Nox.Memory` (`Phase 1`)
- [x] `Nox.Platform.Windows` (Telemetrie, Audio COM, Netzwerk, Apps, Credential Manager, DPAPI, Tray, Hotkeys, Autostart) (`Phase 2/4`)
- [x] `Nox.Recovery` ohne WinUI-3-Abhängigkeit (`Phase 2`)
- [x] `Nox.Design` (Tokens, Glass/Mica/Fallback, Motion) + Nox-Icons (`Phase 3`)
- [x] `Nox.Desktop` (`Nox.exe`) mit 6 funktionsfähigen Ansichten (`Phase 2–5`)
- [x] `Nox.ApiHub` & `Nox.Intelligence` (Provider-Adapter, Streaming, Offline-Diagnose, Tool-Registry) (`Phase 5`)
- [x] Unit- & Integrations-Testprojekte erstellt (`Nox.UnitTests`, `Nox.IntegrationTests`)
- [x] Sicherheits- & Build-Skripte (`scripts/*.ps1`)
- [x] Persistent Memory & Projektübergabe Dokumentation angelegt

## Historische Planung ab Phase 6

Die folgenden Punkte stammen aus der Foundation-Planung. Der aktuelle Stand steht in [TASK_TRACKER.md](TASK_TRACKER.md).
- [x] **Phase 6 — Nox Browser:** WebView2 Evergreen (`159.0.4402.78`) als isoliertes Browser-Modul integrieren
- [ ] **Phase 7 — Nox Gaming & Performance:** Prozessbasierte Spielerkennung, Gaming-Modus-Banner, echte Vorher/Nachher-Messungen
- [x] **Phase 8 — Nox SDK:** NuGet-fähiges SDK-Projekt + mindestens eine eigenständige Beispielanwendung (z. B. Nox Notes)
- [ ] **Phase 9 — Nox Developer & Self-Diagnostics:** 14-stufiger kontrollierter Reparatur-Workflow mit Git-Branching & Rollback
- [ ] **Phase 10 — Security, Installer & Update:** Setup/MSIX-Pipeline, SHA-256-Prüfsummen, Signatur-Strategie
- [ ] **Phase 11 — Android (Nox Mobile):** Kotlin + Jetpack Compose Grundgerüst
- [ ] **Phase 12 — Wear OS (Nox Watch):** Compose for Wear OS & Tiles
- [ ] **Phase 13 — Nox Connect:** Sichere lokale Gerätevernetzung (WLAN/BLE)
- [ ] **Phase 14 — Final Audit:** Vollständige Sicherheits-, Performance- und Qualitätsprüfung
