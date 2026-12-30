# Windows-only regression checks. Uses a temporary fake LocalAppData, no real installs or shortcuts.
$ErrorActionPreference = 'Stop'
$root = Join-Path ([IO.Path]::GetTempPath()) ('nox-installer-test-' + [Guid]::NewGuid().ToString('N'))
$oldLocal = $env:LOCALAPPDATA
$installer = Join-Path $PSScriptRoot 'install.ps1'
$runner = (Get-Command powershell.exe -ErrorAction Stop).Source
$passed = 0

function Assert-True([bool]$Condition, [string]$Message) {
    if (!$Condition) { throw $Message }
}

function Invoke-InstallerTest([bool]$ExpectedSuccess, [string[]]$Arguments) {
    $previous = $ErrorActionPreference
    try {
        $ErrorActionPreference = 'Continue'
        $output = & $runner -NoProfile -NonInteractive -ExecutionPolicy Bypass -File $installer -NoShortcut @Arguments 2>&1
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $previous }
    if (($code -eq 0) -ne $ExpectedSuccess) {
        throw "Unexpected installer exit code $($code): $output"
    }
}

function New-FakePackage([string]$Name, [string]$Content, [bool]$Complete = $true) {
    $dir = Join-Path $root $Name
    $payload = Join-Path $dir 'Nox'
    New-Item -ItemType Directory -Path $payload -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $payload 'Nox.exe') -Value $Content
    if ($Complete) {
        foreach ($file in @('Nox.runtimeconfig.json','Nox.McpServer.exe','Nox.Connect.dll',
            'apps\Nox.Recovery\Nox.Recovery.exe','apps\Nox.Apps.Notes\Nox.Notes.exe')) {
            $p = Join-Path $payload $file
            New-Item -ItemType Directory -Path (Split-Path -Parent $p) -Force | Out-Null
            Set-Content -LiteralPath $p -Value 'test fixture; never executed'
        }
    }
    $zip = Join-Path $dir 'Nox-0.8.0-test-win-x64.zip'
    Compress-Archive -LiteralPath $payload -DestinationPath $zip
    return $zip
}

try {
    New-Item -ItemType Directory -Path $root | Out-Null
    $env:LOCALAPPDATA = Join-Path $root 'FakeLocalAppData'
    New-Item -ItemType Directory -Path $env:LOCALAPPDATA | Out-Null
    $install = Join-Path $env:LOCALAPPDATA 'Programs\Nox'
    $data = Join-Path $env:LOCALAPPDATA 'Nox'
    New-Item -ItemType Directory -Path $data | Out-Null
    Set-Content -LiteralPath (Join-Path $data 'keep.txt') -Value 'user data'

    $one = New-FakePackage 'v1' 'first'
    $oneHash = (Get-FileHash -LiteralPath $one -Algorithm SHA256).Hash
    $two = New-FakePackage 'v2' 'second'
    $twoHash = (Get-FileHash -LiteralPath $two -Algorithm SHA256).Hash
    $bad = New-FakePackage 'bad' 'broken' $false
    $badHash = (Get-FileHash -LiteralPath $bad -Algorithm SHA256).Hash

    Invoke-InstallerTest $false @('-ZipPath',$one)
    Assert-True (!(Test-Path -LiteralPath $install)) 'Missing hash installed files.'
    $passed++

    Invoke-InstallerTest $false @('-ZipPath',$one,'-ExpectedSha256',('0' * 64))
    Assert-True (!(Test-Path -LiteralPath $install)) 'Wrong checksum installed files.'
    $passed++

    $foreign = Join-Path $root 'unrelated'
    New-Item -ItemType Directory -Path $foreign | Out-Null
    Set-Content -LiteralPath (Join-Path $foreign 'keep.txt') -Value 'unrelated'
    Invoke-InstallerTest $false @('-Uninstall','-InstallDir',$foreign)
    Assert-True (Test-Path -LiteralPath (Join-Path $foreign 'keep.txt')) 'Unrelated folder was deleted.'
    $passed++

    New-Item -ItemType Directory -Path $install -Force | Out-Null
    Set-Content -LiteralPath (Join-Path $install 'foreign.txt') -Value 'not Nox'
    Invoke-InstallerTest $false @('-ZipPath',$one,'-ExpectedSha256',$oneHash)
    Assert-True (Test-Path -LiteralPath (Join-Path $install 'foreign.txt')) 'Unmarked folder was overwritten.'
    Invoke-InstallerTest $false @('-Uninstall')
    Assert-True (Test-Path -LiteralPath (Join-Path $install 'foreign.txt')) 'Unmarked folder was deleted.'
    Remove-Item -LiteralPath $install -Recurse -Force
    $passed++

    Invoke-InstallerTest $true @('-ZipPath',$one,'-ExpectedSha256',$oneHash)
    Assert-True ((Get-Content -LiteralPath (Join-Path $install 'Nox.exe') -Raw).Trim() -eq 'first') 'First install was not staged.'
    $passed++

    Invoke-InstallerTest $false @('-ZipPath',$bad,'-ExpectedSha256',$badHash)
    Assert-True ((Get-Content -LiteralPath (Join-Path $install 'Nox.exe') -Raw).Trim() -eq 'first') 'Invalid upgrade damaged previous installation.'
    $passed++

    Invoke-InstallerTest $true @('-ZipPath',$two,'-ExpectedSha256',$twoHash)
    Assert-True ((Get-Content -LiteralPath (Join-Path $install 'Nox.exe') -Raw).Trim() -eq 'second') 'Upgrade failed.'
    $backups = @(Get-ChildItem -LiteralPath (Split-Path -Parent $install) -Directory -Filter 'Nox-backup-*')
    Assert-True ($backups.Count -eq 1) 'Backup was not retained.'
    Assert-True ((Get-Content -LiteralPath (Join-Path $backups[0].FullName 'Nox.exe') -Raw).Trim() -eq 'first') 'Backup content wrong.'
    $passed++

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $unsafe = Join-Path $root 'unsafe.zip'
    $archive = [IO.Compression.ZipFile]::Open($unsafe, [IO.Compression.ZipArchiveMode]::Create)
    try { [void]$archive.CreateEntry('../escape.txt') } finally { $archive.Dispose() }
    $unsafeHash = (Get-FileHash -LiteralPath $unsafe -Algorithm SHA256).Hash
    Invoke-InstallerTest $false @('-ZipPath',$unsafe,'-ExpectedSha256',$unsafeHash)
    Assert-True ((Get-Content -LiteralPath (Join-Path $install 'Nox.exe') -Raw).Trim() -eq 'second') 'Unsafe archive damaged previous installation.'
    $passed++

    $wrapperDir = Join-Path $root 'wrapper'
    New-Item -ItemType Directory -Path $wrapperDir | Out-Null
    Copy-Item -LiteralPath $two -Destination $wrapperDir
    Set-Content -LiteralPath (Join-Path $wrapperDir 'SHA256SUMS.txt') -Value "$twoHash  Nox-0.8.0-test-win-x64.zip"
    $wrapper = Join-Path $root 'artifact.zip'
    Compress-Archive -Path (Join-Path $wrapperDir '*') -DestinationPath $wrapper
    Invoke-InstallerTest $true @('-ZipPath',$wrapper)
    $passed++

    Invoke-InstallerTest $true @('-Uninstall')
    Assert-True (!(Test-Path -LiteralPath $install)) 'Uninstall left the managed app.'
    Assert-True (Test-Path -LiteralPath (Join-Path $data 'keep.txt')) 'Uninstall removed user data.'
    $passed++
    Write-Host "[OK] $passed isolated installer regression scenarios passed."
} finally {
    $env:LOCALAPPDATA = $oldLocal
    if (Test-Path -LiteralPath $root) { Remove-Item -LiteralPath $root -Recurse -Force }
}
