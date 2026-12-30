<p align="center"><img src="src/Nox.Desktop/Assets/nox-logo-256.png" width="100" alt="Nox logo" /></p>

<h1 align="center">Nox</h1>
<p align="center"><strong>ONE INTELLIGENCE. EVERY DEVICE.</strong></p>
<p align="center">
  <a href="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml"><img src="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml/badge.svg" alt="Windows CI" /></a>
  <a href="LICENSE">MIT License</a> · Windows 11 x64 · .NET 10 · WinUI 3
</p>

<p align="center"><a href="https://github.com/magnolp56-ctrl/Nox-Opensource/releases">Windows releases</a> · <a href="https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml">Preview builds</a> · <a href="TEST_REPORT.md">Test evidence</a> · <a href="CONTRIBUTING.md">Contribute</a></p>

*Read this in [German (Deutsch)](README.de.md).*

Nox is a modular, privacy-first, AI-native desktop workspace built on top of **Windows 11 Home and Pro** using **.NET 10** and **WinUI 3**.

> **Important:** Nox is **not** an OS kernel, not a Windows clone, not an Electron wrapper, and never replaces `explorer.exe`. Windows remains solely responsible for the kernel, drivers, hardware, Microsoft Defender, Windows Update, and UAC.

## Download & quick start (Windows 11 x64)

[**Windows releases**](https://github.com/magnolp56-ctrl/Nox-Opensource/releases)

When a portable preview is available there:

1. Download the `Nox-…-win-x64.zip` and `SHA256SUMS.txt` from the same release.
2. Compare the ZIP's SHA-256 using `Get-FileHash -Algorithm SHA256 <path-to-zip>` in PowerShell.
3. Extract the entire ZIP into a folder you own; keep the accompanying files together.
4. Open `Nox/Nox.exe` directly. Do not run as administrator. If Windows reports a missing .NET runtime, install the [official .NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0). If WebView2 is missing, install the [official WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/).
5. Use **Return to Windows** to exit Nox. This is an unsigned preview, not a setup installer; do not bypass security warnings.

**Want to test the newest development build?** Open [Preview builds](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml), select a successful run and download `nox-portable-windows-preview` under Artifacts (GitHub sign-in required). Extract the outer ZIP to get the Nox ZIP and checksum, then follow the steps above. These are temporary unsigned test packages, not public releases.

If no package is available, use the [source build instructions](BUILD.md). See the [release checklist](docs/PACKAGING.md).

New to the codebase? [Read the concise project overview](docs/PROJECT_OVERVIEW.md) for a feature map, evidence and entry points. See the [public maintenance log](docs/MAINTENANCE_LOG.md) for individual verified changes.

## Status & Preview Scope

- **Version:** `0.8.0-connect-preview` (contract `1.10.0`)
- **Solution:** `Nox.sln` — 18 projects (16 product, 2 test projects)
- **Privacy defaults:** `LocalFirst` and `LocalNetwork`
- **Autostart:** **Disabled** by default
- **License:** [MIT](LICENSE)
- **Known limits:** See [KNOWN_ISSUES.md](KNOWN_ISSUES.md) and [SECURITY.md](SECURITY.md)

## Try Nox in three minutes

- Explore the native desktop, launcher and system monitor; no AI account is needed for these local views.
- Open Settings → Appearance to personalize the workspace. Return to Windows is always available.
- For AI, configure your own supported local or remote provider. API usage is not included; external providers have their own terms and billing.

**Current scope:** Windows preview. See [verified tests](TEST_REPORT.md) and [known limitations](KNOWN_ISSUES.md). Mobile clients, signed installers and automatic updates are not yet available.

## Key Features

- **Native WinUI 3 Shell (`Nox.Desktop`):** Floating windows, configurable dock, live hardware widgets, Start Menu, Control Center, Mode Center, Explorer, Terminal, System Monitor, Calculator, Gallery, App Manager, Notes, and Gaming view.
- **Live Rebranding & Theming:** Change the **app/brand name**, **tagline**, **user display name**, **accent colors** (7 presets + custom Hex), **custom background color**, **font scale**, **wallpapers** (PNG/JPG/BMP/WEBP), and **6 glass/solid material variants** directly in *Settings → Appearance* — no rebuild required. See [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md) (also covers full fork-level renaming with `scripts/rename-project.ps1`).
- **Modular AI Hub (`Nox.ApiHub` & `Nox.Intelligence`):** Adapters for Ollama, LM Studio, OpenAI, Gemini, Anthropic, DeepSeek, Mistral, and custom OpenAI-compatible endpoints with streaming, HTTPS enforcement, `AllowAutoRedirect = false`, Windows Credential Manager storage, and a transparent offline diagnostic fallback.
- **Local MCP Server (`Nox.McpServer`):** StdIO JSON-RPC 2.0 server (`2025-03-26`) exposing 7 read-only tools and 1 health resource with default-deny authorization and **no network listener**.
- **LAN Device Handoff Preview (`Nox.Connect`):** Opt-in, mutually authenticated TLS 1.2/1.3 text handoff between two Windows PCs on a private IPv4 network using QR invitations, one-time 8-digit pairing codes, SPKI pinning, and DPAPI-protected device registry (`devices.v1.bin`). See [docs/NOX_CONNECT.md](docs/NOX_CONNECT.md).
- **Security Layer (`Nox.Security`):** Deterministic `PermissionBroker` (Levels 0–5, with Level 5 permanently blocked and untrusted origins capped below Level 2), `PathGuard` (traversal, reparse-point, and reserved-device-name protection), `InputValidator`, `PromptInjectionGuard`, and `SecretRedactor`.
- **Independent Recovery (`Nox.Recovery`):** Standalone tool with **no WinUI 3 / Windows App SDK dependency**.

## Modules

| Project | Target | Responsibility |
|---|---|---|
| `src/Nox.Contracts` | `net10.0` | Shared contracts, DTOs, enums, permission levels (0–5), constants |
| `src/Nox.Core` | `net10.0` | Atomic JSON settings with backup, paths, localization, design tokens, file ops, routing |
| `src/Nox.Security` | `net10.0` | `PermissionBroker`, `PathGuard`, `InputValidator`, `PromptInjectionGuard`, `SecretRedactor` |
| `src/Nox.Connect` | `net10.0` | Local pairing, QR invitations, device grants, TLS transport, text handoff |
| `src/Nox.Memory` | `net10.0` | Local SQLite storage for memory, conversations, tasks, projects, favorites, and audit logs |
| `src/Nox.ApiHub` | `net10.0` | AI provider adapters, discovery, streaming, usage tracking, fallback routing |
| `src/Nox.Intelligence` | `net10.0` | Assistant orchestration, tools, agents, supervisor, skills, read-only self-analysis |
| `src/Nox.Platform.Windows` | `net10.0-windows10.0.22621.0` | Telemetry, Core Audio COM, DPAPI, Credential Manager, CNG identity, tray, hotkeys |
| `src/Nox.Design` | `net10.0-windows10.0.22621.0` | Theme dictionary, live accent updater, Mica/Acrylic glass controller, icons, motion |
| `src/Nox.Recovery` | `net10.0-windows10.0.22621.0` | Standalone recovery CLI (no WinUI dependency) |
| `src/Nox.Desktop` | `net10.0-windows10.0.22621.0` | Native WinUI 3 desktop application (`Nox.exe`, unpackaged/self-contained) |
| `src/Nox.McpServer` | `net10.0` | Local StdIO MCP server (7 read-only tools + health resource) |
| `src/Nox.Browser` / `src/Nox.Gaming` | `net10.0` | Browser session/policy logic and game detection |
| `src/Nox.SDK` / `src/Nox.Apps.Notes` | `.NET 10` / WinUI 3 | App SDK and standalone sample Notes app |

## 5 Independent Ways Back to Windows

1. Top-right **Return to Windows** button.
2. Global emergency shortcut: **`Ctrl+Alt+Shift+X`** (alt: `Ctrl+Alt+Shift+F12`).
3. System tray context menu.
4. Normal exit (`Alt+F4`, Task Manager, or Quit).
5. Standalone `Nox.Recovery.exe` (`--status`, `--terminate`, `--disable-autostart`, `--reset-ui`, `--restore-desktop`, `--open-logs`).

## Build, Test & Safety Check

Requirements: **Windows 11 x64** and **.NET 10 SDK** (also verified on .NET SDK `11.0.101`).

```powershell
# Build (Debug / Release)
.\scripts\build.ps1 -Configuration Debug
.\scripts\build.ps1 -Configuration Release

# Run unit & integration tests
.\scripts\test.ps1 -Configuration Debug

# Launch desktop shell
.\scripts\run.ps1

# Check recovery status
.\scripts\run.ps1 -RecoveryStatus

# Safety, least-privilege & secret scan
.\scripts\verify-safety.ps1
```

## Documentation

- [Customization, Renaming & Colors](docs/CUSTOMIZATION.md)
- [Architecture](ARCHITECTURE.md) · [Decisions (ADRs)](DECISIONS.md) · [Design System](DESIGN_SYSTEM.md)
- [Security Model](SECURITY.md) · [Threat Model](docs/THREAT_MODEL.md)
- [Known Issues & Current Limitations](KNOWN_ISSUES.md)
- [MCP Architecture](docs/MCP_ARCHITECTURE.md) · [Nox Connect Guide](docs/NOX_CONNECT.md) · [SDK](docs/SDK.md)
- [Build Guide](BUILD.md) · [Recovery](RECOVERY.md) · [Contributing](CONTRIBUTING.md) · [Changelog](CHANGELOG.md)
- [German README (README.de.md)](README.de.md)
