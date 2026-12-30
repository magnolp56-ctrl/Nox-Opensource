# Customization, Renaming & Theming

You can customize the app name, tagline, user display name, colors, font scale, and wallpapers **without recompiling** — or fork and rename the entire solution using the included PowerShell script.

## 1. Live Customization (No Rebuild Required)

Open **Settings → Appearance** in the running desktop app to change:

- **Brand / App Name** (`brandName`, default: `Nox`) — updates the window title, top bar label, desktop watermark, Start Menu badge, voice test greeting, About page, and AI identity prompt.
- **Tagline** (`brandTagline`, default: `ONE INTELLIGENCE. EVERY DEVICE.`) — updates the desktop watermark and About page.
- **Your Display Name** (`userProfile.displayName`, default: `User`) — updates greetings, Start Menu header, voice test greeting, About page, and AI identity prompt.
- **Primary & Secondary Accent Colors** (`accentColorHex`, `secondaryAccentHex`) — pick from 7 presets (*Electric Blue*, *Cyan*, *Emerald*, *Amber*, *Rose*, *Violet*, *Titanium*) or enter any `#RRGGBB` / `#AARRGGBB` hex code. Updates `NoxTheme` brushes live across the shell.
- **Custom Background Color** (`customBackgroundHex`, optional) — solid tint behind the shell (leave empty for default wallpaper styling).
- **UI Font Scale** (`uiFontScale`, `0.85`–`1.35`).
- **Wallpaper** — choose a built-in preset or pick a local `.png`, `.jpg`, `.jpeg`, `.bmp`, or `.webp` image.

You can also edit these values directly in `%LOCALAPPDATA%\Nox\config\settings.json`:

```json
{
  "brandName": "MyShell",
  "brandTagline": "MY DESKTOP WORKSPACE",
  "accentColorHex": "#4FD1A5",
  "secondaryAccentHex": "#38BDF8",
  "customBackgroundHex": null,
  "uiFontScale": 1.0,
  "userProfile": {
    "displayName": "Alex"
  }
}
```

Invalid hex strings are ignored safely and fall back to the defaults defined in `src/Nox.Core/NoxDesignTokens.cs`.

## 2. Full Fork Rename (Namespaces, Files & Identifiers)

To rebrand the codebase itself for a fork, run the dry-run helper first:

```powershell
# Preview changes (no files modified)
.\scripts\rename-project.ps1 -NewName "Aurora"

# Apply text replacements + file/folder renames
.\scripts\rename-project.ps1 -NewName "Aurora" -Apply
```

### What to Keep in Mind When Forking

- **Protocol compatibility (`NOX1`):** By default, `rename-project.ps1` keeps the `NOX1` invitation prefix in `Nox.Connect` intact so two compatible forks can still parse each other's pairing strings. Pass `-IncludeProtocolToken` only if you intentionally want an incompatible protocol.
- **App data paths & mutexes:** Changing `Nox` to another name also updates `%LOCALAPPDATA%\<Name>`, `Local\<Name>.Desktop.SingleInstance.v1`, and the autostart registry value name — so the forked build runs side-by-side without overwriting existing local settings.
- **Visual assets:** Replace `src/Nox.Desktop/Assets/nox-icon.ico`, `src/Nox.Desktop/Assets/nox-logo-256.png`, and `src/Nox.Desktop/Assets/wallpapers/*` with your own artwork if desired. *(Duplicate root `assets/` copies were removed to save 12 MB in the repository.)*
- **Hardcoded colors:** Most UI surfaces read from `NoxTheme.xaml` and `NoxGlassController.ApplyAccentResources(...)`. Some view-level XAML elements (listed in [KNOWN_ISSUES.md](../KNOWN_ISSUES.md)) still contain hardcoded neutral/opacity hex colors that can be moved to `NoxTheme.xaml` incrementally.
