# handoff/BUILD_INSTRUCTIONS.md — Reproduzierbare Build- & Test-Anleitung

## Voraussetzungen (auf Testgerät bereits vorhanden)
- Windows 11 Home / Pro (x64, Build 22631 getestet)
- .NET SDK `11.0.101` (mit .NET `10.0.16` LTS Runtime)
- Windows App Runtime `2.7.2.0` (x64)
- Optional: Visual Studio Community 2026 (`18.13.2`) oder VS Code

## Befehle (PowerShell 5.1)
```powershell
cd <repo>

# Build (Debug)
.\scripts\build.ps1 -Configuration Debug

# Build (Release)
.\scripts\build.ps1 -Configuration Release

# Alle Unit- & Integrationstests
.\scripts\test.ps1 -Configuration Debug

# Anwendung starten
.\scripts\run.ps1 -Configuration Debug

# Smoke-Test (startet Nox.exe und beendet sich nach 2,5 s automatisch)
.\scripts\run.ps1 -Configuration Debug -SmokeExitMs 2500

# Unabhängigen Recovery-Status prüfen
.\scripts\run.ps1 -Configuration Debug -RecoveryStatus

# Sicherheits- & Secret-Prüfung
.\scripts\verify-safety.ps1
```

## Wichtige Hinweise
- Keine Administratorrechte erforderlich.
- Bei Hinzufügen neuer Projekte zu `Nox.sln` wegen eines `.NET 11.0.101` `dotnet sln add`-Bugs (de-DE Locale) das Projekt in Visual Studio oder direkt in `Nox.sln` eintragen.
