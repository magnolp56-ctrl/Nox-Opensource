# Nox — Project overview

A short technical introduction for new users, developers and reviewers. For an independent record of individual repository changes, see the [maintenance log](MAINTENANCE_LOG.md).

**Nox** is an independently developed, MIT-licensed, AI-native desktop workspace for Windows 11 x64. It runs above Windows instead of replacing its shell or kernel.

[Source repository](https://github.com/magnolp56-ctrl/Nox-Opensource) · [Downloads](https://github.com/magnolp56-ctrl/Nox-Opensource/releases) · [Current Windows CI](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml) · [Review builds](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml)

## What it does

- A native WinUI 3 workspace with floating windows, dock, launcher, system monitoring, terminal and browser.
- A modular AI hub with local-model integrations (Ollama and LM Studio) and adapters for remote providers, including OpenAI-compatible endpoints. Users configure their own providers; credentials are not bundled.
- A local, read-only MCP server over standard input/output, with permission checks and no network listener.
- An opt-in local-network text handoff preview using authenticated TLS, device grants and pairing codes.
- Reversible desktop behavior and independent recovery. Autostart is disabled by default.

## Find the important code

| Area | Source | Details |
| --- | --- | --- |
| Desktop and theming | [Nox.Desktop](../src/Nox.Desktop), [Nox.Design](../src/Nox.Design) | Windows UI and visual settings |
| AI and orchestration | [Nox.ApiHub](../src/Nox.ApiHub), [Nox.Intelligence](../src/Nox.Intelligence) | Provider adapters, assistants and tools |
| Permission and input checks | [Nox.Security](../src/Nox.Security) | Permission broker, path validation and secret redaction |
| Local integrations | [Nox.McpServer](../src/Nox.McpServer), [Nox.Connect](../src/Nox.Connect) | MCP and local-network handoff |
| Persistence | [Nox.Core](../src/Nox.Core), [Nox.Memory](../src/Nox.Memory) | Local settings and SQLite storage |
| Recovery | [Nox.Recovery](../src/Nox.Recovery) | Separate recovery command-line application |
| Automated verification | [tests](../tests), [CI workflow](../.github/workflows/ci.yml) | Unit, integration and repository safety checks |

The [architecture](../ARCHITECTURE.md), [security model](../SECURITY.md) and [threat model](THREAT_MODEL.md) describe design decisions and trust boundaries.

## Reproducible verification

**Windows CI, 30 December 2026:** [commit b96ddba](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/b96ddba3aca639463ef33462701a731b48379954), [run 52742218576](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52742218576).

- Release x64 build: 0 errors, 49 warnings.
- 86 unit tests and 22 integration tests passed.
- Repository safety and secret scan passed (not an independent security audit).

A separate [packaging run](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52740978864) verified the ZIP structure and checksum for the earlier commit `78ed86f`. The current build status is always available on the workflow pages above. See [TEST_REPORT.md](../TEST_REPORT.md).

## Try or contribute

1. See the [download and quick-start instructions](../README.md#download--quick-start-windows-11-x64). Use a temporary review build if no public release exists, or follow [BUILD.md](../BUILD.md) from source.
2. Open the desktop, launcher and system monitor. No API credentials are required for these local views. Use Return to Windows to exit.
3. Reproduce a [known issue](../KNOWN_ISSUES.md), share minimal non-sensitive steps in an issue, or submit a small pull request. See [CONTRIBUTING.md](../CONTRIBUTING.md).

## Current limitations and priorities

The current version is a Windows development preview (`0.8.0-connect-preview`). A signed installer, in-app automatic updates, Android/Wear OS support and live multi-device acceptance testing remain open. The generated ZIP still requires a clean-profile launch and recovery test before public binary publication. Some UI strings remain in German, and warnings are being reduced. We welcome real feedback and contributions rather than claiming production readiness.

Nox is an independent project and is not affiliated with Microsoft or AI-provider vendors. External AI access is subject to the selected provider's availability and billing.
