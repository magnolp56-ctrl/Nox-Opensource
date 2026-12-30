# Security Model

## System Boundaries

- No kernel modifications, no bootloader changes, and no disabling of Microsoft Defender, Windows Update, or UAC.
- `app.manifest`: `<requestedExecutionLevel level="asInvoker" uiAccess="false" />`.
- `explorer.exe` remains the default Windows shell.
- Autostart (`HKCU\...\Run\Nox`) is **disabled** by default.

## Permission Levels (`PermissionLevel`)

- **Level 0 (`Level0ReadInfo`):** Read-only information (time, telemetry, app catalog, reading memory).
- **Level 1 (`Level1SafeLocal`):** Low-risk local actions.
- **Level 2 (`Level2AuthorizedFileOrApp`):** Authorized file and application actions (e.g., launching an app via AI).
- **Level 3 (`Level3ConfirmableSystemChange`):** System changes requiring confirmation — always blocked unless `userConfirmed = true`.
- **Level 4 (`Level4CriticalAdmin`):** Critical or administrative actions — explicit user approval required every time.
- **Level 5 (`Level5Restricted`):** Permanently blocked, even when confirmed.

Untrusted origins (`IsUntrustedOrigin = true`, such as web page content) are deterministically blocked by `PermissionBroker` for **all actions at Level 2 and above**, even with confirmation.

## Safeguards

- **`SecretRedactor`:** Redacts API keys (`sk-...`, `sk-ant-...`, `AIza...`, `ghp_...`/`github_pat_...`, `AKIA...`, `xox[baprs]-...`), `Bearer` tokens, header secrets, and PEM private key blocks from logs, audit records, and chat messages.
- **`WindowsCredentialStore`:** OS-native credential storage (per-user DPAPI).
- **`WindowsDpapiProtector`:** Optional local encryption for sensitive memory entries stored in SQLite.
- **`InputValidator`:** Enforces HTTPS for external AI endpoints (HTTP allowed only for `localhost`, `127.0.0.1`, and `::1`). Blocks `user:pass@host` UserInfo URLs (both with and without scheme) and validates `ms-settings:` URIs (rejecting `;`, `|`, `&`, spaces, quotes, and line breaks).
- **`PathGuard` & `SafeCodeExecutionGuard`:** Prevent path traversal (`..`), null bytes, escaping allowed roots, symlink/junction/reparse-point traversal (checked across all path segments), and reserved Windows device names (`CON`, `PRN`, `AUX`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`).
- **Hotkeys & Win-key interceptor:** Global shortcuts use `RegisterHotKey` without any hook. Only the optional "Windows key → Start Menu" feature installs a foreground-scoped `WH_KEYBOARD_LL` hook (`WindowsWinKeyInterceptor.cs`) solely to detect solo `Win` taps; it never logs or stores typed characters.
- **`PromptInjectionGuard`:** Flags common override/escalation phrases and wraps untrusted content in `<untrusted_data>` tags.
- **Audit & limits:** Desktop `PermissionBroker` decisions are recorded in SQLite. The separate MCP process uses bounded in-memory audit and inspector logs. `NoxFileOperationsService.ExtractZipArchive` enforces Zip-Slip, Unix symlink, entry-count (`10,000`), and extracted-size (`512 MiB`) limits. `McpStdioClient` caps response lines at `2 MiB`.
- **Local hostname disclosure:** The read-only MCP tool `nox.system.get_info` returns `Environment.MachineName` over local StdIO only.

## Nox Connect (V8.0 Preview)

Users explicitly bind a single private IPv4 address on TCP port `47681`; listening is off at startup. Switching offline, triggering emergency stop, or closing the Devices window ends the session. The local MCP server remains separate.

Pairing ([docs/NOX_CONNECT.md](docs/NOX_CONNECT.md)) requires a verified SPKI public-key fingerprint and a separate one-time 8-digit code. Receiving text requires an explicit per-device grant; incoming text stays untrusted, and the service never handles file paths or remote commands. A private IP is not proof of trust — use only trusted networks, verify both fingerprints, and revoke unknown devices.

## Local MCP Server & Skill Limits

The local `Nox.McpServer` opens no network port, and its 7 read-only tools cannot start processes. The MCP Hub in the desktop UI can launch a user-configured local command with the current Windows user's permissions; client-side tool limits do not sandbox that external process. Only connect trusted local programs and never pass credentials in arguments.

Local skills are scanned on load and activation; executable code is never auto-approved. Pattern checks are defense-in-depth, not complete isolation. Plugin manifest validation (`NoxPluginValidator`) is implemented, but full process isolation, publisher trust, and signed plugin installation are not yet implemented.

## Verification

Run the automated safety and secret scan anytime:

```powershell
.\scripts\verify-safety.ps1
```

## Reporting Vulnerabilities

**GitHub Private Vulnerability Reporting is enabled** on this repository. Please report security issues privately through the **Security → Report a vulnerability** tab instead of opening public issues, and never include secrets, tokens, or personal data.
