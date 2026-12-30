# Übergabe · Nox V8.0 Vorschau (`0.8.0-connect-preview`)

**NOX — ONE INTELLIGENCE. EVERY DEVICE.**

Das maßgebliche Projekt liegt unter `<repo>`. Die Vorschau baut auf V7 (`9f257e0`) auf und umfasst 18 Projekte. [Nox Connect](../docs/NOX_CONNECT.md) unterstützt einzelne Textübergaben zwischen Windows-PCs. Ein gemeinsamer Gerätetest im privaten Netz steht noch aus.

- [Projektstatus](../PROJECT_STATE.md) und [Build](../BUILD.md)
- [MCP Studio und lokaler Server](../docs/MCP_ARCHITECTURE.md)
- [Ergebnisse der V7-Abnahme](../FINAL_AUDIT.md) und [offene Aufgaben](../TASK_TRACKER.md)

## Übernommene Funktionen

- **V6.1 (`bd24add`):** Identity Core, Capability Registry, 7 Persönlichkeitsprofile, 3 reale lokale OneCore-TTS-Stimmen (`Hedda`, `Katja`, `Stefan`), Push-to-Talk, `VoiceOverlay`, Memory/Tasks/Projects SQLite, Poisoning- & Secret-Schutz, `ProactiveEngine`, `VisionFoundation`.
- **V6.2:** `NoxMasterAgent` + MTP, `12` Agentenprofile & Routing, `NoxAgentSupervisor` + Approval Center + globaler Stopp, `NoxSkillEngine` (`5` reale Disk-Skills unter `skills/`), `NoxToolMetadataCatalog`, `McpStdioClient` (JSON-RPC 2.0 `2025-03-26`), `SafeCodeExecutionGuard`, `NoxAutomationEngine` (Idempotenz) + `NoxWorkflowCatalog`, `NoxLearningGuard`, `AgentsView` (8 Tabs), `agent_tasks` / `knowledge_entries` / `learning_notes` in SQLite, **V7.0-Readiness-Verträge** (`NoxEvolutionProposal`, `INoxEvolutionAnalyzer`).
