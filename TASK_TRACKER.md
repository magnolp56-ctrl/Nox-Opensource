# Nox V7.0 · Aufgaben und Freigaben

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
