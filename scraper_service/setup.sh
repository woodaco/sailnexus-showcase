#!/bin/bash
# Cross-platform setup script for SailNexus Python Scraper Service
# Works on Linux, macOS, and Windows with WSL/Git Bash

set -e  # Exit on any error

# Colors for output
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m' # No Color

# Helper functions
print_status() {
    echo -e "${GREEN}✓${NC} $1"
}

print_error() {
    echo -e "${RED}✗${NC} $1" >&2
}

print_warning() {
    echo -e "${YELLOW}⚠${NC} $1"
}

print_info() {
    echo -e "${BLUE}ℹ${NC} $1"
}

# Check if we're in the right directory
check_directory() {
    if [[ ! -f "main.py" ]]; then
        print_error "Please run this script from the scraper_service directory"
        print_info "Current directory: $(pwd)"
        exit 1
    fi
    print_status "Running from correct directory"
}

# Check Python installation
check_python() {
    local python_cmd=""
    
    # Try different Python commands
    for cmd in python3 python; do
        if command -v "$cmd" &> /dev/null; then
            local version=$($cmd --version 2>&1 | grep -oE '[0-9]+\.[0-9]+' | head -1)
            local major=$(echo "$version" | cut -d. -f1)
            local minor=$(echo "$version" | cut -d. -f2)
            
            if [[ $major -eq 3 ]] && [[ $minor -ge 9 ]]; then
                python_cmd="$cmd"
                print_status "Found compatible Python: $($cmd --version 2>&1)"
                break
            else
                print_warning "Found Python $version but need 3.9+"
            fi
        fi
    done
    
    if [[ -z "$python_cmd" ]]; then
        print_error "Python 3.9+ is required but not found"
        print_info "Please install Python 3.9+ from https://python.org"
        exit 1
    fi
    
    echo "$python_cmd"
}

# Setup virtual environment
setup_venv() {
    local python_cmd="$1"
    local venv_dir="venv"
    
    if [[ ! -d "$venv_dir" ]]; then
        print_info "Creating virtual environment..."
        $python_cmd -m venv "$venv_dir"
        print_status "Virtual environment created"
    else
        print_status "Virtual environment already exists"
    fi
    
    # Activate virtual environment
    print_info "Activating virtual environment..."
    source "$venv_dir/bin/activate" || source "$venv_dir/Scripts/activate" 2>/dev/null || {
        print_error "Failed to activate virtual environment"
        exit 1
    }
    
    print_status "Virtual environment activated"
    print_info "Python path: $(which python)"
}

# Install dependencies
install_dependencies() {
    print_info "Upgrading pip..."
    python -m pip install --upgrade pip
    
    # Install Windows-specific requirements if on Windows and file exists
    if [[ "$OSTYPE" == "msys" || "$OSTYPE" == "cygwin" ]] && [[ -f "requirements_windows.txt" ]]; then
        print_info "Installing Windows-specific requirements..."
        pip install -r requirements_windows.txt || {
            print_warning "Some Windows-specific packages failed to install (this may be okay)"
        }
    fi
    
    if [[ ! -f "requirements.txt" ]]; then
        print_error "requirements.txt not found!"
        exit 1
    fi
    
    print_info "Installing main requirements..."
    pip install -r requirements.txt
    print_status "Dependencies installed successfully"
}

# Setup environment configuration
setup_environment() {
    if [[ ! -f ".env" ]]; then
        if [[ -f ".env.template" ]]; then
            print_info "Creating .env file from template..."
            cp ".env.template" ".env"
            
            # Platform-specific URL adjustments for bootstrap config only
            # NOTE: Service URLs (LLM_SERVER_URL, REDIS_URL, etc.) come from DATABASE, not .env
            if [[ "$OSTYPE" == "msys" || "$OSTYPE" == "cygwin" ]]; then
                # Windows/Git Bash - use localhost for ASP.NET backend
                sed -i 's|ASPNET_BASE_URL=http://host.docker.internal:7106|ASPNET_BASE_URL=http://localhost:7106|g' .env
            fi
            
            print_status ".env file created from template"
            print_warning "Please review and update .env file with your specific configuration"
        else
            print_warning ".env.template not found. You'll need to create .env file manually"
        fi
    else
        print_status ".env file already exists"
    fi
}

# Test basic imports
test_imports() {
    print_info "Testing core imports..."
    
    python -c "
import sys
import os
sys.path.append(os.path.dirname(os.path.abspath('.')))

try:
    from fastapi import FastAPI
    print('✓ FastAPI import successful')
except ImportError as e:
    print(f'✗ FastAPI import failed: {e}')
    sys.exit(1)

try:
    from utils.logging_setup import setup_logging
    print('✓ Logging setup import successful')
except ImportError as e:
    print(f'✗ Logging setup import failed: {e}')
    sys.exit(1)

print('✓ Core imports validated')
" || {
        print_error "Core import validation failed"
        exit 1
    }
    
    print_status "Import validation passed"
}

# Validate services if script exists
validate_services() {
    if [[ -f "setup_services.py" ]]; then
        print_info "Running environment validation..."
        python setup_services.py --env-check || {
            print_warning "Environment validation found issues"
            print_info "Run 'python setup_services.py --validate-only' for details"
        }
    fi
}

# Main setup process
main() {
    echo "========================================"
    echo "SailNexus Python Scraper Setup"
    echo "========================================"
    echo "Platform: $OSTYPE"
    echo
    
    check_directory
    
    local python_cmd
    python_cmd=$(check_python)
    
    setup_venv "$python_cmd"
    install_dependencies
    setup_environment
    test_imports
    validate_services
    
    echo
    echo "========================================"
    echo "Setup completed successfully!"
    echo "========================================"
    echo
    echo "Virtual environment: $(pwd)/venv"
    echo "Python version: $(python --version)"
    echo
    echo "Next steps:"
    echo "1. Review and update .env file with your configuration"
    echo "2. Validate external services: python setup_services.py --validate-only"
    echo "3. Start the service: python main.py"
    echo
    echo "To activate the virtual environment in future sessions:"
    if [[ "$OSTYPE" == "msys" || "$OSTYPE" == "cygwin" ]]; then
        echo "  source venv/Scripts/activate"
    else
        echo "  source venv/bin/activate"
    fi
    echo
    echo "To deactivate the virtual environment:"
    echo "  deactivate"
    echo
}

# Run main function
main "$@"