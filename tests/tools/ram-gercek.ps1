# Gercek WinMemory yoklamasi (RamGuard.cs): kendi baslattigi cocuk bir sureci bosaltir, baska surece dokunmaz.
# Kullanim: powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\ram-gercek.ps1
$ErrorActionPreference = 'Stop'
$kok = Split-Path (Split-Path $PSScriptRoot)
$out = Join-Path $PSScriptRoot 'out'
if (-not (Test-Path $out)) { New-Item -ItemType Directory $out | Out-Null }
$exe = Join-Path $out 'ram-gercek.exe'
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
& "$fw\csc.exe" /nologo /noconfig /nostdlib+ /langversion:5 /target:exe "/out:$exe" "/r:$fw\mscorlib.dll" "/r:$fw\System.dll" "/r:$fw\System.Core.dll" (Join-Path $kok 'RamGuard.cs') (Join-Path $PSScriptRoot 'RamReal.cs')
if ($LASTEXITCODE -ne 0) { Write-Host 'DERLEME BASARISIZ'; exit 1 }
& $exe
exit $LASTEXITCODE
