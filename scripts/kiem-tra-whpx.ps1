# Kiem tra WHPX that su chay duoc hay chua (chi DOC, khong sua gi)
# Chay: powershell -ExecutionPolicy Bypass -File kiem-tra-whpx.ps1
$ErrorActionPreference = 'SilentlyContinue'
function Show($k, $v, $ok) { $c = if ($ok) { 'Green' } else { 'Red' }; Write-Host ("{0,-38} {1}" -f $k, $v) -ForegroundColor $c }

$feat = (Get-CimInstance Win32_OptionalFeature -Filter "Name='HypervisorPlatform'").InstallState
Show "1. Tinh nang HypervisorPlatform" "InstallState=$feat (1 = da cai)" ($feat -eq 1)

$cs = Get-CimInstance Win32_ComputerSystem
Show "2. Hypervisor dang chay (sau reboot)" $cs.HypervisorPresent $cs.HypervisorPresent

$bcd = (bcdedit /enum '{current}' 2>$null | Select-String 'hypervisorlaunchtype') -replace '\s+', ' '
if (-not $bcd) { $bcd = '(khong doc duoc - chay bang Admin)' }
Show "3. bcdedit hypervisorlaunchtype" $bcd ($bcd -notmatch 'Off')

$cpu = Get-CimInstance Win32_Processor | Select-Object -First 1
if (-not $cs.HypervisorPresent) {
  Show "4. VT-x/AMD-V bat trong BIOS" $cpu.VirtualizationFirmwareEnabled $cpu.VirtualizationFirmwareEnabled
}

# Goi thang API WHPX - day moi la kiem tra that
Add-Type -Namespace W -Name H -MemberDefinition @'
[DllImport("WinHvPlatform.dll")] public static extern int WHvGetCapability(int code, out int buf, uint size, out uint written);
'@ 2>$null
$present = 0; $w = 0
try { $hr = [W.H]::WHvGetCapability(0, [ref]$present, 4, [ref]$w) } catch { $hr = 'khong nap duoc WinHvPlatform.dll' }
Show "5. API WHPX (WHvGetCapability)" "hr=$hr, HypervisorPresent=$present" (($hr -eq 0) -and ($present -ne 0))

$vbs = (Get-CimInstance -Namespace root\Microsoft\Windows\DeviceGuard -ClassName Win32_DeviceGuard).VirtualizationBasedSecurityStatus
Write-Host ("{0,-38} {1}" -f "6. VBS / Core Isolation", "$vbs (2 = dang chay; neu QEMU crash thu tat Memory Integrity)") -ForegroundColor Yellow

Write-Host ""
if (($hr -eq 0) -and ($present -ne 0)) { Write-Host "=> WHPX THAT SU CHAY DUOC. Neu QEMU van crash thi loi nam o cau hinh VM/GPU, gui log reims-ctl." -ForegroundColor Green }
elseif ($feat -eq 1 -and -not $cs.HypervisorPresent) { Write-Host "=> DA CAI NHUNG CHUA CHAY: khoi dong lai may; neu van vay thi bat VT-x/SVM trong BIOS va chay (Admin): bcdedit /set hypervisorlaunchtype auto" -ForegroundColor Red }
else { Write-Host "=> WHPX CHUA SAN SANG. Xem dong do o tren." -ForegroundColor Red }
