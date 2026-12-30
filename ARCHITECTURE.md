# System Architecture

## Principles

- **Modular monolith** with clear project boundaries instead of premature microservices.
- **Platform separation:** Domain, security, storage, networking, and AI libraries target pure `net10.0` with no WinUI dependency so they remain reusable across CLI tools, tests, SDK consumers, and future clients.
- **Least privilege & defense in depth:** Deterministic `PermissionBroker` (Levels 0–5, with Level 5 permanently blocked), `PathGuard`, `SafeCodeExecutionGuard`, `InputValidator`, `SecretRedactor`, and `PromptInjectionGuard`.
- **Independent recovery:** `Nox.Recovery.exe` has **no** dependency on WinUI 3 or Windows App SDK.

## Dependency Graph

```mermaid
flowchart TD
  Desktop["Nox.Desktop (WinUI 3, unpackaged)"] --> Design["Nox.Design"]
  Desktop --> Platform["Nox.Platform.Windows"]
  Desktop --> Intel["Nox.Intelligence"]
  Desktop --> Memory["Nox.Memory (SQLite)"]
  Desktop --> Security["Nox.Security"]
  Desktop --> Core["Nox.Core"]
  Desktop --> Contracts["Nox.Contracts"]
  Desktop --> Connect["Nox.Connect"]

  Connect --> Security
  Connect --> Contracts
  Desktop -. StdIO .-> MCP["Nox.McpServer"]
  MCP --> Intel
  MCP --> Core
  MCP --> Security
  MCP --> Contracts
  Design --> Core
  Design --> Contracts
  Platform --> Core
  Platform --> Security
  Platform --> Contracts
  Intel --> ApiHub["Nox.ApiHub"]
  Intel --> Security
  Intel --> Core
  Intel --> Contracts
  ApiHub --> Security
  ApiHub --> Core
  ApiHub --> Contracts
  Memory --> Security
  Memory --> Contracts
  Core --> Security
  Core --> Contracts
  Security --> Contracts

  Recovery["Nox.Recovery (Standalone, no WinUI)"] --> Platform
  Recovery --> Core
```

## Key Interfaces (`Nox.Contracts`)

- **Security:** `IPermissionBroker`, `IAuditSink`, `ICredentialStore`, `ISecretProtector`
- **AI / API Hub:** `IAiProviderAdapter`, `INoxTool`, `AiProviderConfig`, `ChatRequest`, `ChatChunk`, `ProviderValidationResult`
- **Platform:** `IHardwareMonitor`, `IAppCatalogService`, `IAudioControlService`, `INetworkStatusService`, `IProcessLauncher`, `IAutostartService`
- **Device Channel:** `INoxDeviceSyncChannel`
- **Memory:** `IMemoryStore`
- **SDK / Settings:** `NoxAppManifest`, `NoxDesignTokenPalette`, `NoxSettingsModel`

## Local Device Channel (`Nox.Connect`)

`Nox.Desktop` connects `INoxDeviceSyncChannel` to `PermissionBroker` and Windows CNG/DPAPI identity storage. The UI explicitly starts and stops listening; `Nox.Connect` handles invitations and mutually authenticated TLS 1.2/1.3 without depending on WinUI, AI, or MCP. See [docs/NOX_CONNECT.md](docs/NOX_CONNECT.md) for protocol limits and storage details.

## Local User Data Paths

- Root: `%LocalAppData%\Nox`
  - `config\settings.json` (+ `.bak` atomic backup)
  - `data\nox-memory.db` (SQLite, WAL mode)
  - `data\devices.v1.bin` (DPAPI-protected paired device registry)
  - `logs\nox-YYYYMMDD.jsonl` (secret-redacted, 2 MB rotation)
  - `backups\` (JSON exports & settings backups)
- API keys: Stored exclusively in **Windows Credential Manager** under `Nox/AI/<provider-id>`.

## MCP, Control Plane & Extensions

- `Nox.Desktop` and `Nox.McpServer` share the read-only catalog defined in `NoxMcpRouter`; the MCP server process manages its own session handshake and validation. See [docs/MCP_ARCHITECTURE.md](docs/MCP_ARCHITECTURE.md).
- `NoxControlPlane` coordinates the agent supervisor and MCP gateway. Emergency stop terminates managed connections and cancels read-only self-analysis ([docs/EVOLUTION_ARCHITECTURE.md](docs/EVOLUTION_ARCHITECTURE.md)).
- `Nox.Browser` manages browser session logic and policies, `Nox.Gaming` monitors processes, and `Nox.SDK` powers the standalone `Nox.Apps.Notes` app ([docs/SDK.md](docs/SDK.md)).
