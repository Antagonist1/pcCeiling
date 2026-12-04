param($sp)
# README goruntuleri (Ingilizce arayuz): .github\img\speed-limit.png (acik, genis, demo) ve system-monitor.png (koyu, yalniz Islemci + Ekran karti kirpimi).
# Kullanim: powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\readme-goruntu.ps1 -sp tests\tools\out
# Yerel IP ve islem adlari kirpimin disinda kalir; kirpim 748x466. Ayar dosyasi shots.ps1 tarafindan geri yazilir.
$root = Split-Path (Split-Path $PSScriptRoot)
$sp = (Resolve-Path $sp).Path
$bash = Join-Path $env:ProgramFiles 'Git\bin\bash.exe'
& $bash (Join-Path $PSScriptRoot 'build-harness2.sh') $sp | Out-Null
if ($LASTEXITCODE -ne 0) { 'HATA  harness2 derlenemedi'; exit 1 }
$shots = Join-Path $PSScriptRoot 'shots.ps1'
foreach ($only in @('l-limit-wide.png', 'd-monitor-wide.png')) {
    $out = Join-Path $sp ('shots\' + $only.Replace('.png', '-en.png'))
    Remove-Item $out -ErrorAction SilentlyContinue   # eski goruntu yeni sanilmasin
    for ($try = 0; $try -lt 2 -and -not (Test-Path $out); $try++) { & $shots -sp $sp -only $only -extra en | Where-Object { $_ -match 'zaman|HATA|ayar dosyasi' } }
    if (-not (Test-Path $out)) { "HATA  goruntu alinamadi: $only"; exit 1 }
}
$img = Join-Path $root '.github\img'
Copy-Item (Join-Path $sp 'shots\l-limit-wide-en.png') (Join-Path $img 'speed-limit.png') -Force
Add-Type -AssemblyName System.Drawing
$src = New-Object System.Drawing.Bitmap (Join-Path $sp 'shots\d-monitor-wide-en.png')
$crop = $src.Clone((New-Object System.Drawing.Rectangle 8, 166, 748, 466), $src.PixelFormat)
$crop.Save((Join-Path $img 'system-monitor.png'), [System.Drawing.Imaging.ImageFormat]::Png)
$crop.Dispose(); $src.Dispose()
'README goruntuleri yazildi: speed-limit.png, system-monitor.png'
