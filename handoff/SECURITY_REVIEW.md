# handoff/SECURITY_REVIEW.md — Sicherheitsprüfung (`0.2.0-advanced`)

## Neu behobene / geprüfte Kontrollen in Runde 2
- [x] **Abhängigkeiten:** `dotnet list Nox.sln package --vulnerable --include-transitive` → **0 anfällige Pakete**.
- [x] **Redirect-Leak-Schutz:** `AiProviderHub` nutzt `SocketsHttpHandler { AllowAutoRedirect = false, ConnectTimeout = 10s }`.
- [x] **Dateisystem-Härtung:** `WindowsProcessLauncher.TryRevealPath` legt keine fremden Ordner mehr automatisch an.
- [x] **Browser-Isolation (`Nox.Browser` + `BrowserView`):** `AreHostObjectsAllowed = false`, `IsWebMessageEnabled = false`, `PermissionRequested` lehnt Kamera/Mikro/Standort/Benachrichtigungen standardmäßig ab, `InputValidator.TryNormalizeBrowserNavigation` blockiert `javascript:`, `vbscript:`, `file:`, `data:`, `ms-`.
- [x] **KI-Seiten-Zusammenfassung:** Wird immer über `PromptInjectionGuard.WrapUntrustedContent(...)` und `isUntrustedOrigin: true` übergeben.
- [x] **Autorisierte Ordner:** `search_authorized_files` & `analyze_project_folder` erzwingen `PathGuard` gegen `Settings.AuthorizedFolders`.
- [x] **SDK-Speicherisolation:** `NoxSdkClient` erzwingt `PathGuard` auf `%LocalAppData%\Nox\apps\{appId}`.
- [x] **Unveränderte Grundregeln:** `asInvoker`, `explorer.exe` unverändert, Autostart aus, 5 Rückkehrwege inkl. `Nox.Recovery.exe`, `verify-safety.ps1` `ExitCode 0`.

## Offene Punkte (P0–P1 für künftige Mitwirkende)
- Explizite Einzelfall-Freigabedialoge für WebView2-Berechtigungen (Kamera/Mikro) & Download-Zielordner ergänzen.
- Bei `Nox.Desktop` und `Nox.Notes` später gemeinsame Runtime-/Installer-Strategie (Phase 10) inkl. echtem Code-Signing-Zertifikat aufsetzen.
