param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [switch]$NoRestore
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $args = @('build', 'Nox.sln', '-c', $Configuration, '-p:Platform=x64')
    if ($NoRestore) { $args += '--no-restore' }
    Write-Host ">>> Build: dotnet $($args -join ' ')" -ForegroundColor Cyan
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "Build fehlgeschlagen (ExitCode $LASTEXITCODE)." }
    Write-Host ">>> Build erfolgreich ($Configuration)." -ForegroundColor Green
}
finally {
    Pop-Location
}
