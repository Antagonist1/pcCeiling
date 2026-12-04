param($sp, $only, [string[]]$extra)   # extra: ek senaryo (ornek: edited); dosya adina eklenir
# Ekran goruntuleri; kullanicinin ayar dosyasi ve baslangic kaydi onceki haline dondurulur.
if ($extra) { $extra = @($extra | ForEach-Object { $_ -split ',' }) }   # -File ile "a,b" tek metin gelir
$ini = Join-Path $env:APPDATA 'pcCeiling\settings.ini'
if (-not (Test-Path $ini)) { "HATA  ayar dosyasi yok: $ini (once tools\ad-tasi.ps1)"; exit 1 }
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$oldRun = (Get-ItemProperty $run).pcCeiling
Copy-Item $ini (Join-Path $sp 'settings.ini.yedek') -Force
New-Item -ItemType Directory -Force (Join-Path $sp 'shots') | Out-Null
try {
    $shots = @()
    foreach ($t in @('light','dark')) {
        foreach ($pg in @('Limit','Settings','Monitor')) {
            $demo = @(); if ($pg -eq 'Limit') { $demo = @('demo') }
            $shots += ,(@($t,$pg,"$($t[0])-$($pg.ToLower())-wide.png") + $demo)
            $shots += ,(@($t,$pg,"$($t[0])-$($pg.ToLower())-tall.png") + $demo + @('tall'))
        }
    }
    foreach ($t in @('light','dark')) {
        $shots += ,@($t,'Notes',"$($t[0])-notes.png")
        $shots += ,@($t,'Notes',"$($t[0])-notes-end.png",'bottom')
    }
    if ($only) { $shots = @($shots | Where-Object { $_[2] -eq $only }) }   # tek goruntu: -only d-monitor-wide.png
    foreach ($s in $shots) {
        $name = $s[2]
        if ($extra) { $name = $name.Replace('.png', '-' + ($extra -join '-') + '.png') }
        $a = @($s[0], $s[1], (Join-Path $sp ('shots\' + $name)))
        if ($s.Count -gt 3) { $a += $s[3..($s.Count - 1)] }
        if ($extra) { $a += $extra }
        if ($extra -contains 'en') {   # Ingilizce goruntu: kullanicinin Turkce profil adlari Ingilizce gosterilsin (ayar dosyasi her goruntuden sonra geri yazilir)
            $enLines = @(Get-Content (Join-Path $sp 'settings.ini.yedek') -Encoding UTF8 | ForEach-Object { $_ -replace '^(LastProfile=|Profile=)Ultra Sessiz', '${1}Ultra Quiet' -replace '^Profile=Sessiz\|', 'Profile=Silent|' -replace '^ProfileOrder=Ultra Sessiz\|Sessiz\|', 'ProfileOrder=Ultra Quiet|Silent|' })
            [IO.File]::WriteAllLines($ini, [string[]]$enLines)
        }
        $p = Start-Process (Join-Path $sp 'harness2.exe') -ArgumentList ($a | ForEach-Object { '"' + $_ + '"' }) -PassThru
        if (-not $p.WaitForExit(30000)) { $p.Kill(); "zaman asimi: $name" }
        else { "$name cikis=$($p.ExitCode)" }
        Copy-Item (Join-Path $sp 'settings.ini.yedek') $ini -Force
    }
}
finally {
    Copy-Item (Join-Path $sp 'settings.ini.yedek') $ini -Force
    Set-ItemProperty $run -Name pcCeiling -Value $oldRun
    "Run kaydi: $((Get-ItemProperty $run).pcCeiling)"
    "ayar dosyasi ayni: $((Get-FileHash $ini).Hash -eq (Get-FileHash (Join-Path $sp 'settings.ini.yedek')).Hash)"
}
