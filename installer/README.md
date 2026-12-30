# Installer Notes

For current per-user preview installation (no administrator rights required), use [scripts/install.ps1](../scripts/install.ps1) or [scripts/install.cmd](../scripts/install.cmd).

A signed MSIX/setup installer is planned for a later milestone:

- Per-user install without requiring elevation
- Standalone `Nox.Recovery.exe` (no WinUI 3 dependency)
- Verified `SHA256SUMS.txt` checksum alongside every release ZIP
- Clean uninstall with optional removal of `%LOCALAPPDATA%\Nox`
- Valid Authenticode / Azure Trusted Signing certificate before claiming signed-release status (no self-signed production signatures)
