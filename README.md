<p align="center"><img src="src/Nox.Desktop/Assets/nox-logo-256.png" width="88" alt="Nox logo" /></p>

<h1 align="center">Nox</h1>
<p align="center"><strong>ONE INTELLIGENCE. EVERY DEVICE.</strong></p>
<p align="center">
  <a href="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml"><img src="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml/badge.svg" alt="Windows CI" /></a>
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-blue.svg" alt="MIT License" /></a>
  <img src="https://img.shields.io/badge/Windows%2011-x64-0078D4.svg" alt="Windows 11 x64" />
  <img src="https://img.shields.io/badge/.NET-10%20%7C%20WinUI%203-512BD4.svg" alt=".NET 10 and WinUI 3" />
</p>

<p align="center">
  <a href="#quick-install-windows-11-x64">Quick Install</a> ·
  <a href="https://github.com/magnolp56-ctrl/Nox-Opensource/releases">Releases</a> ·
  <a href="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml">Preview Builds</a> ·
  <a href="KNOWN_ISSUES.md">Known Issues</a> ·
  <a href="CONTRIBUTING.md">Contribute</a>
</p>

*Read in [German (Deutsch)](README.de.md).*

**Nox** is a modular, local-first AI desktop workspace for **Windows 11 (x64)** built with **.NET 10**, **WinUI 3**, and **WebView2**. It runs *on top of* Windows — it is not an OS kernel, not an Electron wrapper, and never replaces `explorer.exe`, Microsoft Defender, Windows Update, or UAC.

> **Preview status:** `0.8.0-connect-preview` (contract `1.10.0`, 18 projects, MIT-licensed). Unsigned Windows preview; autostart is **disabled** by default.

## Quick Install (Windows 11 x64)

Per-user installation into `%LOCALAPPDATA%\Programs\Nox` — **no administrator rights required**:

```powershell
# From a cloned repository (builds, packages, verifies SHA-256, installs)
.\scripts\install.ps1 -FromSource

# Or from a downloaded release / GitHub Actions artifact ZIP
.\scripts\install.ps1 -ZipPath .\nox-portable-windows-preview.zip

# Once a published GitHub Release exists
.\scripts\install.ps1

# Clean uninstall (preserves user data unless -RemoveData is passed)
.\scripts\install.ps1 -Uninstall
```

Downloaded ZIPs require their SHA-256 checksum. The installer only manages the dedicated per-user Nox directory; an existing unmarked folder is not replaced. Updates preserve a previous managed installation in a separate backup folder, and uninstall preserves user data by default. Windows CI tests isolated installer scenarios; the actual desktop launch and recovery must still be verified manually. CMD users can run `scripts\install.cmd` with the same flags. If Windows prompts for a missing runtime, install the official [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) and [WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).

Manual build & smoke-test commands live in [BUILD.md](BUILD.md).

## Core Capabilities

- **Native WinUI 3 Desktop (`Nox.Desktop`):** Floating windows, configurable dock, Start Menu, Control Center, Explorer, Terminal, System Monitor, Calculator, Gallery, App Manager, Notes, and Gaming view.
- **Live Rebranding & Theming:** Change brand name, tagline, user display name, accent colors (7 presets + custom Hex), background color, font scale, wallpapers (PNG/JPG/BMP/WEBP), and 6 material styles directly under *Settings → Appearance* — no rebuild needed ([docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md)).
- **Modular AI Hub (`Nox.ApiHub`, `Nox.Intelligence`):** Adapters for Ollama, LM Studio, OpenAI, Gemini, Anthropic, DeepSeek, Mistral, and custom OpenAI-compatible APIs — with HTTPS enforcement, `AllowAutoRedirect = false`, Windows Credential Manager storage, and a transparent offline diagnostic fallback (no API keys or cloud accounts required for local views).
- **Local Read-Only MCP Server (`Nox.McpServer`):** StdIO JSON-RPC 2.0 server (`2025-03-26`) exposing 7 read-only tools and 1 health resource with default-deny checks and **no network listener** ([docs/MCP_ARCHITECTURE.md](docs/MCP_ARCHITECTURE.md)).
- **LAN Text Handoff Preview (`Nox.Connect`):** Opt-in mutually authenticated TLS 1.2/1.3 text handoff between two Windows PCs on a private IPv4 network using QR invitations, 8-digit pairing codes, SPKI pinning, and DPAPI storage ([docs/NOX_CONNECT.md](docs/NOX_CONNECT.md)).
- **Security & Recovery (`Nox.Security`, `Nox.Recovery`):** Deterministic Level 0–5 `PermissionBroker` (Level 5 permanently blocked; untrusted origins capped below Level 2), `PathGuard` (traversal, reparse-point, and reserved-name checks), `SecretRedactor`, `PromptInjectionGuard`, and a standalone WinUI-free recovery CLI.

## 5 Ways Back to Windows

1. Top-right **Return to Windows** button.
2. Global emergency shortcut: **`Ctrl+Alt+Shift+X`** (alt: `Ctrl+Alt+Shift+F12`).
3. System tray context menu.
4. Standard exit (`Alt+F4`, Task Manager, or Quit).
5. Standalone `Nox.Recovery.exe` (`--status`, `--terminate`, `--disable-autostart`, `--reset-ui`, `--restore-desktop`, `--open-logs`).

## Solution Layout

| Path | Target | Role |
|---|---|---|
| `src/Nox.Contracts`, `Nox.Core` | `net10.0` | Contracts, settings store, paths, design tokens, routing, file ops |
| `src/Nox.Security`, `Nox.Memory` | `net10.0` | `PermissionBroker`, guards, redaction, local SQLite storage |
| `src/Nox.ApiHub`, `Nox.Intelligence` | `net10.0` | Provider adapters, assistant, tools, agents, supervisor, read-only self-analysis |
| `src/Nox.McpServer`, `Nox.Connect` | `net10.0` | Local StdIO MCP server and opt-in TLS LAN text handoff |
| `src/Nox.Browser`, `Nox.Gaming`, `Nox.SDK` | `net10.0` | Browser policies, game detection, reusable app SDK |
| `src/Nox.Platform.Windows`, `Nox.Design` | Windows | Telemetry, COM audio, DPAPI, CNG identity, tray, hotkeys, theming |
| `src/Nox.Desktop`, `Nox.Apps.Notes` | WinUI 3 | Desktop shell (`Nox.exe`) and standalone SDK sample app |
| `src/Nox.Recovery` | Windows | Standalone recovery CLI (no WinUI dependency) |
| `tests/` | xUnit | 86 unit tests and 22 integration tests (108 total) |

## Documentation

| Topic | Document |
|---|---|
| Build, test & packaging | [BUILD.md](BUILD.md) · [docs/PACKAGING.md](docs/PACKAGING.md) |
| Customization, colors & fork rename | [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md) |
| Architecture & ADRs | [ARCHITECTURE.md](ARCHITECTURE.md) · [docs/DECISIONS.md](docs/DECISIONS.md) |
| Security & threat model | [SECURITY.md](SECURITY.md) · [docs/THREAT_MODEL.md](docs/THREAT_MODEL.md) |
| Known issues & roadmap | [KNOWN_ISSUES.md](KNOWN_ISSUES.md) · [docs/ROADMAP.md](docs/ROADMAP.md) |
| Verification & recovery | [TEST_REPORT.md](TEST_REPORT.md) · [RECOVERY.md](RECOVERY.md) |
| MCP, Connect, Evolution & SDK | [MCP](docs/MCP_ARCHITECTURE.md) · [Connect](docs/NOX_CONNECT.md) · [Evolution](docs/EVOLUTION_ARCHITECTURE.md) · [SDK](docs/SDK.md) |
| Contributing & history | [CONTRIBUTING.md](CONTRIBUTING.md) · [CHANGELOG.md](CHANGELOG.md) · [Archive](docs/archive/README.md) |

## License & Security Reporting

Released under the [MIT License](LICENSE). Private vulnerability reporting is enabled via the GitHub **Security** tab (see [SECURITY.md](SECURITY.md)).
