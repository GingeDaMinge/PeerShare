@echo off
cd /d "%~dp0"
powershell.exe -NoProfile -File ".\package.ps1"
pause
