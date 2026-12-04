@echo off
rem Gunluk deneme tek komutta: birim testleri -> UiDrive derlemesi ve surus. Yayin kapisi kontrol.bat'tir.
rem Govde tests\tools\hizli.ps1'de (sure olcumu bat'ta zahmetli). UiDrive surerken deneme penceresine dokunma.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\hizli.ps1"
exit /b %errorlevel%
