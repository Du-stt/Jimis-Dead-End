@echo off
if not exist "%~dp0Builds\Training\Jimi.exe" (
  echo Build training from the Unity Jimi menu first.
  pause
  exit /b 1
)
start "" "%~dp0Builds\Training\Jimi.exe" -jimiMap
