# AGENTS.md — Verbindliche Arbeitsregeln für Nox

Dieses Dokument richtet sich an alle zukünftigen Entwicklungsagenten (Mensch & KI-Assistenten).

## Identität & Schreibweise
- Produktname ausschließlich: **`Nox`** (nicht NOX in Fließtext, außer bewusst als Logo/Claim `NOX — ONE INTELLIGENCE. EVERY DEVICE.`).
- Projektinhaber: **Project Maintainer**.
- Standardsprache UI & Doku: **Deutsch** (Sekundärsprache: Englisch).

## Nicht verhandelbare Sicherheitsregeln
1. Keine Änderungen am Windows-Kernel, Bootloader oder geschützten Systemdateien.
2. Microsoft Defender, Windows Update und UAC niemals deaktivieren oder umgehen.
3. Keine erzwungene Ersetzung von `explorer.exe`.
4. Least Privilege: `Nox.Desktop` läuft als `asInvoker` (keine unnötigen Adminrechte).
5. Autostart bleibt während der Testphase standardmäßig **aus**.
6. API-Schlüssel und Zugangsdaten **niemals** in JSON, SQLite, Logs, Dokumentation oder Git speichern — ausschließlich im Betriebssystem-Schlüsselspeicher (`ICredentialStore` / Windows Credential Manager).
7. Sicherheitsentscheidungen laufen deterministisch über `IPermissionBroker` (Level 0–4), niemals allein über ein Sprachmodell.
8. Keine erfundenen Hardwarewerte, keine funktionslosen Platzhalter-Buttons, keine erfundenen Signaturen.

## Arbeitszyklus
`ANALYZE -> PLAN -> IMPLEMENT -> BUILD -> TEST -> REVIEW -> FIX -> DOCUMENT -> COMMIT -> CONTINUE`

## Wichtige Toolchain-Hinweise
- **OS:** Windows 11 Home (Build 22631), x64, 8 GB RAM, Intel Core i3-1115G4, Intel UHD Graphics.
- **.NET SDK:** `11.0.101` (Ziel-TFM der Solution: **`net10.0` LTS** / **`net10.0-windows10.0.22621.0`**).
- **Windows App SDK:** `2.7.2` (unpackaged, Runtime `2.7.2.0` lokal installiert).
- **Hinweis zu `dotnet sln add`:** In .NET SDK `11.0.101` (deutsche Locale) wirft `dotnet sln add` beim zweiten Projekt in demselben Lösungsordner einer klassischen `.sln`-Datei fälschlich einen Duplikatfehler. Neue Projekte daher direkt sauber in `Nox.sln` eintragen (oder in Visual Studio Community 2026 hinzufügen).
- **PowerShell:** Windows PowerShell 5.1 — kein `&&` / `||` in Skripten verwenden.

## Repository-Struktur
- Nox V8.0 Vorschau (`0.8.0-connect-preview`, Vertrag `1.10.0`) liegt in `<repo>`. `PROJECT_STATE.md` und `TASK_TRACKER.md` zeigen den Arbeitsstand. `FINAL_AUDIT.md` dokumentiert den separaten V7-Stand.
- `src/Nox.Connect` enthält den lokalen Gerätekanal. Tests verwenden Loopback und temporäre Identitäten. Die Anwendung startet den Empfang nur auf ausdrückliche Anforderung.
- `src/Nox.McpServer` ist das lokale StdIO-Programm. Desktop und Integrationstests beziehen es über Projektreferenzen aus derselben Build-Konfiguration.
- `src/Nox.Contracts` bis `src/Nox.Intelligence`: Plattformunabhängige `net10.0`-Bibliotheken.
- `src/Nox.Platform.Windows`, `src/Nox.Design`, `src/Nox.Recovery`, `src/Nox.Desktop`: Windows-Bibliotheken und Anwendungen.
- `tests/unit/Nox.UnitTests`, `tests/integration/Nox.IntegrationTests`: xUnit-Tests.
- `handoff/`: Vollständiger Übergabeordner für künftige Mitwirkende.
