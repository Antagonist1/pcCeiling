# CHANGELOG.md [Unreleased] bölümü için işlevler: yayın kapısı ve sürüme taşıma.
# Yalnız tanım içerir (dot-source edilir): tools\yayinla.ps1 ve tests\tools\changelog-dene.ps1 kullanır.

# Boşsa sorun yok; değilse neden: "madde yok", "özet yok" ya da "[Unreleased] bölümü yok".
function Test-Unreleased([string]$text) {
    $found = $false; $inSection = $false; $inGroups = $false; $items = 0; $summary = 0
    foreach ($line in ($text -split "`r?`n")) {
        if ($line -match '^##\s+\[Unreleased\]\s*$') { $found = $true; $inSection = $true; continue }
        if (-not $inSection) { continue }
        if ($line -match '^##\s') { break }
        if ($line -match '^###') { $inGroups = $true; continue }
        if ($line -match '^- \S') { $items++; continue }
        if (-not $inGroups -and $line.Trim().Length -gt 0) { $summary++ }
    }
    if (-not $found) { return '[Unreleased] bölümü yok' }
    if ($items -eq 0) { return 'madde yok' }
    if ($summary -eq 0) { return 'özet yok' }
    return ''
}

# İki dosya birlikte (Türkçe ve İngilizce): ikisi de hazırsa '', değilse hangi dosyada ne eksik ("CHANGELOG.en.md [Unreleased] altında madde yok").
# $enText $null ise İngilizce dosya yok demektir.
function Get-UnreleasedGate([string]$trText, $enText) {
    $why = Test-Unreleased $trText
    if ($why) { return "CHANGELOG.md [Unreleased] altında $why" }
    if ($null -eq $enText) { return 'CHANGELOG.en.md yok' }
    $why = Test-Unreleased $enText
    if ($why) { return "CHANGELOG.en.md [Unreleased] altında $why" }
    return ''
}

# [Unreleased] boş olarak yerinde kalır; altına "## [sürüm] - tarih" başlığı gelir, eski özet ve gruplar onun altına geçer.
# Satır sonu (CRLF ya da LF) korunur; öbür sürümlere dokunulmaz.
function Move-Unreleased([string]$text, [string]$version, [string]$date) {
    $eol = if ($text.Contains("`r`n")) { "`r`n" } else { "`n" }
    $lines = New-Object 'System.Collections.Generic.List[string]'
    $lines.AddRange([string[]]($text -split "`r?`n"))
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^##\s+\[Unreleased\]\s*$') {
            $lines.Insert($i + 1, '')
            $lines.Insert($i + 2, "## [$version] - $date")
            return ($lines -join $eol)
        }
    }
    throw 'CHANGELOG.md içinde [Unreleased] bölümü yok.'
}
