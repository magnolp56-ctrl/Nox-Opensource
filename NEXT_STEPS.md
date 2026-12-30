# Next Steps (`0.8.0-connect-preview`)

## Current Priorities (30 December 2026)

1. Download the latest portable Windows preview ZIP built from `main`, verify its SHA-256, and test launch, Recovery, and **Return to Windows** on a clean Windows 11 user profile.
2. Only after documented manual verification, publish a clearly labeled unsigned GitHub prerelease via [docs/PACKAGING.md](docs/PACKAGING.md). Historical reports do not receive unverified binary releases.
3. Design signed automatic updates with provenance verification, explicit user confirmation, and tested rollback while preserving user data.
4. Incrementally resolve the 49 remaining analyzer warnings (starting with `CA1001` in `NoxAgentSupervisor`, `CA1305` in `NoxAssistantService`, and `CA1826`), expand `en-US` UI localization, and complete physical two-PC LAN testing.

## Further V8 Development

1. Validate [Nox Connect](docs/NOX_CONNECT.md) across two physical Windows 11 PCs with distinct private IPv4 addresses (QR import, bidirectional handoff, network loss, revocation, offline toggle, and emergency stop).
2. Before mobile development, evaluate Android build tooling, target test devices, and key-storage compatibility, and get an independent protocol review.
3. Design per-data-type consent, deletion, and conflict resolution before syncing conversations, tasks, or projects.

## Open Work Carried Over from V7

1. Verify remaining manual scenarios in the archived [V7 audit](FINAL_AUDIT.md), particularly emergency stop under concurrent tasks and recovery flows.
2. Address remaining items listed in [TASK_TRACKER.md](TASK_TRACKER.md) and [KNOWN_ISSUES.md](KNOWN_ISSUES.md).
3. Validate code signing and rollback against an isolated test package before any public release.

---

## Archive: Original Foundation Planning

*Historical planning note preserved for reference; most modules listed below have since been implemented.*

1. **Runtime polish & manual UI verification** — interactive checks on Windows 11 (DPI, Glass/Mica vs. Performance mode, Core Audio, tray menu, emergency hotkey, `Nox.Recovery.exe`, and live local Ollama streaming).
2. **Browser (`Nox.Browser`)** — WebView2 Evergreen integration with `IsUntrustedOrigin = true` isolation.
3. **Gaming & Performance (`Nox.Gaming`)** — process-based game detection and reversible gaming mode without DLL injection.
4. **Tool-calling loop (`Nox.ApiHub` / `Nox.Intelligence`)** — expand native JSON tool-call loop with Level 2/3 confirmation dialogs.
5. **SDK & sample app (`Nox.SDK` / `Nox.Apps.Notes`)** — standalone app built on shared contracts and design tokens.
6. **Installer & updates** — per-user MSIX/setup package, `SHA256SUMS.txt`, and signed release strategy.
