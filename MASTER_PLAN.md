# MASTER_PLAN.md — Nox Roadmap (Phase 0 bis Phase 14)

| Phase | Titel | Status | Zusammenfassung |
|---|---|---|---|
| Phase 0 | Environment Discovery | Abgeschlossen | Hardware, OS, .NET, VS 2026, Windows App Runtime 2.7.2, WebView2 159.x analysiert |
| Phase 1 | Architecture Foundation | Abgeschlossen | `Nox.sln`, Central Package Management, Contracts, Core, Security, Memory, Build-/Safety-Skripte |
| Phase 2 | Windows Foundation | Abgeschlossen | Native WinUI 3 Shell (`Nox.exe`), Single-Instance, Tray, Hotkey, `Nox.Recovery.exe` |
| Phase 3 | Design Foundation | Abgeschlossen | `Nox.Design`, Nox Farbpalette, `NoxGlassController` (Acrylic/Mica/Fallback), `NoxMotion`, 5 Visual Modes |
| Phase 4 | Desktop Foundation | Abgeschlossen | Home/Desktop, Launcher + Suche, Favoriten/Verlauf, Kontrollzentrum (echtes Audio COM, Netzwerk, Telemetrie), Einstellungen |
| Phase 5 | Intelligence Foundation | Abgeschlossen | `Nox.ApiHub` (8 Provider-Typen, Streaming, Discovery, Fallback, Kostenlimits), `Nox.Intelligence`, Tool-Registry, Offline-Diagnosemodus, Chat + API Hub UI |
| Phase 6 | Nox Browser | Nicht implementiert | WebView2 Evergreen 159.0.4402.78 bereits vorhanden; strikte Prozess-/Rechte-Isolation planen |
| Phase 7 | Gaming & Performance | Nicht implementiert | Prozessbasierte Spielerkennung (Steam/Epic/Roblox), sichere Profile, Vorher/Nachher-Messungen |
| Phase 8 | Nox SDK & Beispiel-App | Vorbereitet | `NoxAppManifest` & `NoxDesignTokenPalette` in `Nox.Contracts` angelegt |
| Phase 9 | Developer & Self-Diagnostics | Nicht implementiert | 15-stufiger kontrollierter Reparaturprozess (separater Branch, Build, Test, Freigabe, Rollback) |
| Phase 10 | Security & Recovery Vertiefung | Vorbereitet | Installer/MSIX, Prüfsummen, Update-Signaturprüfung (ohne erfundene Zertifikate) |
| Phase 11 | Android (Nox Mobile) | Vorbereitet | Kotlin + Jetpack Compose, nutzt plattformunabhängige Nox-Verträge |
| Phase 12 | Wear OS (Nox Watch) | Vorbereitet | Compose for Wear OS, Tiles & Schnellaktionen (Galaxy Watch8 Zielgerät) |
| Phase 13 | Continuity (Nox Connect) | Nicht implementiert | Lokales WLAN/BLE, verschlüsselte Kopplung, Datei-/Kontextsynchronisierung |
| Phase 14 | Final Audit | Nicht implementiert | Umfassender Architektur-, Sicherheits-, Performance- und Qualitätsaudit |
