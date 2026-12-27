@echo off
setlocal
cd /d "%~dp0.."
set "CSC=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "dist" mkdir "dist"
"%CSC%" /nologo /target:exe /main:OrbitVisualSmoke /platform:x64 /optimize+ /codepage:65001 /r:System.Management.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:Accessibility.dll /r:System.Runtime.Serialization.dll /r:System.IO.Compression.dll /out:"dist\OrbitVisualSmoke.exe" src\*.cs tests\VisualSmoke.cs tests\SpoonerReturnVisibilitySmoke.cs tests\TouchDeckSmoke.cs tests\DeckAccessibilitySmoke.cs tests\DeckTileOperationsSmoke.cs tests\DeckRecoveryIntegrationSmoke.cs tests\DeckButtonPresetsSmoke.cs tests\DeckAppearanceP1Smoke.cs tests\OrbitDialogSmoke.cs tests\DashboardWidgetsSmoke.cs tests\AdvancedSensorsSmoke.cs tests\DeckImportedIconSmoke.cs tests\DeckImportedIconEditorSmoke.cs /win32icon:assets\orbit.ico
if errorlevel 1 exit /b 1
"dist\OrbitVisualSmoke.exe" "%~1"
exit /b %errorlevel%
