# Go cai dat MacVMStudio by HauTranVN
$ErrorActionPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Windows.Forms

$appName = 'MacVMStudio by HauTranVN'
$appDir  = Join-Path $env:LOCALAPPDATA 'MacVMStudio by HauTranVN'
$dataDir = Join-Path $env:USERPROFILE '.local\share\reims-ctl'
$cargoBin = Join-Path $env:USERPROFILE '.cargo\bin'

if (Get-Process -Name 'qemu-system-*' -ErrorAction SilentlyContinue) {
    [Windows.Forms.MessageBox]::Show("May ao macOS dang chay. Hay Dung VM truoc khi go cai dat.", $appName, 'OK', 'Warning') | Out-Null
    exit 1
}

$res = [Windows.Forms.MessageBox]::Show(
    "Ban co chac muon go cai dat $appName khong?`r`n`r`nLuu y: O dia may ao macOS cua ban trong $dataDir\vms se duoc giu lai an toan (ban co the xoa thu cong neu muon giai phong dung luong).",
    "Go cai dat - $appName",
    'YesNo', 'Question')
if ($res -ne 'Yes') { exit 0 }

Get-Process -Name 'MacVMStudio' -ErrorAction SilentlyContinue | Stop-Process -Force

# Remove shortcuts
$desktopLnk = Join-Path ([Environment]::GetFolderPath('Desktop')) "$appName.lnk"
$startLnk   = Join-Path ([Environment]::GetFolderPath('Programs')) "$appName.lnk"
Remove-Item -Force $desktopLnk, $startLnk -ErrorAction SilentlyContinue

# Remove Uninstall registry key
Remove-Item -Path 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MacVMStudioByHauTranVN' -Recurse -Force -ErrorAction SilentlyContinue

# Remove engine binaries & QEMU build (preserve vms/ folder!)
Remove-Item -Force (Join-Path $cargoBin 'reims-ctl.exe'), (Join-Path $cargoBin 'reims-util.exe') -ErrorAction SilentlyContinue
$cur = Join-Path $dataDir 'qemu\current'
if (Test-Path $cur) { cmd.exe /c rmdir "$cur" | Out-Null }
Remove-Item -Recurse -Force (Join-Path $dataDir 'qemu'), (Join-Path $dataDir 'prebuilt'), (Join-Path $dataDir 'install.toml') -ErrorAction SilentlyContinue

# Schedule removal of app folder after script exits
Start-Process cmd.exe -WindowStyle Hidden -ArgumentList "/c ping 127.0.0.1 -n 3 >nul & rmdir /s /q `"$appDir`""

[Windows.Forms.MessageBox]::Show("Da go cai dat $appName thanh cong.`r`n(Thu muc may ao $dataDir\vms va C:\MacVM-Share van duoc giu lai.)", $appName, 'OK', 'Information') | Out-Null
