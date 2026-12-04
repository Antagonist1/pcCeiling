@echo off
rem Tek komutluk kapi: birim testleri (derleme dahil) -> kasitli bozma. Biri basarisizsa durur, cikis 1.
rem Basarida her adim tek satir; hatada yalnizca hatali satirlar yazilir.
rem Derleme ayri adim degil: run-tests.bat butun kaynaklari zaten derler, derleme hatasi orada gorunur.
rem UiDrive (gercek tiklama) KAPIDA DEGIL: kullanicidan Cikis bekler, ayri calisir (bkz. docs\rehber\test-proseduru.md).
rem Butun ciktilar tests\tools\out klasorunde (Norton istisnasi tek yere); gercek pcCeiling.exe'ye dokunulmaz.
setlocal
cd /d "%~dp0.."
if not exist "%~dp0tools\out" mkdir "%~dp0tools\out"
set "LOG=%~dp0tools\out\kontrol.txt"

rem 1/2 Birim testleri
call "%~dp0run-tests.bat" > "%LOG%" 2>&1
if errorlevel 1 (
    findstr /C:"HATA" /C:"BASARISIZ" /C:"error" "%LOG%"
    echo KONTROL BASARISIZ: birim testleri
    exit /b 1
)
for /f "delims=" %%L in ('findstr /C:"TUMU GECTI" "%LOG%"') do echo 1/2 birim testleri: %%L

rem 2/2 Kasitli bozma (her bozma kirmizi olmali)
python "%~dp0tools\mutate.py" > "%LOG%" 2>&1
if errorlevel 1 (
    findstr /V /C:" kirmizi " "%LOG%"
    echo KONTROL BASARISIZ: kasitli bozma
    exit /b 1
)
for /f "delims=" %%L in ('findstr /C:"bozma sayisi" "%LOG%"') do echo 2/2 kasitli bozma: %%L

echo KONTROL TAMAM
exit /b 0
