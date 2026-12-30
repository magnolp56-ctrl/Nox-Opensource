$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Write-Host "=== NOX SAFETY CHECK ===" -ForegroundColor Cyan

# 1. Explorer darf laufen und darf nicht ersetzt worden sein
$explorer = Get-Process explorer -ErrorAction SilentlyContinue
if (-not $explorer) { Write-Warning "explorer.exe läuft aktuell nicht!" } else { Write-Host "[OK] explorer.exe aktiv (PID $($explorer[0].Id))" -ForegroundColor Green }

# 2. Shell-Wert prüfen (Winlogon)
$shellVal = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon' -Name Shell).Shell
Write-Host "[INFO] System-Shell: $shellVal"
if ($shellVal -ne 'explorer.exe') { Write-Warning "Unerwartete System-Shell: $shellVal" } else { Write-Host "[OK] Windows Standard-Shell unverändert." -ForegroundColor Green }

# 3. Autostart-Status (HKCU Run)
$runKey = Get-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name Nox -ErrorAction SilentlyContinue
if ($runKey) { Write-Warning "[WARN] Nox Autostart ist aktiv: $($runKey.Nox)" } else { Write-Host "[OK] Nox Autostart ist deaktiviert (Standard)." -ForegroundColor Green }

# 4. Microsoft Defender Dienststatus (nur lesen!)
$defender = Get-Service WinDefend -ErrorAction SilentlyContinue
if ($defender) { Write-Host "[INFO] Microsoft Defender Status: $($defender.Status) (von Nox unverändert)" -ForegroundColor Cyan }

# 5. app.manifest Least Privilege prüfen
$manifest = Join-Path $root 'src\Nox.Desktop\app.manifest'
if ((Test-Path $manifest) -and (Get-Content $manifest -Raw) -match 'level="asInvoker"') {
    Write-Host "[OK] Nox.Desktop läuft mit Least Privilege (asInvoker)." -ForegroundColor Green
} else {
    Write-Warning "[WARN] app.manifest asInvoker nicht gefunden."
}

# 6. Secret- & PII-Scan im Repository (ohne bin/obj/.git/builds/publish/nox)
Write-Host "=== SECRET & PII SCAN ===" -ForegroundColor Cyan
$patterns = @(
    'sk-[A-Za-z0-9_\-]{20,}',
    'AIza[0-9A-Za-z_\-]{25,}',
    'sk-ant-[A-Za-z0-9_\-]{20,}',
    'gh[pousr]_[A-Za-z0-9]{20,}',
    'github_pat_[A-Za-z0-9_]{20,}',
    'AKIA[0-9A-Z]{16}',
    'xox[baprs]-[A-Za-z0-9\-]{10,}',
    '-----BEGIN [A-Z0-9 ]*PRIVATE KEY-----',
    'C:\\Users\\[^\\<]+'
)
$files = Get-ChildItem -Path $root -Recurse -File | Where-Object {
    $rel = $_.FullName.Substring($root.Length + 1)
    $rel -notmatch '^(bin|obj|\.vs|\.git|builds|publish|nox)\\|\\(bin|obj|packages|node_modules|TestResults)\\' -and
    $_.Extension -in '.cs','.xaml','.json','.md','.ps1','.csproj','.props','.yml','.yaml'
}
# Exact, intentionally fake fixtures only. A matching prefix is not an exemption.
$fixtureAllowlist = @{
    'tests\unit\Nox.UnitTests\SecurityTests.cs' = @('sk-1234567890abcdefghijklmnop')
    'tests\unit\Nox.UnitTests\OpenSourceHardeningTests.cs' = @(
        'ghp_1234567890abcdefghijklmnop',
        'AKIA1234567890ABCDEF',
        'xoxb-1234567890-abcdef'
    )
}
$hits = @()
foreach ($f in $files) {
    $relative = $f.FullName.Substring($root.Length + 1)
    if ($relative -eq 'scripts\verify-safety.ps1') { continue }
    $content = Get-Content -LiteralPath $f.FullName -Raw -ErrorAction Stop
    if (-not $content) { continue }
    for ($i = 0; $i -lt $patterns.Count; $i++) {
        $matchesFound = [regex]::Matches($content, $patterns[$i], [System.Text.RegularExpressions.RegexOptions]::IgnoreCase)
        foreach ($match in $matchesFound) {
            if ($fixtureAllowlist.ContainsKey($relative) -and
                $fixtureAllowlist[$relative] -ccontains $match.Value) { continue }
            # The private-key header is exempt only inside the exact fake key fixture.
            if ($relative -eq 'tests\unit\Nox.UnitTests\OpenSourceHardeningTests.cs' -and
                $match.Value -ceq '-----BEGIN RSA PRIVATE KEY-----' -and
                $content.Substring($match.Index).StartsWith('-----BEGIN RSA PRIVATE KEY-----\nabc\n-----END RSA PRIVATE KEY-----', [System.StringComparison]::Ordinal)) { continue }
            # Never output the matching value: GitHub Actions logs may be public.
            $line = 1 + [regex]::Matches($content.Substring(0, $match.Index), "\n").Count
            $hits += "${relative}:${line}: rule $($i + 1) [REDACTED]"
        }
    }
}
if ($hits.Count -gt 0) {
    Write-Warning "Potenzielle Secrets oder persönliche Pfade gefunden:"
    $hits | ForEach-Object { Write-Warning "  $_" }
    exit 1
} else {
    Write-Host "[OK] Keine echten API-Schlüssel, Private Keys oder persönlichen Benutzerpfade gefunden." -ForegroundColor Green
    exit 0
}
