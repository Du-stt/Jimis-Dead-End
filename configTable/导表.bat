@echo off
cd /d "%~dp0.."
for /d %%P in (*) do if exist "%%P\ProjectSettings\ProjectVersion.txt" call "%%P\Assets\_Project\Tools~\Export.bat"
pause
