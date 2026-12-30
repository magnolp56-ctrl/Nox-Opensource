# Nox Evolution Architecture (`0.7.0-evolution`)

## Grundsatz
Nox Evolution verbessert Software, Konfigurationen, Skills und Workflows — **nicht** die Gewichte des zugrunde liegenden KI-Modells. Standardmodus ist **`Level2Recommend`** (nur Analyse und Vorschläge; keine automatische Selbstmodifikation).

## Aktueller Umfang

Die Ansicht startet die Analyse auf Anforderung. Der Quellpfad wird anhand von `Nox.sln` und `src/Nox.Desktop/Nox.Desktop.csproj` oberhalb des Ausgabeverzeichnisses ermittelt. Fehlt der Quellbaum, bleibt der Analyseknopf deaktiviert.

Die Analyse zählt C#-Quellen und Projekte und sucht in Dateien bis 2 MiB nach TODO- und FIXME-Kommentaren. Sie überspringt unter anderem Build-Ausgaben und Verzeichnisverknüpfungen. Vorschläge zu Warnungen, Remote-MCP und Wake Word sind allgemeine Prüfpunkte. Der Scan startet weder einen Build noch eine Installation.

Der Notfall-Stopp bricht die Analyse über das Abbruchsignal des Supervisors ab. Die Evaluierungslogik vergleicht übergebene Messwerte. Für automatische Implementierung, Freigabe und Rollback steht die Integration noch aus.

## Zielablauf mit 14 Stufen
`OBSERVE → DIAGNOSE → PROPOSE → AUTHORIZE → ISOLATE → IMPLEMENT → BUILD → TEST → EVALUATE → REVIEW → APPROVE → DEPLOY → MONITOR → ROLLBACK IF REQUIRED`

## Geschützte Sicherheitsgrenzen (`ProtectedSecurityBoundaries`)
`PermissionBroker`, `NoxMcpGateway`, `NoxAgentSupervisor`, `WindowsCredentialStore`, `WindowsDpapiProtector`, `Nox.Recovery`, `NoxUpdateEngine`, `PromptInjectionGuard`, `SecretRedactor`, `PathGuard`.

Änderungen an diesen Komponenten werden ohne gesonderte technische Prüfung und ausdrückliche Benutzerfreigabe durch `NoxAutonomyPolicy` blockiert.

## Update & Supply Chain
- Release-Kanäle: `Stable` (Standard), `Preview`, `Developer`, `Experimental`.
- SHA-256-Prüfsummen werden validiert — **ehrlicher Hinweis:** ein Hash allein ersetzt keine vertrauenswürdige Authenticode-Signatur (noch ausstehend vor externem Release).
- Windows Update bleibt vollständig unter Windows-Kontrolle.
