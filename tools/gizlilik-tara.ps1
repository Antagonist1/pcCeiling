# GitHub'a cikmadan once depoya girecek her dosyayi tarar: yasak sozcukler, yerel kullanici yolu, e-posta, anahtar bicimleri.
# Bulursa dosya:satir ve turunu yazar (bulunan metni YAZMAZ, kayda gercek ad gecmesin); cikis kodu 1. Temizse tek satir, cikis 0.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\gizlilik-tara.ps1 [-Kok <depo klasoru>] [-Liste <yasak sozcuk dosyasi>]
# Yasak sozcuk listesi (tools\yasak.txt) depoya girmeyen yerel dosyadir; her satir bir sozcuk, # ile baslayan satir aciklamadir.
# Liste yoksa tarama GECMEZ: bos listeyle "temiz" demek yaniltir.
param(
    [string]$Kok = (Split-Path $PSScriptRoot),
    [string]$Liste = ''
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
if (-not $Liste) { $Liste = Join-Path $Kok 'tools\yasak.txt' }

function Stop-Scan($why) { "GIZLILIK TARAMASI GECMEDI: $why"; exit 1 }

if (-not (Test-Path -LiteralPath $Liste)) { Stop-Scan "yasak sozcuk listesi yok ($Liste); once doldurulmali" }
$words = @(Get-Content -LiteralPath $Liste -Encoding UTF8 | ForEach-Object { $_.Trim() } | Where-Object { $_ -and -not $_.StartsWith('#') })
if ($words.Count -eq 0) { Stop-Scan 'yasak sozcuk listesi bos' }

# Sabit kaliplar. Betigin kendi kaynagi da taranir; bu yuzden kalip metinleri parcali yazilir.
$patterns = @(
    @{ Ad = 'yerel kullanici yolu'; Re = '[A-Za-z]:\\Users\\[A-Za-z0-9._ -]+' },
    @{ Ad = 'e-posta';              Re = '[A-Za-z0-9._%+-]+@[A-Za-z0-9-]+(\.[A-Za-z0-9-]+)*\.[A-Za-z]{2,}'; Haric = '@users\.noreply\.github\.com$' },
    @{ Ad = 'GitHub anahtari';      Re = ('gh' + 'p_[A-Za-z0-9]{10,}') },
    @{ Ad = 'GitHub anahtari';      Re = ('github' + '_pat_[A-Za-z0-9_]{10,}') },
    @{ Ad = 'ozel anahtar';         Re = ('BEGIN' + ' [A-Z ]*PRIVATE' + ' KEY') }
)

$git = (Get-Command git -ErrorAction Stop).Source
Push-Location $Kok
try {
    $raw = & $git -c core.quotepath=false ls-files -co --exclude-standard -z
    if ($LASTEXITCODE -ne 0) { Stop-Scan "git dosya listesi alinamadi ($Kok bir git deposu degil mi)" }
    $files = @(([string]($raw -join '')) -split "`0" | Where-Object { $_ })
}
finally { Pop-Location }
if ($files.Count -eq 0) { Stop-Scan 'taranacak dosya yok' }

$found = New-Object Collections.Generic.List[string]
$index = 0
foreach ($rel in $files) {
    $index++
    # Dosya adinda yasak sozcuk
    for ($w = 0; $w -lt $words.Count; $w++) {
        if ($rel.IndexOf($words[$w], [StringComparison]::OrdinalIgnoreCase) -ge 0) { $found.Add("${rel}: dosya adinda yasak sozcuk #$($w + 1)") }
    }
    $path = Join-Path $Kok $rel
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { continue }
    $bytes = [IO.File]::ReadAllBytes($path)
    $head = [Math]::Min($bytes.Length, 8000)
    $binary = $false
    for ($i = 0; $i -lt $head; $i++) { if ($bytes[$i] -eq 0) { $binary = $true; break } }
    if ($binary) { continue }   # ikili dosya (simge, resim): metin taramasi anlamsiz; resimlere gozle bakilir
    $lines = [Text.Encoding]::UTF8.GetString($bytes) -split "`r?`n"
    for ($n = 0; $n -lt $lines.Count; $n++) {
        $line = $lines[$n]
        for ($w = 0; $w -lt $words.Count; $w++) {
            if ($line.IndexOf($words[$w], [StringComparison]::OrdinalIgnoreCase) -ge 0) { $found.Add("${rel}:$($n + 1): yasak sozcuk #$($w + 1)") }
        }
        foreach ($p in $patterns) {
            foreach ($m in [regex]::Matches($line, $p.Re)) {
                if ($p.Haric -and $m.Value -match $p.Haric) { continue }
                $found.Add("${rel}:$($n + 1): $($p.Ad)")
                break
            }
        }
    }
}

if ($found.Count -gt 0) {
    $found
    "GIZLILIK TARAMASI GECMEDI: $($found.Count) bulgu, $($files.Count) dosya"
    exit 1
}
"gizlilik taramasi temiz: $($files.Count) dosya"
exit 0
