"""Core :class:`ServiceValidator` class and module-level convenience helpers."""

import asyncio
import logging
import time
from datetime import datetime
from typing import Any, Callable, Dict, Optional, Tuple

from config import config
from integrations.anti_bot import FlareSolverrClient
from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
from models.enums import ServiceStatus
from transport import get_transport

from .checks import ChecksMixin
from .monitoring import MonitoringMixin
from .recovery import RecoveryMixin
from .types import ServiceCriticality, ServiceHealth, SystemHealth

logger = logging.getLogger(__name__)


class ServiceValidator(ChecksMixin, RecoveryMixin, MonitoringMixin):
    """ service health validator with auto-recovery"""

    def __init__(self, enable_auto_recovery: bool = True, check_interval: int = 60):
        self.enable_auto_recovery = enable_auto_recovery
        self.check_interval = check_interval
        self.services: Dict[str, ServiceHealth] = {}
        self.recovery_strategies: Dict[str, Callable] = {}
        self.service_clients: Dict[str, Any] = {}
        self.monitoring_task: Optional[asyncio.Task] = None
        self.startup_complete = False
        self.runtime_checks_enabled = True

        # Recovery configuration
        self.max_recovery_attempts = 3
        self.recovery_timeout = 300  # 5 minutes
        self.failure_threshold = 3

        # Initialize service definitions
        self._initialize_service_definitions()

        # Health check cache
        self._health_cache: Dict[str, Tuple[ServiceHealth, float]] = {}
        self._cache_ttl = 10  # seconds

        logger.info("ServiceValidator initialized with auto-recovery: %s", enable_auto_recovery)

    def _initialize_service_definitions(self):
        """Initialize service definitions and clients"""

        # NOTE: SQL Server is NOT monitored here - Python communicates with ASP.NET via HTTP only.
        # All database operations are handled by the ASP.NET backend.
        # The Python scraper should NEVER connect directly to SQL Server.

        # ASP.NET Core Backend - CRITICAL for Python service
        aspnet_url = config.get('ASPNET_BASE_URL')
        self.services['aspnet'] = ServiceHealth(
            name="ASP.NET Backend",
            status=ServiceStatus.UNKNOWN,
            criticality=ServiceCriticality.CRITICAL,
            url=aspnet_url,
            response_time_ms=None,
            last_check=datetime.now(),
            error_message=None,
            consecutive_failures=0,
            recovery_attempts=0,
            metadata={'type': 'api', 'framework': 'aspnet-core'}
        )

        # FlareSolverr
        flaresolverr_url = config.get('FLARESOLVERR_URL')
        self.services['flaresolverr'] = ServiceHealth(
            name="FlareSolverr",
            status=ServiceStatus.UNKNOWN,
            criticality=ServiceCriticality.IMPORTANT,
            url=flaresolverr_url,
            response_time_ms=None,
            last_check=datetime.now(),
            error_message=None,
            consecutive_failures=0,
            recovery_attempts=0,
            metadata={'type': 'proxy', 'purpose': 'cloudflare_bypass'}
        )

        # LLM Service
        llm_url = config.get('LLM_URL')
        self.services['llm'] = ServiceHealth(
            name="LLM Service",
            status=ServiceStatus.UNKNOWN,
            criticality=ServiceCriticality.OPTIONAL,
            url=llm_url,
            response_time_ms=None,
            last_check=datetime.now(),
            error_message=None,
            consecutive_failures=0,
            recovery_attempts=0,
            metadata={'type': 'llm', 'model': config.get('LLM_MODEL')}
        )

        # Qdrant Vector Database
        qdrant_url = config.get('QDRANT_URL')
        self.services['qdrant'] = ServiceHealth(
            name="Qdrant Vector DB",
            status=ServiceStatus.UNKNOWN,
            criticality=ServiceCriticality.OPTIONAL,
            url=qdrant_url,
            response_time_ms=None,
            last_check=datetime.now(),
            error_message=None,
            consecutive_failures=0,
            recovery_attempts=0,
            metadata={'type': 'vector_db', 'purpose': 'semantic_search'}
        )

        # Redis (optional)
        redis_url = config.get('REDIS_URL')
        if redis_url:
            self.services['redis'] = ServiceHealth(
                name="Redis Cache",
                status=ServiceStatus.UNKNOWN,
                criticality=ServiceCriticality.ENHANCEMENT,
                url=redis_url,
                response_time_ms=None,
                last_check=datetime.now(),
                error_message=None,
                consecutive_failures=0,
                recovery_attempts=0,
                metadata={'type': 'cache', 'purpose': 'performance'}
            )

        # Initialize service clients
        self._initialize_service_clients()

        # Register recovery strategies
        self._register_recovery_strategies()

    def _initialize_service_clients(self):
        """Initialize service clients for health checks"""
        try:
            # Only initialize clients if URLs are available
            if self.services['aspnet'].url:
                self.service_clients['aspnet'] = get_aspnet_client()

            if self.services['flaresolverr'].url:
                self.service_clients['flaresolverr'] = FlareSolverrClient(
                    base_url=self.services['flaresolverr'].url
                )

            if self.services['llm'].url:
                self.service_clients['llm'] = get_transport()

        except Exception as e:
            logger.warning(f"Failed to initialize some service clients: {e}")

    async def startup_validation(self, timeout: int = 120, fail_on_critical: bool = False) -> SystemHealth:
        """
        Perform startup validation

        Args:
        timeout: Maximum time to wait for all services
        fail_on_critical: Whether to fail if critical services are down

        Returns:
        SystemHealth object with validation results
        """
        logger.info("Starting comprehensive service validation...")
        start_time = time.time()

        # Check all services concurrently
        tasks = []
        for service_name in self.services.keys():
            task = asyncio.create_task(self._check_service_health(service_name))
            tasks.append((service_name, task))

        # Wait for all checks with timeout
        completed_tasks = []
        try:
            completed_tasks = await asyncio.wait_for(
                asyncio.gather(*[task for _, task in tasks], return_exceptions=True),
                timeout=timeout
            )
        except asyncio.TimeoutError:
            logger.warning(f"Service validation timed out after {timeout}s")
            # Cancel pending tasks
            for _, task in tasks:
                if not task.done():
                    task.cancel()

        # Process results
        for i, (service_name, _) in enumerate(tasks):
            if i < len(completed_tasks) and not isinstance(completed_tasks[i], Exception):
                self.services[service_name] = completed_tasks[i]
            else:
                # Mark as unknown if check failed or timed out
                self.services[service_name].status = ServiceStatus.UNKNOWN
                self.services[service_name].error_message = "Health check timed out or failed"

        # Determine overall system health
        overall_status = self._calculate_overall_status()

        # Check if we can proceed
        critical_failures = [
            name for name, service in self.services.items()
            if service.criticality == ServiceCriticality.CRITICAL and service.status != ServiceStatus.HEALTHY
        ]

        if critical_failures and fail_on_critical:
            error_msg = f"Critical services failed: {', '.join(critical_failures)}"
            logger.error(error_msg)
            raise RuntimeError(error_msg)
        elif critical_failures:
            logger.warning(f"Critical services unavailable but continuing: {', '.join(critical_failures)}")

        self.startup_complete = True
        validation_time = time.time() - start_time

        logger.info(f"Service validation completed in {validation_time:.2f}s")
        logger.info(f"Overall status: {overall_status.value}")

        # Log service status summary
        for name, service in self.services.items():
            status_emoji = {
                ServiceStatus.HEALTHY: "✅",
                ServiceStatus.DEGRADED: "⚠️",
                ServiceStatus.UNHEALTHY: "❌",
                ServiceStatus.UNKNOWN: "❓",
                ServiceStatus.RECOVERING: "🔄",
                ServiceStatus.DISABLED: "⏸️"
            }.get(service.status, "❓")

            logger.info(f"  {status_emoji} {service.name}: {service.status.value}")
            if service.error_message:
                logger.info(f"    Error: {service.error_message}")

        return SystemHealth(
            overall_status=overall_status,
            services=self.services.copy(),
            last_update=datetime.now(),
            startup_complete=self.startup_complete,
            runtime_checks_enabled=self.runtime_checks_enabled
        )

    async def _check_service_health(self, service_name: str) -> ServiceHealth:
        """Check health of a specific service"""
        service = self.services[service_name]
        start_time = time.time()

        # Check cache first
        cached_result = self._get_cached_health(service_name)
        if cached_result:
            return cached_result

        try:
            if service_name == 'aspnet':
                health = await self._check_aspnet_health()
            elif service_name == 'flaresolverr':
                health = await self._check_flaresolverr_health()
            elif service_name == 'llm':
                health = await self._check_llm_health()
            elif service_name == 'qdrant':
                health = await self._check_qdrant_health()
            elif service_name == 'redis':
                health = await self._check_redis_health()
            else:
                health = service
                health.status = ServiceStatus.UNKNOWN
                health.error_message = f"Unknown service: {service_name}"

            # Update timing
            health.response_time_ms = (time.time() - start_time) * 1000
            health.last_check = datetime.now()

            # Update failure tracking
            if health.status == ServiceStatus.HEALTHY:
                health.consecutive_failures = 0
            else:
                health.consecutive_failures += 1

            # Cache result
            self._cache_health(service_name, health)

            return health

        except Exception as e:
            logger.error(f"Health check failed for {service_name}: {e}")
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = str(e)
            service.response_time_ms = (time.time() - start_time) * 1000
            service.last_check = datetime.now()
            service.consecutive_failures += 1
            return service


# Global instance
_service_validator: Optional[ServiceValidator] = None


def get_service_validator() -> ServiceValidator:
    """Get global service validator instance"""
    global _service_validator
    if _service_validator is None:
        _service_validator = ServiceValidator()
    return _service_validator


async def validate_startup(timeout: int = 120, fail_on_critical: bool = False) -> SystemHealth:
    """Convenience function for startup validation"""
    validator = get_service_validator()
    return await validator.startup_validation(timeout=timeout, fail_on_critical=fail_on_critical)


async def start_monitoring():
    """Convenience function to start runtime monitoring"""
    validator = get_service_validator()
    await validator.start_runtime_monitoring()


async def stop_monitoring():
    """Convenience function to stop runtime monitoring"""
    validator = get_service_validator()
    await validator.stop_runtime_monitoring()


def get_system_health() -> SystemHealth:
    """Convenience function to get system health"""
    validator = get_service_validator()
    return validator.get_system_health()


def is_system_ready() -> bool:
    """Convenience function to check if system is ready"""
    validator = get_service_validator()
    return validator.is_system_ready()
