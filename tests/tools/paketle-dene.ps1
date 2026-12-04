# tools\paketle.ps1 denemesi: sahte exe ile zip paketi; gercek exe'ye ve dist klasorune dokunmaz. Inno Setup derlemesi burada yapilmaz
# (gercek yayinda; .iss icin kuru derleme ayri: bkz. docs\rehber\test-proseduru.md).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\paketle-dene.ps1 [-Betik <bozulmus kopya>]
param([string]$Betik)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
if (-not $Betik) { $Betik = Join-Path $PSScriptRoot '..\..\tools\paketle.ps1' }
$box = Join-Path $PSScriptRoot 'out\paketle'
$kok = Join-Path $box 'kok'
$cikis = Join-Path $box 'dist'

$script:passed = 0
$script:failed = 0
function Test-That($name, $ok, $seen) {
    if ($ok) { $script:passed++ } else { $script:failed++; "HATA  $name -> $seen" }
}
function Reset-Box {
    if (Test-Path $box) { Remove-Item $box -Recurse -Force }
    New-Item -ItemType Directory -Force $kok | Out-Null
    [IO.File]::WriteAllText((Join-Path $kok 'pcCeiling.exe'), 'sahte exe')
    [IO.File]::WriteAllText((Join-Path $kok 'pcCeiling.exe.config'), '<configuration/>')
    [IO.File]::WriteAllText((Join-Path $kok 'LICENSE'), 'MIT sahte')
    [IO.File]::WriteAllText((Join-Path $kok 'baska.txt'), 'pakete girmemeli')
}
function Invoke-Pack([string[]]$more) {
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $Betik, '-Kok', $kok, '-Cikis', $cikis, '-SetupYok')
    $ErrorActionPreference = 'Continue'
    $text = (& powershell.exe @a @more 2>&1 | Out-String)
    return @{ Code = $LASTEXITCODE; Text = $text.Trim() }
}
function Get-Entries($zip) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    try { $n = @($z.Entries | ForEach-Object { $_.FullName }); [Array]::Sort($n, [StringComparer]::Ordinal); return $n } finally { $z.Dispose() }
}
function Read-Entry($zip, $name) {
    $z = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        $r = New-Object IO.StreamReader(($z.GetEntry($name)).Open())
        try { return $r.ReadToEnd() } finally { $r.Dispose() }
    } finally { $z.Dispose() }
}

try {
    Reset-Box
    $r = Invoke-Pack @('-Surum', '0.12.1')
    $zip = Join-Path $cikis 'pcCeiling-0.12.1-portable.zip'
    Test-That 'paket: cikis 0' ($r.Code -eq 0) "$($r.Code) $($r.Text)"
    Test-That 'paket: zip adi dogru' (Test-Path $zip) (@(Get-ChildItem $cikis -ErrorAction SilentlyContinue | ForEach-Object Name) -join ',')
    if (Test-Path $zip) {
        Test-That 'zip: tam dort dosya' ((Get-Entries $zip) -join ',' -ceq 'LICENSE,README.txt,pcCeiling.exe,pcCeiling.exe.config') ((Get-Entries $zip) -join ',')
        Test-That 'zip: exe icerigi aynen' ((Read-Entry $zip 'pcCeiling.exe') -ceq 'sahte exe') (Read-Entry $zip 'pcCeiling.exe')
        $note = Read-Entry $zip 'README.txt'
        Test-That 'README.txt: surum var, iki dilde --reset var' ($note -match '0\.12\.1' -and [regex]::Matches($note, '--reset').Count -eq 2) $note
        Test-That 'README.txt: uc satir' (@($note.Trim() -split "`r?`n").Count -eq 3) $note
    }
    Test-That 'setup yok: dist icinde yalniz zip' (@(Get-ChildItem $cikis).Count -eq 1) (@(Get-ChildItem $cikis | ForEach-Object Name) -join ',')

    $r = Invoke-Pack @('-Surum', '0.12.1')
    Test-That 'ikinci kez: zip yeniden yazilir, cikis 0' ($r.Code -eq 0 -and (Get-Entries $zip).Count -eq 4) "$($r.Code) $($r.Text)"

    # -Kok verilmezse betigin bir ustu (proje koku) kullanilir; cikis yine deneme klasorune gider, gercek dosyalar yalniz okunur
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $Betik, '-Surum', '0.12.1', '-Cikis', (Join-Path $box 'dist2'), '-SetupYok')
    $t = (& powershell.exe @a 2>&1 | Out-String)
    Test-That 'Kok verilmezse proje koku bulunur' ($LASTEXITCODE -eq 0 -and (Test-Path (Join-Path $box 'dist2\pcCeiling-0.12.1-portable.zip'))) "$LASTEXITCODE $t"

    $r = Invoke-Pack @('-Surum', '0.12')
    Test-That 'surum iki parca: reddedilir' ($r.Code -ne 0 -and $r.Text -match 'uc parcali') "$($r.Code) $($r.Text)"

    Reset-Box
    Remove-Item (Join-Path $kok 'pcCeiling.exe')
    $r = Invoke-Pack @('-Surum', '0.12.1')
    Test-That 'exe yok: reddedilir ve zip olusmaz' ($r.Code -ne 0 -and $r.Text -match 'pcCeiling\.exe' -and -not (Test-Path (Join-Path $cikis 'pcCeiling-0.12.1-portable.zip'))) "$($r.Code) $($r.Text)"

    Reset-Box
    Remove-Item (Join-Path $kok 'LICENSE')
    $r = Invoke-Pack @('-Surum', '0.12.1')
    Test-That 'LICENSE yok: reddedilir' ($r.Code -ne 0 -and $r.Text -match 'LICENSE') "$($r.Code) $($r.Text)"
}
catch { $script:failed++; "HATA  deneme yarida kaldi -> $_" }
finally {
    for ($i = 0; $i -lt 10 -and (Test-Path $box); $i++) { try { Remove-Item $box -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Milliseconds 300 } }
}

"paketle denemesi: $($script:passed)/$($script:passed + $script:failed) gecti"
if ($script:failed) { exit 1 }
exit 0
