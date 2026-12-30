# handoff/ARCHITECTURE.md — Architektur-Übergabe

Siehe ergänzend [../ARCHITECTURE.md](../ARCHITECTURE.md) und [../DECISIONS.md](../DECISIONS.md).

## Kurzüberblick für schnelle Einarbeitung
- **Lösung:** `Nox.sln` (Visual Studio Community 2026 kompatibel, 12 Projekte: 10 `src`, 2 `tests`).
- **Central Package Management:** Alle NuGet-Versionen liegen zentral in `Directory.Packages.props`.
- **Plattformunabhängige Schicht (`net10.0`):** `Nox.Contracts`, `Nox.Core`, `Nox.Security`, `Nox.Memory`, `Nox.ApiHub`, `Nox.Intelligence`.
- **Windows-Schicht (`net10.0-windows10.0.22621.0`):** `Nox.Platform.Windows`, `Nox.Design` (`UseWinUI=true`), `Nox.Recovery` (OHNE WinUI!), `Nox.Desktop` (`Nox.exe`, WinUI 3 unpackaged, `win-x64`).
- **DI-Container:** `src/Nox.Desktop/Services/NoxAppHost.cs` verdrahtet alle Dienste als Singletons.
- **UI-Navigation:** `MainWindow.xaml.cs` verwaltet 6 Ansichten (`HomeView`, `LauncherView`, `ControlCenterView`, `IntelligenceView`, `MemoryView`, `SettingsView`) über ein Floating Glass Dock.
- **Persistence:**
  - `%LocalAppData%\Nox\config\settings.json` (+ `.bak`)
  - `%LocalAppData%\Nox\data\nox-memory.db` (SQLite WAL)
  - `%LocalAppData%\Nox\logs\nox-YYYYMMDD.jsonl` (secret-bereinigt)
  - API-Schlüssel: ausschließlich Windows Credential Manager (`Nox/AI/<provider-id>`).
