# Build & Test Guide (`0.8.0-connect-preview`)

# Quick Install (Per-User, No Admin)

```powershell
# Build, package, verify SHA-256, and install to %LOCALAPPDATA%\Programs\Nox
.\scripts\install.ps1 -FromSource

# Or via CMD wrapper
scripts\install.cmd -FromSource

# Uninstall (keeps %LOCALAPPDATA%\Nox unless -RemoveData is added)
.\scripts\install.ps1 -Uninstall
```

## Requirements

- **Windows 11 (x64)**
- **.NET 10 SDK** (also verified on **.NET SDK `11.0.101`**)
- Optional for UI editing: **Visual Studio 2026** with **.NET Desktop Development** and **Windows Application SDK** workloads

## Key Outputs (`Release | x64`)

- **Solution:** `Nox.sln` (18 projects including `Nox.McpServer` and `Nox.Connect`)
- **Desktop app:** `src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe`
- **Standalone SDK sample app:** `src\Nox.Apps.Notes\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.Notes.exe`
- **Standalone recovery tool (no WinUI 3):** `src\Nox.Recovery\bin\Release\net10.0-windows10.0.22621.0\Nox.Recovery.exe`

## Reproducible PowerShell Commands

From the repository root:

```powershell
# Restore
dotnet restore Nox.sln -p:Platform=x64

# Build (Debug / Release)
dotnet build Nox.sln -c Debug -p:Platform=x64 --no-restore
dotnet build Nox.sln -c Release -p:Platform=x64 --no-restore

# Run automated tests (always run via Nox.sln)
dotnet test Nox.sln -c Release -p:Platform=x64 --no-build
dotnet test Nox.sln -c Debug -p:Platform=x64 --no-build

# Isolated installer checks (Windows, dummy packages only)
.\scripts\test-installer.ps1

# Safety and secret scan
.\scripts\verify-safety.ps1

# Launch desktop app
Start-Process "src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe"
```

## Quick Smoke Launches

```powershell
# Open Nox Connect view without enabling network listening (auto-exits after 9s)
& ".\src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe" --open-window=devices --smoke-exit-ms=9000

# Open MCP Studio & Evolution view (auto-exits after 8s)
& ".\src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe" --open-window=evolution --smoke-exit-ms=8000
```

The build copies `Nox.McpServer.exe` alongside `Nox.exe` and into the integration test output folder. No separate build or background server is required.

## Portable Preview Archive

To build an unsigned portable ZIP locally:

```powershell
.\scripts\package-preview.ps1
```

See [docs/PACKAGING.md](docs/PACKAGING.md) for the release checklist and checksum verification steps.

## Toolchain Notes

- **Self-contained Windows App SDK (`ADR-002`):** `Nox.Desktop` and `Nox.Apps.Notes` set `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` to avoid DDLM bootstrapper error `0x80670016` on Windows 11 systems without matching framework registration.
- **Test platform mapping:** Run `dotnet test Nox.sln -c Release -p:Platform=x64` rather than invoking an individual test `.csproj`, so `Release|x64` maps properly to `Any CPU` for pure `.NET` test projects.
- **Adding projects:** Edit `Nox.sln` directly or use Visual Studio 2026 (see `.NET SDK 11.0.101` locale quirk in [KNOWN_ISSUES.md](KNOWN_ISSUES.md)).
