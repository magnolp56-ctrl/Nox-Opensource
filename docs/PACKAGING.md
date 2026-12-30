# Portable Windows preview: build and release checklist

This workflow prepares a review artifact only. It never publishes a GitHub Release, signs any binary, changes the installed app, or includes user settings.

## Build on Windows 11 x64

From the public repository root with .NET 10 SDK installed, in PowerShell:

```powershell
.\scripts\build.ps1 -Configuration Release
.\scripts\test.ps1 -Configuration Release
.\scripts\package-preview.ps1
```

The packaging script reads the project build manifests, checks required files and consistent versions, and produces `builds/Nox-<version>-win-x64.zip`. It also prints the SHA-256. Keep `Nox.exe` with its dependencies; the archive isn't an installer. The .NET SDK is for building, not required for end users; .NET 10 Desktop Runtime and Edge WebView2 Runtime may be needed.

## Build with GitHub Actions

In the public repository, open Actions → Build portable Windows preview → Run workflow (available once the workflow is on the default branch). The workflow must pass build, tests and archive checks. Download its `nox-portable-windows-preview` artifact, then extract the outer artifact ZIP to get the actual Nox ZIP and `SHA256SUMS.txt`. Do not distribute the outer CI ZIP.

## Manual release gate, before publication

- Use a clean Windows 11 x64 test machine / user profile, not an existing Nox installation.
- Verify the archive hash and extract to a fresh folder. Launch the **extracted** Nox.exe without elevation; confirm the Home Hub, settings, terminal and browser open, and that Return to Windows works. Test Recovery and ensure Explorer is unchanged. Record what works or remains untested.
- Ensure the archive contains no user data, settings, keys, or logs. Review the build manifest and use a redacted secret scan; never print secret values in CI logs.
- Prepare a GitHub prerelease with the matching version, the Nox ZIP, the SHA256SUMS.txt, supported Windows version, runtime prerequisites, known issues and the unsigned preview notice. Publish only after maintainer review and explicit approval.
- Update the README with real screenshots that do not show personal paths, usernames, IP addresses, or keys. Don't claim a signed installer or full production readiness.
