# RECOVERY.md — Sichere Rückkehr zu Windows & Wiederherstellung

Windows bleibt jederzeit vollständig funktionsfähig. Nox verändert weder Kernel, Bootloader, Microsoft Defender, Windows Update noch `explorer.exe`. Autostart ist standardmäßig **deaktiviert**.

## 5 unabhängige Rückkehrwege zu Windows
1. **Sichtbarer Button** `Zurück zu Windows` oben rechts in der Nox System Bar.
2. **Globale Notfall-Tastenkombinationen:**
   - Primär: **`Strg + Alt + Umschalt + X`**
   - Alternativ (neu in V5.2): **`Strg + Alt + Umschalt + F12`**
3. **System-Tray-Menü** neben der Windows-Uhr (Rechtsklick → `Zurück zu Windows` / `Nox vollständig beenden` / `Recovery-Werkzeug starten`).
4. **Normales Windows-Beenden:** `Alt+F4`, `Strg+Umschalt+Esc` (Windows Task-Manager) oder `Strg+Alt+Entf`.
5. **Unabhängiges Recovery-Werkzeug (ohne WinUI 3):**
   ```powershell
   & "<repo>\src\Nox.Recovery\bin\Release\net10.0-windows10.0.22621.0\Nox.Recovery.exe" --status
   ```

## Notfall-Stopp in V7.0

„Alle stoppen“ in Agents und „Emergency Stop“ im MCP Studio stoppen den Agenten-Supervisor, sperren das Gateway und trennen die vom Desktop verwalteten Verbindungen. Die Selbstanalyse erhält das Abbruchsignal. Nach dem Zurücksetzen ist eine neue Verbindung erforderlich. Unabhängig gestartete Prozesse bleiben außerhalb dieses Stopps.

Mit `--status` lässt sich der Zustand ohne Änderungen prüfen. Die automatische Wiederherstellung von Datenbanken und ein vollständiger Update-Rollback stehen noch aus.

## Konfigurations-Wiederherstellung
- `settings.json` wird atomar über `.tmp` gespeichert und legt automatisch `settings.json.bak` an.
- Bei beschädigter Datei stellt `NoxSettingsStore` automatisch aus `.bak` oder den sicheren Standardwerten wieder her.
- Über `Nox Settings → Wiederherstellung` lassen sich alle Einstellungen auf Standard zurücksetzen.
- Datenpfade: `%LocalAppData%\Nox\config\`, `%LocalAppData%\Nox\data\`, `%LocalAppData%\Nox\logs\`.

## Sicherheitsprüfung ausführen
```powershell
& "<repo>\scripts\verify-safety.ps1"
```
