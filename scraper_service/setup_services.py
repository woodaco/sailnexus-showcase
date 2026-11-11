#!/usr/bin/env python3
"""
 service setup and validation script for SailNexus Python Scraper Service.
Validates and sets up all external dependencies including Docker services, local LLM servers, and database connections.
"""

import os
import sys
import asyncio
import logging
import argparse
import subprocess
import platform
from typing import Optional
from dataclasses import dataclass
from urllib.parse import urlparse

import httpx

from transport.http_pool import HttpClientKind, get_client
import psutil
from dotenv import load_dotenv

from defaults import DEFAULT_LLM_URL
from constants.config_keys import ConfigKeys

# Default Redis port when the URL has no explicit port component.
_DEFAULT_REDIS_PORT = 6379
# Conversion factor: bytes -> gigabytes (1024^3).
_BYTES_PER_GB = 1024 ** 3
# System resource recommendations.
_MIN_MEMORY_GB = 4
_MIN_DISK_GB = 5
# Minimum supported Python version (matches validate_setup.py floor).
_MIN_PYTHON_VERSION: tuple[int, int] = (3, 9)

# Load environment variables
load_dotenv()

# Configure logging
logging.basicConfig(
    level=logging.INFO,
    format='%(asctime)s - %(levelname)s - %(message)s',
    handlers=[
        logging.StreamHandler(),
        logging.FileHandler('setup_services.log')
    ]
)
logger = logging.getLogger(__name__)

@dataclass
class ServiceConfig:
    """Configuration for external service validation"""
    name: str
    url: str
    health_endpoint: str
    required: bool = True
    timeout: int = 30
    docker_service: Optional[str] = None
    install_command: Optional[str] = None
    description: str = ""

class ServiceValidator:
    """Validates and manages external service dependencies"""
    
    def __init__(self, validate_only: bool = False):
        self.validate_only = validate_only
        self.services = self._get_service_configs()
        self.results = {}
        
    def _get_service_configs(self) -> list[ServiceConfig]:
        """Get service configurations for bootstrap validation.

        NOTE: Only ASPNET_BASE_URL is validated here because it's the bootstrap config source.
        All other service URLs (LLM server, Redis, Qdrant, FlareSolverr) come from the DATABASE
        and are validated AFTER the main application loads configuration from the .NET API.
        """
        # Only validate the bootstrap config source - the .NET backend
        # All other service URLs come from the database AFTER the app starts
        aspnet_url = os.getenv(ConfigKeys.ASPNET_BASE_URL)
        if not aspnet_url:
            # NO FALLBACK - this is a required bootstrap config
            raise ValueError(
                "ASPNET_BASE_URL environment variable is not set. "
                "This is required for the Python service to fetch configuration from the .NET API. "
                "Set ASPNET_BASE_URL to your ASP.NET Core backend URL (e.g., http://localhost:7106)"
            )

        base_configs = [
            ServiceConfig(
                name="ASP.NET Core Backend (Config Source)",
                url=aspnet_url,
                health_endpoint="/api/health",
                required=True,
                description="Main application backend API - SOURCE OF ALL CONFIGURATION"
            )
        ]

        # NOTE: We do NOT validate local LLM server, Redis, Qdrant, FlareSolverr here!
        # Those URLs come from the database and are validated by the main app
        # after it loads configuration via load_from_database()

        return base_configs
    
    async def validate_http_service(self, service: ServiceConfig) -> tuple[bool, str]:
        """Validate HTTP-based service availability"""
        try:
            url = service.url.rstrip('/') + service.health_endpoint

            client = get_client(HttpClientKind.Internal)
            response = await client.get(
                url,
                timeout=httpx.Timeout(
                    connect=min(5.0, service.timeout),
                    read=service.timeout,
                    write=min(5.0, service.timeout),
                    pool=min(5.0, service.timeout),
                ),
            )
            if response.status_code == 200:
                return True, f"Service healthy (HTTP {response.status_code})"
            else:
                return False, f"Service returned HTTP {response.status_code}"

        except httpx.ConnectError:
            return False, "Connection refused - service not running"
        except httpx.TimeoutException:
            return False, f"Timeout after {service.timeout}s"
        except Exception as e:
            return False, f"Error: {str(e)}"
    
    async def validate_redis_service(self, service: ServiceConfig) -> tuple[bool, str]:
        """Validate Redis service availability"""
        try:
            import redis.asyncio as redis
            
            # Parse Redis URL
            parsed = urlparse(service.url)
            host = parsed.hostname or 'localhost'
            port = parsed.port or _DEFAULT_REDIS_PORT
            
            client = redis.Redis(host=host, port=port, decode_responses=True)
            result = await client.ping()
            await client.aclose()
            
            if result:
                return True, "Redis service healthy"
            else:
                return False, "Redis ping failed"
                
        except ImportError:
            return False, "Redis client not available - install with: pip install redis"
        except Exception as e:
            return False, f"Redis error: {str(e)}"
    
    async def validate_postgresql_service(self, service: ServiceConfig) -> tuple[bool, str]:
        """
        Stub for PostgreSQL service validation.

        The Python scraper service does NOT connect to PostgreSQL directly.
        All database access is handled by the .NET backend via ASPNET_BASE_URL.
        This method exists only for interface compatibility with validate_service().
        """
        return False, "PostgreSQL validation not applicable - Python service uses .NET API for all data access"
    
    def check_docker_service(self, service_name: str) -> tuple[bool, str]:
        """Check if Docker service is running"""
        try:
            result = subprocess.run(
                ["docker", "ps", "--filter", f"name={service_name}", "--format", "{{.Status}}"],
                capture_output=True,
                text=True,
                timeout=10
            )
            
            if result.returncode == 0 and result.stdout.strip():
                status = result.stdout.strip()
                if "Up" in status:
                    return True, f"Docker service running: {status}"
                else:
                    return False, f"Docker service not healthy: {status}"
            else:
                return False, f"Docker service '{service_name}' not found"
                
        except subprocess.TimeoutExpired:
            return False, "Docker command timeout"
        except FileNotFoundError:
            return False, "Docker not installed or not in PATH"
        except Exception as e:
            return False, f"Docker check error: {str(e)}"
    
    def check_docker_availability(self) -> tuple[bool, str]:
        """Check if Docker is available and running"""
        try:
            result = subprocess.run(
                ["docker", "version", "--format", "{{.Server.Version}}"],
                capture_output=True,
                text=True,
                timeout=10
            )
            
            if result.returncode == 0:
                version = result.stdout.strip()
                return True, f"Docker available: {version}"
            else:
                return False, "Docker daemon not running"
                
        except FileNotFoundError:
            return False, "Docker not installed"
        except Exception as e:
            return False, f"Docker error: {str(e)}"
    
    async def start_docker_service(self, service: ServiceConfig) -> bool:
        """Start a Docker service if not running"""
        if self.validate_only:
            logger.info(f"Validate-only mode: Would start {service.docker_service}")
            return False
            
        if not service.docker_service or not service.install_command:
            return False
            
        logger.info(f"Starting Docker service: {service.docker_service}")
        
        try:
            # Stop existing container if present
            subprocess.run(
                ["docker", "stop", service.docker_service],
                capture_output=True,
                timeout=30
            )
            subprocess.run(
                ["docker", "rm", service.docker_service],
                capture_output=True,
                timeout=30
            )
            
            # Start new container
            result = subprocess.run(
                service.install_command.split(),
                capture_output=True,
                text=True,
                timeout=120
            )
            
            if result.returncode == 0:
                logger.info(f"Started {service.docker_service} successfully")
                # Wait for service to be ready
                await asyncio.sleep(10)
                return True
            else:
                logger.error(f"Failed to start {service.docker_service}: {result.stderr}")
                return False
                
        except Exception as e:
            logger.error(f"Error starting {service.docker_service}: {e}")
            return False
    
    async def validate_service(self, service: ServiceConfig) -> tuple[bool, str]:
        """Validate a single service"""
        logger.info(f"Validating {service.name}...")
        
        # Special handling for different service types
        if "redis" in service.name.lower():
            return await self.validate_redis_service(service)
        elif "postgresql" in service.name.lower():
            return await self.validate_postgresql_service(service)
        else:
            return await self.validate_http_service(service)
    
    async def validate_all_services(self) -> dict[str, tuple[bool, str]]:
        """Validate all configured services"""
        logger.info("Starting service validation...")
        
        # Check Docker availability first
        docker_available, docker_status = self.check_docker_availability()
        logger.info(f"Docker status: {docker_status}")
        
        results = {}
        
        for service in self.services:
            # Check if Docker service is running first
            if service.docker_service and docker_available:
                docker_running, docker_msg = self.check_docker_service(service.docker_service)
                if not docker_running and not self.validate_only:
                    logger.warning(f"{service.name} Docker service not running: {docker_msg}")
                    if await self.start_docker_service(service):
                        logger.info(f"Successfully started {service.docker_service}")
                    else:
                        logger.error(f"Failed to start {service.docker_service}")
            
            # Validate service functionality
            is_healthy, message = await self.validate_service(service)
            results[service.name] = (is_healthy, message)
            
            status = "✓" if is_healthy else "✗"
            level = logging.INFO if is_healthy else logging.ERROR if service.required else logging.WARNING
            logger.log(level, f"{status} {service.name}: {message}")
            
            # Store detailed results
            self.results[service.name] = {
                'healthy': is_healthy,
                'message': message,
                'required': service.required,
                'url': service.url,
                'description': service.description
            }
        
        return results
    
    def print_summary(self):
        """Print validation summary"""
        logger.info("")
        logger.info("=" * 80)
        logger.info("SERVICE VALIDATION SUMMARY")
        logger.info("=" * 80)

        healthy_required = 0
        total_required = 0
        healthy_optional = 0
        total_optional = 0

        for service_name, result in self.results.items():
            status = "HEALTHY" if result['healthy'] else "UNHEALTHY"
            req_status = "REQUIRED" if result['required'] else "OPTIONAL"

            logger.info(f"{status:<12} {req_status:<10} {service_name}")
            logger.info(f"             URL: {result['url']}")
            logger.info(f"             Status: {result['message']}")
            logger.info(f"             Description: {result['description']}")
            logger.info("")

            if result['required']:
                total_required += 1
                if result['healthy']:
                    healthy_required += 1
            else:
                total_optional += 1
                if result['healthy']:
                    healthy_optional += 1

        logger.info(f"Required services: {healthy_required}/{total_required} healthy")
        logger.info(f"Optional services: {healthy_optional}/{total_optional} healthy")

        if healthy_required == total_required:
            logger.info("All required services are healthy. Python scraper service can start.")
        else:
            logger.error(f"{total_required - healthy_required} required services are unhealthy.")
            logger.error("Please fix the unhealthy required services before starting the scraper.")

        logger.info("=" * 80)
    
    def generate_setup_commands(self):
        """Generate setup commands for missing services"""
        logger.info("")
        logger.info("SETUP COMMANDS FOR MISSING SERVICES:")
        logger.info("-" * 50)

        for service_name, result in self.results.items():
            if not result['healthy']:
                service = next(s for s in self.services if s.name == service_name)
                if service.install_command:
                    logger.info(f"{service_name}:")
                    logger.info(f"  Command: {service.install_command}")
                elif service.docker_service:
                    logger.info(f"{service_name}:")
                    logger.info(f"  Start with Docker Compose: docker-compose up -d {service.docker_service}")
                else:
                    logger.info(f"{service_name}:")
                    logger.info("  Manual setup required - check service documentation")

def check_local_llm() -> None:
    """Verify local LLM server is running and models are available.
    This only checks connectivity to any OpenAI-compatible server.
    """
    from config import config
    logger.info("Checking local LLM server availability...")

    import httpx
    llm_url = config.get("LLM_URL", DEFAULT_LLM_URL)
    try:
        response = httpx.get(
            f"{llm_url}/v1/models",
            timeout=httpx.Timeout(connect=5.0, read=10.0, write=5.0, pool=5.0),
        )
        if response.status_code == 200:
            data = response.json()
            models = [m.get("id", "") for m in data.get("data", [])]
            logger.info(f"✓ Local LLM server is running with {len(models)} model(s) loaded")
            for model in models:
                logger.info(f"  - {model}")
        else:
            logger.warning(f"✗ Local LLM server returned HTTP {response.status_code}")
    except Exception as e:
        logger.warning(f"✗ Cannot connect to local LLM server at {llm_url}: {e}")
        logger.info("  Ensure your local LLM server is running and a model is loaded.")

def validate_environment_variables() -> bool:
    """Validate required BOOTSTRAP environment variables.

    NOTE: Only bootstrap variables are validated here.
    All service URLs (LLM_URL, REDIS_URL, QDRANT_URL, FLARESOLVERR_URL)
    come from the DATABASE and are NOT required in environment variables.
    """
    logger.info("Validating bootstrap environment variables...")

    # Only bootstrap vars are required - service URLs come from database
    required_vars = {
        'ASPNET_BASE_URL': 'ASP.NET Core backend URL (config source)',
        'PYTHON_SCRAPER_API_KEY': 'API key for authentication',
        'REQUEST_SIGNING_SECRET': 'Secret for request signing'
    }

    # These are informational only - NOT required in env (they come from database)
    database_vars = [
        'LLM_URL', 'REDIS_URL', 'QDRANT_URL', 'FLARESOLVERR_URL'
    ]

    missing_vars = []

    for var, description in required_vars.items():
        value = os.getenv(var)
        if not value or value.strip() == '':
            missing_vars.append(f"{var} ({description})")
        else:
            # Mask sensitive values
            if 'KEY' in var or 'SECRET' in var:
                display = value[:8] + '...' if len(value) > 8 else '***'
            else:
                display = value[:30] + '...' if len(value) > 30 else value
            logger.info(f"✓ {var}: {display}")

    # Check if any database vars are set (informational only)
    for var in database_vars:
        value = os.getenv(var)
        if value and value.strip():
            logger.warning(f"⚠ {var} is set in environment but will be IGNORED - value comes from DATABASE")

    if missing_vars:
        logger.error("Missing required bootstrap environment variables:")
        for var in missing_vars:
            logger.error(f"  ✗ {var}")
        logger.error("Please update your .env file with the required bootstrap values.")
        logger.info("NOTE: Service URLs (LLM_URL, REDIS_URL, etc.) come from the DATABASE, not .env")
        return False

    logger.info("✓ All required bootstrap environment variables are set")
    return True

def check_system_requirements() -> bool:
    """Check system requirements"""
    logger.info("Checking system requirements...")
    
    # Check Python version
    python_version = sys.version_info
    if python_version < _MIN_PYTHON_VERSION:
        min_str = f"{_MIN_PYTHON_VERSION[0]}.{_MIN_PYTHON_VERSION[1]}"
        logger.error(f"Python {min_str}+ required, found {python_version.major}.{python_version.minor}")
        return False

    logger.info(f"✓ Python {python_version.major}.{python_version.minor}.{python_version.micro}")

    # Check available memory
    memory = psutil.virtual_memory()
    memory_gb = memory.total / _BYTES_PER_GB

    if memory_gb < _MIN_MEMORY_GB:
        logger.warning(f"Low memory: {memory_gb:.1f}GB (recommended: 8GB+)")
    else:
        logger.info(f"✓ Memory: {memory_gb:.1f}GB available")

    # Check disk space
    disk = psutil.disk_usage('.')
    disk_gb = disk.free / _BYTES_PER_GB

    if disk_gb < _MIN_DISK_GB:
        logger.warning(f"Low disk space: {disk_gb:.1f}GB free (recommended: 10GB+)")
    else:
        logger.info(f"✓ Disk space: {disk_gb:.1f}GB free")
    
    return True

async def main():
    """Main setup and validation routine"""
    parser = argparse.ArgumentParser(description="Setup and validate SailNexus Python Scraper Service")
    parser.add_argument("--validate-only", action="store_true", help="Only validate services, don't start them")
    parser.add_argument("--check-llm", action="store_true", help="Check local LLM server connectivity and models")
    parser.add_argument("--skip-docker", action="store_true", help="Skip Docker service validation")
    parser.add_argument("--env-check", action="store_true", help="Only check environment variables")
    
    args = parser.parse_args()
    
    logger.info("SailNexus Python Scraper Service Setup")
    logger.info("=" * 60)
    
    # Check system requirements
    if not check_system_requirements():
        sys.exit(1)
    
    # Validate environment variables
    if not validate_environment_variables():
        sys.exit(1)
    
    if args.env_check:
        logger.info("Environment variable check complete.")
        return
    
    # Check local LLM server if requested
    if args.check_llm:
        check_local_llm()
    
    # Validate services
    validator = ServiceValidator(validate_only=args.validate_only)
    results = await validator.validate_all_services()
    
    # Print summary
    validator.print_summary()
    
    # Generate setup commands for missing services
    unhealthy_services = [name for name, (healthy, _) in results.items() if not healthy]
    if unhealthy_services and not args.validate_only:
        validator.generate_setup_commands()
    
    # Check if we can start the service
    required_services = [s for s in validator.services if s.required]
    unhealthy_required = [s.name for s in required_services if not results.get(s.name, (False, ""))[0]]
    
    if unhealthy_required:
        logger.error(f"Cannot start service: {len(unhealthy_required)} required services unhealthy")
        sys.exit(1)
    else:
        logger.info("✓ All required services are healthy. Service can start.")

if __name__ == "__main__":
    if platform.system() == "Windows":
        # Windows-specific asyncio setup
        asyncio.set_event_loop_policy(asyncio.WindowsProactorEventLoopPolicy())
    
    asyncio.run(main())