param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',
    [switch]$NoBuild
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location $root
try {
    $args = @('test', 'Nox.sln', '-c', $Configuration, '-p:Platform=x64', '--verbosity', 'normal')
    if ($NoBuild) { $args += '--no-build' }
    Write-Host ">>> Tests: dotnet $($args -join ' ')" -ForegroundColor Cyan
    & dotnet @args
    if ($LASTEXITCODE -ne 0) { throw "Tests fehlgeschlagen (ExitCode $LASTEXITCODE)." }
    Write-Host ">>> Alle Tests bestanden." -ForegroundColor Green
}
finally {
    Pop-Location
}
