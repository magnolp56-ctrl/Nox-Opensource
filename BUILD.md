# Nox V8.0 Vorschau bauen und testen (`0.8.0-connect-preview`)

## Projektpfad
- **Primäres Repository:** `<repo>`
- **Solution (Visual Studio Community 2026):** `<repo>\Nox.sln` (18 Projekte einschließlich `Nox.McpServer` und `Nox.Connect`)
- **Ausführbare Anwendung (`Release | x64`):**
  `<repo>\src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe`
- **Standalone SDK-App (`Nox.Notes`):**
  `<repo>\src\Nox.Apps.Notes\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.Notes.exe`
- **Unabhängiges Recovery-Werkzeug (ohne WinUI 3):**
  `<repo>\src\Nox.Recovery\bin\Release\net10.0-windows10.0.22621.0\Nox.Recovery.exe`

## Reproduzierbare Befehle (PowerShell)
```powershell
Set-Location "<repo>"

# Restore
dotnet restore Nox.sln -p:Platform=x64

# Debug & Release Build
dotnet build Nox.sln -c Debug -p:Platform=x64 --no-restore
dotnet build Nox.sln -c Release -p:Platform=x64 --no-restore

# Automatisierte Tests (immer über Nox.sln ausführen!)
dotnet test Nox.sln -c Release -p:Platform=x64 --no-build

dotnet test Nox.sln -c Debug -p:Platform=x64 --no-build

# Anwendung starten
Start-Process "src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe"
```

## Nox Connect starten

Der Kurztest öffnet die Geräteansicht ohne Netzfreigabe. Die [Kopplung](docs/NOX_CONNECT.md) beginnt erst über die Oberfläche.

```powershell
& ".\src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe" --open-window=devices --smoke-exit-ms=9000
```

## MCP Studio starten

Für den direkten Start im Projektstamm eignet sich dieser Kurztest. Die Anwendung beendet sich nach acht Sekunden.

```powershell
& ".\src\Nox.Desktop\bin\x64\Release\net10.0-windows10.0.22621.0\win-x64\Nox.exe" --open-window=evolution --smoke-exit-ms=8000
```

Der Build legt `Nox.McpServer.exe`, die DLL und die Laufzeitdateien neben `Nox.exe` und im Ausgabeordner der Integrationstests ab. Der Desktop startet den Server erst nach einem Klick. Ein separater Server-Build ist nicht erforderlich.

## Bekannte Toolchain-Hinweise
- **Self-Contained Windows App SDK (`ADR-002`):** `Nox.Desktop` und `Nox.Apps.Notes` nutzen `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>`, um den Bootstrapper-Fehler `0x80670016` auf Windows 11 Home zu vermeiden.
- **Test-Plattform-Mapping:** `dotnet test Nox.sln -c Release -p:Platform=x64` statt eines einzelnen Test-`.csproj` nutzen (Solution mappt `Release|x64` → `Release|Any CPU` für reine `.NET`-Testprojekte).
- **`.NET SDK 11.0.101` (`de-DE`):** Neue Projekte direkt in `Nox.sln` oder Visual Studio Community 2026 hinzufügen.
