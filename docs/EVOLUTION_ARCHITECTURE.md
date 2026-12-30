# Evolution Architecture

*Originally introduced in `0.7.0-evolution`; current repository version is `0.8.0-connect-preview`.*

## Core Principle

Nox Evolution improves software, configuration, skills, and workflows — **not** underlying AI model weights. Default autonomy mode is **`Level2Recommend`** (analysis and proposals only; no automatic self-modification).

## Current Scope

- Analysis runs only when explicitly requested. The source root is discovered above the output directory by locating `Nox.sln` and `src/Nox.Desktop/Nox.Desktop.csproj`. If absent, the Analyze button stays disabled.
- The scanner counts `.cs` and `.csproj` files and inspects files up to `2 MiB` for `TODO:` / `FIXME:` comments while skipping build outputs and reparse points. Proposals for compiler warnings, remote MCP, and local wake-word support are static review items independent of the scanned repo. The scan never triggers builds or installs.
- Emergency stop cancels analysis via the supervisor's `CancellationToken`. Evaluation helpers compare provided snapshots. Automated isolated implementation, approval execution, and rollback remain future work.

## Target 14-Stage Pipeline

`OBSERVE → DIAGNOSE → PROPOSE → AUTHORIZE → ISOLATE → IMPLEMENT → BUILD → TEST → EVALUATE → REVIEW → APPROVE → DEPLOY → MONITOR → ROLLBACK IF REQUIRED`

## Protected Security Boundaries (`ProtectedSecurityBoundaries`)

`PermissionBroker`, `NoxMcpGateway`, `NoxAgentSupervisor`, `WindowsCredentialStore`, `WindowsDpapiProtector`, `Nox.Recovery`, `NoxUpdateEngine`, `PromptInjectionGuard`, `SecretRedactor`, `PathGuard`.

Changes touching these components are blocked by `NoxAutonomyPolicy` without separate technical review and explicit user approval.

## Updates & Supply Chain

- Release channels: `Stable` (default), `Preview`, `Developer`, `Experimental`.
- SHA-256 checksums are validated — **note:** a hash alone does not replace an Authenticode code-signing certificate (still pending prior to signed releases).
- Windows Update remains entirely under Windows control.
