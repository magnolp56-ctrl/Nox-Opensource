# Nox Threat Model (`0.7.0-evolution`)

| Bedrohung | Gegenmaßnahme (durch Code erzwungen) | Status |
|---|---|---|
| Direct / Indirect Prompt Injection | `PromptInjectionGuard` + Wrapping von Web-, MCP- & Sprachdaten | VERIFIED |
| Memory / Knowledge Poisoning | `NoxMemoryIntelligence.CanStoreAsMemory`, `NoxLearningGuard`, Projekttrennung | VERIFIED |
| Skill Poisoning / Rechteeskalation | `NoxSkillEngine.ValidateSkillSafety` blockiert `Level4+` & gefährliche Muster | VERIFIED |
| MCP Namespace Hijacking / Spoofing | `NoxMcpRouter.TryRegister` verweigert `nox.*` für externe Server | VERIFIED |
| Unautorisierte MCP-/Tool-Ausführung | `NoxMcpGateway` Default Deny + `PermissionBroker` L0–L5 (`Level5Restricted` unumgehbar) | VERIFIED |
| Path Traversal / Symlink Escape | `PathGuard` + `SafeCodeExecutionGuard` (`FileAttributes.ReparsePoint`) | VERIFIED |
| Secret Leakage (Logs/Inspector/Git) | `SecretRedactor` + `CredentialManager` + `scripts/verify-safety.ps1` | VERIFIED |
| Selbstgenehmigung / Endlosschleife | `NoxAgentSupervisor` (Limits, `userTriggered`-Check, globaler Emergency Stop) | VERIFIED |
| Unsichere Updates / Experimental Drift | `NoxUpdateEngine` (Kanal-Sperre, SHA-256, Freigabepflicht; Authenticode noch offen) | PARTIAL |
| Plugin-Code im Hauptprozess | `NoxPluginValidator` erzwingt Prozessisolation für Drittanbieter | IMPLEMENTED |
| Windows-Shell-Zerstörung | Kein Kernel-/Defender-/UAC-/Update-Eingriff, `explorer.exe` unberührt, `Nox.Recovery.exe` | VERIFIED |
