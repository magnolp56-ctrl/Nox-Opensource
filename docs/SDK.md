# Nox SDK in V7.0

`Nox.SDK` enthält den `NoxSdkClient` für lokale .NET-Anwendungen. Der Vertrag liegt in `Nox.Contracts`, die Beispielanwendung in `src/Nox.Apps.Notes`. Für die Projektversion `0.7.0-evolution` gilt die Vertragsversion `1.9.0`.

1. Eine Anwendung beschreibt sich mit `NoxAppManifest` und einer eindeutigen App-ID.
2. Der Client stellt Ereignisse, Benachrichtigungen, Berechtigungsprüfung, lokale Protokolle und Designwerte bereit.
3. `TryWriteScopedJson` legt Daten im appbezogenen Verzeichnis ab. Zugangsdaten gehören ausschließlich in den Windows-Schlüsselspeicher.
4. Die Anwendung gibt den Client beim Beenden mit `Dispose` frei.

MCP-Integrationen nutzen derzeit die [lokale StdIO-Schnittstelle](MCP_ARCHITECTURE.md). Ein veröffentlichtes MCP-SDK und die Installation nativer Drittanbieter-Plugins sind noch offen.
