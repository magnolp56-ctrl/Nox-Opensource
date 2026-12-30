# Local MCP Architecture

Nox uses JSON-RPC 2.0 over StdIO. Both client and server implement a subset of MCP specification `2025-03-26` directly in .NET — with no external MCP SDK package and no network HTTP listener.

## Connection Flow

1. In **MCP Studio**, clicking *Test local Nox.McpServer* launches `Nox.McpServer.exe` from the desktop output folder, queries the catalog, and exits.
2. *Manage servers* opens the **MCP Hub**. Newly added entries start disabled. Enabling allows manual connection; only clicking *Connect* launches the chosen local executable with the current Windows user's permissions.
3. Without explicit escalation, the client restricts itself to discovery. Tool calls require at least Level 2 on both client configuration and user confirmation. Changing the permission limit disconnects the session. Command arguments are held in memory only and not persisted to disk.
4. External MCP clients can launch `Nox.McpServer.exe` directly. Passing `--repo="<project-path>"` grants read access to that single directory; omitting it leaves `nox.project.list` empty. The desktop emergency stop does not control independently launched server processes.

## Protocol & Boundaries

- The client validates protocol version and response IDs, queries declared capabilities, processes one tool call at a time, and caps response lines at `2 MiB`. Timeouts or malformed JSON terminate the session.
- `initialize` and `notifications/initialized` must finish before calling tools or reading resources. Each StdIO instance holds its own session, relies on local process launch trust, and provides no remote authentication.
- The tool catalog comes from `NoxMcpRouter.RegisterNativeReadOnlyCatalog`. All seven native tools accept empty arguments (`{}`); extra parameters are rejected, requests pass through `NoxMcpGateway`, and only native read-only tools are permitted. Output checks verify top-level JSON kind (object/array) rather than full JSON Schema validation.
- The server keeps audit events in memory. The desktop inspector shows host connection events. Tool responses from external servers are wrapped as untrusted data.
- The health resource `nox://status/health` is readable via `resources/read` and reports local file presence and `explorer.exe` status. Deeper database integrity checks remain future work.

| Tool | Output |
|---|---|
| `nox.system.get_info` | OS, architecture, processor count, runtime, and local machine name (`Environment.MachineName`) |
| `nox.system.get_memory` | Available system memory and server heap metrics |
| `nox.project.list` | Authorized project directory or empty list |
| `nox.project.get_status` | Count of `.csproj` and `.cs` source files |
| `nox.diagnostics.get_health` | Explorer status, settings file, DB file, and startup crash log presence |
| `nox.evolution.get_version` | App, contract, and MCP protocol versions |
| `nox.evolution.get_proposals` | Read-only self-analysis proposals for the authorized project |

## References

Follows the MCP specification (`2025-03-26`) for [lifecycle](https://modelcontextprotocol.io/specification/2025-03-26/basic/lifecycle), [StdIO transport](https://modelcontextprotocol.io/specification/2025-03-26/basic/transports), [tools](https://modelcontextprotocol.io/specification/2025-03-26/server/tools), and [resources](https://modelcontextprotocol.io/specification/2025-03-26/server/resources). Batch requests, Streamable HTTP, OAuth, and external-client interoperability have not yet been validated.
