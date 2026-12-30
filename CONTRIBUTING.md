# Contributing

Thank you for your interest in contributing! This project is open source under the [MIT License](LICENSE).

## Getting Started

1. Install **Windows 11 (x64)** and the **.NET 10 SDK** (or newer SDK with `net10.0` targeting support).
2. Optional for full UI editing: **Visual Studio 2026** with the **.NET Desktop Development** and **Windows Application SDK** workloads.
3. Fork the repository, create a feature branch, and build/test locally:

```powershell
.\scripts\build.ps1 -Configuration Debug
.\scripts\test.ps1 -Configuration Debug
.\scripts\verify-safety.ps1
```

## Contribution Guidelines

- **Respect Windows system boundaries:** Never modify `explorer.exe`, Defender, Windows Update, UAC, or registry shell keys. Keep `requestedExecutionLevel` set to `asInvoker`.
- **Keep secrets and personal data out of commits:** Never commit API keys, local user paths, email addresses, `.db`, `.log`, or `publish/` output.
- **PermissionBroker enforcement:** Any action touching files, processes, or network resources must go through `IPermissionBroker`.
- **Tests:** Add unit or integration tests in `tests/` for new features or bug fixes.
- **Naming & theming:** Prefer `settings.BrandName`, `settings.BrandTagline`, `settings.UserProfile.DisplayName`, `NoxDesignTokens`, and `NoxTheme.xaml` brushes over hardcoded strings or hex colors.

## Reporting Bugs & Security Issues

- Use the GitHub issue templates in `.github/ISSUE_TEMPLATE/` for bugs and feature requests.
- For security vulnerabilities, please review [SECURITY.md](SECURITY.md) before filing a public report.

## Small, useful first contributions

- Reproduce a [known issue](KNOWN_ISSUES.md) on Windows 11 with the current preview, and attach minimal steps and the commit/version. Avoid personal paths, API keys and private data.
- Translate one view's German labels into the existing localization system, or replace hard-coded colors with existing design tokens.
- Add a regression test for a specific bug or permission boundary. Include the failing case and the fix.

Start with a small pull request. Open a discussion in an issue before making large architecture changes. Use [the test report](TEST_REPORT.md) and the Actions checks to verify your contribution.
