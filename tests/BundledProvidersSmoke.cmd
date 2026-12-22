@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "dist" mkdir "dist"
"%CSC%" /nologo /target:exe /main:OrbitBundledSmoke /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Accessibility.dll /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /resource:providers\stage\PresentMon-2.6.1-x64.exe,Orbit.PresentMon.exe /resource:providers\stage\sensors.zip,Orbit.SensorPack /out:dist\OrbitBundledSmoke.exe src\*.cs tests\BundledProvidersSmoke.cs
if errorlevel 1 exit /b 1
dist\OrbitBundledSmoke.exe %*
exit /b %errorlevel%
