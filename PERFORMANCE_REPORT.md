# Nox V7.0 · Ressourcenmessung am 26. Dezember 2026

> **Historical V7 record.** The measurements, checkmarks and conclusions below apply to the originally documented version only. For the current V8 preview, see [PROJECT_STATE.md](PROJECT_STATE.md), [TEST_REPORT.md](TEST_REPORT.md) and [docs/MAINTENANCE_LOG.md](docs/MAINTENANCE_LOG.md).

Release x64, Profil `Eco` und Darstellung `Minimal`. Gemessen wurde die Zeit zwischen dem Start des Prozesses und dem ersten erkennbaren Fensterhandle. Die CPU-Stichprobe begann drei Sekunden danach und lief rund 2,6 Sekunden. Der Wert bezieht sich auf alle logischen Prozessoren. Im Hintergrund liefen Entwicklungswerkzeuge.

| Startargument für `--open-window` | Zeit zum Fenster | Arbeitssatz | Privat | Spitze bis zur Messung | CPU |
|---|---:|---:|---:|---:|---:|
| `evolution`, erster Start | 19,14 s | 191,9 MiB | 95,0 MiB | 197,7 MiB | 0,15 % |
| `agents,diagnostics,evolution`, zweiter Start | 1,53 s | 197,4 MiB | 100,3 MiB | 203,8 MiB | 0,00 % |

Die zwei Stichproben erlauben keine Aussage zur Ursache des langsameren ersten Starts oder zum Dauerbetrieb. Das Fensterhandle bestätigt weder die vollständige Interaktivität noch das Layout.

---

# Archiv · Hardware-Messungen bis V6.2

## Testhardware
- Acer Aspire A315-58 · Windows 11 Home (`10.0.22631`, 64-Bit) · Intel Core i3-1115G4 (2C/4T) · Intel UHD Graphics (`30.0.101.1404`) · 7,78 GB RAM · 1920×1080 (`96 DPI / 100 %`, 1 Monitor)

## Vergleich `v0.5.2-final` → `v0.6.0` → `v0.6.1` → `v0.6.2-agents` (`Release | x64`)
| Szenario | Zielwert | v0.5.2-final | v0.6.0 | v0.6.1 (warm) | v0.6.2-agents (warm) |
|---|---:|---:|---:|---:|---:|
| `Nox Agents` (8 Tabs, MTP, Skills) | `< 250 MB` | — | — | — | **`186,6 MB`** WS / `93,9 MB` Priv / Peak `191,8 MB` / **`0,0 %`** CPU |
| `Nox KI` (`IntelligenceView`) | `< 250 MB` | — | `190,1 MB` | `195,5 MB` | **`195,5 MB`** WS / `99,6 MB` Priv / Peak `201,2 MB` / **`0,0 %`** CPU / **`1082 ms`** |
| `Nox Diagnose` (`DiagnosticsView`) | `< 250 MB` | `184,2 MB` | `187,0 MB` | `190,0 MB` | **`192,9 MB`** WS / `97,7 MB` Priv / Peak `195,7 MB` / **`0,0 %`** CPU / **`1135 ms`** |
| `Nox Voice` (Sphere Overlay) | `< 250 MB` | — | — | **`181,8 MB`** (`0 %` CPU) | — |
| `Nox Memory` (4 Tabs, SQLite) | `< 250 MB` | — | — | **`187,8 MB`** (`0 %` CPU, `1105 ms`) | — |
| `Nox Browser 2.0` (WebView2) | `< 250 MB` | — | **`200,3 MB`** (`0 %` CPU, `876 ms`) | — | — |

*(Echte `System.Diagnostics.Process`-Messwerte. Keine Hintergrund-Agenten-Prozesse, Lazy Loading für alle Views/Skills. Erststart nach Neubau durch Echtzeit-AV-Scanning ca. 22 s; anschließende Warmstarts `1082–1151 ms`.)*
