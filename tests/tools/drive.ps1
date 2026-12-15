param($sp, [switch]$goruntu, [switch]$en)
# Ekrana yalniz HATA satirlari ve tek ozet satiri basilir; tam cikti <sp>\shots\drive.txt'te kalir.
# -en: Ingilizce arayuz turu (UiDrive -en); cikti <sp>\shots-en\ altinda, ozet satirinda 'en' yazar.
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$ini = Join-Path $env:APPDATA 'pcCeiling\settings.ini'
if (-not (Test-Path $ini)) { "HATA  ayar dosyasi yok: $ini (once tools\ad-tasi.ps1)"; exit 1 }
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$oldRun = (Get-ItemProperty $run).pcCeiling
$bak = Join-Path $sp 'settings.ini.yedek'
$shots = Join-Path $sp ($(if ($en) { 'shots-en' } else { 'shots' }))
$log = Join-Path $shots 'drive.txt'
Copy-Item $ini $bak -Force
New-Item -ItemType Directory -Force $shots | Out-Null
$timedOut = $false
$crash = ''
$sw = [Diagnostics.Stopwatch]::StartNew()
try {
    # Deneme bilinen bir baslangic durumundan baslar (ekran karti siniri yok); asil dosya sonda geri yazilir
    $lines = @(Get-Content $bak -Encoding UTF8 | Where-Object { $_ -notmatch '^(LastProfile|GpuMode|GpuWatt|GpuMhz|LastPageWide|LastPageTall|CpuWhen|CpuSplit|BaseDeleted|HeatGuard|HeatCpu|HeatGpu|HeatProfile|Refresh|UpdateCheck|UpdateLast|RamGuard|RamStartMb|RamTargetMb|RamExclude)=|^Profile=(Agresif|Deneme|Ikili)\|' })
    $lines += 'LastProfile=Agresif', 'GpuMode=0', 'GpuWatt=0', 'GpuMhz=0', 'LastPageWide=0', 'LastPageTall=1', 'UpdateCheck=0', 'Profile=Agresif|0|2|100|0|2|100|0|0'
    [IO.File]::WriteAllLines($ini, [string[]]$lines)
    Remove-Item $log -ErrorAction SilentlyContinue
    $a = @('"' + $shots + '"')
    if ($en) { $a += '-en' }
    if ($goruntu) { $a += '-goruntu' }
    $p = Start-Process (Join-Path $sp 'uidrive.exe') -ArgumentList $a -PassThru
    if (-not $p.WaitForExit(240000)) { $p.Kill(); $timedOut = $true }
}
catch { $crash = "$_" }
finally {
    Copy-Item $bak $ini -Force
    if ($oldRun) { Set-ItemProperty $run -Name pcCeiling -Value $oldRun }
}
$same = (Get-FileHash $ini).Hash -eq (Get-FileHash $bak).Hash

$out = @()
if (Test-Path $log) { $out = @(Get-Content $log -Encoding UTF8) }
$passed = @($out | Where-Object { $_ -cmatch '^ok ' }).Count
$failed = @($out | Where-Object { $_ -cmatch '^HATA ' }).Count
# HATA satiri ve (istisnada) altindaki birkac devam satiri
$left = 0
foreach ($line in $out) {
    if ($line -cmatch '^HATA ') { $line; $left = 6 }
    elseif ($line -cmatch '^(ok |TUMU|BASARISIZ)') { $left = 0 }
    elseif ($left -gt 0) { $line; $left-- }
}
if ($crash) { "HATA  deneme calismadi: $crash" }
if ($timedOut) { "HATA  zaman asimi; son satir: $($out | Select-Object -Last 1)" }
$done = $out.Count -gt 0 -and $out[-1] -ceq 'TUMU GECTI'
if (-not $done -and -not $failed -and -not $timedOut -and -not $crash) { "HATA  deneme yarida kaldi; son satir: $($out | Select-Object -Last 1)" }
$enTag = ''
if ($en) { $enTag = ' en' }
$iniText = 'ayar dosyası aynı'
if (-not $same) { $iniText = 'AYAR DOSYASI FARKLI, yedek: ' + $bak }
"UiDrive${enTag}: $passed/$($passed + $failed) geçti · $([int]$sw.Elapsed.TotalSeconds) sn · $iniText"
if ($done -and $same -and -not $timedOut -and -not $crash) { exit 0 }
exit 1
