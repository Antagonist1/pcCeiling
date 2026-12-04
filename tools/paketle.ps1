# Yayin paketleri: dist\pcCeiling-<surum>-portable.zip ve dist\pcCeiling-<surum>-setup.exe (Inno Setup).
# Derleme yapmaz: kokteki pcCeiling.exe'yi paketler. tools\yayinla.ps1 yayin/buyuk/donemden sonra cagirir; GitHub'a gondermez.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\paketle.ps1 -Surum 0.12.1
#   ... -SetupYok   yalniz zip (Inno Setup kurulu degilse ya da deneme icin)
# Test icin: -Kok (exe, config, LICENSE, app.ico'nun klasoru), -Cikis (dist yerine baska klasor).
param(
    [Parameter(Mandatory)][string]$Surum,
    [string]$Kok = '',
    [string]$Cikis = '',
    [switch]$SetupYok
)
$ErrorActionPreference = 'Stop'
# Varsayilan degerler param blogunda degil burada: Mandatory ile birlikte $PSScriptRoot orada bos gelir
if (-not $Kok) { $Kok = Split-Path $PSScriptRoot }
if ($Surum -notmatch '^\d+\.\d+\.\d+$') { throw "Surum uc parcali olmali (0.12.1): $Surum" }
if (-not $Cikis) { $Cikis = Join-Path $Kok 'dist' }
$files = 'pcCeiling.exe', 'pcCeiling.exe.config', 'LICENSE'
foreach ($f in $files) { if (-not (Test-Path -LiteralPath (Join-Path $Kok $f))) { throw "Paketlenecek dosya yok: $f" } }
New-Item -ItemType Directory -Force $Cikis | Out-Null

# 1. portable zip: exe, config, LICENSE ve uc satirlik README.txt (tam dort dosya)
$zip = Join-Path $Cikis "pcCeiling-$Surum-portable.zip"
if (Test-Path $zip) { Remove-Item $zip -Force }
$readme = @(
    "pcCeiling $Surum (portable) - CPU & GPU throttling for Windows laptops",
    "Run pcCeiling.exe. Settings are kept in %APPDATA%\pcCeiling. To remove: run pcCeiling.exe --reset, then delete this folder.",
    "pcCeiling.exe'yi calistir. Ayarlar %APPDATA%\pcCeiling icinde durur. Kaldirmak icin: once pcCeiling.exe --reset, sonra klasoru sil."
) -join "`r`n"
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::Open($zip, 'Create')
try {
    foreach ($f in $files) {
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, (Join-Path $Kok $f), $f, 'Optimal')
    }
    $entry = $archive.CreateEntry('README.txt', 'Optimal')
    $w = New-Object IO.StreamWriter($entry.Open(), (New-Object Text.UTF8Encoding $false))
    try { $w.Write($readme + "`r`n") } finally { $w.Dispose() }
}
finally { $archive.Dispose() }
"zip: $zip"

# 2. kurulum dosyasi (Inno Setup)
if ($SetupYok) { return }
$iscc = @(
    (Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'),
    (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
) | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup (ISCC.exe) kurulu degil. winget install JRSoftware.InnoSetup' }
$iss = Join-Path $Kok 'installer\pcCeiling.iss'
& $iscc "/DAppVer=$Surum" "/DSrc=$Kok" "/O$Cikis" /Qp $iss | Out-Host
if ($LASTEXITCODE) { throw "Inno Setup derlemesi basarisiz (cikis $LASTEXITCODE)" }
$setup = Join-Path $Cikis "pcCeiling-$Surum-setup.exe"
if (-not (Test-Path $setup)) { throw "Kurulum dosyasi olusmadi: $setup" }
"setup: $setup"
