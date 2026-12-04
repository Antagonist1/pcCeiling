# tools\gizlilik-tara.ps1 ve tools\paketle.ps1'i kasitli bozar; her bozmada ilgili deneme betigi kirmizi (cikis 1) olmali.
# Kullanim: python tests\tools\betik-boz.py   (hedef basina tek satir ozet, yakalanmayan varsa cikis 1)
import os, subprocess, sys

here = os.path.dirname(os.path.abspath(__file__))
kok = os.path.dirname(os.path.dirname(here))
out = os.path.join(here, 'out')
os.makedirs(out, exist_ok=True)

# (eski metin, yeni metin, kirmizi olmasi beklenen deneme maddesi); eski metin dosyada TEK kez gecmeli
GIZLILIK = [
 ("if (-not (Test-Path -LiteralPath $Liste))", "if ($false)", 'liste yok'),
 ("if ($words.Count -eq 0)", "if ($false)", 'liste bos'),
 ("$line.IndexOf($words[$w], [StringComparison]::OrdinalIgnoreCase)", "$line.IndexOf($words[$w], [StringComparison]::Ordinal)", 'buyuk kucuk harf'),
 ("if ($p.Haric -and", "if ($false -and", 'noreply serbest'),
 ("ls-files -co --exclude-standard -z", "ls-files -co -z", '.gitignore dosyasi taranmaz'),
 ("if ($binary) { continue }", "if ($false) { continue }", 'ikili dosya atlanir'),
 ("if ($rel.IndexOf($words[$w], [StringComparison]::OrdinalIgnoreCase) -ge 0)", "if ($false)", 'dosya adinda'),
 ('"${rel}:$($n + 1): yasak sozcuk #$($w + 1)"', '"${rel}:$($n + 1): yasak sozcuk $($words[$w])"', 'sozcuk kendisi yazilmaz'),
 ("Re = '[A-Za-z0-9._%+-]+@", "Re = 'ZZZ[A-Za-z0-9._%+-]+@", 'e-posta'),
 ("Re = '[A-Za-z]:", "Re = 'ZZ[A-Za-z]:", 'yerel kullanici yolu'),
 ("('gh' + 'p_", "('gh' + 'q_", 'GitHub anahtari'),
 ("('github' + '_pat_", "('github' + '_pet_", 'ince GitHub anahtari'),
 ("('BEGIN' + ", "('BEGINN' + ", 'ozel anahtar'),
 ("exit 1\n}\n\"gizlilik taramasi temiz", "exit 0\n}\n\"gizlilik taramasi temiz", 'yasak sozcuk'),
]
PAKETLE = [
 ("if ($Surum -notmatch '^\\d+\\.\\d+\\.\\d+$')", "if ($false)", 'surum iki parca'),
 ("if (-not (Test-Path -LiteralPath (Join-Path $Kok $f)))", "if ($false)", 'exe yok'),
 ("$files = 'pcCeiling.exe', 'pcCeiling.exe.config', 'LICENSE'", "$files = 'pcCeiling.exe', 'pcCeiling.exe.config'", 'tam dort dosya'),
 ('"pcCeiling-$Surum-portable.zip"', '"pcCeiling-$Surum-port.zip"', 'zip adi dogru'),
 ("To remove: run pcCeiling.exe --reset, then", "To remove: run pcCeiling.exe, then", 'iki dilde --reset'),
 ("if ($SetupYok) { return }", "", 'setup yok'),
 ("if (-not $Kok) { $Kok = Split-Path $PSScriptRoot }", "", 'Kok verilmezse'),
 ("$archive.CreateEntry('README.txt', 'Optimal')", "$archive.CreateEntry('OKU.txt', 'Optimal')", 'tam dort dosya'),
]
CHANGELOG = [
 ("if ($null -eq $enText) { return 'CHANGELOG.en.md yok' }", "", 'Ingilizce dosya yoksa'),
 ("$why = Test-Unreleased $enText", "$why = ''", 'Ingilizcesi maddesizse'),
 ("$why = Test-Unreleased $trText", "$why = ''", 'Turkcesi maddesizse'),
 ("if ($line -match '^- \\S') { $items++; continue }", "", 'maddesiz'),
 ('$lines.Insert($i + 2, "## [$version] - $date")', '', 'tasima'),
]
HEDEFLER = [
 ('changelog', os.path.join(kok, 'tools', 'changelog.ps1'), os.path.join(here, 'changelog-dene.ps1'), CHANGELOG),
 ('gizlilik-tara', os.path.join(kok, 'tools', 'gizlilik-tara.ps1'), os.path.join(here, 'gizlilik-tara-dene.ps1'), GIZLILIK),
 ('paketle', os.path.join(kok, 'tools', 'paketle.ps1'), os.path.join(here, 'paketle-dene.ps1'), PAKETLE),
]

toplam_bad = 0
for ad, betik, dene, M in HEDEFLER:
    bozuk = os.path.join(out, ad + '-bozuk.ps1')
    src = open(betik, 'rb').read().decode('utf-8-sig').replace('\r\n', '\n')
    bad = 0
    for old, new, beklenen in M:
        if src.count(old) != 1:
            print('ESLESME', ad, src.count(old), old)
            bad += 1
            continue
        open(bozuk, 'wb').write(src.replace(old, new).encode('utf-8-sig'))   # BOM: Turkce harfli betik PowerShell 5.1'de dogru okunsun
        r = subprocess.run(['powershell', '-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', dene, '-Betik', bozuk],
                           capture_output=True, text=True, encoding='utf-8', errors='replace')
        if r.returncode == 0:
            print('YAKALANMADI', ad, beklenen, '<-', old)
            bad += 1
    if os.path.exists(bozuk):
        os.remove(bozuk)
    print('%s bozma: %d bozma, yakalanmayan %d' % (ad, len(M), bad))
    toplam_bad += bad
sys.exit(1 if toplam_bad else 0)
