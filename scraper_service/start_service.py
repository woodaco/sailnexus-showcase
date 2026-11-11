#!/usr/bin/env python3
"""
Startup wrapper for Python Scraper Service
Provides graceful error handling and fallback mechanisms
"""

import os
import sys
import logging
import platform
import subprocess
from pathlib import Path
from typing import Any

# Minimum supported Python version. Hard floor for the runtime —
# anything older lacks features the codebase relies on (typing
# generics, asyncio improvements).
MIN_PYTHON_VERSION: tuple[int, int] = (3, 8)

# Configure basic logging for startup phase
logging.basicConfig(
    level=logging.INFO,
    format='%(asctime)s - %(levelname)s - %(message)s',
    handlers=[logging.StreamHandler()]
)
logger = logging.getLogger(__name__)

def print_banner() -> None:
    """Print startup banner"""
    logger.info("=" * 60)
    logger.info("Python Scraper Service Startup Wrapper")
    logger.info("=" * 60)
    logger.info(f"Python: {sys.version}")
    logger.info(f"Platform: {platform.platform()}")
    logger.info(f"Working Directory: {os.getcwd()}")
    logger.info(f"Script Location: {Path(__file__).parent.absolute()}")
    logger.info("=" * 60)

def check_python_version() -> bool:
    """Check if Python version is compatible"""
    try:
        if sys.version_info < MIN_PYTHON_VERSION:
            min_str = f"{MIN_PYTHON_VERSION[0]}.{MIN_PYTHON_VERSION[1]}"
            logger.error(f"Python {min_str}+ required, found {sys.version}")
            logger.error(f"Please upgrade Python to {min_str} or higher")
            return False
        logger.info(f"Python version: {sys.version_info.major}.{sys.version_info.minor}.{sys.version_info.micro}")
        return True
    except Exception as e:
        logger.error(f"Failed to check Python version: {e}")
        return False

def check_critical_imports() -> dict[str, Any]:
    """Check availability of critical imports"""
    import_results = {
        'fastapi': {'available': False, 'error': None},
        'uvicorn': {'available': False, 'error': None},
        'asyncio': {'available': False, 'error': None},
        'logging': {'available': False, 'error': None},
        'os': {'available': False, 'error': None},
    }
    
    # Test critical imports
    critical_imports = [
        ('fastapi', 'fastapi'),
        ('uvicorn', 'uvicorn'),
        ('asyncio', 'asyncio'),
        ('logging', 'logging'),
        ('os', 'os'),
    ]
    
    for name, module in critical_imports:
        try:
            __import__(module)
            import_results[name]['available'] = True
            logger.info(f"{name}: Available")
        except ImportError as e:
            import_results[name]['error'] = str(e)
            logger.error(f"{name}: {e}")
        except Exception as e:
            import_results[name]['error'] = str(e)
            logger.warning(f"{name}: Unexpected error - {e}")
    
    return import_results

def check_optional_imports() -> dict[str, Any]:
    """Check availability of optional imports"""
    optional_results = {
        'dotenv': {'available': False, 'error': None},
        'requests': {'available': False, 'error': None},
        'crawl4ai': {'available': False, 'error': None},
    }
    
    optional_imports = [
        ('dotenv', 'dotenv'),
        ('requests', 'requests'),
        ('crawl4ai', 'crawl4ai'),
    ]

    logger.info("Checking optional dependencies...")
    for name, module in optional_imports:
        try:
            __import__(module)
            optional_results[name]['available'] = True
            logger.info(f"{name}: Available")
        except ImportError as e:
            optional_results[name]['error'] = str(e)
            logger.warning(f"{name}: {e} (optional)")
        except Exception as e:
            optional_results[name]['error'] = str(e)
            logger.warning(f"{name}: Unexpected error - {e} (optional)")
    
    return optional_results

def check_configuration() -> bool:
    """Check if configuration can be loaded.

    NOTE: Configuration MUST be loaded from the database via the .NET API.
    There are NO FALLBACKS. If configuration fails, the service MUST fail.
    """
    try:
        logger.info("Checking configuration...")

        # Try to import config
        from config import config
        logger.info("Configuration module imported successfully")

        # Test basic configuration access
        env = config.get('ENVIRONMENT')
        if env is None:
            logger.warning("ENVIRONMENT not set, defaulting to 'development'")
            env = 'development'
        logger.info(f"Environment: {env}")

        # Verify ASPNET_BASE_URL is set (required bootstrap config)
        aspnet_url = config.get('ASPNET_BASE_URL')
        if not aspnet_url:
            logger.error("ASPNET_BASE_URL is not set - this is REQUIRED")
            logger.error("Set ASPNET_BASE_URL to your ASP.NET Core backend URL")
            return False
        logger.info(f"ASPNET_BASE_URL: {aspnet_url}")

        # Test service availability checking
        try:
            services = config.get_service_status()
            available_count = sum(1 for status in services.values() if status)
            total_count = len(services)
            logger.info(f"Service discovery: {available_count}/{total_count} services available")
        except Exception as e:
            logger.error(f"Service discovery failed: {e}")
            logger.error("The service cannot start without proper configuration from the database.")
            return False

        return True

    except ImportError as e:
        logger.error(f"Configuration import failed: {e}")
        logger.error("The service cannot start without proper configuration.")
        logger.error("Ensure all dependencies are installed: pip install -r requirements.txt")
        return False
    except Exception as e:
        logger.error(f"Configuration check failed: {e}")
        logger.error("The service cannot start without proper configuration from the database.")
        return False

def install_missing_dependencies(missing_packages: list[str]) -> bool:
    """Attempt to install missing critical dependencies"""
    if not missing_packages:
        return True

    logger.info(f"Attempting to install missing packages: {', '.join(missing_packages)}")

    try:
        # Try pip install
        subprocess.check_call([
            sys.executable, '-m', 'pip', 'install', '--quiet'
        ] + missing_packages)

        logger.info("Successfully installed missing packages")
        return True

    except subprocess.CalledProcessError as e:
        logger.error(f"Failed to install packages: {e}")
        logger.error("Please install manually:")
        logger.error(f"pip install {' '.join(missing_packages)}")
        return False
    except Exception as e:
        logger.error(f"Unexpected error during installation: {e}")
        return False

def start_full_service() -> None:
    """Start the full service.

    NOTE: There is no 'minimal mode'. Configuration is REQUIRED.
    The service must have proper database configuration to start.
    """
    logger.info("Starting full service...")

    try:
        # Import and run the main application
        from main import app
        from config import config
        import uvicorn

        # Get port from config - no hardcoded default
        port = config.get('PORT')
        if port is None:
            port = os.getenv('PYTHON_SERVICE_PORT')
        if port is None:
            logger.error("PORT not configured in database or environment")
            raise ValueError("PORT must be configured in database or set as PYTHON_SERVICE_PORT env var")
        port = int(port)
        logger.info(f"Starting full service on port {port}")

        uvicorn.run(app, host="0.0.0.0", port=port)

    except ImportError as e:
        logger.error(f"Failed to import main application: {e}")
        logger.error("The service cannot start without proper configuration.")
        raise
    except Exception as e:
        logger.error(f"Failed to start service: {e}")
        logger.error("The service cannot start. Check configuration and dependencies.")
        raise

def main() -> int:
    """Main startup logic.

    NOTE: There is no 'minimal mode' or fallback. Configuration is REQUIRED.
    If configuration fails, the service MUST fail.
    """
    try:
        print_banner()

        # Step 1: Check Python version
        if not check_python_version():
            return 1

        # Step 2: Check critical imports
        logger.info("Checking critical dependencies...")
        critical_imports = check_critical_imports()

        # Identify missing critical packages
        missing_critical = []
        for name, result in critical_imports.items():
            if not result['available'] and name in ['fastapi', 'uvicorn']:
                missing_critical.append(name)

        # Try to install missing critical packages
        if missing_critical:
            logger.warning(f"Missing critical packages: {missing_critical}")
            if install_missing_dependencies(missing_critical):
                # Re-check imports after installation
                critical_imports = check_critical_imports()

        # Check if we can proceed
        has_critical_deps = critical_imports['fastapi']['available'] and critical_imports['uvicorn']['available']

        if not has_critical_deps:
            logger.error("Cannot start service: FastAPI and/or Uvicorn not available")
            logger.error("Please install with: pip install fastapi uvicorn")
            return 1

        # Step 3: Check optional imports
        check_optional_imports()

        # Step 4: Check configuration - REQUIRED, NO FALLBACK
        config_ok = check_configuration()
        if not config_ok:
            logger.error("Configuration check failed - cannot start service")
            logger.error("Ensure ASPNET_BASE_URL is set and the .NET backend is accessible")
            return 1

        # Step 5: Start the service
        logger.info("All checks passed - starting service")
        start_full_service()

        return 0

    except KeyboardInterrupt:
        logger.info("Service stopped by user")
        return 0
    except Exception as e:
        logger.critical(f"CRITICAL ERROR: {e}")
        logger.debug("Full traceback:", exc_info=True)
        return 1

if __name__ == "__main__":
    sys.exit(main())