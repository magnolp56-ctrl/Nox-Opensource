# handoff/KNOWN_ISSUES.md — Bekannte Einschränkungen (Projektübergabe)

Vollständige Details: [../KNOWN_ISSUES.md](../KNOWN_ISSUES.md).

## Die wichtigsten Punkte für künftige Mitwirkende
1. **Self-Contained Windows App SDK (`ADR-002`):** Nicht zurück auf Framework-Dependent stellen, solange DDLM `0x80670016` auf dem Testgerät auftritt.
2. **`.NET 11.0.101` `dotnet sln add` Bug:** Neue Projekte direkt in `Nox.sln` (oder über Visual Studio 2026) hinzufügen.
3. **Visuelle Abnahme offen:** Live-Prozessstart, Fenstertitel, Speicher, CPU und sauberes Beenden sind verifiziert; eine echte visuelle Begutachtung (Layout, Glass-Wirkung, Hover, Multi-Monitor, Hotkey-Druck) durch einen menschlichen Reviewer steht noch aus.
4. **Live-KI-Test offen:** `OllamaAdapter`, `OpenAiCompatibleAdapter` und `AnthropicAdapter` sind über Mock-HTTP unit-getestet (noch kein Live-Ollama/Cloud-Key vorhanden); Function-Calling-Loop + Bestätigungsdialog für Level 2/3 bei externen LLMs sind der nächste Schritt.
5. **Defender-Anzeige `Stopped` auf Testgerät:** Ursache ist aktives Drittanbieter-AV (ein Drittanbieter-Virenscanner) laut Windows Security Center — keine Änderung durch Nox.
6. **Code-Analysis-Warnungen:** 0 Fehler in Debug/Release; verbleibende `CA*`-Warnungen sind optionales Refactoring (z. B. `CA1305`, `CA1707`).
