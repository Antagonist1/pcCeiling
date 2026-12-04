# hizli.bat'in govdesi: birim testleri -> UiDrive derlemesi ve surus. Katman basina tek satir ve sure.
# Biri basarisizsa yalniz hatali satirlar yazilir, cikis 1.
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$tests = Split-Path $PSScriptRoot
$out = Join-Path $PSScriptRoot 'out'
New-Item -ItemType Directory -Force $out | Out-Null

# 1 · birim testleri
$sw = [Diagnostics.Stopwatch]::StartNew()
$unit = @(& cmd.exe /c "`"$tests\run-tests.bat`"")
if ($LASTEXITCODE -ne 0) {
    $unit | Where-Object { $_ -cmatch 'HATA|BASARISIZ|error' }
    'HIZLI BASARISIZ: birim testleri'
    exit 1
}
"1 birim: $($unit | Where-Object { $_ -cmatch 'TUMU GECTI' }) · $([int]$sw.Elapsed.TotalSeconds) sn"

# 3 · UiDrive derlemesi ve surus. Derleme komutu tek yerde: build-uidrive.sh (Git Bash ile)
$bash = Join-Path $env:ProgramFiles 'Git\bin\bash.exe'
if (-not (Test-Path $bash)) { "HIZLI BASARISIZ: Git Bash yok ($bash)"; exit 1 }
$sw.Restart()
$built = @(& $bash (Join-Path $PSScriptRoot 'build-uidrive.sh') $out)
if ($LASTEXITCODE -ne 0) {
    $built
    'HIZLI BASARISIZ: UiDrive derlemesi'
    exit 1
}
"3 UiDrive derleme: tamam · $([int]$sw.Elapsed.TotalSeconds) sn"
& (Join-Path $PSScriptRoot 'drive.ps1') -sp $out
if ($LASTEXITCODE -ne 0) { 'HIZLI BASARISIZ: UiDrive'; exit 1 }
& (Join-Path $PSScriptRoot 'drive.ps1') -sp $out -en
if ($LASTEXITCODE -ne 0) { 'HIZLI BASARISIZ: UiDrive en'; exit 1 }
'HIZLI TAMAM'
exit 0
