@echo off
rem Testleri derleyip calistirir. Uygulama kaynaklari + tests\Tests.cs, giris noktasi Tests.
setlocal
cd /d "%~dp0.."

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "REF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
rem Tum deneme ciktilari tek klasorde (Norton istisnasi icin): tests\tools\out
if not exist "%~dp0tools\out" mkdir "%~dp0tools\out"
set "OUT=%~dp0tools\out\tests.exe"

"%CSC%" /nologo /noconfig /nostdlib+ /langversion:5 /codepage:65001 /target:exe /main:Tests /r:"%REF%\mscorlib.dll" /r:"%REF%\System.dll" /r:"%REF%\System.Core.dll" /r:"%REF%\System.Drawing.dll" /r:"%REF%\System.Windows.Forms.dll" /r:"%REF%\System.Management.dll" /resource:CHANGELOG.md,CHANGELOG.md /resource:CHANGELOG.en.md,CHANGELOG.en.md /out:"%OUT%" *.cs tests\Tests.cs
if errorlevel 1 (
    echo.
    echo TEST DERLEMESI BASARISIZ
    exit /b 1
)

"%OUT%"
exit /b %errorlevel%
