# Threat Model (`0.8.0-connect-preview`)

| Threat | Mitigation (enforced in code) | Status |
|---|---|---|
| Direct / indirect prompt injection | `PromptInjectionGuard` + `<untrusted_data>` wrapping for web, MCP, and voice input | VERIFIED |
| Memory / knowledge poisoning | `NoxMemoryIntelligence.CanStoreAsMemory`, `NoxLearningGuard`, project scoping | VERIFIED |
| Skill poisoning / privilege escalation | `NoxSkillEngine.ValidateSkillSafety` blocks `Level4+` and suspicious patterns | VERIFIED |
| MCP namespace hijacking / spoofing | `NoxMcpRouter.TryRegister` denies `nox.*` prefix for external servers | VERIFIED |
| Unauthorized MCP / tool execution | `NoxMcpGateway` default deny + `PermissionBroker` Levels 0–5 (`Level5Restricted` unbypassable) | VERIFIED |
| Path traversal / symlink / device-name escape | `PathGuard` + `SafeCodeExecutionGuard` (full-segment `ReparsePoint` checks + reserved names) | VERIFIED |
| Zip-Slip / Zip-Bomb / symlink archive extraction | `NoxFileOperationsService.ExtractZipArchive` (root check, Unix symlink block, `10,000` entries / `512 MiB` caps) | VERIFIED |
| Secret leakage (logs / inspector / git) | `SecretRedactor` + Windows Credential Manager + `scripts/verify-safety.ps1` | VERIFIED |
| Self-approval / runaway agent loops | `NoxAgentSupervisor` (runtime/call/token/cost limits, `userTriggered` check, emergency stop) | VERIFIED |
| Unverified LAN peer / MITM (`Nox.Connect`) | Mutual TLS 1.2/1.3, SPKI fingerprint pinning, 8-digit one-time code, opt-in receive grant | PARTIAL (physical two-PC LAN validation pending) |
| Unsafe updates / experimental drift | `NoxUpdateEngine` (channel lock, SHA-256 check, explicit approval; Authenticode pending) | PARTIAL |
| Untrusted plugin code in main process | `NoxPluginValidator` performs manifest metadata validation only; full process isolation/sandboxing, publisher trust, and signed plugin installation are not yet implemented | PARTIAL |
| Windows shell / OS tampering | No kernel/Defender/UAC/Update changes, `explorer.exe` untouched, standalone `Nox.Recovery.exe` | VERIFIED |
