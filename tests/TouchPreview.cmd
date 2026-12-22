@echo off
setlocal
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
set "TEST=%~dp0TouchPreview.cs"
cd /d "%~1"
if not exist dist mkdir dist
"%CSC%" /nologo /target:exe /main:OrbitTouchPreview /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /out:dist\OrbitTouchPreview.exe src\*.cs "%TEST%"
if errorlevel 1 exit /b 1
dist\OrbitTouchPreview.exe
exit /b %errorlevel%
