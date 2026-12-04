# tools\changelog.ps1 denemesi: sahte metinlerle; gerçek CHANGELOG.md'ye yazmaz.
# Başarıda tek satır "N/N"; hata varsa HATA satırları, çıkış 1.
#   powershell -NoProfile -ExecutionPolicy Bypass -File tests\tools\changelog-dene.ps1 [-Betik <bozulmuş kopya>]
param([string]$Betik)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.Encoding]::UTF8
if (-not $Betik) { $Betik = Join-Path $PSScriptRoot '..\..\tools\changelog.ps1' }
. $Betik

$script:passed = 0
$script:failed = 0
function Test-That($name, $ok, $seen) {
    if ($ok) { $script:passed++ } else { $script:failed++; "HATA  $name -> $seen" }
}

$nl = "`r`n"
$old = "## [0.2.0] - 2026-12-01${nl}Eski özet${nl}### Added${nl}- eski: madde${nl}"
$head = "# Changelog${nl}${nl}Giriş yazısı.${nl}${nl}"
$empty = "$head## [Unreleased]${nl}${nl}$old"
$noSummary = "$head## [Unreleased]${nl}### Added${nl}- yeni: madde${nl}${nl}$old"
$full = "$head## [Unreleased]${nl}Kısa özet.${nl}### Added${nl}- yeni: madde${nl}### Fixed${nl}- düzelen: madde${nl}${nl}$old"

Test-That 'maddesiz [Unreleased] "madde yok" der' ((Test-Unreleased $empty) -eq 'madde yok') (Test-Unreleased $empty)
Test-That 'özetsiz [Unreleased] "özet yok" der' ((Test-Unreleased $noSummary) -eq 'özet yok') (Test-Unreleased $noSummary)
Test-That 'dolu [Unreleased] için sorun yok' ((Test-Unreleased $full) -eq '') (Test-Unreleased $full)
Test-That 'önceki sürümün maddesi [Unreleased]''i doldurmuş sayılmaz' ((Test-Unreleased "## [Unreleased]${nl}${nl}$old") -eq 'madde yok') (Test-Unreleased "## [Unreleased]${nl}${nl}$old")
Test-That '[Unreleased] hiç yoksa söyler' ((Test-Unreleased $old) -like '*bölümü yok*') (Test-Unreleased $old)

$moved = Move-Unreleased $full '0.12.1' '2026-12-05'
$expectTop = "$head## [Unreleased]${nl}${nl}## [0.12.1] - 2026-12-05${nl}Kısa özet.${nl}### Added${nl}- yeni: madde${nl}### Fixed${nl}- düzelen: madde${nl}${nl}$old"
Test-That 'taşıma: [Unreleased] boş kalır, altında sürüm başlığı ve tarih, özet ve gruplar onun altında' ($moved -ceq $expectTop) $moved
Test-That 'taşıma: öbür sürümler aynen kalır' ($moved.EndsWith($old)) ''
Test-That 'taşıma: CRLF korunur (tek başına LF yok)' ($moved -notmatch "(?<!`r)`n") 'tek LF var'
$lf = Move-Unreleased ($full -replace "`r`n", "`n") '0.12.1' '2026-12-05'
Test-That 'taşıma: LF dosyada LF kalır' (($lf -notmatch "`r") -and $lf.Contains("## [0.12.1] - 2026-12-05`nKısa özet.")) $lf
Test-That 'taşımadan sonra [Unreleased] yeniden boş sayılır' ((Test-Unreleased $moved) -eq 'madde yok') (Test-Unreleased $moved)
$threw = $false
try { Move-Unreleased $old '0.12.1' '2026-12-05' | Out-Null } catch { $threw = $true }
Test-That 'taşıma: [Unreleased] yoksa hata verir' $threw 'hata yok'

# İki dosya (Türkçe + İngilizce): kapı ikisine de bakar, eksik olan dosyayı söyler; taşıma ikisine de uygulanır
$enFull = "$head## [Unreleased]${nl}Short summary.${nl}### Added${nl}- new: item${nl}${nl}$old"
Test-That 'iki dosya hazırsa kapı geçer' ((Get-UnreleasedGate $full $enFull) -eq '') (Get-UnreleasedGate $full $enFull)
Test-That 'İngilizcesi maddesizse kapı durur ve İngilizce dosyayı söyler' ((Get-UnreleasedGate $full $empty) -eq 'CHANGELOG.en.md [Unreleased] altında madde yok') (Get-UnreleasedGate $full $empty)
Test-That 'Türkçesi maddesizse kapı durur ve Türkçe dosyayı söyler' ((Get-UnreleasedGate $empty $enFull) -eq 'CHANGELOG.md [Unreleased] altında madde yok') (Get-UnreleasedGate $empty $enFull)
Test-That 'İngilizce dosya yoksa kapı durur' ((Get-UnreleasedGate $full $null) -eq 'CHANGELOG.en.md yok') (Get-UnreleasedGate $full $null)
$movedEn = Move-Unreleased $enFull '0.12.1' '2026-12-05'
Test-That 'taşıma: İngilizce dosya da aynı sürüm ve tarihle taşınır' ($movedEn.Contains("## [0.12.1] - 2026-12-05${nl}Short summary.${nl}### Added${nl}- new: item")) $movedEn

$total = $script:passed + $script:failed
if ($script:failed) { "CHANGELOG DENEMESI KIRMIZI: $($script:passed)/$total"; exit 1 }
"changelog denemesi: $($script:passed)/$total"
