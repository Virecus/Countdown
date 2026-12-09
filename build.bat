@echo off
REM Countdown - Windows uzerinde derleme (ek kurulum gerekmez, .NET Framework 4.x yeterli)
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo csc.exe bulunamadi. .NET Framework 4.x yuklu olmali.
  pause
  exit /b 1
)

set ICON=
if exist app.ico set ICON=/win32icon:app.ico

"%CSC%" /nologo /codepage:65001 /target:winexe /optimize+ /out:Countdown.exe /win32manifest:app.manifest %ICON% ^
  /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Runtime.Serialization.dll /r:System.Xml.dll ^
  src\*.cs

if errorlevel 1 (
  echo.
  echo DERLEME BASARISIZ
  pause
  exit /b 1
)

echo.
echo Tamam: Countdown.exe olusturuldu.
pause
