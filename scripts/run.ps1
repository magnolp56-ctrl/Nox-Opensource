param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [switch]$RecoveryStatus,
    [int]$SmokeExitMs = 0
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

if ($RecoveryStatus) {
    $rec = Join-Path $root "src\Nox.Recovery\bin\$Configuration\net10.0-windows10.0.22621.0\Nox.Recovery.exe"
    if (-not (Test-Path $rec)) { throw "Nox.Recovery.exe nicht gefunden: $rec" }
    & $rec --status
    exit $LASTEXITCODE
}

$exe = Join-Path $root "src\Nox.Desktop\bin\x64\$Configuration\net10.0-windows10.0.22621.0\win-x64\Nox.exe"
if (-not (Test-Path $exe)) {
    $exe = Join-Path $root "src\Nox.Desktop\bin\$Configuration\net10.0-windows10.0.22621.0\win-x64\Nox.exe"
}
if (-not (Test-Path $exe)) { throw "Nox.exe nicht gefunden. Bitte zuerst scripts/build.ps1 ausführen." }

if ($SmokeExitMs -gt 0) {
    Start-Process -FilePath $exe -ArgumentList "--smoke-exit-ms=$SmokeExitMs" -Wait
} else {
    Start-Process -FilePath $exe
}
