@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "dist" mkdir "dist"
"%CSC%" /nologo /target:exe /main:OrbitStartupSmoke /platform:x64 /codepage:65001 /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Accessibility.dll /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /out:"dist\OrbitStartupSmoke.exe" src\*.cs tests\OrbitStartupSmoke.cs
if errorlevel 1 exit /b 1
"dist\OrbitStartupSmoke.exe"
exit /b %errorlevel%
