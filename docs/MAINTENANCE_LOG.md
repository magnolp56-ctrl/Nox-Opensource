# Public repository maintenance log

This is a factual record for **Nox-Opensource**, separate from the [project introduction](PROJECT_OVERVIEW.md), software version history and earlier development handoffs. It records only public repository work.

## 30 December 2026

| Change | Evidence | Verification / limits |
| --- | --- | --- |
| Public preview source and MIT license | [Initial public commit](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/5f56da4a43d8d6bdbe208933dabba792f7e7cf4b) | Source is available. This is not a production release. |
| Simplified Windows instructions and ZIP build workflow | [dc46b6c](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/dc46b6c7c73f531824a22bc1ce3207ea881f2dae), [78ed86f](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/78ed86fc4a1e08ed9a6c8a53b77e9b8e27d5b09a) | Build, tests, ZIP structure and checksum passed in [package run 52740978864](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52740978864). No public binary release. |
| Secret scan hardened and current test evidence recorded | [b96ddba](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/b96ddba3aca639463ef33462701a731b48379954) | Secret values are omitted from scan warnings, and multiple matches are checked. [CI run 52742218576](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/runs/52742218576): 86 unit tests, 22 integration tests, 0 build errors, 49 warnings, safety scan passed. |
| README design, contributor entry points and release preparation | [4cd6b32](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/4cd6b323f4d42a07bea73546558d22e17b5311a6) | Public README verified in GitHub; automated preview build and a manually gated prerelease workflow added. Prerelease workflow has not yet been executed. |
| Concise technical introduction | [455fcf0](https://github.com/magnolp56-ctrl/Nox-Opensource/commit/455fcf01329bc6c7b69fe1631dccb4ecc630c6a3) | Links checked. Current CI and review package status are shown on the Actions pages. |

## Current verification and next steps

- [Current CI runs](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/ci.yml) and [package runs](https://github.com/magnolp56-ctrl/Nox-Opensource/actions/workflows/portable-preview.yml) are authoritative for new commits. The successful results above apply only to their specified commits.
- Before a public binary release: use the exact latest ZIP on Windows, verify its SHA-256, launch on a clean profile without elevation, and test recovery and return to Windows. See [PACKAGING.md](PACKAGING.md).
- Signed installer, reliable in-app update/rollback, physical two-PC LAN validation, and further compiler-warning reduction are open work. The automated checks do not constitute independent security certification.

## Documentation map

| Need | Current source |
| --- | --- |
| Short introduction | [PROJECT_OVERVIEW.md](PROJECT_OVERVIEW.md) |
| Current project state and priorities | [PROJECT_STATE.md](../docs/archive/PROJECT_STATE.md), [NEXT_STEPS.md](../docs/archive/NEXT_STEPS.md), [TASK_TRACKER.md](../docs/archive/TASK_TRACKER.md) |
| Verified results | [TEST_REPORT.md](../TEST_REPORT.md) and GitHub Actions |
| Distribution | [README.md](../README.md), [PACKAGING.md](PACKAGING.md) |
| Architecture and safety | [ARCHITECTURE.md](../ARCHITECTURE.md), [SECURITY.md](../SECURITY.md), [THREAT_MODEL.md](THREAT_MODEL.md) |
| Historical evidence | Earlier sections in [CHANGELOG.md](../CHANGELOG.md), [FINAL_AUDIT.md](../docs/archive/FINAL_AUDIT.md), [MASTER_CHECKLIST.md](../docs/archive/MASTER_CHECKLIST.md), [PERFORMANCE_REPORT.md](../docs/archive/PERFORMANCE_REPORT.md) and the [handoff directory](archive/handoff) |

Historical records describe their originally tested versions. They are retained for transparency and are not proof for current binaries. The project is independently maintained; this record does not imply affiliation with any AI provider.
