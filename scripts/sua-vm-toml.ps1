# Sua vm.toml bi hong sau khi bam "Thao dia cai (Eject)" trong MacVM Studio v2.3
# Cach chay (tat MacVM Studio truoc):  powershell -ExecutionPolicy Bypass -File sua-vm-toml.ps1
param([string]$VmName = "macos-vm", [string]$Path = "")
$ErrorActionPreference = 'Stop'
if (-not $Path) {
    $vmDir = $null
    $reg = Join-Path $env:USERPROFILE ".config\reims-ctl\vms.toml"
    if (Test-Path $reg) {
        $curName = $null; $curDir = $null
        foreach ($rl in [IO.File]::ReadAllLines($reg)) {
            $t = $rl.Trim()
            if ($t -match '^\[\[vm\]\]') {
                if ($curName -eq $VmName -and $curDir) { $vmDir = $curDir; break }
                $curName = $null; $curDir = $null; continue
            }
            if ($t -match '^name\s*=\s*[''"]([^''"]+)[''"]') { $curName = $Matches[1] }
            elseif ($t -match '^dir\s*=\s*''([^'']+)''') { $curDir = $Matches[1] }
            elseif ($t -match '^dir\s*=\s*"([^"]+)"') { $curDir = $Matches[1] -replace '\\\\','\' }
        }
        if (-not $vmDir -and $curName -eq $VmName -and $curDir) { $vmDir = $curDir }
    }
    if (-not $vmDir) { $vmDir = Join-Path $env:USERPROFILE ".local\share\reims-ctl\vms\$VmName" }
    $Path = Join-Path $vmDir "vm.toml"
}
if (-not (Test-Path $Path)) { Write-Host "Khong thay $Path" -ForegroundColor Red; exit 1 }

$lines = [IO.File]::ReadAllLines($Path)
# Dong hop le cua TOML: rong, comment, [bang], key = ..., phan tu mang ("..."/'...'), dong dong mang ]
$ok = '^\s*($|#|\[|[A-Za-z0-9_.-]+\s*=|"|''|\])'
$cut = -1
$inArray = $false
for ($i = 0; $i -lt $lines.Length; $i++) {
    $l = $lines[$i]
    if ($inArray) { if ($l -match '^\s*\]') { $inArray = $false }; continue }
    if ($l -match '^\s*[A-Za-z0-9_.-]+\s*=\s*\[\s*$') { $inArray = $true; continue }
    if ($l -notmatch $ok) { $cut = $i; break }
}
# Tim them key bi lap trong cung bang (dau hieu file bi ghi chong)
$seen = @{}; $table = ''
for ($i = 0; $i -lt $lines.Length -and ($cut -lt 0 -or $i -lt $cut); $i++) {
    $l = $lines[$i]
    if ($l -match '^\s*\[([^\]]+)\]') { $table = $Matches[1]; continue }
    if ($l -match '^\s*([A-Za-z0-9_.-]+)\s*=') {
        $k = "$table.$($Matches[1])"
        if ($seen.ContainsKey($k)) { $cut = $i; break }
        $seen[$k] = 1
    }
}

if ($cut -lt 0) { Write-Host "vm.toml khong thay cho hong nao. Khong sua gi." -ForegroundColor Green; exit 0 }

Write-Host "Phat hien rac tu dong $($cut + 1):" -ForegroundColor Yellow
$lines[$cut..($lines.Length - 1)] | ForEach-Object { Write-Host "   $_" -ForegroundColor DarkYellow }
Copy-Item $Path "$Path.bak" -Force
$fixed = $lines[0..($cut - 1)]
[IO.File]::WriteAllText($Path, (($fixed -join "`n") + "`n"), (New-Object Text.UTF8Encoding $false))
Write-Host "Da cat bo phan rac. Ban cu luu o $Path.bak" -ForegroundColor Green

# Chi bat lai mang neu khong con gan dia cai (tranh bat mang nham luc dang cai Offline)
$hasInstaller = ($fixed | Where-Object { $_ -match '^\s*installer\s*=' }).Count -gt 0
if ($hasInstaller) {
    Write-Host "VM van dang gan dia cai -> giu nguyen trang thai mang. Mo MacVM Studio va bam Khoi dong macOS." -ForegroundColor Green
    exit 0
}
$rc = Join-Path $env:USERPROFILE ".cargo\bin\reims-ctl.exe"
if (-not (Test-Path $rc)) { $c = Get-Command reims-ctl -ErrorAction SilentlyContinue; if ($c) { $rc = $c.Source } }
if (Test-Path $rc) {
    $env:HOME = $env:USERPROFILE
    & $rc set $VmName --network true
    if ($LASTEXITCODE -eq 0) { Write-Host "Da bat lai mang. Mo MacVM Studio va bam Khoi chay macOS." -ForegroundColor Green }
    else { Write-Host "reims-ctl set --network bao loi (exit $LASTEXITCODE). Gui anh chup man hinh nay." -ForegroundColor Red }
} else { Write-Host "Khong tim thay reims-ctl.exe, bo qua buoc bat mang." -ForegroundColor Yellow }
