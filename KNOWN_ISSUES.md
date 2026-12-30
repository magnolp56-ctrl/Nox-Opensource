# KNOWN_ISSUES.md — Bekannte Einschränkungen, Offene Bugs & Behobene Punkte

## Behoben in der Open-Source-Bereinigung (V8.0 Vorschau)

- Persönliche Pfade, Benutzername, Hardware-/AV-Hinweise und verschachtelte Privatrepo-Referenzen wurden aus Code, Konfiguration, Doku und Tests entfernt (Details: [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md)).
- Live-Konfiguration für `BrandName`, `BrandTagline`, `UserProfile.DisplayName`, `AccentColorHex`, `SecondaryAccentHex`, `CustomBackgroundHex` und `UiFontScale` ist jetzt verdrahtet und in **Einstellungen → Erscheinungsbild** editierbar (inkl. `.webp`-Wallpaper-Picker).
- Sicherheitsfixes: Reparse-Point-Prüfung über alle Pfadsegmente in `PathGuard` & `SafeCodeExecutionGuard`, reservierte Windows-Gerätenamen in `PathGuard`, `UserInfo`-Bypass in `InputValidator.TryNormalizeBrowserNavigation`, erweiterter `SecretRedactor` (GitHub/AWS/Slack/PEM), Zip-Bomb-/Symlink-Limits in `ExtractZipArchive`, 2-MiB-Zeilenlimit & Escaped-Quotes in `McpStdioClient`, nebenläufiger TLS-Listener (`SemaphoreSlim(4)`) in `NoxConnectChannel`, ehrliche Dokumentation des `WH_KEYBOARD_LL`-Hooks.
- Laufzeitfixes: echte RAM-Abfrage statt festem Wert in `SettingsView`, `DispatcherQueue` + `IDisposable` in `AgentsView`/`EvolutionView`, `ConcurrentDictionary` für `ActiveMcpClients`, Guarded JSON-Parsing in `OpenAiCompatibleAdapter`, `SqliteCacheMode.Default`, dynamische `CultureInfo` in `HomeView`/`MainWindow`, `ToggleSwitch`-Desync in `DevicesView`, dynamische Git-Bash-Erkennung in `WindowsTerminalSession`.

## Nox V8.0 Vorschau — Offene Punkte & Bugs

1. **Nox Connect ([docs/NOX_CONNECT.md](docs/NOX_CONNECT.md)):** Setzt eine private IPv4-Adresse voraus; nach einem Adresswechsel kann eine neue Kopplung nötig sein. Bei einer Bestätigungsunterbrechung kann ein Eintrag bereits auf einem der beiden Geräte existieren. Der Textempfang bleibt bei einer frischen Kopplung gesperrt. Physische LAN-Abnahme über zwei echte PCs sowie Android und Wear OS stehen aus.
2. **Vollständige englische Übersetzung (`en-US`):** Der Sprachschalter wirkt auf Begrüßung, Datumsformate und `NoxLocalization`-Einträge; der Großteil der WinUI-Views enthält noch deutsche Texte.
3. **Verbleibende hartcodierte Hex-Farben in Einzelviews:** Akzent-, Sekundär- und Hintergrundfarben werden live über `NoxTheme.xaml` aktualisiert; rund 150 neutrale/Alpha-Hex-Werte in `MainWindow.xaml` und Einzelviews sind noch nicht vollständig in `NoxTheme.xaml`-Tokens überführt.
4. **MCP-Server-Konfiguration nicht persistent:** Im Tab *Agents → MCP Hub* hinzugefügte Server bleiben nur während der laufenden Sitzung im Speicher.
5. **Evolution-Selbstanalyse:** Drei Vorschläge in `NoxEvolutionEngine.cs` (`evo.code-analysis`, `evo.mcp-remote-auth`, `evo.wakeword-local`) sind allgemeine statische Prüfpunkte unabhängig vom gescannten Repo.
6. **`Nox.Apps.Notes` Theme-Synchronisation:** Nutzt aktuell fest `NoxVisualMode.Premium` statt der Einstellungen aus der Haupt-App.
7. **Live-Sprach- & Cloud-LLM-Abnahme:** `Ollama`, `LM Studio`, `OpenAI`, `Anthropic` und `Gemini` sind über Mock-HTTP getestet; eine Live-Abnahme gegen echte Endpoints sowie eine lokale Wake-Word-Engine (`WakeWordEnabled` vorbereitet, aber ohne Engine) stehen aus.
8. **Code-Signing & Installer:** Es existiert ein Vorschau-ZIP-Skript (`scripts/package-preview.ps1`), aber noch kein authenticode-signiertes MSIX/Setup.
9. **Compiler-/Analyzer-Warnungen & `async void`:** Es verbleiben empfohlene .NET-Code-Analysis-Hinweise (`CA1001`, `CA1305`, `CA1707`, `CA1822` etc.) sowie zahlreiche `async void` Event-Handler und leere `catch`-Blöcke, die schrittweise bereinigt werden können.
10. **`.NET SDK 11.0.101` `dotnet sln add` Bug (deutsche Locale):** Beim Hinzufügen eines zweiten Projekts in denselben Lösungsordner einer klassischen `.sln` meldet `dotnet sln add` fälschlich ein Duplikat. Workaround: `Nox.sln` direkt pflegen oder Visual Studio 2026 nutzen.
11. **Windows App Runtime Bootstrapper:** Gelöst über `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` (größeres Ausgabeverzeichnis, dafür stabiler Start ohne externes DDLM-Setup).
12. **Helligkeit & Bluetooth im Kontrollzentrum:** Öffnen dokumentiert die offiziellen Windows-Einstellungen (`ms-settings:display`, `ms-settings:bluetooth`).
