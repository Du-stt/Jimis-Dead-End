@echo off
setlocal
set "src=%~dp0.."
set "root=%src%\..\..\.."
set "tool=%root%\Tools\ConfigExporter"
if not exist "%tool%" mkdir "%tool%"
"%windir%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /define:CONFIG_EXPORT /r:System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Web.Extensions.dll /out:"%tool%\Export.exe" "%~dp0Export.cs" "%src%\TrainingConfig.cs" "%src%\CombatRules.cs" "%src%\MonsterRules.cs"
if errorlevel 1 exit /b 1
"%tool%\Export.exe" "%root%\configTable" "%src%\Resources\Training.json"
