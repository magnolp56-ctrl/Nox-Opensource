# Architecture Decision Records (ADRs)

| ID | Decision | Summary |
|---|---|---|
| ADR-001 | Native WinUI 3 + .NET 10 LTS instead of Electron | Lower RAM/CPU overhead, native Mica/DesktopAcrylic materials, direct Win32/COM interop, Visual Studio 2026 compatibility. |
| ADR-002 | Unpackaged self-contained Windows App SDK | Uses `<WindowsPackageType>None</WindowsPackageType>` + `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` to avoid DDLM bootstrapper error `0x80670016` on Windows 11. |
| ADR-003 | Standalone `Nox.Recovery.exe` (no WinUI) | Pure .NET recovery CLI stays launchable even if UI configuration or WinUI fails. |
| ADR-004 | Keep `explorer.exe` + 5 return paths | Runs as `asInvoker`, autostart disabled by default, with Return button, `Ctrl+Alt+Shift+X`/`F12`, tray menu, standard exit, and `Nox.Recovery.exe`. |
| ADR-005 | Windows Credential Manager & DPAPI | API keys live exclusively in `CredWriteW`/`CredReadW`/`CredDeleteW`; sensitive memory entries use optional per-user DPAPI (`ProtectedData`). |
| ADR-006 | Endpoint/capability-based provider detection | `ProviderDetector` identifies providers via URL, port, protocol path, and model IDs — never solely from key prefixes. |
| ADR-007 | Lightweight Win32 telemetry | `WindowsHardwareMonitor` uses `GetSystemTimes`, `GlobalMemoryStatusEx`, `GetSystemPowerStatus`, and `powrprof.dll` instead of heavy WMI/PowerShell polling. |
| ADR-008 | Original visual design inspired by translucent glass hierarchies | Two-layer separation (translucent chrome vs. high-contrast content cards), original palette and icon assets — no third-party proprietary assets copied. |
| ADR-009 | Maintain classic `Nox.sln` directly | Avoids a `.NET SDK 11.0.101` (`de-DE`) `dotnet sln add` duplicate-project quirk when adding projects to the same solution folder. |
