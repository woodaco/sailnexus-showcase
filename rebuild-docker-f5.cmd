@echo off
REM F5 Docker Smart Restart Script - Called by Visual Studio
REM Restarts the Python container (~2s) instead of rebuilding the image.
REM Volume mount (./scraper_service:/app) picks up code changes automatically.
REM To force a full rebuild: powershell start-dev.ps1 -F5Mode -RebuildPython -NoBackend
echo ============================================
echo F5 DOCKER RESTART STARTING
echo ============================================

cd /d "%~dp0"
powershell.exe -ExecutionPolicy Bypass -NoProfile -NonInteractive -File "%~dp0start-dev.ps1" -F5Mode -NoBackend

if errorlevel 1 (
    echo ============================================
    echo RESTART FAILED WITH EXIT CODE %ERRORLEVEL%
    echo ============================================
    exit /b %ERRORLEVEL%
)

echo ============================================
echo F5 DOCKER RESTART COMPLETE
echo ============================================
exit /b 0
