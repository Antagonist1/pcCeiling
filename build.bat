@echo off
rem .NET Framework 4.5 hedefli derleme (C# 5, v4.5 referans assembly'leri)
setlocal
cd /d "%~dp0"

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "REF=%ProgramFiles(x86)%\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.5"

rem Referans paketi (Developer Pack / Visual Studio) kurulu degilse
rem Windows'un kendi .NET 4.x assembly'leriyle derle.
if not exist "%REF%\mscorlib.dll" set "REF=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319"
if not exist "%CSC%" goto nocsc
if not exist "%REF%\mscorlib.dll" goto noref

rem Explorer'da gorunen exe ikonu (yoksa varsayilan ikon)
set "ICON="
if exist app.ico set "ICON=/win32icon:app.ico"

"%CSC%" /nologo /noconfig /nostdlib+ /langversion:5 /codepage:65001 /target:winexe /platform:anycpu %ICON% /r:"%REF%\mscorlib.dll" /r:"%REF%\System.dll" /r:"%REF%\System.Core.dll" /r:"%REF%\System.Drawing.dll" /r:"%REF%\System.Windows.Forms.dll" /r:"%REF%\System.Management.dll" /resource:CHANGELOG.md,CHANGELOG.md /resource:CHANGELOG.en.md,CHANGELOG.en.md /out:pcCeiling.exe *.cs
if errorlevel 1 goto fail

copy /y App.config pcCeiling.exe.config >nul
echo.
echo Derleme tamam: pcCeiling.exe (.NET Framework 4.5, WinForms)
goto end

:nocsc
echo.
echo csc.exe bulunamadi: %CSC%
goto end

:noref
echo.
echo .NET Framework referans assembly'leri bulunamadi.
goto end

:fail
echo.
echo DERLEME BASARISIZ - yukaridaki hatalara bakin.

:end
echo.
pause
