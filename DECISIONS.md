# DECISIONS.md — Architecture Decision Records (ADRs)

## ADR-001: Native WinUI 3 + .NET 10 LTS statt Electron
- **Status:** Angenommen
- **Kontext:** Testgerät besitzt 8 GB RAM und Dual-Core i3-1115G4. Das Protokoll schließt Electron ohne triftigen Grund aus.
- **Entscheidung:** Natives WinUI 3 mit `Microsoft.WindowsAppSDK 2.7.2` (Runtime `2.7.2.0` bereits installiert) und `.NET 10` LTS (`net10.0` / `net10.0-windows10.0.22621.0`).
- **Konsequenz:** Geringerer RAM-Bedarf, echte Mica-/DesktopAcrylic-Materialien, direkter Win32-/COM-Zugriff, volle VS-2026-Kompatibilität.

## ADR-002: Unpackaged Self-Contained Windows App SDK Deployment
- **Status:** Angenommen (Phase 0–5)
- **Kontext:** Beim Live-Smoke-Test zeigte sich `ERROR 0x80670016` im Windows App Runtime Bootstrapper (fehlende DDLM-Registrierung trotz vorhandenem Framework-Paket `Microsoft.WindowsAppRuntime.2_2.7.2.0_x64`).
- **Entscheidung:** `<WindowsPackageType>None</WindowsPackageType>` + `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` (`win-x64`). Damit startet `Nox.exe` ohne Bootstrapper und ohne separate Windows-App-Runtime-Installation zuverlässig auf Windows 11 Home/Pro. In Phase 10 wird zusätzlich MSIX/Setup bewertet.

## ADR-003: Unabhängiges `Nox.Recovery.exe` ohne WinUI-Abhängigkeit
- **Status:** Angenommen
- **Kontext:** Wenn das UI-Framework oder eine UI-Konfiguration jemals fehlschlägt, muss die Rückkehr zu Windows garantiert bleiben.
- **Entscheidung:** Reines .NET-Konsolen-/Werkzeugprogramm ohne `Microsoft.WindowsAppSDK`-Referenz.

## ADR-004: Keine Explorer-Ersetzung, 5 unabhängige Rückkehrwege
- **Status:** Verbindlich
- **Entscheidung:** `explorer.exe` bleibt unverändert die System-Shell. Nox läuft als `asInvoker`-Anwendung mit sichtbarem Button „Zurück zu Windows“, globalem Hotkey (`Strg+Alt+Umschalt+X`), System-Tray-Menü, normaler Beendigung und `Nox.Recovery.exe`. Autostart ist standardmäßig deaktiviert.

## ADR-005: API-Schlüssel ausschließlich im Windows Credential Manager
- **Status:** Verbindlich
- **Entscheidung:** `WindowsCredentialStore` nutzt `advapi32.dll` (`CredWriteW`/`CredReadW`/`CredDeleteW`). Sensible Gedächtniseinträge werden optional über Windows DPAPI (`ProtectedData`, `CurrentUser`) verschlüsselt.

## ADR-006: Anbietererkennung ohne alleinige API-Schlüssel-Heuristik
- **Status:** Verbindlich
- **Entscheidung:** `ProviderDetector` identifiziert KI-Anbieter anhand von Endpunkt-URL, Port, Pfadprotokoll und entdeckten Modell-IDs — niemals allein anhand eines Schlüsselpräfixes.

## ADR-007: Leichtgewichtige Telemetrie ohne permanenten WMI-/PowerShell-Overhead
- **Status:** Angenommen
- **Entscheidung:** `WindowsHardwareMonitor` nutzt direkte Win32-Aufrufe (`GetSystemTimes`, `GlobalMemoryStatusEx`, `GetSystemPowerStatus`, `powrprof.dll`) und schreibgeschützte Registry-Metadaten (CPU/GPU-Name). Das schont den Dual-Core-Laptop spürbar.

## ADR-008: Recherche-Übernahme von Apple HIG (Liquid Glass) ohne Marken-/Asset-Kopie
- **Status:** Angenommen
- **Quellen:** Apple Human Interface Guidelines (Liquid Glass: strikte Trennung Inhalts- vs. Funktionsebene, Konzentrizität, dynamischer Kontrast), Microsoft Learn (WinUI 3 System Backdrops `DesktopAcrylicController` / `MicaController` mit `IsSupported()`-Fallback), OpenAI/Gemini/Anthropic/Ollama/LM Studio API-Dokumentationen.
- **Entscheidung:** Zwei-Ebenen-Hierarchie (transluzentes Dock & Top-Bar vs. klar lesbare Karten im Inhaltsbereich), eigenständige Nox-Palette (`#090A0E` bis `#956BFF`), eigens generiertes geometrisches Nox-Icon.

## ADR-009: Klassische `Nox.sln` direkt gepflegt wegen .NET-11-SDK-Bug
- **Status:** Angenommen
- **Kontext:** `dotnet sln add` im installierten .NET SDK `11.0.101` (de-DE) scheiterte beim zweiten Projekt in einem Lösungsordner einer klassischen `.sln`-Datei.
- **Entscheidung:** Vollständige, Visual-Studio-2026-kompatible `Nox.sln` sauber direkt gepflegt.
