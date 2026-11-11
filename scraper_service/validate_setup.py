#!/usr/bin/env python3
"""
Quick validation script to verify the Python environment is correctly set up.
Run this after completing the setup process.
"""

import sys
import os
import importlib
from pathlib import Path

# Minimum Python version this validator considers "compatible". Stricter
# than start_service.py's runtime floor because validation is a
# developer-facing setup check and we want them on a modern interpreter.
MIN_PYTHON_VERSION: tuple[int, int] = (3, 9)


def check_python_version() -> bool:
    """Check Python version compatibility"""
    version = sys.version_info
    if version < MIN_PYTHON_VERSION:
        min_str = f"{MIN_PYTHON_VERSION[0]}.{MIN_PYTHON_VERSION[1]}"
        print(f"❌ Python {version.major}.{version.minor} is too old. Required: Python {min_str}+")
        return False
    
    print(f"✅ Python {version.major}.{version.minor}.{version.micro} - Compatible")
    return True

def check_virtual_environment() -> bool:
    """Check if running in virtual environment"""
    if hasattr(sys, 'real_prefix') or (hasattr(sys, 'base_prefix') and sys.base_prefix != sys.prefix):
        print(f"✅ Virtual environment active: {sys.prefix}")
        return True
    else:
        print("⚠️  Not running in virtual environment")
        return False

def check_required_packages() -> tuple[bool, list[str]]:
    """Check if required packages can be imported"""
    required_packages = [
        'fastapi',
        'uvicorn',
        'aiohttp',
        'crawl4ai',
        'redis',
        'qdrant_client',
        'sentence_transformers',
        'sklearn',
        'numpy',
        'pandas'
    ]
    
    missing_packages = []
    for package in required_packages:
        try:
            importlib.import_module(package)
            print(f"✅ {package}")
        except ImportError:
            print(f"❌ {package} - Missing")
            missing_packages.append(package)
    
    return len(missing_packages) == 0, missing_packages

def check_project_structure() -> tuple[bool, list[str]]:
    """Check if project files are in the correct location"""
    required_files = [
        'main.py',
        'config.py',
        'requirements.txt',
        '.env.template'
    ]
    
    missing_files = []
    for file in required_files:
        if Path(file).exists():
            print(f"✅ {file}")
        else:
            print(f"❌ {file} - Missing")
            missing_files.append(file)
    
    required_dirs = [
        'api',
        'models', 
        'services',
        'utils'
    ]
    
    for dir_name in required_dirs:
        if Path(dir_name).is_dir():
            print(f"✅ {dir_name}/")
        else:
            print(f"❌ {dir_name}/ - Missing")
            missing_files.append(f"{dir_name}/")
    
    return len(missing_files) == 0, missing_files

def check_environment_file() -> bool:
    """Check if .env file exists and has basic configuration"""
    env_file = Path('.env')
    if not env_file.exists():
        print("❌ .env file missing")
        return False
    
    print("✅ .env file exists")
    
    # Check for required environment variables
    with open('.env', 'r', encoding='utf-8') as f:
        content = f.read()
    
    # Only bootstrap vars are required - service URLs come from database
    required_vars = [
        'PYTHON_SCRAPER_API_KEY',
        'REQUEST_SIGNING_SECRET',
        'ASPNET_BASE_URL'
    ]
    # NOTE: LLM_URL, REDIS_URL, QDRANT_URL, FLARESOLVERR_URL come from DATABASE
    
    missing_vars = []
    for var in required_vars:
        if var not in content or f"{var}=" not in content:
            missing_vars.append(var)
    
    if missing_vars:
        print(f"⚠️  Missing environment variables: {', '.join(missing_vars)}")
        return False
    
    print("✅ Required environment variables present")
    return True

def test_basic_imports() -> bool:
    """Test that core application modules can be imported"""
    try:
        sys.path.append(os.path.dirname(os.path.abspath(__file__)))

        # Test core FastAPI setup
        from fastapi import FastAPI  # noqa: F401
        print("✅ FastAPI import successful")

        # Test config loading
        from config import Config  # noqa: F401
        print("✅ Config module import successful")

        # Test logging setup
        from utils.logging_setup import setup_logging  # noqa: F401
        print("✅ Logging setup import successful")

        # Test API modules
        from api.crawl4ai_api import router  # noqa: F401
        print("✅ API modules import successful")
        
        return True
        
    except ImportError as e:
        print(f"❌ Import error: {e}")
        return False
    except Exception as e:
        print(f"❌ Error testing imports: {e}")
        return False

def main() -> int:
    """Run all validation checks"""
    print("SailNexus Python Scraper Service - Setup Validation")
    print("=" * 65)
    
    all_good = True
    
    print("\n🔍 Checking Python version...")
    if not check_python_version():
        all_good = False
    
    print("\n🔍 Checking virtual environment...")
    if not check_virtual_environment():
        print("   ⚠️  Recommended to use virtual environment")
    
    print("\n🔍 Checking project structure...")
    structure_ok, missing_files = check_project_structure()
    if not structure_ok:
        print(f"   Missing files/directories: {', '.join(missing_files)}")
        all_good = False
    
    print("\n🔍 Checking environment configuration...")
    if not check_environment_file():
        all_good = False
    
    print("\n🔍 Checking required packages...")
    packages_ok, missing_packages = check_required_packages()
    if not packages_ok:
        print(f"   Install missing packages: pip install {' '.join(missing_packages)}")
        all_good = False
    
    print("\n🔍 Testing core imports...")
    if not test_basic_imports():
        all_good = False
    
    print("\n" + "=" * 65)
    if all_good:
        print("🎉 Setup validation PASSED! The Python scraper service should start successfully.")
        print("\nNext steps:")
        print("1. Run: python setup_services.py --validate-only")
        print("2. Start external services if needed")
        print("3. Run: python main.py")
    else:
        print("❌ Setup validation FAILED! Please fix the issues above before starting the service.")
        print("\nCommon fixes:")
        print("1. Install missing packages: pip install -r requirements.txt")
        print("2. Copy .env.template to .env and configure values")
        print("3. Ensure you're in the correct directory (scraper_service/)")
    
    print("=" * 65)
    return 0 if all_good else 1

if __name__ == "__main__":
    exit(main())