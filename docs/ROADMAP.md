# Roadmap

This consolidated roadmap replaces the older overlapping planning files kept in [archive/](archive/README.md).

## Completed Foundations (`0.1.0` → `0.8.0-connect-preview`)

- **Core, Security & Storage:** Modular `net10.0` architecture, deterministic `PermissionBroker` (Levels 0–5), `PathGuard` / `SafeCodeExecutionGuard`, `SecretRedactor`, `PromptInjectionGuard`, atomic settings with backup, SQLite memory/tasks/projects/audit, and standalone `Nox.Recovery.exe`.
- **Desktop & Ecosystem:** Native WinUI 3 shell, floating windows, dock, Start Menu, Control/Mode Centers, Explorer, Terminal, System Monitor, Browser (WebView2 isolation), Gaming monitor, Calculator, Gallery, App Manager, `Nox.SDK`, and standalone `Nox.Apps.Notes`.
- **AI & Local Integrations:** 8 AI provider adapters with HTTPS enforcement and offline fallback, 12 safe tools, agent supervisor, skills engine, local read-only StdIO `Nox.McpServer` (7 tools + health resource), and `Nox.Connect` mutual-TLS text handoff preview.
- **Open-Source Readiness:** MIT license, live brand/color customization, fork rename script, per-user `install.ps1` / `install.cmd`, GitHub Actions CI, portable ZIP workflow, Dependabot config, and private vulnerability reporting.

## Current Priorities

1. Complete clean-profile Windows 11 testing of the latest portable preview ZIP and publish the first signed-off unsigned GitHub prerelease.
2. Add real screenshots (free of personal paths/IPs) to `README.md`.
3. Finish non-breaking analyzer warning cleanup and expand `en-US` UI localization.
4. Persist MCP Hub server configurations (without storing secrets) and sync `Nox.Apps.Notes` theming with main settings.
5. Validate `Nox.Connect` across two physical Windows 11 PCs on a private LAN (QR import, bidirectional handoff, revocation, network loss, emergency stop).

## Future Milestones

- **Installer & Updates:** Authenticode-signed MSIX/setup package and opt-in updates with verified provenance and rollback.
- **Security & Plugins:** Out-of-process isolation, publisher trust, and signature verification for third-party plugins.
- **Voice:** Optional offline local wake-word engine (currently push-to-talk only).
- **Mobile & Wearables:** Android (`Kotlin` / Jetpack Compose) and Wear OS clients building on the platform-agnostic contracts.
