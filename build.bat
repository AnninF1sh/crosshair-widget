@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" -Install -Run
if errorlevel 1 (
    echo.
    echo Build or installation failed. See the messages above.
    pause
    exit /b 1
)
exit /b 0
