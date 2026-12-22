@echo off
setlocal
cd /d "%~dp0"
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo Requires Windows x64 with .NET Framework 4.8.
  exit /b 1
)
set "DEST=%~1"
if not defined DEST set "DEST=dist"
if not exist "%DEST%" mkdir "%DEST%"
python scripts\prepare_providers.py
if errorlevel 1 exit /b 1
"%CSC%" /nologo /target:exe /platform:x64 /optimize+ /codepage:65001 /r:System.Runtime.Serialization.dll /r:providers\stage\sensors\LibreHardwareMonitorLib.dll /out:"providers\stage\sensors\Orbit.SensorHost.exe" providers\SensorHost.cs
if errorlevel 1 exit /b 1
python scripts\prepare_providers.py pack
if errorlevel 1 exit /b 1
"%CSC%" /resource:providers\stage\PresentMon-2.6.1-x64.exe,Orbit.PresentMon.exe /resource:providers\stage\sensors.zip,Orbit.SensorPack /resource:providers\PRESENTMON-LICENSE.md,Orbit.PresentMonLicense /nologo /target:winexe /win32icon:assets\orbit.ico /platform:x64 /optimize+ /debug- /codepage:65001 /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Accessibility.dll /out:"%DEST%\Orbit.exe" src\*.cs
exit /b %errorlevel%
