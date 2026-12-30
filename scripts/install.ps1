<#
.SYNOPSIS
  Per-user Windows 11 installer / uninstaller for Nox (no administrator rights required).

.DESCRIPTION
  Installs Nox cleanly into %LOCALAPPDATA%\Programs\Nox without modifying explorer.exe,
  Windows Defender, UAC, Windows Update, or autostart.

  Modes:
    - Default (no flags): downloads the latest published GitHub Release ZIP + SHA256SUMS.txt
      and verifies the SHA-256 hash before extracting.
    - -ZipPath <file>: installs from a local Nox ZIP (or an outer GitHub Actions artifact ZIP)
      and verifies SHA-256 if SHA256SUMS.txt sits next to it or -ExpectedSha256 is provided.
    - -FromSource: builds the current repository in Release x64, packages the portable ZIP,
      and installs it directly.
    - -Uninstall: removes the installed folder and shortcuts (keeps user data unless -RemoveData).

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -FromSource
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -ZipPath .\nox-portable-windows-preview.zip
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -Uninstall
#>
param(
    [string]$Repository = 'magnolp56-ctrl/Nox-Opensource',
    [string]$InstallDir = (Join-Path $env:LOCALAPPDATA 'Programs\Nox'),
    [string]$ZipPath,
    [string]$ExpectedSha256,
    [switch]$FromSource,
    [switch]$NoShortcut,
    [switch]$Uninstall,
    [switch]$RemoveData
)

$ErrorActionPreference = 'Stop'

$startMenuShortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'Nox.lnk'
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('Desktop')) 'Nox.lnk'
$userDataDir = Join-Path $env:LOCALAPPDATA 'Nox'

function Remove-ShortcutIfPresent([string]$Path) {
    if (Test-Path -LiteralPath $Path) {
        Remove-Item -LiteralPath $Path -Force
        Write-Host "[OK] Removed shortcut: $Path" -ForegroundColor Green
    }
}

function New-AppShortcut([string]$ShortcutPath, [string]$TargetExe, [string]$WorkingDir) {
    $shell = New-Object -ComObject WScript.Shell
    $sc = $shell.CreateShortcut($ShortcutPath)
    $sc.TargetPath = $TargetExe
    $sc.WorkingDirectory = $WorkingDir
    $sc.Description = 'Nox — Local-first AI desktop workspace for Windows 11'
    $iconPath = Join-Path $WorkingDir 'Assets\nox-icon.ico'
    if (Test-Path -LiteralPath $iconPath) {
        $sc.IconLocation = $iconPath
    }
    $sc.Save()
    Write-Host "[OK] Created shortcut: $ShortcutPath" -ForegroundColor Green
}

function Assert-Sha256([string]$FilePath, [string]$Expected) {
    $cleanExpected = ($Expected -replace '\s.*$', '').Trim().ToLowerInvariant()
    if ($cleanExpected -notmatch '^[a-f0-9]{64}$') {
        throw "Invalid SHA-256 format: $Expected"
    }
    $actual = (Get-FileHash -LiteralPath $FilePath -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $cleanExpected) {
        throw "SHA-256 mismatch! Expected $cleanExpected, got $actual. Aborting without installing."
    }
    Write-Host "[OK] SHA-256 verified: $actual" -ForegroundColor Green
}

function Stop-RunningNox {
    $running = @(Get-Process -Name 'Nox', 'Nox.Desktop', 'Nox.Notes' -ErrorAction SilentlyContinue)
    if ($running.Count -gt 0) {
        throw 'Nox is currently running. Please exit Nox ("Return to Windows" or tray menu) before installing or uninstalling.'
    }
}

# --- UNINSTALL MODE ---
if ($Uninstall) {
    Stop-RunningNox
    Remove-ShortcutIfPresent $startMenuShortcut
    Remove-ShortcutIfPresent $desktopShortcut
    if (Test-Path -LiteralPath $InstallDir) {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force
        Write-Host "[OK] Removed installation directory: $InstallDir" -ForegroundColor Green
    } else {
        Write-Host "[INFO] Install directory not found: $InstallDir"
    }
    if ($RemoveData -and (Test-Path -LiteralPath $userDataDir)) {
        Remove-Item -LiteralPath $userDataDir -Recurse -Force
        Write-Host "[OK] Removed user data directory: $userDataDir" -ForegroundColor Green
    } elseif (Test-Path -LiteralPath $userDataDir) {
        Write-Host "[INFO] User data preserved at $userDataDir (pass -RemoveData to delete it)."
    }
    exit 0
}

# --- INSTALL MODES ---
Stop-RunningNox
$tempRoot = Join-Path ([IO.Path]::GetTempPath()) ("nox-install-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $tempRoot | Out-Null

try {
    $resolvedZip = $null
    $resolvedHash = $ExpectedSha256

    if ($FromSource) {
        $repoRoot = Split-Path -Parent $PSScriptRoot
        if (-not (Test-Path -LiteralPath (Join-Path $repoRoot 'Nox.sln'))) {
            throw 'Nox.sln not found. Run -FromSource from inside the repository.'
        }
        Write-Host '[1/3] Building Nox (Release x64)...' -ForegroundColor Cyan
        Push-Location $repoRoot
        try {
            & dotnet restore Nox.sln -p:Platform=x64
            if ($LASTEXITCODE -ne 0) { throw "dotnet restore failed ($LASTEXITCODE)." }
            & dotnet build Nox.sln -c Release -p:Platform=x64 --no-restore
            if ($LASTEXITCODE -ne 0) { throw "dotnet build failed ($LASTEXITCODE)." }
            Write-Host '[2/3] Packaging portable ZIP...' -ForegroundColor Cyan
            $pkgOut = Join-Path $tempRoot 'pkg'
            & (Join-Path $repoRoot 'scripts\package-preview.ps1') -OutputDirectory $pkgOut | Out-Null
        } finally {
            Pop-Location
        }
        $builtZip = @(Get-ChildItem -LiteralPath $pkgOut -Filter 'Nox-*-win-x64.zip' -File)
        if ($builtZip.Count -ne 1) { throw 'Expected exactly one packaged ZIP.' }
        $resolvedZip = $builtZip[0].FullName
    }
    elseif (-not [string]::IsNullOrWhiteSpace($ZipPath)) {
        if (-not (Test-Path -LiteralPath $ZipPath -PathType Leaf)) {
            throw "ZIP file not found: $ZipPath"
        }
        $fullZip = (Resolve-Path -LiteralPath $ZipPath).Path
        $siblingSums = Join-Path (Split-Path -Parent $fullZip) 'SHA256SUMS.txt'
        if ([string]::IsNullOrWhiteSpace($resolvedHash) -and (Test-Path -LiteralPath $siblingSums -PathType Leaf)) {
            $resolvedHash = (Get-Content -LiteralPath $siblingSums -TotalCount 1).Trim()
        }

        # Check if this is an outer GitHub Actions artifact wrapper ZIP
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [IO.Compression.ZipFile]::OpenRead($fullZip)
        try {
            $innerZipEntry = $archive.Entries | Where-Object { $_.FullName -match '^Nox-.*-win-x64\.zip$' } | Select-Object -First 1
            $innerSumsEntry = $archive.Entries | Where-Object { $_.FullName -eq 'SHA256SUMS.txt' } | Select-Object -First 1
        } finally {
            $archive.Dispose()
        }

        if ($innerZipEntry) {
            Write-Host '[INFO] Detected GitHub Actions artifact wrapper ZIP; extracting inner package...' -ForegroundColor Cyan
            $unwrapDir = Join-Path $tempRoot 'unwrap'
            Expand-Archive -LiteralPath $fullZip -DestinationPath $unwrapDir -Force
            $innerZip = @(Get-ChildItem -LiteralPath $unwrapDir -Filter 'Nox-*-win-x64.zip' -File)
            if ($innerZip.Count -ne 1) { throw 'Inner Nox ZIP not found inside wrapper archive.' }
            $resolvedZip = $innerZip[0].FullName
            $innerSumsPath = Join-Path $unwrapDir 'SHA256SUMS.txt'
            if ([string]::IsNullOrWhiteSpace($resolvedHash) -and (Test-Path -LiteralPath $innerSumsPath)) {
                $resolvedHash = (Get-Content -LiteralPath $innerSumsPath -TotalCount 1).Trim()
            }
        } else {
            $resolvedZip = $fullZip
        }
    }
    else {
        Write-Host "[1/3] Checking latest GitHub release for $Repository..." -ForegroundColor Cyan
        $apiUrl = "https://api.github.com/repos/$Repository/releases?per_page=5"
        $releases = @(Invoke-RestMethod -Uri $apiUrl -Headers @{ 'User-Agent' = 'Nox-Installer' })
        $release = $releases | Where-Object { -not $_.draft -and $_.assets.Count -gt 0 } | Select-Object -First 1

        if (-not $release) {
            Write-Host ''
            Write-Host '[INFO] No published GitHub release exists yet for this preview.' -ForegroundColor Yellow
            Write-Host 'You can install right away using one of these options:' -ForegroundColor Yellow
            Write-Host '  1. Build & install from this repo:'
            Write-Host '     powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -FromSource'
            Write-Host '  2. Install from a downloaded Actions artifact ZIP:'
            Write-Host '     powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -ZipPath .\nox-portable-windows-preview.zip'
            exit 2
        }

        $zipAsset = $release.assets | Where-Object { $_.name -match '^Nox-.*-win-x64\.zip$' } | Select-Object -First 1
        $sumsAsset = $release.assets | Where-Object { $_.name -eq 'SHA256SUMS.txt' } | Select-Object -First 1
        if (-not $zipAsset -or -not $sumsAsset) {
            throw "Release '$($release.tag_name)' is missing the Windows ZIP or SHA256SUMS.txt."
        }

        Write-Host "[2/3] Downloading $($zipAsset.name) ($($release.tag_name))..." -ForegroundColor Cyan
        $dlZip = Join-Path $tempRoot $zipAsset.name
        $dlSums = Join-Path $tempRoot 'SHA256SUMS.txt'
        Invoke-WebRequest -Uri $zipAsset.browser_download_url -OutFile $dlZip -UseBasicParsing
        Invoke-WebRequest -Uri $sumsAsset.browser_download_url -OutFile $dlSums -UseBasicParsing
        $resolvedZip = $dlZip
        $resolvedHash = (Get-Content -LiteralPath $dlSums -TotalCount 1).Trim()
    }

    if (-not [string]::IsNullOrWhiteSpace($resolvedHash)) {
        Assert-Sha256 $resolvedZip $resolvedHash
    } else {
        Write-Host '[WARN] No SHA256SUMS.txt or -ExpectedSha256 supplied; proceeding without hash verification.' -ForegroundColor Yellow
    }

    Write-Host "[3/3] Installing to $InstallDir..." -ForegroundColor Cyan
    $extractDir = Join-Path $tempRoot 'extract'
    Expand-Archive -LiteralPath $resolvedZip -DestinationPath $extractDir -Force

    $payloadDir = Join-Path $extractDir 'Nox'
    if (-not (Test-Path -LiteralPath (Join-Path $payloadDir 'Nox.exe'))) {
        if (Test-Path -LiteralPath (Join-Path $extractDir 'Nox.exe')) {
            $payloadDir = $extractDir
        } else {
            throw 'Invalid archive: Nox.exe not found.'
        }
    }

    $installParent = Split-Path -Parent $InstallDir
    if (-not (Test-Path -LiteralPath $installParent)) {
        New-Item -ItemType Directory -Path $installParent -Force | Out-Null
    }
    if (Test-Path -LiteralPath $InstallDir) {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force
    }
    Move-Item -LiteralPath $payloadDir -Destination $InstallDir

    $exePath = Join-Path $InstallDir 'Nox.exe'
    if (-not $NoShortcut) {
        New-AppShortcut $startMenuShortcut $exePath $InstallDir
        New-AppShortcut $desktopShortcut $exePath $InstallDir
    }

    Write-Host ''
    Write-Host '[OK] Nox installed successfully (unsigned preview, per-user, no admin).' -ForegroundColor Green
    Write-Host "     Executable : $exePath"
    Write-Host "     User data  : $userDataDir (autostart remains OFF)"
    Write-Host "     Uninstall  : powershell -NoProfile -ExecutionPolicy Bypass -File scripts\install.ps1 -Uninstall"
    Write-Host '     Tip        : If Windows reports a missing runtime, install .NET 10 Desktop Runtime (x64) and WebView2 Runtime.'
}
finally {
    if (Test-Path -LiteralPath $tempRoot) {
        Remove-Item -LiteralPath $tempRoot -Recurse -Force -ErrorAction SilentlyContinue
    }
}
