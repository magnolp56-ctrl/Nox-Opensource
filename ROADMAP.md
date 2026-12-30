# ROADMAP.md — Nox Entwicklungsroadmap (V2.0 → V9.0)

> **Current V8 preview:** See [current project state](PROJECT_STATE.md) and [maintenance log](docs/MAINTENANCE_LOG.md). Priorities: verified portable distribution, clean Windows startup and recovery, then signed updates, LAN acceptance and localization. Earlier V2–V7 descriptions and commit references are historical development notes, not current release evidence.

**NOX — ONE INTELLIGENCE. EVERY DEVICE.**

## Abgeschlossene / konsolidierte Phasen
- **V2.0 (`foundation-v0.1.0`, `6b66bfc`):** Architekturfundament, `Nox.Contracts`, `Nox.Core`, `Nox.Security`, `Nox.Memory`, `Nox.ApiHub`, `Nox.Intelligence`, `Nox.Platform.Windows`, `Nox.Recovery`, Projektübergabe.
- **V3.0 (`advanced-v0.2.0`, `91c411f`):** `Nox.Browser` (WebView2 Evergreen), `Nox.Gaming` (Roblox-Erkennung), `Nox.SDK`, `Nox.Apps.Notes`, Event Bus, Notification Center, 12 KI-Tools, GPU-/Prozess-/Energie-Integration.
- **V4.0 (`desktop-v0.4.0`, `4d7f011`):** 10-Layer Liquid-Glass-Desktop, Material System 2.0, Wallpaper Engine (6× 1080p), Dock 2.0, 38px System Bar, Kontrollzentrum 2.0, WMI-Helligkeit, Spotlight-Suche, Multitasking.
- **V5.1 (`ecosystem-v0.5.1`, `b173858`):** `NoxAppRouter`, interne Dateizuordnungen, `NoxShortcutRegistry`, `Nox Explorer`, `Nox Terminal`, `Nox System Monitor`, `Nox Settings` (20 Kategorien), `Nox App-Manager`, `Nox Notes`, `Nox Rechner`, `Nox Galerie`, `Nox Diagnose`, `Nox Ausführen`.
- **V5.2 FINAL (`v5.2-final`):** Signature Design Language (`Obsidian #08090C` → `Violet #8B75FF`), suchbare Settings + Nicht stören + Sound-System, Explorer-Tastenkürzel, Terminal Split-Panel, System Monitor Rasterlinien, Fuzzy DE/EN-Suche, zweiter Notfall-Hotkey (`Strg+Alt+Umschalt+F12`), Shortcut JSON Export/Import, reale Terminal-/Netzwerk-/Safety-Integrationstests, `MASTER_CHECKLIST.md`.

## Historischer Entwicklungsstand V7.0

V7.0 integriert MCP Studio, einen lokalen Server, das Gateway, die Selbstanalyse und den gemeinsamen Notfall-Stopp. Die [Abnahme](FINAL_AUDIT.md) unterscheidet vorhandene Funktionen von offenen Anforderungen.

## Frühere Planungsziele und verbleibende Arbeiten

Die Abschnitte V5.3 bis V6.2 beschreiben frühere Ziele. Den aktuellen Status enthält die [Checkliste](MASTER_CHECKLIST.md).
### V5.3 — Application Integration, Stability & Quality
- Pop-out/Standalone-Fenster-Modus für Kern-Apps (wo RAM-Budget es erlaubt), `Nox Media`, `Nox Calendar`, `Nox Capture`, `Nox Clipboard`.
- Echtes ConPTY-Rendering für interaktive Fullscreen-TUIs (`vim`, `htop`, PowerShell-PSReadLine).
- Interaktive End-to-End-UI-Tests (Drag-and-Drop, Dock-Sortierung, Custom-Wallpaper-Picker, Multi-Monitor, 125 %/150 %-DPI).
- Bereinigung verbleibender optionaler Code-Analysis-Hinweise (`CA1001`, `CA1305`, `CA1822`).

### V6.0 — Advanced Intelligence
- Natives Tool-Calling-JSON-Protokoll für OpenAI/Gemini/Anthropic/Ollama inkl. Level-2/3-Bestätigungsdialog.
- Live-Verification mit echtem `ollama serve` (`qwen2.5:3b`) und optionalem Cloud-API-Schlüssel.
- Modellverwaltung, Token-/Kostenlimits und Fallback-Routing im Produktivbetrieb.

### V6.1 — Voice, Memory & Personality
- Lokale Wakeword-Erkennung („Nox“), Push-to-Talk, STT/TTS mit sichtbarer Mikrofonanzeige.
- Erweitertes kontrollierbares Gedächtnis (Tagging, Export, Verschlüsselung, Lösch-Workflows).

### V6.2 — Agents, Tools & Automation
- Programmier-, Recherche- und Diagnose-Agenten auf Basis von `NoxToolRegistry` + `IPermissionBroker`.

### V7.0 — Controlled Self-Improvement
- Der 14-stufige [Zielablauf](docs/EVOLUTION_ARCHITECTURE.md) ist teilweise umgesetzt. Der durchgängige Ablauf von der isolierten Änderung bis zum geprüften Rollback bleibt offen.

## Spätere Versionen

### V8.0 — Connected Device Ecosystem
- `Nox.Connect` (lokales WLAN/BLE, verschlüsselte Kopplung), Android (`mobile/android`, Jetpack Compose), Samsung Galaxy Watch8 (`mobile/wear`, Compose for Wear OS + Tiles).

### V9.0 — Professional Release
- Abschluss-Sicherheits- & Performance-Audit, Installer/MSIX + SHA-256 + echtes Code-Signing-Zertifikat, Windows 11 Pro Validierung, Installation auf einem primären Windows-11-PC.
