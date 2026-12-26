@echo off
setlocal
cd /d "%~dp0"
call build.cmd
if errorlevel 1 exit /b 1
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
"%CSC%" /nologo /main:Checks /platform:anycpu /optimize+ /utf8output /codepage:65001 /win32manifest:app.manifest /win32icon:Momo.ico /resource:soft.wav,soft.wav /resource:mew.wav,mew.wav /resource:trill.wav,trill.wav /resource:bright.wav,bright.wav /out:bin\Checks.exe Desktop.cs Stacking.cs LiveCat.cs Voices.cs Pointer.cs Windows.cs Drawing.cs Motion.cs Studio.cs IconMake.cs Checks.cs
if errorlevel 1 exit /b 1
bin\Checks.exe
