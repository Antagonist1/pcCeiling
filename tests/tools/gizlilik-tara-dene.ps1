# tools\gizlilik-tara.ps1 denemesi: tests\tools\out altinda sahte git deposu; gercek depoya, gercek yasak listesine dokunmaz.
# Basarida tek satir; hata varsa HATA satirlari, cikis 1.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\gizlilik-tara-dene.ps1 [-Betik <bozulmus kopya>]
param([string]$Betik)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
if (-not $Betik) { $Betik = Join-Path $PSScriptRoot '..\..\tools\gizlilik-tara.ps1' }
$box = Join-Path $PSScriptRoot 'out\gizlilik-tara'
$kok = Join-Path $box 'depo'
$liste = Join-Path $box 'yasak.txt'
$word = 'zzgizlisozcuk'   # sahte yasak sozcuk

$script:passed = 0
$script:failed = 0
function Test-That($name, $ok, $seen) {
    if ($ok) { $script:passed++ } else { $script:failed++; "HATA  $name -> $seen" }
}
# Antivirus / dizinleyici yeni git klasorunu kisa sure tutabilir: birkac kez denenir
function Remove-Box {
    for ($i = 0; $i -lt 10 -and (Test-Path $box); $i++) {
        try { Remove-Item $box -Recurse -Force -ErrorAction Stop } catch { Start-Sleep -Milliseconds 500 }
    }
    if (Test-Path $box) { throw "deneme klasoru silinemedi: $box" }
}
function New-Repo {
    Remove-Box
    New-Item -ItemType Directory -Force (Join-Path $kok 'src') | Out-Null
    & git -C $kok init -q -b main 2>$null | Out-Null
    [IO.File]::WriteAllText($liste, "# aciklama satiri`r`n$word`r`n", (New-Object Text.UTF8Encoding $false))
    Add-File 'src\temiz.txt' "merhaba dunya`r`nhello@users.noreply.github.com`r`n"
}
function Add-File($rel, $text) {
    $p = Join-Path $kok $rel
    New-Item -ItemType Directory -Force (Split-Path $p) | Out-Null
    [IO.File]::WriteAllText($p, $text, (New-Object Text.UTF8Encoding $false))
}
function Invoke-Scan([string]$list = $liste) {
    $a = @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', $Betik, '-Kok', $kok, '-Liste', $list)
    $ErrorActionPreference = 'Continue'
    $text = (& powershell.exe @a | Out-String)
    return @{ Code = $LASTEXITCODE; Text = $text.Trim() }
}

try {
    New-Repo
    $r = Invoke-Scan
    Test-That 'temiz depo: cikis 0' ($r.Code -eq 0) "$($r.Code) $($r.Text)"
    Test-That 'temiz depo: tek satir, dosya sayisi' ($r.Text -match '1 dosya') $r.Text

    New-Repo
    Add-File 'src\kod.cs' "satir bir`r`nsatir iki $word burada`r`n"
    $r = Invoke-Scan
    Test-That 'yasak sozcuk: cikis 1' ($r.Code -eq 1) "$($r.Code) $($r.Text)"
    Test-That 'yasak sozcuk: dosya ve satir yazilir' ($r.Text -match 'kod\.cs:2:') $r.Text
    Test-That 'yasak sozcuk: sozcuk kendisi yazilmaz' (-not $r.Text.Contains($word)) $r.Text

    New-Repo
    Add-File 'src\kod.cs' "buyuk harfle $($word.ToUpperInvariant())`r`n"
    $r = Invoke-Scan
    Test-That 'yasak sozcuk: buyuk kucuk harf ayirmaz' ($r.Code -eq 1) "$($r.Code) $($r.Text)"

    New-Repo
    Add-File ("src\$word.txt") "icerik temiz`r`n"
    $r = Invoke-Scan
    Test-That 'yasak sozcuk dosya adinda: cikis 1' ($r.Code -eq 1 -and $r.Text -match 'dosya adinda') "$($r.Code) $($r.Text)"

    New-Repo
    Add-File '.gitignore' "gizli/`r`n"
    Add-File 'gizli\not.txt' "burada $word var`r`n"
    $r = Invoke-Scan
    Test-That '.gitignore icindeki dosya taranmaz' ($r.Code -eq 0) "$($r.Code) $($r.Text)"

    New-Repo
    $r = Invoke-Scan (Join-Path $box 'yok.txt')
    Test-That 'liste yok: cikis 1 ve nedeni' ($r.Code -eq 1 -and $r.Text -match 'listesi yok') "$($r.Code) $($r.Text)"

    New-Repo
    [IO.File]::WriteAllText($liste, "# yalniz aciklama`r`n", (New-Object Text.UTF8Encoding $false))
    $r = Invoke-Scan
    Test-That 'liste bos: cikis 1' ($r.Code -eq 1 -and $r.Text -match 'bos') "$($r.Code) $($r.Text)"

    New-Repo
    Add-File 'a.txt' ('yol: C:' + '\Users\biri\Desktop' + "`r`n")
    $r = Invoke-Scan
    Test-That 'yerel kullanici yolu: cikis 1' ($r.Code -eq 1 -and $r.Text -match 'a\.txt:1: yerel kullanici yolu') "$($r.Code) $($r.Text)"

    New-Repo
    Add-File 'a.txt' ('mail: kisi' + '@ornek.com' + "`r`n")
    $r = Invoke-Scan
    Test-That 'e-posta: cikis 1' ($r.Code -eq 1 -and $r.Text -match 'a\.txt:1: e-posta') "$($r.Code) $($r.Text)"

    New-Repo
    Add-File 'a.txt' ('12345+Biri' + '@users.noreply.github.com' + "`r`n")
    $r = Invoke-Scan
    Test-That 'noreply e-postasi serbest' ($r.Code -eq 0) "$($r.Code) $($r.Text)"

    New-Repo
    Add-File 'a.txt' ('token = gh' + 'p_abcdefghijklmnopqrstuvwxyz0123' + "`r`n")
    $r = Invoke-Scan
    Test-That 'GitHub anahtari: cikis 1' ($r.Code -eq 1 -and $r.Text -match 'GitHub anahtari') "$($r.Code) $($r.Text)"

    New-Repo
    Add-File 'a.txt' ('github' + '_pat_ABCDEFGHIJKLMNOP_qrstuv' + "`r`n")
    $r = Invoke-Scan
    Test-That 'ince GitHub anahtari: cikis 1' ($r.Code -eq 1) "$($r.Code) $($r.Text)"

    New-Repo
    Add-File 'a.txt' ('-----BEGIN' + ' RSA PRIVATE' + " KEY-----`r`n")
    $r = Invoke-Scan
    Test-That 'ozel anahtar: cikis 1' ($r.Code -eq 1 -and $r.Text -match 'ozel anahtar') "$($r.Code) $($r.Text)"

    New-Repo
    [IO.File]::WriteAllBytes((Join-Path $kok 'simge.bin'), [byte[]](0, 1, 2, 0) + [Text.Encoding]::UTF8.GetBytes($word))
    $r = Invoke-Scan
    Test-That 'ikili dosya atlanir' ($r.Code -eq 0) "$($r.Code) $($r.Text)"

    New-Repo
    $env:GIT_CEILING_DIRECTORIES = $box   # ustteki (proje) deposu bulunmasin
    try { $r = & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $Betik -Kok $box -Liste $liste | Out-String; $code = $LASTEXITCODE }
    finally { Remove-Item Env:GIT_CEILING_DIRECTORIES }
    Test-That 'git deposu degilse gecmez' ($code -eq 1) "$code $r"
}
catch { $script:failed++; "HATA  deneme yarida kaldi -> $_" }
finally { Remove-Box }

"gizlilik-tara denemesi: $($script:passed)/$($script:passed + $script:failed) geçti"
if ($script:failed) { exit 1 }
exit 0
