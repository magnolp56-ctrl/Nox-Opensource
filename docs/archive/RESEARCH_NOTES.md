# RESEARCH_NOTES.md — Technische Recherche (Phase 0 / Phase 1)

Dokumentierte Recherchequellen und übernommene Prinzipien (ohne Kopie geschützter Assets oder Implementierungen):

## 1. Apple Human Interface Guidelines (Liquid Glass & macOS)
- Quelle: https://developer.apple.com/design/human-interface-guidelines/
- Zentrale Prinzipien:
  - **Strikte Zwei-Ebenen-Hierarchie:** Transluzente Materialien ausschließlich auf der Funktionsebene (Floating Dock, Top-Statusleiste, Popovers), ruhige Standardflächen auf der Inhaltsebene für optimale Lesbarkeit.
  - **Konzentrische Geometrie:** Verschachtelte Eckenradien harmonisch aufeinander abstimmen (`24` Dock, `18` Cards, `12` Controls, `999` Pills).
  - **Dynamischer Kontrast & Lichtkanten:** Subtile Kantenbeleuchtung (`NoxRimBorderBrush`, `NoxVioletEdgeBrush`) statt aggressiver Neon-Rahmen.
  - **Bewegung mit Zweck:** Spring-basierte Reaktionen (`DampingRatio = 0.62`, kurze Perioden), jederzeit abschaltbar (`ReducedMotion` / `Performance`).
- Übertragung auf Nox: Eigenständige dunkle Farbpalette (`#090A0E`, `#15171D`, `#343840`, `#BFC5CE`, `#76B8FF`, `#956BFF`), geometrisches Nox-Icon (`src/Nox.Desktop/Assets/nox-icon.ico`), 5 konsistente Visual Modes.

## 2. Microsoft Learn — Windows App SDK & WinUI 3
- Quellen:
  - https://learn.microsoft.com/windows/apps/
  - https://learn.microsoft.com/dotnet/
- Kernerkenntnisse:
  - Aktuelle stabile Version auf NuGet zum Recherchezeitpunkt: `Microsoft.WindowsAppSDK 2.7.2` (Runtime `2.7.2.0` lokal auf dem Testgerät installiert).
  - Für unpackaged Desktop-Builds (`<WindowsPackageType>None</WindowsPackageType>`) erfordert Framework-Dependent Deployment eine funktionierende Bootstrapper-DDLM-Registrierung. Auf dem Testgerät trat `ERROR 0x80670016` auf; daher Einsatz von `<WindowsAppSDKSelfContained>true</WindowsAppSDKSelfContained>` (offiziell dokumentierter Self-Contained-Modus, kein Bootstrapper nötig).
  - System Backdrops: `DesktopAcrylicController.IsSupported()` und `MicaController.IsSupported()` vor Initialisierung prüfen, `FallbackColor` setzen und sauberen Solid-Fallback anbieten.

## 3. KI-Provider-APIs (Nox API Hub)
- Quellen:
  - https://platform.openai.com/docs/
  - https://ai.google.dev/
  - https://docs.anthropic.com/
  - Lokale Server: Ollama (`http://127.0.0.1:11434`, `/api/tags`, `/api/chat` NDJSON), LM Studio (`http://127.0.0.1:1234/v1`, OpenAI-kompatibel).
- Wichtige Architekturfolgerungen:
  - Google Gemini bietet eine OpenAI-kompatible Schnittstelle unter `https://generativelanguage.googleapis.com/v1beta/openai` sowie native Endpoints.
  - Anthropic nutzt `POST /v1/messages` mit `x-api-key` und `anthropic-version`-Header (SSE-Streaming mit `content_block_delta` / `message_stop`).
  - Anbietererkennung erfolgt über Endpunkt-URL, Port, Pfad und optional entdeckte Modell-IDs — niemals allein anhand eines API-Schlüsselpräfixes.

## 4. WebView2 Runtime (Vorbereitung Phase 6)
- Quelle: https://learn.microsoft.com/microsoft-edge/webview2/
- Status auf Testgerät: Evergreen Runtime `159.x` bereits installiert; NuGet-Paket `Microsoft.Web.WebView2 1.0.4443.33` verfügbar.
