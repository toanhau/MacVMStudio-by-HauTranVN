<#
  MacVMStudio by HauTranVN - Build from Source
  Compiles MacVMStudio.exe, MacVMDrop.exe, and SetupStub.exe using the built-in
  Windows .NET Framework 4.x C# compiler (csc.exe) — no Visual Studio required.

  Usage:
    .\build.ps1                # Build executables into .\dist\
    .\build.ps1 -BuildIso      # Also rebuild macvm-tools-clipboard.iso (requires Python + pycdlib)
#>
param(
  [switch]$BuildIso
)

$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$Dist = Join-Path $Root 'dist'
New-Item -ItemType Directory -Force -Path $Dist | Out-Null

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
  $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
  throw "Could not find .NET Framework 4.x csc.exe"
}

$icon = Join-Path $Root 'installer\app.ico'

Write-Host "[1/3] Building MacVMStudio.exe ..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ /utf8output `
  "/win32icon:$icon" `
  "/out:$(Join-Path $Dist 'MacVMStudio.exe')" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
  /r:System.Management.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  /r:Microsoft.VisualBasic.dll `
  (Join-Path $Root 'src\MacVMStudio.cs') `
  (Join-Path $Root 'src\HostInfo.cs') `
  (Join-Path $Root 'src\ClipBridge.cs') `
  (Join-Path $Root 'src\Diagnostics.cs') `
  (Join-Path $Root 'src\QmpTyper.cs')
if ($LASTEXITCODE -ne 0) { throw "MacVMStudio.exe build failed" }

Write-Host "[2/3] Building MacVMDrop.exe ..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ /utf8output `
  "/win32icon:$icon" `
  "/out:$(Join-Path $Dist 'MacVMDrop.exe')" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
  /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  (Join-Path $Root 'src\MacVMDrop.cs') `
  (Join-Path $Root 'src\ClipBridge.cs')
if ($LASTEXITCODE -ne 0) { throw "MacVMDrop.exe build failed" }

Write-Host "[3/3] Building SetupStub.exe ..." -ForegroundColor Cyan
& $csc /nologo /target:winexe /optimize+ /utf8output `
  "/win32icon:$icon" `
  "/out:$(Join-Path $Dist 'SetupStub.exe')" `
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll `
  /r:System.Management.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll `
  /r:Microsoft.VisualBasic.dll `
  (Join-Path $Root 'installer\SetupWizard.cs')
if ($LASTEXITCODE -ne 0) { throw "SetupStub.exe build failed" }

# Copy runtime helper scripts & guest scripts to dist\
Copy-Item (Join-Path $Root 'scripts\*') $Dist -Force
New-Item -ItemType Directory -Force -Path (Join-Path $Dist 'guest') | Out-Null
Copy-Item (Join-Path $Root 'guest\*') (Join-Path $Dist 'guest') -Force
Copy-Item (Join-Path $Root 'docs\engine-manifest.txt') $Dist -Force

if ($BuildIso) {
  Write-Host "[ISO] Building macvm-tools-clipboard.iso ..." -ForegroundColor Cyan
  & python (Join-Path $Root 'src\build_tools_iso.py')
  if ($LASTEXITCODE -ne 0) { throw "build_tools_iso.py failed (install pycdlib: pip install pycdlib)" }
  $iso = Join-Path $Root 'macvm-tools-clipboard.iso'
  if (Test-Path $iso) { Move-Item $iso (Join-Path $Dist 'macvm-tools-clipboard.iso') -Force }
}

Write-Host "`nBuild succeeded! Output files in: $Dist" -ForegroundColor Green
Get-ChildItem $Dist -File | Select-Object Name, Length | Format-Table -AutoSize
