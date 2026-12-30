# Test Report (`0.8.0-connect-preview`)

> **Latest verified status:** See [GitHub Actions CI](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml) and [Preview Builds](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml) for the exact commit you are evaluating. Historical sections below describe earlier versions only and do not authorize unverified binary releases.

## Current Preview Verification (`0.8.0-connect-preview`)

| Check | Result | Notes |
|---|---|---|
| Release x64 build (`Nox.sln`, 18 projects) | Passed | 0 errors, 49 analyzer warnings on commit `8bc2a98` (see [KNOWN_ISSUES.md](KNOWN_ISSUES.md) for breakdown) |
| Unit tests (`Nox.UnitTests`) | 86 passed | 0 failed, 0 skipped |
| Integration tests (`Nox.IntegrationTests`) | 22 passed | Includes live `Nox.McpServer.exe` StdIO handshake & `Nox.Connect` mutual-TLS loopback |
| Safety, secret & PII scan (`scripts/verify-safety.ps1`) | Passed | Checks `explorer.exe`, `asInvoker`, autostart off, secrets, and user paths (not a formal audit) |
| Clean-profile manual launch of packaged ZIP | Pending | Required manual gate before publishing a public prerelease |
| Signed installer / physical two-PC LAN test | Pending | Unsigned preview; LAN tests currently use loopback |

## Archived Results (V7.0 `0.7.0-evolution` — 26 Dec 2026)

- 17 projects built cleanly in Debug and Release (`x64`), 0 errors, 42 warnings.
- 59/59 unit tests and 16/16 integration tests passed in both configurations.
- Two automated Release smoke launches (`--smoke-exit-ms=9000`) exited with code `0`.

## Explicitly Untested / Deferred

- Live paid cloud LLM endpoints (OpenAI / Gemini / Anthropic) — verified via HTTP mocks only.
- Live local `ollama serve` / LM Studio session — verified via HTTP mocks only.
- Remote MCP (Streamable HTTP / OAuth) — intentionally disabled in favor of local StdIO.
- Local wake-word engine — not yet integrated (`Push-to-Talk` only).
- Interactive microphone speech recognition, physical `Win` key tap, `Win+L`, and power actions — require manual testing on Windows 11.
