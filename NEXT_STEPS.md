# Nächste Schritte für Nox V8.0

## Aktuelle Prioritäten (30. Dezember 2026)

1. Das neueste konkrete ZIP verifizieren und in einem sauberen Windows-Benutzerprofil starten; Recovery und Rückkehr zu Windows testen.
2. Nach dokumentierter Prüfung ein klar gekennzeichnetes, unsigniertes GitHub-Prerelease veröffentlichen. Siehe [Release-Checkliste](docs/PACKAGING.md).
3. Sichere automatische Updates mit signierter Herkunft, ausdrücklicher Installationsfreigabe und getesteter Rückkehr zur vorherigen Version planen; Benutzerdaten schützen.
4. Die verbleibenden Compiler-Warnungen, Lokalisierung, UI und zwei reale LAN-Geräte gezielt prüfen.

## Weitere V8-Entwicklung

1. [Nox Connect](docs/NOX_CONNECT.md) auf zwei physischen Windows-PCs mit verschiedenen Adressen prüfen. QR-Import, beide Übertragungsrichtungen, Netzverlust, Widerruf, Offline-Wechsel und Notfall-Stopp protokollieren.
2. Für den nächsten mobilen Schritt die Android-Bauumgebung, Testgerät und Kompatibilität der Geräteschlüssel prüfen. Das Protokoll vor der Übernahme unabhängig prüfen lassen.
3. Pro Datenart eigene Freigaben, Löschung und Konfliktbehandlung planen, bevor Konversationen, Aufgaben oder Projekte synchronisiert werden.

## Offene Arbeiten aus V7.0

1. Die offenen Szenarien in der [Abnahme](FINAL_AUDIT.md) prüfen, insbesondere die Notfallbedienung und die Wiederherstellung.
2. Die [Aufgabenliste](TASK_TRACKER.md) für die noch fehlenden Integrationen abarbeiten.
3. Vor einem Release Signatur und Rückkehr zum letzten funktionierenden Stand mit einem isolierten Testpaket prüfen.

## Archiv der ursprünglichen Foundation-Planung

Mehrere der nachfolgend genannten Projekte sind inzwischen vorhanden.

1. **Runtime-Feinschliff & manuelle UI-Verifikation (Priorität 1):**
   - `Nox.exe` auf einem Windows-Testgerät interaktiv prüfen: Desktop-Layout, DPI-Skalierung, Glass/Mica vs. Performance Mode, Core-Audio-Lautstärke, Tray-Menü, Notfall-Hotkey (`Strg+Alt+Umschalt+X`) und `Nox.Recovery.exe`.
   - Falls ein lokales Ollama installiert wird (`ollama serve` + z. B. kleines Modell für 8 GB RAM wie `qwen2.5:3b` oder `llama3.2:1b`), Ende-zu-Ende-Streaming mit `Nox KI` testen.
2. **Phase 6 — Nox Browser (Priorität 2):**
   - Neues Projekt `src/Nox.Browser` anlegen (`Microsoft.Web.WebView2`), da WebView2 Evergreen `159.0.4402.78` bereits installiert ist.
   - Strikte Trennung: Webseiteninhalte sind stets `IsUntrustedOrigin = true` und dürfen niemals direkt privilegierte Tools oder Systembefehle auslösen.
3. **Phase 7 — Nox Gaming & Performance Engine (Priorität 3):**
   - Sichere Spielerkennung (Steam, Epic, Roblox, benutzerdefinierte Profile), dezente Benachrichtigung „Spiel erkannt. Gaming-Modus aktivieren?“, keine DLL-Injection/Anti-Cheat-Eingriffe.
   - Echte CPU-/RAM-/VRAM-Verlaufskurven und Vergleich vor/nach Aktivierung.
4. **Tool-Calling-Loop im `Nox.ApiHub` / `Nox.Intelligence` ausbauen (Priorität 4):**
   - Aktuell sind `NoxToolRegistry` + `IPermissionBroker` fertig getestet und im Offline-Diagnosemodus aktiv; für Cloud-/Ollama-Provider als Nächstes nativen JSON-Tool-Call-Parser + Bestätigungsdialog für Level 2/3 in `IntelligenceView` verdrahten.
5. **Phase 8 — Nox SDK & erste Beispiel-App (Priorität 5):**
   - `src/Nox.SDK` und eine eigenständige Beispiel-App (`Nox Notes`) auf Basis von `Nox.Contracts` und `Nox.Design` erstellen.
6. **Phase 10 — Installer & Update (Priorität 6):**
   - Benutzerbezogenes MSIX- oder Setup-Paket, Prüfsummen (`SHA256SUMS.txt`), dokumentierte Code-Signing-Optionen (keine erfundenen Zertifikate).
