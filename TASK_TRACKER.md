# Nox V7.0 · Aufgaben und Freigaben

> **Current V8 status (30 December 2026):** The following new priorities supersede the archived V7 planning table. Refer to [public maintenance log](docs/MAINTENANCE_LOG.md), [test evidence](TEST_REPORT.md), and [known issues](KNOWN_ISSUES.md).

| Area | Status | Next verified step |
| --- | --- | --- |
| Windows CI (recorded commit) | VERIFIED | 108 tests passed, 0 build errors. Re-run for each new commit. |
| Portable preview package | PARTIAL | Automated package and checksum verified previously; clean-profile Windows launch required for current ZIP. |
| Public releases | PARTIAL | Manually gated publication workflow added; not yet executed. |
| Automatic update and rollback | PLANNED | Design signed provenance and recovery tests before implementation. |
| LAN/device acceptance | PARTIAL | Two physical Windows devices and reconnect/revocation tests remain open. |
| Warning reduction and UI polish | PARTIAL | Fix compiler warnings and improve localization incrementally. |

## Archived V7 tracker

Stand 26. Dezember 2026. Die [Abnahme](FINAL_AUDIT.md) beschreibt die Nachweise. V7.0 ist ein Entwicklungsstand.

| Bereich | Status | Nächster prüfbarer Schritt |
|---|---|---|
| Wiederherstellung und Zusammenführung | VERIFIED | Der Hauptstand enthält die V7-Quellen. Ältere Kopien bleiben unverändert. |
| Solution und Regression | VERIFIED | 17 Projekte und jeweils 75 erfolgreiche Tests unter Debug und Release beibehalten. |
| Lokaler MCP-Server | VERIFIED | Die sieben lesenden Werkzeuge und die Health-Ressource bleiben der freigegebene lokale Umfang. |
| MCP Studio und Berechtigungen | PARTIAL | Durchgängige Tests der UI für Serververwaltung, Bestätigungen, Verbindungsabbruch und Inspector ergänzen. |
| Externe MCP-Verbindungen | BLOCKED | Vor Freischaltung von Streamable HTTP Authentifizierung, Origin-Prüfung, Zielbeschränkungen, Sitzungsablauf und Ratenlimits abnehmen. |
| Werkzeugkatalog und SDK | PARTIAL | MCP-, Skill- und Agentenmetadaten vereinheitlichen. Kompatibilität mit externen Clients prüfen. |
| Skills und Plugins | PARTIAL | Für ausführbare Pakete Herkunft, Signatur, Abhängigkeiten, Isolation, Installation und Deinstallation nachweisen. |
| Ereignisse, Wissen und Diagnose | PARTIAL | Modell-, Werkzeug- und Sicherheitsereignisse korrelieren. Aufbewahrung, Datenminimierung und Widerruf testen. |
| Selbstanalyse, Bewertung und Freigaben | PARTIAL | Einen genehmigten Änderungsvorschlag in einem isolierten Arbeitsbereich mit Diff und echten Testergebnissen bis zur Freigabe führen. |
| Notfall-Stopp | PARTIAL | Abbruch bei mehreren gleichzeitig laufenden Arbeitsabläufen und physischen Hotkeys prüfen. |
| Updates und Recovery | PARTIAL | Signaturprüfung, Safe Mode, Wiederherstellung aus einem geprüften Stand und Datenbankmigration mit Rollback an Testdaten abnehmen. |
| Lieferkette und Distribution | PARTIAL | Eine vollständige Komponentenliste einschließlich nativer Artefakte erzeugen und mit dem signierten Paket vergleichen. |
| Leistung | PARTIAL | Ersten Start mehrfach messen, Dauerbetrieb und Speicherentwicklung unter Last prüfen. |
| V8 und spätere Versionen | PLANNED | Geräteverträge sind vorbereitet. Kopplung, mobile Apps und Fernsteuerung sind nicht freigegeben. |
