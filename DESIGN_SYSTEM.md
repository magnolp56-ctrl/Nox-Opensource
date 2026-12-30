# DESIGN_SYSTEM.md — V5.2 Nox Signature Design Language

## Kanonische Farbpalette (`NoxDesignTokens.cs` & `NoxTheme.xaml`)
| Token | HEX | Verwendung |
|---|---|---|
| Obsidian | `#08090C` | Haupthintergründe / System Bar |
| Graphite | `#14171D` | Fenster- & Kartenoberflächen |
| Carbon | `#20242C` | Sekundäre Oberflächen / Menüs |
| Titanium | `#8993A3` | Metallische Details / gedämpfter Text |
| Silver | `#C4CBD6` | Sekundärer Text & Symbole |
| Ice | `#EAF4FF` | Primärer Text |
| Electric Blue | `#438CFF` | Hauptakzent / aktive Buttons |
| Cyan | `#6DDCFF` | Dezente Lichtreflexionen / Hervorhebungen |
| Violet | `#8B75FF` | Kontrollierte KI- & Fokus-Akzente |

Semantisch: Success `#4FD1A5` · Warning `#F0B866` · Error `#F27474`.

## Themes / Designprofile
`Nox Obsidian` · `Nox Graphite Glass` · `Nox Titanium` · `Nox Minimal` · `Nox Performance` · `Nox Custom`.

## Gemeinsame Komponenten & Systeme
- `NoxTheme.xaml`: `NoxGlassCardStyle`, `NoxAccentCardStyle`, `NoxBadgeStyle`, `NoxPillButtonStyle`, `NoxPrimaryButtonStyle`, `NoxSafetyExitButtonStyle`, `NoxSearchBoxStyle`, `NoxDockButtonStyle`, Typografie-Styles.
- `NoxIconFactory`: Einheitliche Gradient-Squircles mit Specular-Sheen (keine Emojis als System-Icons).
- `NoxMotion` / `NoxMotion2`: Spring-Dock, Window-Open, Overlay-Pop (respektiert `ReducedMotion`, `Eco`, `Performance`, `Gaming`).
- `WindowsSoundService`: Optional, Standard **AUS**, native Windows-Systemklänge ohne fremde Audio-Assets.
