# Nox SDK

*Originally introduced in `0.7.0-evolution` (contract `1.9.0`); current repository version is `0.8.0-connect-preview` (contract `1.10.0`).*

`Nox.SDK` provides `NoxSdkClient` for local .NET applications. Shared contracts live in `Nox.Contracts`, and the standalone sample app lives in `src/Nox.Apps.Notes`.

1. An app identifies itself using `NoxAppManifest` and a unique app ID.
2. `NoxSdkClient` exposes events, notifications, permission checks, local logging, and design tokens.
3. `TryWriteScopedJson` writes data under an app-scoped directory. Credentials belong exclusively in Windows Credential Manager.
4. Apps release client resources via `Dispose` on exit.

MCP integrations currently use the [local StdIO interface](MCP_ARCHITECTURE.md). A published standalone MCP SDK, full plugin process isolation, and signed third-party plugin installation remain future work.
