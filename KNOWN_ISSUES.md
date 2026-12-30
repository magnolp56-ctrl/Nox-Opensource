# Known Issues & Current Limitations

## Fixed in Open-Source Hardening (`0.8.0-connect-preview`)

- Removed personal paths, machine/AV notes, hardcoded RAM values, and nested private-repository references from source, configuration, docs, and tests (see [docs/CUSTOMIZATION.md](docs/CUSTOMIZATION.md)).
- Wired live configuration for `BrandName`, `BrandTagline`, `UserProfile.DisplayName`, `AccentColorHex`, `SecondaryAccentHex`, `CustomBackgroundHex`, and `UiFontScale` in *Settings → Appearance* (including `.webp` wallpaper picker support).
- Security fixes: full-segment reparse-point checks in `PathGuard` & `SafeCodeExecutionGuard`, reserved Windows device-name sanitization in `PathGuard`, scheme-less `user:pass@host` UserInfo blocking in `InputValidator.TryNormalizeBrowserNavigation`, expanded `SecretRedactor` (GitHub/AWS/Slack/PEM), ZIP entry/size/symlink limits in `ExtractZipArchive`, `2 MiB` line limit & escaped-quote parsing in `McpStdioClient`, bounded concurrent TLS listener (`SemaphoreSlim(4)`) in `NoxConnectChannel`, and accurate documentation of the foreground-scoped `WH_KEYBOARD_LL` hook.
- Runtime fixes: live RAM detection in `SettingsView`, `DispatcherQueue` marshaling & `IDisposable` cleanup in `AgentsView` and `EvolutionView`, `ConcurrentDictionary` for `ActiveMcpClients`, guarded JSON parsing in `OpenAiCompatibleAdapter`, `SqliteCacheMode.Default`, dynamic `CultureInfo` in `HomeView` & `MainWindow`, `ToggleSwitch` revert handling in `DevicesView`, and dynamic Git Bash discovery in `WindowsTerminalSession`.

## Open Limitations & Bugs (`0.8.0-connect-preview`)

1. **Nox Connect ([docs/NOX_CONNECT.md](docs/NOX_CONNECT.md)):** Requires a private IPv4 address; IP changes may require re-pairing. An interrupted confirmation can leave one device with a partial entry. Receiving text defaults to blocked on new pairings. Physical two-PC LAN testing as well as Android and Wear OS clients are still pending.
2. **Incomplete English UI localization (`en-US`):** The language switch updates greetings, date formatting, and `NoxLocalization` keys, but most WinUI views still contain German UI strings.
3. **Remaining hardcoded neutral hex colors:** Primary accent, secondary accent, and background colors update live through `NoxTheme.xaml`. Roughly 150 neutral/alpha hex colors across `MainWindow.xaml` and individual views have not yet been migrated to theme tokens.
4. **MCP Hub server list is in-memory only:** External MCP servers added under *Agents → MCP Hub* are not persisted across restarts.
5. **Evolution self-analysis:** Three proposals in `NoxEvolutionEngine.cs` (`evo.code-analysis`, `evo.mcp-remote-auth`, `evo.wakeword-local`) are static checklists independent of the scanned repository.
6. **`Nox.Apps.Notes` theme sync:** Uses `NoxVisualMode.Premium` directly instead of reading settings from the main desktop app.
7. **Live LLM & voice validation:** `Ollama`, `LM Studio`, `OpenAI`, `Anthropic`, and `Gemini` adapters are verified with mock HTTP tests; live endpoint validation and a local wake-word engine (`WakeWordEnabled` is prepared without an engine) remain open.
8. **Code signing & installer:** `scripts/package-preview.ps1` builds an unsigned portable ZIP; an Authenticode-signed MSIX/installer and in-app updater with rollback are not yet implemented.
9. **Analyzer warnings & `async void`:** Builds produce `0` errors and `49` recommended `.NET` code-analysis warnings (`CA1001`, `CA1305`, `CA1707`, `CA1822`, etc.). Cleanup of warnings, `async void` handlers, and empty `catch` blocks is ongoing.
10. **`.NET SDK 11.0.101` `dotnet sln add` locale quirk:** Adding a second project to the same solution folder in a classic `.sln` on a German locale can falsely report a duplicate. Workaround: edit `Nox.sln` directly or use Visual Studio 2026.
11. **Windows App Runtime bootstrapper:** `Nox.Desktop` and `Nox.Apps.Notes` use `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` to avoid DDLM bootstrapper error `0x80670016` (larger output folder, reliable unpackaged startup).
12. **Display brightness & Bluetooth controls:** Open the official Windows Settings pages (`ms-settings:display`, `ms-settings:bluetooth`).
