@echo off
REM Simple batch file setup for SailNexus Python Scraper Service
REM This is a simpler alternative to the PowerShell script

echo ========================================
echo SailNexus Python Scraper Setup
echo ========================================

REM Check if we're in the right directory
if not exist "main.py" (
    echo ERROR: Please run this script from the scraper_service directory
    echo Current directory: %CD%
    pause
    exit /b 1
)

REM Check if Python is available
python --version >nul 2>&1
if errorlevel 1 (
    echo ERROR: Python is not installed or not in PATH
    echo Please install Python 3.9+ from https://python.org
    echo Make sure to check "Add Python to PATH" during installation
    pause
    exit /b 1
)

echo Found Python:
python --version

REM Create virtual environment if it doesn't exist
if not exist "venv" (
    echo Creating Python virtual environment...
    python -m venv venv
    if errorlevel 1 (
        echo ERROR: Failed to create virtual environment
        pause
        exit /b 1
    )
    echo Virtual environment created successfully.
) else (
    echo Virtual environment already exists.
)

REM Activate virtual environment
echo Activating virtual environment...
call venv\Scripts\activate.bat
if errorlevel 1 (
    echo ERROR: Failed to activate virtual environment
    pause
    exit /b 1
)

REM Upgrade pip
echo Upgrading pip...
python -m pip install --upgrade pip

REM Install Windows-specific requirements if they exist
if exist "requirements_windows.txt" (
    echo Installing Windows-specific requirements...
    pip install -r requirements_windows.txt
    if errorlevel 1 (
        echo WARNING: Some Windows-specific packages failed to install
        echo This may not be critical - continuing with main requirements
    )
)

REM Install main requirements
if exist "requirements.txt" (
    echo Installing main requirements...
    pip install -r requirements.txt
    if errorlevel 1 (
        echo ERROR: Failed to install main requirements
        pause
        exit /b 1
    )
    echo Dependencies installed successfully.
) else (
    echo ERROR: requirements.txt not found!
    pause
    exit /b 1
)

REM Setup environment file
if not exist ".env" (
    if exist ".env.template" (
        echo Creating .env file from template...
        copy ".env.template" ".env"
        echo .env file created. Please review and update the configuration values.
    ) else (
        echo WARNING: .env.template not found. You'll need to create a .env file manually.
    )
) else (
    echo .env file already exists.
)

REM Test basic imports
echo Testing Python service imports...
python -c "import sys; sys.path.append('.'); from fastapi import FastAPI; print('✓ FastAPI import successful')"
if errorlevel 1 (
    echo ERROR: FastAPI import failed. Check your installation.
    pause
    exit /b 1
)

python -c "import sys; sys.path.append('.'); from utils.logging_setup import setup_logging; print('✓ Logging setup import successful')"
if errorlevel 1 (
    echo ERROR: Core module import failed. Check your installation.
    pause
    exit /b 1
)

echo.
echo ========================================
echo Setup completed successfully!
echo ========================================
echo.
echo Virtual environment: %CD%\venv
echo Python version: 
python --version
echo.
echo Next steps:
echo 1. Review and update .env file with your configuration
echo 2. Validate external services: python setup_services.py --validate-only
echo 3. Start the service: python main.py
echo.
echo To activate the virtual environment in future sessions:
echo   venv\Scripts\activate.bat
echo.
echo To deactivate the virtual environment:
echo   deactivate
echo.

REM Run validation if setup_services.py exists
if exist "setup_services.py" (
    echo Running quick validation...
    python setup_services.py --env-check
    if errorlevel 1 (
        echo WARNING: Environment validation found issues
        echo Run 'python setup_services.py --validate-only' for details
    )
)

echo Setup complete! Press any key to exit.
pause >nul