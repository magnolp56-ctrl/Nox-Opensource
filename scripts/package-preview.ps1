param(
    [string]$OutputDirectory = (Join-Path $PSScriptRoot '..\builds')
)

# Nur lokale Windows-Vorschau, ohne Signierung oder Upload.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
$framework = 'net10.0-windows10.0.22621.0'
$windows = "x64\Release\$framework\win-x64"
$files = [ordered]@{}

function Add-NoxProjectOutput([string]$Project, [string]$Configuration, [string]$Prefix) {
    $projectRoot = Join-Path $root "src\$Project"
    $bin = [IO.Path]::GetFullPath((Join-Path $projectRoot "bin\$Configuration")) + '\'
    $manifest = Join-Path $projectRoot "obj\$Configuration\$Project.csproj.FileListAbsolute.txt"
    # Nur die von MSBuild erfassten Ausgabedateien des Projekts aufnehmen.
    foreach ($line in Get-Content -LiteralPath $manifest -Encoding UTF8) {
        if ([string]::IsNullOrWhiteSpace($line)) { continue }
        $path = [IO.Path]::GetFullPath($line)
        if (!$path.StartsWith($bin, [StringComparison]::OrdinalIgnoreCase) -or $path.EndsWith('.pdb')) { continue }
        $entry = $Prefix + $path.Substring($bin.Length).Replace('\','/')
        if ($entry -match '\.(db|sqlite|log|bin|pfx|key)$' -or
            ($entry -match '(^|/)(settings|secrets)\.json$')) { throw "Unerwartete Datei im Build: $entry" }
        $files[$entry] = $path
    }
}

Add-NoxProjectOutput 'Nox.Desktop' $windows ''
Add-NoxProjectOutput 'Nox.Recovery' "Release\$framework" 'apps/Nox.Recovery/'
Add-NoxProjectOutput 'Nox.Apps.Notes' $windows 'apps/Nox.Apps.Notes/'
$files['NOX_CONNECT.md'] = Join-Path $root 'docs\NOX_CONNECT.md'
$required = @('Nox.exe', 'Nox.Connect.dll', 'Views/DevicesView.xbf', 'zxing.dll', 'Nox.McpServer.exe',
              'apps/Nox.Recovery/Nox.Recovery.exe', 'apps/Nox.Apps.Notes/Nox.Notes.exe')
foreach ($entry in $required) {
    if (!$files.Contains($entry)) { throw "Release-Build unvollstaendig: $entry" }
}
$version = (Get-Item -LiteralPath $files['Nox.exe']).VersionInfo.ProductVersion
foreach ($entry in $required | Where-Object { $_ -like '*.exe' }) {
    if ((Get-Item -LiteralPath $files[$entry]).VersionInfo.ProductVersion -ne $version) {
        throw "Unterschiedliche Build-Versionen bei $entry"
    }
}

$folder = [IO.Directory]::CreateDirectory([IO.Path]::GetFullPath($OutputDirectory))
$name = 'Nox-' + ($version -split '\+')[0] + '-win-x64.zip'
$target = Join-Path $folder.FullName $name
if (Test-Path -LiteralPath $target) { throw "Zieldatei existiert bereits: $target" }
$temp = $target + '.' + [Guid]::NewGuid().ToString('N') + '.tmp'
try {
    $zip = [IO.Compression.ZipFile]::Open($temp, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($entry in $files.Keys) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $zip, $files[$entry], "Nox/$entry", [IO.Compression.CompressionLevel]::Fastest)
        }
    }
    finally { $zip.Dispose() }
    [IO.File]::Move($temp, $target)
}
finally {
    if ([IO.File]::Exists($temp)) { [IO.File]::Delete($temp) }
}
Get-FileHash -LiteralPath $target -Algorithm SHA256
