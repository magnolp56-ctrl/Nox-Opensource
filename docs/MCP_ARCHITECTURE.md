# Lokales MCP in Nox V7.0

Nox verwendet JSON-RPC 2.0 über StdIO. Client und Server implementieren einen Teil der MCP-Version `2025-03-26` direkt in .NET. Es gibt kein separates MCP-SDK-Paket und keinen HTTP-Listener.

## Verbindung

1. Im MCP Studio startet „Lokalen Nox.McpServer testen“ die EXE aus dem Desktop-Ausgabeordner. Der Test fragt den Katalog ab und beendet den Prozess.
2. „Server verwalten“ öffnet den MCP Hub. Ein neuer Eintrag ist deaktiviert. „Aktivieren“ erlaubt die manuelle Verbindung. Erst „Verbinden“ führt das gewählte lokale Programm mit Windows-Benutzerrechten aus.
3. Ohne weitere Erlaubnis beschränkt sich der Client auf die Erkennung. Werkzeugaufrufe brauchen mindestens Stufe 2 auf beiden Seiten der Client-Konfiguration sowie eine Bestätigung. Bei einer Änderung des Limits wird die Verbindung getrennt. Der Hub speichert keine Argumente auf der Festplatte.
4. Ein externer Client kann `Nox.McpServer.exe` selbst starten. Mit `--repo="<Projektpfad>"` legt der startende Prozess genau ein Projekt fest. Ohne Parameter bleibt `nox.project.list` leer. Der Desktop-Notfall-Stopp erfasst keine unabhängig gestarteten Server.

## Protokoll und Grenzen

- Der Client prüft die ausgehandelte Version und die Antwort-ID. Er fragt die angekündigten Fähigkeiten ab. Die Transportverbindung verarbeitet je einen Werkzeugaufruf. Ein Zeitlimit oder fehlerhaftes JSON beendet die Sitzung.
- `initialize` und `notifications/initialized` müssen vor dem Zugriff auf Werkzeuge und Ressourcen abgeschlossen sein. Jede StdIO-Instanz hat eine eigene Sitzung. Sie vertraut auf den lokalen Prozessstart und bietet keine Remote-Authentifizierung.
- Der Katalog stammt aus `NoxMcpRouter.RegisterNativeReadOnlyCatalog`. Alle Eingaben sind leer oder `{}`. Der Server verwirft Zusatzargumente, prüft das Gateway und lässt nur native Leseoperationen zu. Er prüft den JSON-Grundtyp der Ausgabe. Dies ist keine allgemeine JSON-Schema-Implementierung.
- Der Server speichert Prüfereignisse im Arbeitsspeicher. Der Desktop-Inspector zeigt Verbindungsereignisse seines Hosts. Werkzeugantworten externer Prozesse werden als unvertrauenswürdige Daten gekennzeichnet.
- Die Health-Ressource `nox://status/health` kann über `resources/read` gelesen werden. Sie meldet die Existenz lokaler Dateien und den Explorer-Status. Eine Datenbankprüfung erfordert weitere Tests.

| Werkzeug | Ergebnis |
|---|---|
| `nox.system.get_info` | Betriebssystem, Architektur, Prozessorzahl, Laufzeit und Rechnername |
| `nox.system.get_memory` | Prozess- und GC-Werte |
| `nox.project.list` | Freigegebenes Projekt oder leere Liste |
| `nox.project.get_status` | Anzahl von Projektdateien und C#-Quellen |
| `nox.diagnostics.get_health` | Explorer, Einstellungen, Datenbankdatei und Absturzprotokoll |
| `nox.evolution.get_version` | Build-, Vertrags- und Protokollversion |
| `nox.evolution.get_proposals` | Vorschläge der Selbstanalyse im freigegebenen Projekt |

## Referenzen

Die Implementierung orientiert sich am [MCP-Verbindungsablauf](https://modelcontextprotocol.io/specification/2025-03-26/basic/lifecycle), am [StdIO-Transport](https://modelcontextprotocol.io/specification/2025-03-26/basic/transports) sowie an [Werkzeugen](https://modelcontextprotocol.io/specification/2025-03-26/server/tools) und [Ressourcen](https://modelcontextprotocol.io/specification/2025-03-26/server/resources). Für Batch-Anfragen, Streamable HTTP, OAuth und die Interoperabilität mit externen Anwendungen liegt keine Abnahme vor.
