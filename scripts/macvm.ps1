<#
  MacVMStudio by HauTranVN - Engine Helper v2.2
  Ho tro Native Windows (WHPX + steelbrain/reims-vgpu Metal 3 -> Vulkan 1.4 + SDL3 Window)
  Dung:
    macvm.ps1 gui | whpx-enable | native-install | doctor | create | start | stop | eject | tui
#>
param(
  [Parameter(Position=0)][string]$Cmd = 'gui',
  [ValidateSet('native','wsl2')][string]$Mode = 'native',
  [string]$VmName = 'macos-vm',
  [int]$Cores = 8,
  [string]$Ram = '16G',
  [string]$Disk = '128G',
  [string]$Resolution = '1920x1080',
  [string]$MacOS = 'tahoe',
  [string]$GpuFilter = '',
  [bool]$PinPCores = $true,
  [ValidateSet('13','14','15')][string]$Version = '15',
  [int]$Gpu = 1,
  [string]$Distro = 'Ubuntu'
)
$ErrorActionPreference = 'Stop'
$Root      = Split-Path -Parent $MyInvocation.MyCommand.Path
$CfgFile   = Join-Path $Root 'macvm.json'
$ReimsDir  = 'C:\reims-vgpu'
$ReimsCtl  = Join-Path $env:USERPROFILE '.cargo\bin\reims-ctl.exe'

function To-WslPath([string]$p) { '/mnt/' + $p.Substring(0,1).ToLower() + ($p.Substring(2) -replace '\\','/') }
$Engine = To-WslPath (Join-Path $Root 'engine')

function Load-Cfg {
  $def = [ordered]@{
    Mode       = $Mode
    VmName     = $VmName
    Cores      = $Cores
    Ram        = $Ram
    Disk       = $Disk
    Resolution = $Resolution
    MacOS      = $MacOS
    GpuFilter  = $GpuFilter
    PinPCores  = $PinPCores
    Version    = $Version
    Gpu        = $Gpu
    Distro     = $Distro
  }
  if (Test-Path $CfgFile) {
    $loaded = Get-Content $CfgFile -Raw | ConvertFrom-Json
    foreach ($k in @($def.Keys)) {
      if ($null -ne $loaded.$k) { $def[$k] = $loaded.$k }
    }
  }
  [pscustomobject]$def
}
function Save-Cfg($c) { $c | ConvertTo-Json | Set-Content $CfgFile -Encoding utf8 }
$cfg = Load-Cfg
foreach ($k in 'Mode','VmName','Cores','Ram','Disk','Resolution','MacOS','GpuFilter','PinPCores','Version','Gpu','Distro') {
  if ($PSBoundParameters.ContainsKey($k)) { $cfg.$k = (Get-Variable $k).Value }
}

# v2.3.1: 1 = the hypervisor REALLY runs (WHPX API, what QEMU checks); 3 = installed but not running
# (restart needed / VT-x off in BIOS / hypervisorlaunchtype Off); 2 = not installed.
function Test-WhpxApi {
  try {
    if (-not ('MacVM.Whpx' -as [type])) {
      Add-Type -Namespace MacVM -Name Whpx -MemberDefinition '[DllImport("WinHvPlatform.dll")] public static extern int WHvGetCapability(int code, out long buf, uint size, out uint written);' -ErrorAction Stop
    }
    $v = [long]0; $w = [uint32]0
    $hr = [MacVM.Whpx]::WHvGetCapability(0, [ref]$v, 8, [ref]$w)
    return ($hr -eq 0 -and ($v -band 1) -ne 0)
  } catch { return $false }
}
function Get-WhpxState {
  if (Test-WhpxApi) { return 1 }
  $f = Get-CimInstance Win32_OptionalFeature -Filter "Name='HypervisorPlatform'" -ErrorAction SilentlyContinue
  if ($null -eq $f) { return 0 }
  if ([int]$f.InstallState -eq 1) { return 3 }
  return [int]$f.InstallState
}

function Enable-Whpx {
  $state = Get-WhpxState
  if ($state -eq 1) {
    Write-Host "[OK] Windows Hypervisor Platform (WHPX) da bat san!" -ForegroundColor Green
    return
  }
  Write-Host "[1/1] Dang bat Windows Hypervisor Platform (can quyen Administrator)..." -ForegroundColor Cyan
  $p = Start-Process powershell.exe -Verb RunAs -Wait -PassThru -ArgumentList @(
    '-NoProfile', '-Command',
    'Enable-WindowsOptionalFeature -Online -FeatureName HypervisorPlatform -All -NoRestart; Write-Host "Da bat HypervisorPlatform. Vui long KHOI DONG LAI MAY 1 lan!" -ForegroundColor Green; Start-Sleep -Seconds 4'
  )
  if ($p.ExitCode -eq 0) {
    Write-Host ">>> Da bat WHPX. Hay KHOI DONG LAI Windows truoc khi Start VM (ban co the chay '2. Cai Reims Engine' ngay bay gio trong luc cho restart)." -ForegroundColor Yellow
  } else {
    Write-Host ">>> Khong the bat WHPX (ma loi $($p.ExitCode)). Hay chay bang Run as Administrator." -ForegroundColor Red
  }
}

function Install-BundledEngine([string]$bundle) {
  # Ban cai offline: reims-ctl + QEMU Reims da va loi (chuot, HiDPI, blender) dong goi san, khong can MSYS2/build
  Write-Host "[MacVM Native] Cai engine dong goi san tu $bundle ..." -ForegroundColor Cyan
  $cargoBin = Join-Path $env:USERPROFILE '.cargo\bin'
  $data     = Join-Path $env:USERPROFILE '.local\share\reims-ctl'
  New-Item -ItemType Directory -Force -Path $cargoBin, (Join-Path $data 'qemu'), (Join-Path $data 'prebuilt') | Out-Null
  if (Get-Process -Name 'qemu-system-*' -ErrorAction SilentlyContinue) {
    throw "May ao dang chay (qemu-system). Hay Dung VM truoc khi cai engine."
  }
  foreach ($exe in 'reims-ctl.exe','reims-util.exe') {
    $src = Join-Path $bundle $exe
    if (Test-Path $src) { Copy-Item $src (Join-Path $cargoBin $exe) -Force }
  }
  $build = Get-ChildItem (Join-Path $bundle 'qemu') -Directory | Select-Object -First 1
  if ($null -eq $build) { throw "Thieu thu muc qemu trong $bundle" }
  $dstBuild = Join-Path $data ('qemu\' + $build.Name)
  & robocopy.exe $build.FullName $dstBuild /E /NFL /NDL /NJH /NJS /NP | Out-Null
  if ($LASTEXITCODE -ge 8) { throw "Chep QEMU that bai (robocopy $LASTEXITCODE)" }
  $current = Join-Path $data 'qemu\current'
  if (Test-Path $current) { cmd.exe /c rmdir "$current" | Out-Null }
  cmd.exe /c mklink /J "$current" "$dstBuild" | Out-Null
  $pre = Join-Path $bundle 'prebuilt'
  if (Test-Path $pre) {
    & robocopy.exe $pre (Join-Path $data 'prebuilt') /E /NFL /NDL /NJH /NJS /NP | Out-Null
  }
  $commit = ''
  $cf = Join-Path $bundle 'COMMIT.txt'
  if (Test-Path $cf) { $commit = (Get-Content $cf -Raw).Trim() }
  $toml = "repo = '$bundle'`r`ncommit = `"$commit`"`r`nqemu = '$dstBuild'`r`ninstalled_at = `"$((Get-Date).ToString('yyyy-MM-dd HH:mm:ss zzz'))`"`r`n"
  [IO.File]::WriteAllText((Join-Path $data 'install.toml'), $toml)
  $userPath = [Environment]::GetEnvironmentVariable('Path','User')
  if ($userPath -notlike "*$cargoBin*") {
    [Environment]::SetEnvironmentVariable('Path', ($cargoBin + ';' + $userPath).TrimEnd(';'), 'User')
  }
  & (Join-Path $cargoBin 'reims-ctl.exe') --version
  Write-Host "[OK] Da cai engine: $dstBuild" -ForegroundColor Green
}

function Install-NativeReims {
  $bundle = $env:MACVM_ENGINE_BUNDLE
  if (-not $bundle) { $bundle = Join-Path $Root 'engine-bundle' }
  if (Test-Path (Join-Path $bundle 'reims-ctl.exe')) { Install-BundledEngine $bundle; return }
  # User profile paths containing spaces break QEMU builds, so checkout at C:\reims-vgpu
  $isEn = ($env:MACVM_LANG -eq 'en')
  if ($isEn) {
    Write-Host "[MacVM Native] Installing / Updating steelbrain/reims-vgpu at $ReimsDir ..." -ForegroundColor Cyan
  } else {
    Write-Host "[MacVM Native] Đang cài đặt / Cập nhật steelbrain/reims-vgpu tại $ReimsDir ..." -ForegroundColor Cyan
  }
  $bash = 'C:\msys64\usr\bin\bash.exe'
  if ((Test-Path $bash) -and (Test-Path (Join-Path $ReimsDir 'scripts\install-ctl.sh'))) {
    $env:MSYSTEM = 'CLANG64'
    $env:CHERE_INVOKING = '1'
    & $bash -lc "cd /c/reims-vgpu && scripts/install-ctl.sh --yes"
    return
  }
  $scriptUrl = 'https://raw.githubusercontent.com/steelbrain/reims-vgpu/master/scripts/install.ps1'
  $tmpScript = Join-Path $env:TEMP 'reims-install.ps1'
  Invoke-WebRequest -Uri $scriptUrl -OutFile $tmpScript -UseBasicParsing
  & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $tmpScript -Checkout $ReimsDir -Yes
}

function Ensure-ReimsPath {
  $cargoBin = Join-Path $env:USERPROFILE '.cargo\bin'
  $msysBin  = 'C:\msys64\clang64\bin'
  foreach ($d in $cargoBin, $msysBin) {
    if ((Test-Path $d) -and ($env:Path -notlike "*$d*")) {
      $env:Path = "$d;$env:Path"
    }
  }
  if (-not (Test-Path $ReimsCtl)) {
    throw "Chua tim thay reims-ctl tai $ReimsCtl. Hay bam '2. Cai Reims Engine' truoc."
  }
}

function Set-PCoreAffinity {
  if (-not $cfg.PinPCores) { return }
  # Tren i7-14700K: 8 P-Cores = 16 logical threads dau tien (CPU 0..15 -> bitmask 0xFFFF = 65535)
  Start-Sleep -Seconds 2
  $procs = Get-Process -Name 'qemu-system-*' -ErrorAction SilentlyContinue
  foreach ($p in $procs) {
    try {
      $p.ProcessorAffinity = [IntPtr]0x0000FFFF
      $p.PriorityClass     = 'High'
      Write-Host "[P-Core Pinning] Da ghim PID $($p.Id) ($($p.ProcessName)) vao 8 P-Cores (16 luong dau) + High Priority!" -ForegroundColor Green
    } catch {
      Write-Host "[P-Core Pinning] Khong the ghim PID $($p.Id): $_" -ForegroundColor Yellow
    }
  }
}

function Invoke-Native([string]$action) {
  $isEn = ($env:MACVM_LANG -eq 'en')
  if ($action -eq 'doctor') {
    if ($isEn) { Write-Host "=== CHECKING WINDOWS HYPERVISOR PLATFORM (WHPX) ===" -ForegroundColor Cyan }
    else { Write-Host "=== KIỂM TRA WINDOWS HYPERVISOR PLATFORM (WHPX) ===" -ForegroundColor Cyan }
    $st = Get-WhpxState
    if ($st -eq 1) {
      if ($isEn) { Write-Host "WHPX: RUNNING (WHvGetCapability OK)" -ForegroundColor Green }
      else { Write-Host "WHPX: ĐANG CHẠY (WHvGetCapability OK)" -ForegroundColor Green }
    } elseif ($st -eq 3) {
      if ($isEn) { Write-Host "WHPX: INSTALLED BUT NOT RUNNING -> restart Windows; if it stays so enable VT-x/SVM in BIOS or run (Admin) bcdedit /set hypervisorlaunchtype auto" -ForegroundColor Yellow }
      else { Write-Host "WHPX: ĐÃ CÀI NHƯNG CHƯA CHẠY -> khởi động lại máy; nếu vẫn vậy bật VT-x/SVM trong BIOS hoặc chạy (Admin) bcdedit /set hypervisorlaunchtype auto" -ForegroundColor Yellow }
    } else {
      if ($isEn) { Write-Host "WHPX: DISABLED (InstallState = $st) -> Click '1. Enable WHPX' and restart PC" -ForegroundColor Yellow }
      else { Write-Host "WHPX: CHƯA BẬT (InstallState = $st) -> Bấm '1. Bật WHPX' và khởi động lại máy" -ForegroundColor Yellow }
    }
    if (Test-Path $ReimsCtl) {
      Ensure-ReimsPath
      Write-Host "`n=== REIMS-CTL DOCTOR ===" -ForegroundColor Cyan
      & $ReimsCtl doctor
      if ($isEn) { Write-Host "`n=== VULKAN GPU LIST ===" -ForegroundColor Cyan }
      else { Write-Host "`n=== DANH SÁCH GPU VULKAN ===" -ForegroundColor Cyan }
      & $ReimsCtl gpus
    } else {
      if ($isEn) { Write-Host "reims-ctl is not installed ($ReimsCtl). Click '2. Install Engine' to download and build QEMU + reims-vgpu." -ForegroundColor Yellow }
      else { Write-Host "reims-ctl chưa cài ($ReimsCtl). Bấm '2. Cài Reims Engine' để tải và build QEMU + reims-vgpu." -ForegroundColor Yellow }
    }
    return
  }
  Ensure-ReimsPath
  switch ($action) {
    'create' {
      Write-Host "[MacVM] Tao VM '$($cfg.VmName)' (macOS $($cfg.MacOS)) va tai bo cai chinh chu tu Apple..." -ForegroundColor Cyan
      & $ReimsCtl create $cfg.VmName --macos $cfg.MacOS
      & $ReimsCtl set $cfg.VmName --cpus $cfg.Cores --memory $cfg.Ram --resolution $cfg.Resolution --disk-controller nvme
      if ($cfg.GpuFilter) {
        try { & $ReimsCtl set $cfg.VmName --gpu $cfg.GpuFilter } catch { Write-Host "Ghi chu: Dung GPU mac dinh ($($_.Exception.Message))" -ForegroundColor Yellow }
      }
      Write-Host "[OK] Da tao xong VM '$($cfg.VmName)'. Bam 'Start macOS' de mo cua so macOS!" -ForegroundColor Green
    }
    'start' {
      & $ReimsCtl set $cfg.VmName --cpus $cfg.Cores --memory $cfg.Ram --resolution $cfg.Resolution
      $instImg = Join-Path $env:USERPROFILE ".local\share\reims-ctl\vms\$($cfg.VmName)\installer.img"
      $vmToml  = Join-Path $env:USERPROFILE ".local\share\reims-ctl\vms\$($cfg.VmName)\vm.toml"
      if ((Test-Path $vmToml) -and ((Get-Content $vmToml -Raw) -notmatch 'installer\s*=')) {
        try {
          & $ReimsCtl set $cfg.VmName --disk-controller nvme
          if (Test-Path $instImg) { Remove-Item $instImg -Force -ErrorAction SilentlyContinue }
        } catch {}
      }
      if ($cfg.GpuFilter) {
        try { & $ReimsCtl set $cfg.VmName --gpu $cfg.GpuFilter } catch {}
      }
      Write-Host "[MacVM] Dang khoi dong VM '$($cfg.VmName)' voi cua so SDL3 + Vulkan ($($cfg.GpuFilter))..." -ForegroundColor Cyan
      Start-Process -FilePath $ReimsCtl -ArgumentList @('start', $cfg.VmName) -NoNewWindow
      Set-PCoreAffinity
    }
    'stop'  { & $ReimsCtl stop $cfg.VmName }
    'eject' { & $ReimsCtl eject $cfg.VmName; if ($LASTEXITCODE -eq 0) { & $ReimsCtl set $cfg.VmName --network true } }
    'tui'   { & $ReimsCtl }
  }
}

# --- Nhanh WSL2 Fallback (cua @claude) ---
function Invoke-WslEngine([string]$action) {
  $env:MACVM_CORES = "$($cfg.Cores)"; $env:MACVM_RAM = $cfg.Ram; $env:MACVM_DISK = $cfg.Disk
  $env:MACVM_VERSION = "$($cfg.Version)"; $env:MACVM_GPU = "$($cfg.Gpu)"
  $env:WSLENV = 'MACVM_CORES/u:MACVM_RAM/u:MACVM_DISK/u:MACVM_VERSION/u:MACVM_GPU/u'
  wsl.exe -d $cfg.Distro -- bash -c "sed 's/\r$//' '$Engine/run-macos.sh' | bash -s -- $action"
}

function Show-Gui {
  Add-Type -AssemblyName System.Windows.Forms, System.Drawing
  $f = New-Object Windows.Forms.Form -Property @{
    Text            = 'MacVM Accelerator v0.2 (Native WHPX + Reims Vulkan)'
    Size            = '540,520'
    StartPosition   = 'CenterScreen'
    FormBorderStyle = 'FixedDialog'
    MaximizeBox     = $false
  }
  $script:y = 15
  function Add-Row($label, $ctrl) {
    $f.Controls.Add((New-Object Windows.Forms.Label -Property @{ Text=$label; Location="15,$($script:y+3)"; Size='165,20' }))
    $ctrl.Location = "185,$script:y"; $ctrl.Width = 320; $f.Controls.Add($ctrl); $script:y += 32
  }

  $whpxOn = ((Get-WhpxState) -eq 1)
  $reimsOn = (Test-Path $ReimsCtl)
  $statusTxt = "WHPX: " + ($(if ($whpxOn) { "DA BAT" } else { "CHUA BAT (Can buoc 1 + Restart)" })) +
               "  |  Reims-vGPU: " + ($(if ($reimsOn) { "DA CAI" } else { "CHUA CAI (Can buoc 2)" }))
  $lblStatus = New-Object Windows.Forms.Label -Property @{
    Text      = $statusTxt
    Location  = "15,$script:y"
    Size      = '495,22'
    ForeColor = $(if ($whpxOn -and $reimsOn) { [Drawing.Color]::DarkGreen } else { [Drawing.Color]::DarkRed })
  }
  $f.Controls.Add($lblStatus); $script:y += 28

  $cbMode = New-Object Windows.Forms.ComboBox -Property @{ DropDownStyle='DropDownList' }
  [void]$cbMode.Items.Add('Native Windows (WHPX + Reims Vulkan + SDL3 Window) - Khuyen nghi')
  [void]$cbMode.Items.Add('WSL2 Linux KVM (Docker qemux/qemu-macos + Dozen)')
  $cbMode.SelectedIndex = $(if ($cfg.Mode -eq 'wsl2') { 1 } else { 0 })

  $cbMac = New-Object Windows.Forms.ComboBox -Property @{ DropDownStyle='DropDownList' }
  'tahoe (macOS 26 - ho tro Reims Metal vGPU day du nhat)','15 (Sequoia)','14 (Sonoma)' | ForEach-Object { [void]$cbMac.Items.Add($_) }
  $cbMac.SelectedIndex = 0

  $cbGpu = New-Object Windows.Forms.ComboBox -Property @{ DropDownStyle='DropDownList' }
  'NVIDIA GeForce RTX 4080 SUPER','NVIDIA GeForce RTX 3060','Intel(R) UHD Graphics 770' | ForEach-Object { [void]$cbGpu.Items.Add($_) }
  $cbGpu.SelectedIndex = $(if ($cfg.GpuFilter -match '3060') { 1 } elseif ($cfg.GpuFilter -match 'UHD') { 2 } else { 0 })

  $nCores = New-Object Windows.Forms.NumericUpDown -Property @{ Minimum=4; Maximum=[Environment]::ProcessorCount; Value=[int]$cfg.Cores }
  $nRam   = New-Object Windows.Forms.NumericUpDown -Property @{ Minimum=8; Maximum=64; Value=[int]($cfg.Ram -replace '\D','') }
  $cbRes  = New-Object Windows.Forms.ComboBox -Property @{ DropDownStyle='DropDownList' }
  '1920x1080','2560x1440','3840x2160' | ForEach-Object { [void]$cbRes.Items.Add($_) }
  $cbRes.SelectedItem = $(if ($cbRes.Items.Contains($cfg.Resolution)) { $cfg.Resolution } else { '1920x1080' })

  $chPin  = New-Object Windows.Forms.CheckBox -Property @{ Text='Ghim 8 nhan P-Core (16 luong dau i7-14700K) + High Priority'; Checked=[bool]$cfg.PinPCores }

  Add-Row 'Kien truc Engine' $cbMode
  Add-Row 'Ban macOS' $cbMac
  Add-Row 'Card GPU Vulkan' $cbGpu
  Add-Row 'So luong CPU' $nCores
  Add-Row 'Dung luong RAM (GB)' $nRam
  Add-Row 'Do phan giai Window' $cbRes
  Add-Row 'Toi uu CPU Gen 14' $chPin

  $sync = {
    $cfg.Mode       = $(if ($cbMode.SelectedIndex -eq 1) { 'wsl2' } else { 'native' })
    $cfg.MacOS      = ($cbMac.SelectedItem.ToString().Split(' ')[0])
    $cfg.GpuFilter  = $cbGpu.SelectedItem.ToString()
    $cfg.Cores      = [int]$nCores.Value
    $cfg.Ram        = "$($nRam.Value)G"
    $cfg.Resolution = $cbRes.SelectedItem.ToString()
    $cfg.PinPCores  = [bool]$chPin.Checked
    Save-Cfg $cfg
  }
  $run = { param($c)
    & $sync
    $a = @('-NoExit','-ExecutionPolicy','Bypass','-File',"`"$PSCommandPath`"",$c)
    Start-Process powershell.exe -ArgumentList $a
  }

  $btns = @(
    @('1. Bat WHPX (Admin)',    { & $run 'whpx-enable' }),
    @('2. Cai Reims Engine',    { & $run 'native-install' }),
    @('3. Kiem tra Doctor/GPU', { & $run 'doctor' }),
    @('4. Tao VM + Tai macOS',  { & $run 'create' }),
    @('5. Start macOS (Window)',{ & $run 'start' }),
    @('6. Stop VM',             { & $run 'stop' }),
    @('7. Eject Bo Cai',        { & $run 'eject' }),
    @('8. Mo Reims TUI',        { & $run 'tui' }),
    @('9. Pin P-Core Ngay',     { & $sync; Set-PCoreAffinity })
  )
  $i = 0
  foreach ($b in $btns) {
    $btn = New-Object Windows.Forms.Button -Property @{
      Text     = $b[0]
      Size     = '158,34'
      Location = "$(15 + ($i % 3) * 168),$($script:y + [Math]::Floor($i/3) * 40)"
    }
    $btn.Add_Click($b[1]); $f.Controls.Add($btn); $i++
  }

  $helpTxt = "Huong dan Native Windows (khong can WSL2):`r`n" +
             "• Buoc 1: Bam '1. Bat WHPX' va '2. Cai Reims Engine' (tu tai MSYS2 + build QEMU Reims + Metal2Vulkan vao C:\reims-vgpu), sau do Restart may 1 lan.`r`n" +
             "• Buoc 2: Bam '3. Kiem tra Doctor/GPU' -> '4. Tao VM + Tai macOS' -> '5. Start macOS'.`r`n" +
             "• Trong cua so macOS: Bam chuot vao de capture phim/chuot, bam Ctrl+Alt+Win de tha chuot ve Windows."
  $f.Controls.Add((New-Object Windows.Forms.Label -Property @{ Text=$helpTxt; Location="15,$($script:y+128)"; Size='500,85' }))
  [void]$f.ShowDialog()
}

switch ($Cmd) {
  'gui'            { Show-Gui }
  'whpx-enable'    { Enable-Whpx }
  'native-install' { Install-NativeReims }
  'doctor'         { Invoke-Native 'doctor' }
  'create'         { Invoke-Native 'create' }
  'start'          { if ($cfg.Mode -eq 'wsl2') { Invoke-WslEngine 'start' } else { Invoke-Native 'start' } }
  'stop'           { if ($cfg.Mode -eq 'wsl2') { Invoke-WslEngine 'stop' }  else { Invoke-Native 'stop' } }
  'eject'          { Invoke-Native 'eject' }
  'tui'            { Invoke-Native 'tui' }
  default          { Save-Cfg $cfg; Invoke-WslEngine $Cmd }
}
