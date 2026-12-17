@echo off
setlocal enabledelayedexpansion

set "ROOT=%~dp0"
set "SRC=%ROOT%src"
set "OUT=%ROOT%dist"

echo ============================================
echo  Crosshair Widget - Build
echo ============================================
echo.

set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "!CSC!" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"

if not exist "!CSC!" (
    echo [ERROR] .NET Framework 4.x C# compiler not found.
    echo         Expected at %%WINDIR%%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
    echo         Windows 10 / 11 should have this built in.
    echo.
    pause
    exit /b 1
)

echo [1/2] Compiler: !CSC!

if not exist "%OUT%" mkdir "%OUT%"

echo [2/2] Compiling...
echo.

"!CSC!" /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 ^
    /out:"%OUT%\CrosshairWidget.exe" ^
    /win32icon:"%ROOT%app.ico" ^
    "%SRC%\Native.cs" "%SRC%\CrosshairSettings.cs" "%SRC%\CrosshairStyle.cs" ^
    "%SRC%\FlatSlider.cs" "%SRC%\OverlayForm.cs" "%SRC%\SettingsForm.cs" ^
    "%SRC%\CrosshairDesignerForm.cs" "%SRC%\Program.cs"

if errorlevel 1 goto :failed

echo.
echo ============================================
echo  BUILD OK
echo  Output: %OUT%\CrosshairWidget.exe
echo ============================================
echo.
echo  Double-click the exe to run. It lives in the system tray.
echo.
pause
exit /b 0

:failed
echo.
echo ============================================
echo  BUILD FAILED
echo  Copy the error lines above and send them back.
echo ============================================
echo.
pause
exit /b 1
