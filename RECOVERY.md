# Recovery & Safe Return to Windows

Windows remains fully operational at all times. Nox never modifies the kernel, bootloader, Microsoft Defender, Windows Update, or `explorer.exe`. Autostart is **disabled** by default.

## 5 Independent Ways Back to Windows

1. **Top-right button:** **Return to Windows** in the Nox System Bar.
2. **Global emergency shortcuts:**
   - Primary: **`Ctrl + Alt + Shift + X`**
   - Alternative: **`Ctrl + Alt + Shift + F12`**
3. **System tray menu:** Right-click the tray icon → *Return to Windows*, *Exit Nox*, or *Launch Recovery Tool*.
4. **Standard Windows exit:** `Alt+F4`, `Ctrl+Shift+Esc` (Task Manager), or `Ctrl+Alt+Del`.
5. **Standalone recovery tool (no WinUI 3 dependency):**
   ```powershell
   .\src\Nox.Recovery\bin\Release\net10.0-windows10.0.22621.0\Nox.Recovery.exe --status
   ```
   Supported flags: `--status`, `--terminate`, `--disable-autostart`, `--reset-ui`, `--restore-desktop`, `--open-logs`.

## Emergency Stop (Agents, MCP & Connect)

Clicking **Stop All** (Agents) or **Emergency Stop** (MCP Studio) halts the agent supervisor, locks the MCP gateway, stops any active `Nox.Connect` listener, drops managed MCP client sessions, and cancels running self-analysis. Independently launched external processes remain outside this scope.

Automatic database recovery and full update rollback are not yet implemented.

## Settings Recovery

- `settings.json` is written atomically via `.tmp` with an automatic `settings.json.bak` copy.
- If `settings.json` is corrupted, `NoxSettingsStore` restores from `.bak` or falls back to safe defaults.
- All settings can be reset under *Settings → Recovery*.
- Local data directories: `%LocalAppData%\Nox\config\`, `data\`, and `logs\`.

## Run Safety Scan

```powershell
.\scripts\verify-safety.ps1
```
