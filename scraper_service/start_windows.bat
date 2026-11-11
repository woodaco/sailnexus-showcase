@echo off
REM Windows startup script for Python scraper service
REM Handles virtual environments and graceful fallbacks

echo ========================================
echo Python Scraper Service Startup (Windows)
echo ========================================

REM Set default port if not specified
if "%PYTHON_SERVICE_PORT%"=="" set PYTHON_SERVICE_PORT=8001

REM Change to script directory
cd /d "%~dp0"
echo Working directory: %CD%

echo.
echo [1/6] Checking Python installation...

REM Check if Python is installed
python --version >nul 2>&1
if %errorlevel% neq 0 (
    echo ERROR: Python is not installed or not in PATH
    echo.
    echo Please install Python 3.8+ from https://python.org
    echo Make sure to check "Add Python to PATH" during installation
    echo.
    pause
    exit /b 1
)

REM Get Python version for display
for /f "tokens=2" %%i in ('python --version 2^>^&1') do set PYTHON_VERSION=%%i
echo Found Python %PYTHON_VERSION%

echo.
echo [2/6] Checking for virtual environment...

REM Check for virtual environments in common locations
set VENV_FOUND=0
set VENV_PATH=

REM Check for 'venv' directory
if exist "venv\Scripts\activate.bat" (
    set VENV_PATH=venv
    set VENV_FOUND=1
    echo Found virtual environment: venv\
    goto :activate_venv
)

REM Check for 'env' directory
if exist "env\Scripts\activate.bat" (
    set VENV_PATH=env
    set VENV_FOUND=1
    echo Found virtual environment: env\
    goto :activate_venv
)

REM Check for '.venv' directory
if exist ".venv\Scripts\activate.bat" (
    set VENV_PATH=.venv
    set VENV_FOUND=1
    echo Found virtual environment: .venv\
    goto :activate_venv
)

REM Check for 'scraper_venv' directory
if exist "scraper_venv\Scripts\activate.bat" (
    set VENV_PATH=scraper_venv
    set VENV_FOUND=1
    echo Found virtual environment: scraper_venv\
    goto :activate_venv
)

if %VENV_FOUND%==0 (
    echo No virtual environment found. Using system Python.
    echo Consider creating a virtual environment with: python -m venv venv
    goto :check_dependencies
)

:activate_venv
echo Activating virtual environment: %VENV_PATH%
call "%VENV_PATH%\Scripts\activate.bat"
if %errorlevel% neq 0 (
    echo WARNING: Failed to activate virtual environment
    echo Falling back to system Python
    goto :check_dependencies
)
echo Virtual environment activated successfully

:check_dependencies
echo.
echo [3/6] Checking dependencies...

REM Check if requirements file exists
if not exist "requirements.txt" (
    echo WARNING: requirements.txt not found
    echo Some dependencies may be missing
    goto :check_fastapi
)

REM Try to install/update requirements
echo Installing/updating requirements...
pip install -r requirements.txt --quiet
if %errorlevel% neq 0 (
    echo WARNING: Some requirements may have failed to install
    echo Continuing with available packages...
)

:check_fastapi
REM Check if FastAPI is available (critical dependency)
python -c "import fastapi" >nul 2>&1
if %errorlevel% neq 0 (
    echo ERROR: FastAPI is not installed
    echo Installing FastAPI...
    pip install fastapi uvicorn --quiet
    if %errorlevel% neq 0 (
        echo ERROR: Failed to install FastAPI
        echo Please install manually: pip install fastapi uvicorn
        pause
        exit /b 1
    )
)

echo Dependencies check completed

echo.
echo [4/6] Checking configuration...

REM Check if config file exists
if not exist "config.py" (
    echo ERROR: config.py not found
    echo Please ensure you're in the correct directory
    pause
    exit /b 1
)

REM Test configuration loading
python -c "from config import config; print('Configuration loaded successfully')" >nul 2>&1
if %errorlevel% neq 0 (
    echo WARNING: Configuration has issues, but continuing...
    echo The service will use fallback defaults
)

echo.
echo [5/6] Checking service startup...

REM Check if main.py exists
if not exist "main.py" (
    echo ERROR: main.py not found
    echo Please ensure you're in the scraper_service directory
    pause
    exit /b 1
)

REM Check if start_service.py exists (our wrapper)
if exist "start_service.py" (
    echo Using startup wrapper: start_service.py
    set START_SCRIPT=start_service.py
) else (
    echo Using direct startup: main.py
    set START_SCRIPT=main.py
)

echo.
echo [6/6] Starting Python Scraper Service...
echo Port: %PYTHON_SERVICE_PORT%
echo Script: %START_SCRIPT%
echo.

REM Create a simple health check before starting
echo Testing import capabilities...
python -c "import sys; print(f'Python executable: {sys.executable}'); print(f'Python version: {sys.version}'); import fastapi; print('✓ FastAPI available')" 2>nul
if %errorlevel% neq 0 (
    echo WARNING: Some imports failed, but attempting to start service anyway...
)

echo.
echo ========================================
echo Starting service...
echo Press Ctrl+C to stop the service
echo ========================================
echo.

REM Start the service with error handling
python %START_SCRIPT%
set SERVICE_EXIT_CODE=%errorlevel%

echo.
echo ========================================
echo Service stopped with exit code: %SERVICE_EXIT_CODE%

if %SERVICE_EXIT_CODE% neq 0 (
    echo.
    echo Service encountered an error. Check the logs above for details.
    echo.
    echo Common issues:
    echo - Port %PYTHON_SERVICE_PORT% may already be in use
    echo - Missing dependencies ^(run: pip install -r requirements.txt^)
    echo - Configuration errors ^(check .env file^)
    echo - Python version compatibility ^(requires Python 3.8+^)
    echo.
    pause
) else (
    echo Service shut down normally.
)

echo ========================================
exit /b %SERVICE_EXIT_CODE%