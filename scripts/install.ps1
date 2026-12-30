<#
.SYNOPSIS
  Per-user Windows 11 installer / uninstaller for Nox (no administrator rights required).

.DESCRIPTION
  Installs Nox cleanly into %LOCALAPPDATA%\Programs\Nox without modifying explorer.exe,
  Windows Defender, UAC, Windows Update, or autostart. Existing managed installations are backed up.

  Modes:
    - Default (no flags): downloads the latest published GitHub Release ZIP + SHA256SUMS.txt
      and verifies the SHA-256 hash before extracting.
    - -ZipPath <file>: installs from a local Nox ZIP (or an outer GitHub Actions artifact ZIP)
      and requires SHA256SUMS.txt or -ExpectedSha256 before installing.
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
        $shell = New-Object -ComObject WScript.Shell
        $shortcut = $shell.CreateShortcut($Path)
        $expectedTarget = Join-Path $InstallDir 'Nox.exe'
        if (-not [string]::Equals($shortcut.TargetPath, $expectedTarget, [StringComparison]::OrdinalIgnoreCase)) {
            Write-Warning 'An unrelated shortcut was preserved.'
            return
        }
        Remove-Item -LiteralPath $Path -Force
        Write-Host "[OK] Removed shortcut: $Path" -ForegroundColor Green
    }
}

function New-AppShortcut([string]$ShortcutPath, [string]$TargetExe, [string]$WorkingDir) {
    $shell = New-Object -ComObject WScript.Shell
    $sc = $shell.CreateShortcut($ShortcutPath)
    if ((Test-Path -LiteralPath $ShortcutPath) -and
        -not [string]::Equals($sc.TargetPath, $TargetExe, [StringComparison]::OrdinalIgnoreCase)) {
        Write-Warning 'An unrelated shortcut was preserved.'
        return
    }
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

# Establish one dedicated install location. Never delete an arbitrary caller path.
$expectedInstallDir = [IO.Path]::GetFullPath((Join-Path $env:LOCALAPPDATA 'Programs\Nox')).TrimEnd('\')
if (-not [IO.Path]::IsPathRooted($InstallDir) -or
    -not [string]::Equals([IO.Path]::GetFullPath($InstallDir).TrimEnd('\'), $expectedInstallDir, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'InstallDir must be the dedicated per-user Nox directory.'
}
$InstallDir = $expectedInstallDir
$ownerMarker = '.nox-install-owner'
$ownerValue = 'Nox-Portable-Install-v1'
$installParent = Split-Path -Parent $InstallDir

function Assert-NoReparsePath([string]$Path) {
    $current = [IO.Path]::GetFullPath($Path)
    while ($current) {
        if (Test-Path -LiteralPath $current) {
            $entry = Get-Item -LiteralPath $current -Force
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Reparse points are not allowed in an installation path: $current"
            }
        }
        $parent = Split-Path -Parent $current
        if (!$parent -or $parent -eq $current) { break }
        $current = $parent
    }
}

function Assert-NoReparseTree([string]$Path) {
    Assert-NoReparsePath $Path
    if (!(Test-Path -LiteralPath $Path -PathType Container)) { return }
    $dirs = [System.Collections.Generic.Stack[string]]::new()
    $dirs.Push($Path)
    while ($dirs.Count -gt 0) {
        foreach ($entry in Get-ChildItem -LiteralPath ($dirs.Pop()) -Force) {
            if ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Reparse point inside installation: $($entry.FullName)"
            }
            if ($entry.PSIsContainer) { $dirs.Push($entry.FullName) }
        }
    }
}

function Assert-OwnedInstall([string]$Path) {
    Assert-NoReparsePath $Path
    if (!(Test-Path -LiteralPath $Path)) { return }
    if (!(Test-Path -LiteralPath $Path -PathType Container)) { throw 'Installation destination is not a directory.' }
    $marker = Join-Path $Path $ownerMarker
    if (!(Test-Path -LiteralPath $marker -PathType Leaf) -or
        (Get-Content -LiteralPath $marker -Raw).Trim() -cne $ownerValue -or
        !(Test-Path -LiteralPath (Join-Path $Path 'Nox.exe') -PathType Leaf)) {
        throw 'Existing directory is not a managed Nox installation. Nothing was removed; review or move it manually.'
    }
    Assert-NoReparseTree $Path
}

function Assert-PreviewArchive([string]$FilePath) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [IO.Compression.ZipFile]::OpenRead($FilePath)
    try {
        if ($archive.Entries.Count -gt 20000) { throw 'Too many ZIP entries.' }
        $seen = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
        [long]$total = 0
        foreach ($entry in $archive.Entries) {
            $name = $entry.FullName.Replace('\', '/').TrimEnd('/')
            if ([string]::IsNullOrWhiteSpace($name) -or $name.StartsWith('/') -or
                $name -match '[<>:"|?*\x00-\x1f]' -or
                ($name.Split('/') | Where-Object { $_ -eq '.' -or $_ -eq '..' -or $_ -eq '' -or $_.EndsWith('.') -or $_.EndsWith(' ') -or $_ -match '^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])(\.|$)' })) {
                throw 'Unsafe ZIP entry path.'
            }
            if (!$seen.Add($name)) { throw 'Duplicate ZIP entry.' }
            if (((($entry.ExternalAttributes -shr 16) -band 0xF000) -eq 0xA000) -or
                (($entry.ExternalAttributes -band 0x400) -ne 0)) { throw 'ZIP symlink or reparse entry rejected.' }
            $total += $entry.Length
            if ($total -gt 2GB) { throw 'ZIP exceeds extraction size limit.' }
        }
    } finally { $archive.Dispose() }
}

Assert-NoReparsePath $InstallDir
Assert-OwnedInstall $InstallDir
if ($RemoveData -and !$Uninstall) { throw '-RemoveData is only valid with -Uninstall.' }
if ($FromSource -and $ZipPath) { throw 'Select either -FromSource or -ZipPath, not both.' }

# --- UNINSTALL MODE ---
if ($Uninstall) {
    Stop-RunningNox
    if (!$NoShortcut) {
        Remove-ShortcutIfPresent $startMenuShortcut
        Remove-ShortcutIfPresent $desktopShortcut
    }
    if (Test-Path -LiteralPath $InstallDir) {
        Remove-Item -LiteralPath $InstallDir -Recurse -Force
        Write-Host "[OK] Removed installation directory: $InstallDir" -ForegroundColor Green
    } else {
        Write-Host "[INFO] Install directory not found: $InstallDir"
    }
    if ($RemoveData -and (Test-Path -LiteralPath $userDataDir)) {
        Assert-NoReparseTree $userDataDir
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
        if ([string]::IsNullOrWhiteSpace($resolvedHash)) {
            # Locally built, not downloaded: hash the freshly produced package.
            $resolvedHash = (Get-FileHash -LiteralPath $resolvedZip -Algorithm SHA256).Hash
        }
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

        # Snapshot the input, then validate the archive before reading or extracting.
        $localCopy = Join-Path $tempRoot 'input.zip'
        Copy-Item -LiteralPath $fullZip -Destination $localCopy
        $fullZip = $localCopy
        Assert-PreviewArchive $fullZip
        # Check if this is an outer GitHub Actions artifact wrapper ZIP
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [IO.Compression.ZipFile]::OpenRead($fullZip)
        try {
            $innerZipEntry = $archive.Entries | Where-Object { $_.FullName -match '^Nox-.*-win-x64\.zip$' } | Select-Object -First 1
            $innerSumsEntry = $archive.Entries | Where-Object { $_.FullName -eq 'SHA256SUMS.txt' } | Select-Object -First 1
            if ($innerZipEntry -and ($archive.Entries.Count -ne 2 -or !$innerSumsEntry)) {
                throw 'Expected wrapper ZIP with exactly one Nox ZIP and SHA256SUMS.txt.'
            }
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
        throw 'No SHA-256 checksum supplied. Installation has been canceled.'
    }

    Write-Host "[3/3] Installing to $InstallDir..." -ForegroundColor Cyan
    $extractDir = Join-Path $tempRoot 'extract'
    Assert-PreviewArchive $resolvedZip
    Expand-Archive -LiteralPath $resolvedZip -DestinationPath $extractDir

    $payloadDir = Join-Path $extractDir 'Nox'
    if (-not (Test-Path -LiteralPath (Join-Path $payloadDir 'Nox.exe'))) {
        if (Test-Path -LiteralPath (Join-Path $extractDir 'Nox.exe')) {
            $payloadDir = $extractDir
        } else {
            throw 'Invalid archive: Nox.exe not found.'
        }
    }

    foreach ($required in @('Nox.exe','Nox.runtimeconfig.json','Nox.McpServer.exe','Nox.Connect.dll',
        'apps\Nox.Recovery\Nox.Recovery.exe','apps\Nox.Apps.Notes\Nox.Notes.exe')) {
        if (!(Test-Path -LiteralPath (Join-Path $payloadDir $required) -PathType Leaf)) {
            throw "Incomplete Nox package: $required"
        }
    }
    Assert-NoReparseTree $payloadDir
    Assert-NoReparsePath $installParent
    if (!(Test-Path -LiteralPath $installParent)) {
        New-Item -ItemType Directory -Path $installParent -Force | Out-Null
    }
    # Stage beside the final path, then move the old installation to a unique backup.
    $stage = Join-Path $installParent ('.Nox-stage-' + [Guid]::NewGuid().ToString('N'))
    $backup = $null
    $movedNew = $false
    try {
        Move-Item -LiteralPath $payloadDir -Destination $stage
        Set-Content -LiteralPath (Join-Path $stage $ownerMarker) -Value $ownerValue -Encoding ASCII
        Assert-OwnedInstall $stage
        Assert-OwnedInstall $InstallDir
        if (Test-Path -LiteralPath $InstallDir) {
            $backup = Join-Path $installParent ('Nox-backup-' + [Guid]::NewGuid().ToString('N'))
            Move-Item -LiteralPath $InstallDir -Destination $backup
        }
        Move-Item -LiteralPath $stage -Destination $InstallDir
        $movedNew = $true
        Assert-OwnedInstall $InstallDir
    } catch {
        # Only restore a managed backup. Never erase an unexpected destination.
        if ($backup -and (Test-Path -LiteralPath $backup)) {
            try {
                if ($movedNew -and (Test-Path -LiteralPath $InstallDir)) {
                    Assert-NoReparseTree $InstallDir
                    $failedPath = Join-Path $installParent ('Nox-failed-' + [Guid]::NewGuid().ToString('N'))
                    Move-Item -LiteralPath $InstallDir -Destination $failedPath
                }
                if (Test-Path -LiteralPath $InstallDir) { throw 'Unexpected destination exists; leave it untouched.' }
                Move-Item -LiteralPath $backup -Destination $InstallDir
            } catch { Write-Warning "Automatic rollback failed; previous installation is preserved at $backup." }
        }
        throw
    } finally {
        if (Test-Path -LiteralPath $stage) {
            Assert-NoReparseTree $stage
            Remove-Item -LiteralPath $stage -Recurse -Force
        }
    }
    if ($backup) { Write-Host "[INFO] Previous Nox installation preserved at $backup" }

    $exePath = Join-Path $InstallDir 'Nox.exe'
    if (-not $NoShortcut) {
        try {
            New-AppShortcut $startMenuShortcut $exePath $InstallDir
            New-AppShortcut $desktopShortcut $exePath $InstallDir
        } catch { Write-Warning 'Nox installed, but shortcuts could not be created.' }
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
