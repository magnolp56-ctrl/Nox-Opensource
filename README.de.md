<p align="center"><img src="src/Nox.Desktop/Assets/nox-logo-256.png" width="88" alt="Nox Logo" /></p>

<h1 align="center">Nox</h1>
<p align="center"><strong>ONE INTELLIGENCE. EVERY DEVICE.</strong></p>

*Englische Hauptseite: [README.md](README.md).*

**Nox** ist eine modulare, datenschutzorientierte KI-Desktop-Umgebung auf Basis von **Windows 11 (x64)** mit **.NET 10**, **WinUI 3** und **WebView2**. Nox ersetzt niemals `explorer.exe`, Microsoft Defender, Windows Update oder UAC.

> **Vorschaustand:** `0.8.0-connect-preview` (Vertrag `1.10.0`, 18 Projekte, [MIT-Lizenz](LICENSE)). Unsignierte Windows-Vorschau; Autostart ist standardmäßig **deaktiviert**.

## Schnelle Installation (Windows 11 x64)

Benutzerbezogen nach `%LOCALAPPDATA%\Programs\Nox` — **ohne Adminrechte**:

```powershell
# Direkt aus dem geklonten Repo (baut, paketiert, prüft SHA-256 und installiert)
.\scripts\install.ps1 -FromSource

# Oder aus einer heruntergeladenen ZIP / GitHub-Actions-Artefaktdatei
.\scripts\install.ps1 -ZipPath .\nox-portable-windows-preview.zip

# Sobald ein GitHub-Release veröffentlicht ist
.\scripts\install.ps1

# Saubere Deinstallation (Benutzerdaten bleiben erhalten, außer mit -RemoveData)
.\scripts\install.ps1 -Uninstall
```

Heruntergeladene ZIPs benötigen eine SHA-256-Prüfsumme. Der Installer akzeptiert nur den vorgesehenen Nox-Ordner. Unbekannte bestehende Ordner werden nicht ersetzt; frühere verwaltete Installationen bleiben als Backup erhalten. Benutzerdaten werden standardmäßig bei der Deinstallation bewahrt. Der echte Desktop-Start und Recovery müssen weiterhin manuell geprüft werden.

CMD-Nutzer können `scripts\install.cmd` mit denselben Parametern ausführen. Bei fehlender Runtime bitte die offizielle [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) bzw. [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) installieren.

## Wichtigste Funktionen

- **Native WinUI-3-Oberfläche (`Nox.Desktop`):** Schwebende Fenster, Dock, Startmenü, Kontrollzentrum, Explorer, Terminal, System Monitor, Rechner, Galerie, App-Manager, Notizen und Gaming-Ansicht.
- **Live-Anpassung (Name & Farben):** Markenname, Tagline, Anzeigename, Akzent-/Hintergrundfarben, Schriftgröße, Wallpaper (PNG/JPG/BMP/WEBP) und 6 Materialien direkt unter *Einstellungen → Erscheinungsbild* — Details & Fork-Rename in [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md).
- **Modularer KI-Hub (`Nox.ApiHub`, `Nox.Intelligence`):** Ollama, LM Studio, OpenAI, Gemini, Anthropic, DeepSeek, Mistral und Custom-APIs mit HTTPS-Pflicht, `AllowAutoRedirect = false`, Windows Credential Manager und lokalem Diagnosemodus.
- **Lokaler MCP-Server (`Nox.McpServer`):** StdIO JSON-RPC 2.0 (`2025-03-26`), 7 schreibgeschützte Werkzeuge + Health-Ressource, **kein Netzwerk-Listener**.
- **LAN-Textübergabe (`Nox.Connect`):** Optionale, beidseitig TLS-authentifizierte Textübergabe zwischen zwei Windows-PCs per QR-Einladung und Einmalcode ([docs/NOX_CONNECT.md](docs/NOX_CONNECT.md)).
- **Sicherheit & Rückkehr (`Nox.Security`, `Nox.Recovery`):** `PermissionBroker` (Level 0–5), `PathGuard`, `SecretRedactor`, `PromptInjectionGuard` und eigenständiges `Nox.Recovery.exe` (ohne WinUI-Abhängigkeit).

## 5 unabhängige Wege zurück zu Windows

1. Button **„Zurück zu Windows“** oben rechts.
2. Notfall-Tastenkombination **`Strg+Alt+Umschalt+X`** (alternativ `Strg+Alt+Umschalt+F12`).
3. System-Tray-Menü neben der Uhr.
4. Normales Beenden (`Alt+F4`, Task-Manager oder Beenden).
5. `Nox.Recovery.exe` (`--status`, `--terminate`, `--disable-autostart`, `--reset-ui`, `--restore-desktop`, `--open-logs`).

## Weitere Dokumentation (Englisch)

- [BUILD.md](BUILD.md) · [ARCHITECTURE.md](ARCHITECTURE.md) · [SECURITY.md](SECURITY.md) · [KNOWN_ISSUES.md](KNOWN_ISSUES.md)
- [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md) · [docs/ROADMAP.md](docs/ROADMAP.md) · [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md) · [docs/archive/](docs/archive/README.md)
