@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "dist\Orbit.exe" call build.cmd
if errorlevel 1 exit /b 1
"%CSC%" /nologo /target:exe /main:OrbitUpdateSmoke /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Accessibility.dll /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /out:"dist\OrbitUpdateSmoke.exe" src\*.cs tests\UpdateSmoke.cs
if errorlevel 1 exit /b 1
"dist\OrbitUpdateSmoke.exe" "dist\Orbit.exe"
exit /b %errorlevel%
