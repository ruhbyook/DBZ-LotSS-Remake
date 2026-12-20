@echo off
if not exist "%~dp0generated\current\RemakePc.exe" (
  echo Build the independent PC game first: pwsh -File scripts\publish-pc.ps1
  pause
  exit /b 1
)
start "" /D "%~dp0generated\current" "%~dp0generated\current\RemakePc.exe" --launcher
