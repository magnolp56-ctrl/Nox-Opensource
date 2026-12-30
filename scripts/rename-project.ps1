<#
.SYNOPSIS
  Safe fork-level rename helper for Nox (dry-run by default).
.EXAMPLE
  .\scripts\rename-project.ps1 -NewName "Aurora"
  .\scripts\rename-project.ps1 -NewName "Aurora" -Apply
#>
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z][A-Za-z0-9]{1,30}$')]
    [string]$NewName,

    [switch]$IncludeProtocolToken,
    [switch]$Apply
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$newUpper = $NewName.ToUpperInvariant()
$newLower = $NewName.ToLowerInvariant()

$extensions = @('.cs', '.xaml', '.csproj', '.props', '.sln', '.md', '.json', '.ps1', '.manifest', '.yml', '.yaml')
$files = Get-ChildItem -Path $root -Recurse -File -Force | Where-Object {
    $rel = $_.FullName.Substring($root.Length + 1)
    $rel -notmatch '^(bin|obj|\.vs|\.git|publish|nox)\\|\\(bin|obj|packages|node_modules|TestResults)\\' -and
    $_.Name -ne 'rename-project.ps1' -and
    $_.Extension -in $extensions
}

Write-Host "=== Fork Rename Helper (Target: $NewName | Apply: $Apply) ===" -ForegroundColor Cyan
$changedFiles = 0

foreach ($f in $files) {
    $text = [IO.File]::ReadAllText($f.FullName, [Text.Encoding]::UTF8)
    $updated = $text

    # Temporarily shield NOX1 protocol prefix unless explicitly opting in
    if (-not $IncludeProtocolToken) {
        $updated = $updated -creplace '\bNOX1\b', '__KEEP_PROTO_V1__'
    }

    # Case-preserving token replacement
    $updated = [regex]::Replace($updated, '(?<![A-Za-z0-9])NOX(?![A-Za-z0-9])', $newUpper)
    $updated = [regex]::Replace($updated, '(?<![A-Za-z0-9])Nox(?![a-z])', $NewName)
    $updated = [regex]::Replace($updated, '(?<![A-Za-z0-9])nox(?![A-Za-z0-9])', $newLower)

    if (-not $IncludeProtocolToken) {
        $updated = $updated.Replace('__KEEP_PROTO_V1__', 'NOX1')
    }

    if ($updated -ne $text) {
        $changedFiles++
        $rel = $f.FullName.Substring($root.Length + 1)
        if ($Apply) {
            [IO.File]::WriteAllText($f.FullName, $updated, (New-Object Text.UTF8Encoding($false)))
            Write-Host "[UPDATED] $rel" -ForegroundColor Green
        } else {
            Write-Host "[DRY-RUN] Would update: $rel"
        }
    }
}

# Rename files/directories bottom-up so parent paths stay valid during traversal
$items = Get-ChildItem -Path $root -Recurse -Force | Where-Object {
    $rel = $_.FullName.Substring($root.Length + 1)
    $rel -notmatch '^(bin|obj|\.vs|\.git|publish|nox)\\|\\(bin|obj|packages|node_modules|TestResults)\\' -and
    $_.Name -match '(?i)nox' -and
    $_.FullName -ne $root
} | Sort-Object { $_.FullName.Length } -Descending

$renamedItems = 0
foreach ($item in $items) {
    $newItemName = $item.Name -creplace 'NOX', $newUpper -creplace 'Nox', $NewName -creplace 'nox', $newLower
    if ($newItemName -ne $item.Name) {
        $renamedItems++
        $rel = $item.FullName.Substring($root.Length + 1)
        if ($Apply) {
            Rename-Item -LiteralPath $item.FullName -NewName $newItemName
            Write-Host "[RENAMED] $rel -> $newItemName" -ForegroundColor Green
        } else {
            Write-Host "[DRY-RUN] Would rename: $rel -> $newItemName"
        }
    }
}

Write-Host "Summary: $changedFiles file(s) with text updates, $renamedItems file(s)/folder(s) to rename." -ForegroundColor Cyan
if (-not $Apply) {
    Write-Host "No changes written. Re-run with -Apply after backing up or committing." -ForegroundColor Yellow
}
