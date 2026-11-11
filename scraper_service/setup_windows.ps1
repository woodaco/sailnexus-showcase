# PowerShell Setup Script for SailNexus Python Scraper Service
# Requires: PowerShell 5.1+ and Administrator privileges for some operations

param(
    [switch]$InstallPython,
    [switch]$SkipDocker,
    [switch]$SkipServices,
    [switch]$DevMode,
    [string]$PythonVersion = "3.11.0"
)

# Color coding for output
function Write-Status {
    param([string]$Message, [string]$Color = "Green")
    Write-Host $Message -ForegroundColor $Color
}

function Write-Error {
    param([string]$Message)
    Write-Host $Message -ForegroundColor Red
}

function Write-Warning {
    param([string]$Message)
    Write-Host $Message -ForegroundColor Yellow
}

# Check if running as administrator
function Test-Administrator {
    $currentUser = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($currentUser)
    return $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

# Install Chocolatey if not present
function Install-Chocolatey {
    if (!(Get-Command choco -ErrorAction SilentlyContinue)) {
        Write-Status "Installing Chocolatey package manager..."
        Set-ExecutionPolicy Bypass -Scope Process -Force
        [System.Net.ServicePointManager]::SecurityProtocol = [System.Net.ServicePointManager]::SecurityProtocol -bor 3072
        iex ((New-Object System.Net.WebClient).DownloadString('https://community.chocolatey.org/install.ps1'))
        
        # Refresh environment variables
        $env:Path = [System.Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path","User")
        
        if (!(Get-Command choco -ErrorAction SilentlyContinue)) {
            Write-Error "Failed to install Chocolatey. Please install manually."
            exit 1
        }
        Write-Status "Chocolatey installed successfully."
    } else {
        Write-Status "Chocolatey already installed."
    }
}

# Install Python using Chocolatey or Windows Store
function Install-Python {
    if ($InstallPython -or !(Get-Command python -ErrorAction SilentlyContinue)) {
        Write-Status "Installing Python $PythonVersion..."
        
        if (Test-Administrator) {
            choco install python --version=$PythonVersion -y
        } else {
            Write-Warning "Not running as administrator. Attempting to install Python via winget..."
            winget install Python.Python.3.11
        }
        
        # Refresh environment variables
        $env:Path = [System.Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path","User")
        
        # Verify installation
        if (Get-Command python -ErrorAction SilentlyContinue) {
            $pythonVersion = python --version
            Write-Status "Python installed successfully: $pythonVersion"
        } else {
            Write-Error "Python installation failed. Please install Python manually from https://python.org"
            exit 1
        }
    } else {
        $pythonVersion = python --version
        Write-Status "Python already installed: $pythonVersion"
    }
}

# Install Docker Desktop
function Install-Docker {
    if (!$SkipDocker -and !(Get-Command docker -ErrorAction SilentlyContinue)) {
        Write-Status "Installing Docker Desktop..."
        
        if (Test-Administrator) {
            choco install docker-desktop -y
        } else {
            Write-Warning "Not running as administrator. Please install Docker Desktop manually from https://docker.com"
            Write-Warning "Or run this script as administrator to install automatically."
            return
        }
        
        Write-Status "Docker Desktop installed. Please restart your computer and enable WSL 2 if prompted."
        Write-Warning "You may need to restart this script after Docker is fully set up."
    } else {
        if (Get-Command docker -ErrorAction SilentlyContinue) {
            Write-Status "Docker already installed."
        } else {
            Write-Warning "Docker not found. Skipping Docker setup as requested."
        }
    }
}

# Install Git if not present
function Install-Git {
    if (!(Get-Command git -ErrorAction SilentlyContinue)) {
        Write-Status "Installing Git..."
        
        if (Test-Administrator) {
            choco install git -y
        } else {
            winget install Git.Git
        }
        
        # Refresh environment variables
        $env:Path = [System.Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [System.Environment]::GetEnvironmentVariable("Path","User")
        
        if (Get-Command git -ErrorAction SilentlyContinue) {
            Write-Status "Git installed successfully."
        } else {
            Write-Error "Git installation failed."
        }
    } else {
        Write-Status "Git already installed."
    }
}

# Create and activate virtual environment
function Setup-VirtualEnvironment {
    $venvPath = "venv"
    
    # Remove existing venv if it exists and we're in dev mode
    if ($DevMode -and (Test-Path $venvPath)) {
        Write-Status "Removing existing virtual environment for fresh setup..."
        Remove-Item -Path $venvPath -Recurse -Force
    }
    
    if (!(Test-Path $venvPath)) {
        Write-Status "Creating Python virtual environment..."
        python -m venv $venvPath
        
        if (!(Test-Path "$venvPath\Scripts\activate.ps1")) {
            Write-Error "Failed to create virtual environment."
            exit 1
        }
        Write-Status "Virtual environment created successfully."
    } else {
        Write-Status "Virtual environment already exists."
    }
    
    # Activate virtual environment
    Write-Status "Activating virtual environment..."
    & "$venvPath\Scripts\Activate.ps1"
    
    # Verify activation
    if ($env:VIRTUAL_ENV) {
        Write-Status "Virtual environment activated: $env:VIRTUAL_ENV"
    } else {
        Write-Error "Failed to activate virtual environment."
        exit 1
    }
}

# Install Python dependencies
function Install-Dependencies {
    Write-Status "Upgrading pip..."
    python -m pip install --upgrade pip
    
    Write-Status "Installing wheel and setuptools..."
    pip install wheel setuptools
    
    # Check for Windows-specific requirements
    $requirementsFile = "requirements.txt"
    $windowsRequirementsFile = "requirements_windows.txt"
    
    if (Test-Path $windowsRequirementsFile) {
        Write-Status "Installing Windows-specific requirements from $windowsRequirementsFile..."
        pip install -r $windowsRequirementsFile
    }
    
    if (Test-Path $requirementsFile) {
        Write-Status "Installing requirements from $requirementsFile..."
        pip install -r $requirementsFile
    } else {
        Write-Error "requirements.txt not found!"
        exit 1
    }
    
    Write-Status "Python dependencies installed successfully."
}

# Setup environment configuration
function Setup-Environment {
    $envFile = ".env"
    $envTemplate = ".env.template"
    
    if (!(Test-Path $envFile)) {
        if (Test-Path $envTemplate) {
            Write-Status "Creating .env file from template..."
            Copy-Item $envTemplate $envFile
            
            # Update Windows-specific defaults for BOOTSTRAP config only
            # NOTE: Service URLs (OLLAMA_URL, REDIS_URL, etc.) come from DATABASE, not .env
            $envContent = Get-Content $envFile
            $envContent = $envContent -replace "ASPNET_BASE_URL=http://host.docker.internal:7106", "ASPNET_BASE_URL=http://localhost:7106"
            $envContent | Set-Content $envFile
            
            Write-Status ".env file created from template."
            Write-Warning "Please review and update the .env file with your specific configuration values."
        } else {
            Write-Warning ".env.template not found. You'll need to create a .env file manually."
        }
    } else {
        Write-Status ".env file already exists."
    }
}

# Validate Python service can start
function Test-PythonService {
    Write-Status "Testing Python service startup..."
    
    # Quick import test
    $importTest = @"
import sys
import os
sys.path.append(os.path.dirname(os.path.abspath(__file__)))

try:
    from fastapi import FastAPI
    from api.crawl4ai_api import router
    from utils.logging_setup import setup_logging
    print("✓ Core imports successful")
except ImportError as e:
    print(f"✗ Import error: {e}")
    sys.exit(1)

print("✓ Python service imports validated")
"@
    
    $importTest | python
    
    if ($LASTEXITCODE -eq 0) {
        Write-Status "Python service validation passed."
    } else {
        Write-Error "Python service validation failed. Check dependencies and configuration."
        exit 1
    }
}

# Main setup flow
function Main {
    Write-Status "=== SailNexus Python Scraper Service Setup ==="
    Write-Status "Setting up Python environment for Windows..."
    
    # Check current directory
    if (!(Test-Path "main.py")) {
        Write-Error "Please run this script from the scraper_service directory."
        exit 1
    }
    
    # Install system dependencies
    if (Test-Administrator) {
        Install-Chocolatey
        Install-Python
        Install-Docker
        Install-Git
    } else {
        Write-Warning "Not running as administrator. Some installations may be skipped."
        Write-Warning "For full automated setup, please run as administrator."
        Install-Python
    }
    
    # Setup Python environment
    Setup-VirtualEnvironment
    Install-Dependencies
    Setup-Environment
    
    # Validate setup
    Test-PythonService
    
    # Run services validation if not skipped
    if (!$SkipServices) {
        Write-Status "Running services validation..."
        python setup_services.py --validate-only
    }
    
    Write-Status "=== Setup Complete ==="
    Write-Status "✓ Python virtual environment configured"
    Write-Status "✓ Dependencies installed"
    Write-Status "✓ Environment configuration ready"
    
    if (!$SkipServices) {
        Write-Status "✓ External services validated"
    }
    
    Write-Status ""
    Write-Status "Next steps:"
    Write-Status "1. Review and update .env file with your configuration"
    Write-Status "2. Start external services (run: python setup_services.py)"
    Write-Status "3. Start the Python service (run: python main.py)"
    Write-Status ""
    Write-Status "To activate the virtual environment in future sessions:"
    Write-Status "  .\venv\Scripts\Activate.ps1"
    Write-Status ""
    Write-Status "To start all services with Docker:"
    Write-Status "  docker-compose up -d"
}

# Run main setup
try {
    Main
} catch {
    Write-Error "Setup failed: $_"
    exit 1
}