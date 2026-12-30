# SECURITY.md — Sicherheitsmodell von Nox

## Verbindliche Systemgrenzen
- Keine Kernel-Manipulation, kein Bootloader-Eingriff, keine Deaktivierung von Microsoft Defender, Windows Update oder UAC.
- `app.manifest`: `<requestedExecutionLevel level="asInvoker" uiAccess="false" />`.
- `explorer.exe` bleibt unverändert die Windows-Standard-Shell.
- Autostart (`HKCU\...\Run\Nox`) ist standardmäßig **nicht** gesetzt.

## Berechtigungsstufen (`PermissionLevel`)
- **Level 0 (`Level0ReadInfo`):** Informationen lesen (Uhrzeit, Telemetrie, App-Liste, Gedächtnis lesen).
- **Level 1 (`Level1SafeLocal`):** Ungefährliche lokale Aktionen.
- **Level 2 (`Level2AuthorizedFileOrApp`):** Autorisierte Datei- und Anwendungsaktionen (z. B. Programmstart via KI).
- **Level 3 (`Level3ConfirmableSystemChange`):** Bestätigungspflichtige Systemänderungen — ohne `userConfirmed = true` immer blockiert.
- **Level 4 (`Level4CriticalAdmin`):** Kritische/administrative Aktionen — immer ausdrückliche Freigabe erforderlich.

- **Level 5 (`Level5Restricted`)** bleibt auch bei einer Bestätigung gesperrt.

Nicht vertrauenswürdige Quellen (`IsUntrustedOrigin = true`, z. B. spätere Webseiten im Browser) werden im `PermissionBroker` deterministisch für **alle Aktionen ab Level 2** blockiert — selbst bei gesetzter Bestätigung.

## Schutzmechanismen
- **`SecretRedactor`:** Filtert API-Schlüssel (`sk-...`, `sk-ant-...`, `AIza...`, `ghp_...`/`github_pat_...`, `AKIA...`, `xox[baprs]-...`), `Bearer`-Tokens, Header-Secrets und PEM-Private-Key-Blöcke aus Logs, Audit-Einträgen und Chat-Nachrichten.
- **`WindowsCredentialStore`:** OS-nativer Schlüsselspeicher (DPAPI pro Benutzer).
- **`WindowsDpapiProtector`:** Optionale lokale Verschlüsselung sensibler Gedächtniseinträge in SQLite.
- **`InputValidator`:** Erzwingt HTTPS für externe KI-Endpunkte; HTTP nur für `localhost`/`127.0.0.1`/`::1`. Blockiert UserInfo-URLs (`https://user:pass@...` und schemalose `user:pass@...`) und validiert `ms-settings:`-URIs (inkl. Schutz vor `;`, `|`, `&`, Zeilenumbrüchen).
- **`PathGuard` & `SafeCodeExecutionGuard`:** Verhindern Path Traversal (`..`), Null-Bytes, Ausbruch aus erlaubten Stammverzeichnissen, Symlink-/Junction-/Reparse-Point-Umgehung (über alle Pfadsegmente) und reservierte Windows-Gerätenamen (`CON`, `NUL`, `COM1`–`COM9`, `LPT1`–`LPT9`).
- **Tastenkürzel & Win-Key-Hinweis:** Globale Kurzbefehle nutzen `RegisterHotKey` (ohne Hook). Nur die optionale Funktion „Windows-Taste → Startmenü“ installiert separat einen foreground-begrenzten `WH_KEYBOARD_LL`-Hook (`WindowsWinKeyInterceptor.cs`), der ausschließlich solo `Win`-Taps erkennt und niemals Zeichen speichert oder weiterleitet.
- **`PromptInjectionGuard`:** Erkennt typische Override-/Escalate-Muster in Benutzereingaben und kapselt externe Inhalte mit `<untrusted_data>`.
- Der Desktop protokolliert Entscheidungen des Permission Brokers im SQLite-Audit. Der separate MCP-Prozess verwendet einen begrenzten Arbeitsspeicher für Audit und Inspector. Hinweis: Das schreibgeschützte MCP-Werkzeug `nox.system.get_info` gibt lokal über StdIO `Environment.MachineName` zurück.
- **ZIP- & MCP-Limits:** `NoxFileOperationsService.ExtractZipArchive` prüft Zip-Slip, Unix-Symlink-Einträge, Eintragsanzahl (`10.000`) und Entpackgröße (`512 MiB`). `McpStdioClient` begrenzt Antwortzeilen auf `2 MiB`.

## Nox Connect in der V8.0-Vorschau

Der Benutzer aktiviert genau eine private IPv4-Adresse auf TCP-Port `47681`. Beim normalen Start gibt es keinen Empfang. Ein Offline-Wechsel, der Notfall-Stopp und das Schließen des Gerätefensters beenden die Sitzung. Der lokale MCP-Server bleibt davon getrennt.

Die [Gerätekopplung](docs/NOX_CONNECT.md) setzt eine geprüfte öffentliche Schlüsselkennung und einen getrennten Einmalcode voraus. Die Anzeige fremder Texte braucht eine eigene Freigabe pro Gerät. Ankommende Texte bleiben nicht vertrauenswürdig. Der Dienst verarbeitet keine Dateipfade oder Fernbefehle. Eine private IP-Adresse ist kein Vertrauensnachweis. Verwende nur ein bekanntes Netz, prüfe beide Gerätekennungen und widerrufe unbekannte Einträge.

## Grenzen von V7.0

Der lokale MCP-Server öffnet keinen Netzwerkport. Seine sieben Werkzeuge können keine Programme starten. Der Hub kann auf ausdrückliche Bedienung ein lokales Programm verbinden. Dieser Prozess besitzt die Rechte des Windows-Benutzers. Das Werkzeuglimit im Client isoliert den gestarteten Prozess nicht. Nur bekannte Programme verwenden und keine Zugangsdaten als Argumente übergeben.

Lokale Skills werden beim Laden und Aktivieren geprüft. Ausführbarer Code erhält keine automatische Freigabe. Die Erkennung verdächtiger Anweisungen bietet keinen vollständigen Schutz. Der Plugin-Validator prüft Metadaten. Für die Vertrauensprüfung von Herausgebern und die Installation signierter Erweiterungen fehlt noch eine vollständige Umsetzung.

## Verifikation
Automatisierte Prüfung jederzeit ausführbar via:
```powershell
.\scripts\verify-safety.ps1
```
