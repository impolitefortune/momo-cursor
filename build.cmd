@echo off
setlocal
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Missing .NET Framework 4.x compiler.
  exit /b 1
)
if not exist bin mkdir bin
"%CSC%" /nologo /target:winexe /main:Momo.Program /platform:anycpu /optimize+ /debug- /utf8output /codepage:65001 /win32manifest:app.manifest /win32icon:Momo.ico /resource:soft.wav,soft.wav /resource:mew.wav,mew.wav /resource:trill.wav,trill.wav /resource:bright.wav,bright.wav /out:bin\Momo.exe /reference:System.Drawing.dll /reference:System.Windows.Forms.dll Desktop.cs Stacking.cs LiveCat.cs Voices.cs Pointer.cs Windows.cs Drawing.cs Motion.cs Studio.cs IconMake.cs
if errorlevel 1 exit /b 1
echo Built "%CD%\bin\Momo.exe"
