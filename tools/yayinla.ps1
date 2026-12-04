# Sürüm numarası + derleme: numarayı verir, Version.cs'e yazar, pcCeiling.exe'yi derler.
# İş Günlüğü'nün tools\yayinla.ps1 sisteminin bu projeye uyarlaması (ortak sürüm indeksi: ~\.claude\CLAUDE.md "Sürüm numarası").
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\yayinla.ps1         aynı gün: derleme +1, yeni çalışma günü: gün +1
#   ... -Yayin   yayın (0.12.0 -> 0.12.1), yalnızca kullanıcı "yayınla" deyince
#   ... -Buyuk   büyük güncelleme (0.12.x -> 0.13.0), yalnızca kullanıcı isteyince
#   ... -Donem   dönem (0.x -> 1.0.0), yalnızca kullanıcı "1.0 olsun" deyince
#   ... -Dene    hiçbir şeyi değiştirmeden çıkacak numarayı yazar
# Numara dört parça: dönem.büyük.yayın.GünDerleme. Son parça = yayından sonraki çalışma günü x 100 + o günün derleme sırası
# (0.12.1.302 = yayından itibaren 3. gün, 2. derleme; sayım 1'den başlar, yayın günü 1. gündür). Programda üç parça (0.12.1) gösterilir.
# Kapı: kontrol (birim testleri + kasıtlı bozma) geçmezse, program açıksa ya da (yayın/büyük/dönem için) CHANGELOG.md'de
# [Unreleased] altında özet ve madde yazılmamışsa HİÇBİR ŞEY değişmez. Kapılar geçince [Unreleased] sürüme taşınır, tarih basılır.
param([switch]$Yayin, [switch]$Buyuk, [switch]$Donem, [switch]$Dene)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
. (Join-Path $PSScriptRoot 'changelog.ps1')

# 1. Numara: tools\surum.txt son derlemeyi tutar ("0.12.0.0 2026-12-02").
$stateFile = Join-Path $PSScriptRoot 'surum.txt'
$state = [IO.File]::ReadAllText($stateFile).Trim() -split '\s+'
$v = @($state[0].Split('.') | ForEach-Object { [int]$_ })
$day = [math]::Floor($v[3] / 100); $build = $v[3] % 100
$today = (Get-Date).ToString('yyyy-MM-dd')
if ($Donem) { $v[0]++; $v[1] = 0; $v[2] = 0; $day = 1; $build = 0 }
elseif ($Buyuk) { $v[1]++; $v[2] = 0; $day = 1; $build = 0 }
elseif ($Yayin) { $v[2]++; $day = 1; $build = 0 }   # yayın günü 1. gündür (0.12.1.100)
elseif ($state[1] -ne $today) { $day++; $build = 1 }   # ara verilen günler sayılmaz, yalnızca iş yapılan gün
else { $build++ }
if ($build -gt 99) { throw 'Bir günde 99 derlemeden fazlası numaraya sığmaz.' }
$v[3] = $day * 100 + $build
$release = "$($v[0]).$($v[1]).$($v[2])"
$full = "$release.$($v[3])"
"Yeni sürüm: $full (programda $release)"
$release_type = $Yayin -or $Buyuk -or $Donem
$logFile = Join-Path $root 'CHANGELOG.md'
$logFileEn = Join-Path $root 'CHANGELOG.en.md'   # İngilizce arayüzün sürüm notları; Türkçesiyle birlikte hazır olmalı
$logGate = ''
if ($release_type) {
  $enText = $null
  if (Test-Path $logFileEn) { $enText = [IO.File]::ReadAllText($logFileEn, [Text.Encoding]::UTF8) }
  $logGate = Get-UnreleasedGate ([IO.File]::ReadAllText($logFile, [Text.Encoding]::UTF8)) $enText
}
if ($Dene) {
  if ($release_type) { if ($logGate) { "Kapı durdurur: $logGate" } else { 'Kapı geçer: CHANGELOG.md ve CHANGELOG.en.md [Unreleased] hazır (hiçbir dosya değişmedi)' } }
  return
}

# 2. Kapılar (biri başarısızsa hiçbir şey değişmez)
if ($logGate) {
  throw "$logGate; önce onu yaz (numara ve sürüm notu birlikte, iki dilde). Hiçbir şey değişmedi."
}
& (Join-Path $root 'tests\kontrol.bat') | Out-Host
if ($LASTEXITCODE) { throw 'Kontrol (birim testleri / kasıtlı bozma) başarısız, hiçbir şey değişmedi.' }
$exe = Join-Path $root 'pcCeiling.exe'
if (Get-Process pcCeiling -ErrorAction SilentlyContinue) {
  throw 'pcCeiling açık (yönetici olarak çalışıyor, kapatamam). Tepsiden Çıkış yap, sonra yeniden çalıştır; hiçbir şey değişmedi.'
}

# 3. Numarayı Version.cs'e yaz ve derle; derleme başarısızsa eski Version.cs geri konur.
$verFile = Join-Path $root 'Version.cs'
$old = [IO.File]::ReadAllText($verFile)
$new = "// Bu dosyayi tools\yayinla.ps1 yazar; elle duzenlenmez. Numara: donem.buyuk.yayin.GunDerleme`r`n" +
  "[assembly: System.Reflection.AssemblyVersion(`"$full`")]`r`n" +
  "[assembly: System.Reflection.AssemblyFileVersion(`"$full`")]`r`n" +
  "[assembly: System.Reflection.AssemblyInformationalVersion(`"$release`")]`r`n"
[IO.File]::WriteAllText($verFile, $new, (New-Object Text.UTF8Encoding $false))
$oldLog = [IO.File]::ReadAllText($logFile, [Text.Encoding]::UTF8)   # derleme başarısız olursa geri konur
$oldLogEn = if (Test-Path $logFileEn) { [IO.File]::ReadAllText($logFileEn, [Text.Encoding]::UTF8) } else { $null }
if ($release_type) {
  [IO.File]::WriteAllText($logFile, (Move-Unreleased $oldLog $release $today), (New-Object Text.UTF8Encoding $false))
  [IO.File]::WriteAllText($logFileEn, (Move-Unreleased $oldLogEn $release $today), (New-Object Text.UTF8Encoding $false))
}
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$ref = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.5'
if (-not (Test-Path (Join-Path $ref 'mscorlib.dll'))) { $ref = $fw }
$a = @('/nologo', '/noconfig', '/nostdlib+', '/langversion:5', '/codepage:65001', '/target:winexe', '/platform:anycpu')
if (Test-Path (Join-Path $root 'app.ico')) { $a += "/win32icon:$(Join-Path $root 'app.ico')" }
foreach ($n in 'mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Windows.Forms', 'System.Management') { $a += "/r:$(Join-Path $ref "$n.dll")" }
$a += '/resource:CHANGELOG.md,CHANGELOG.md', '/resource:CHANGELOG.en.md,CHANGELOG.en.md'
$a += "/out:$exe"
$a += (Get-ChildItem -Path $root -Filter *.cs | ForEach-Object { $_.FullName })
& (Join-Path $fw 'csc.exe') @a | Out-Host
if ($LASTEXITCODE) {
  [IO.File]::WriteAllText($verFile, $old, (New-Object Text.UTF8Encoding $false))
  [IO.File]::WriteAllText($logFile, $oldLog, (New-Object Text.UTF8Encoding $false))
  if ($null -ne $oldLogEn) { [IO.File]::WriteAllText($logFileEn, $oldLogEn, (New-Object Text.UTF8Encoding $false)) }
  throw 'Derleme başarısız, Version.cs, CHANGELOG.md ve CHANGELOG.en.md eski haline döndü, hiçbir şey değişmedi.'
}
Copy-Item (Join-Path $root 'App.config') "$exe.config" -Force
[IO.File]::WriteAllText($stateFile, "$full $today`r`n", (New-Object Text.UTF8Encoding $false))
"Tamam: pcCeiling.exe $full (dosya sürümü $((Get-Item $exe).VersionInfo.FileVersion), programda $((Get-Item $exe).VersionInfo.ProductVersion))"

# 4. Yayın paketleri (yalnız yayın/büyük/dönem): dist\ altında portable zip ve kurulum dosyası. GitHub'a göndermez (tools\github-yayin.ps1).
# Paket olmazsa numara, sürüm notu ve exe yerinde kalır (geri alınmaz); sorun giderilince tools\paketle.ps1 -Surum tek başına yeniden çalıştırılır.
if ($release_type) {
  try { & (Join-Path $PSScriptRoot 'paketle.ps1') -Surum $release | Out-Host }
  catch { throw "Paketleme başarısız: $($_.Exception.Message)`n$release derlendi ve numara verildi; sorunu giderip şunu çalıştır: tools\paketle.ps1 -Surum $release" }
}
