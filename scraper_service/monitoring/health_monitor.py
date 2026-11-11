"""
 Health Monitor for Scraper Service

This module provides health monitoring capabilities including:
1. Health check endpoints for all service dependencies
2. Service dependency monitoring with auto-recovery
3. Performance metrics collection and analysis
4. Resource usage tracking with alerting
5. Auto-recovery mechanisms for failed services

Key Features:
- Multi-tier health checking (basic, detailed, deep)
- Circuit breaker patterns for service calls
- Automatic service recovery attempts
- Performance baseline tracking
- Resource usage alerting
- Service dependency mapping
- Health history tracking
"""

import asyncio
import httpx
from transport.http_pool import HttpClientKind, get_client
from datetime import datetime, timezone
from typing import Dict, List, Optional, Any
from dataclasses import dataclass, field
from enum import Enum
from collections import deque
import redis.asyncio as redis

import structlog

logger = structlog.get_logger(__name__)
from config import config
from config import health_status

from monitoring.health.deep_checks import DeepChecksMixin
from monitoring.health.recovery import RecoveryMixin
from monitoring.health.metrics_loops import MetricsLoopsMixin


class ServiceType(str, Enum):
    """Service type enumeration"""
    HTTP_API = "http_api"
    DATABASE = "database"
    CACHE = "cache"
    VECTOR_DB = "vector_db"
    LLM = "llm"
    BROWSER = "browser"
    EXTERNAL = "external"


@dataclass
class ServiceHealth:
    """Service health information"""
    name: str
    service_type: ServiceType
    status: str
    response_time_ms: float = 0.0
    last_check: Optional[datetime] = None
    error_message: Optional[str] = None
    details: Dict[str, Any] = field(default_factory=dict)
    consecutive_failures: int = 0
    last_success: Optional[datetime] = None
    recovery_attempts: int = 0
    max_recovery_attempts: int = 3


@dataclass
class SystemMetrics:
    """System performance metrics"""
    timestamp: datetime
    cpu_percent: float
    memory_percent: float
    memory_used_gb: float
    memory_available_gb: float
    disk_usage_percent: float
    disk_free_gb: float
    load_average: List[float]
    network_bytes_sent: int
    network_bytes_recv: int
    active_connections: int
    uptime_seconds: float
    swap_percent: float = 0.0
    open_files: int = 0


@dataclass
class PerformanceBaseline:
    """Performance baseline for comparison"""
    cpu_baseline: float = 20.0
    memory_baseline: float = 50.0
    response_time_baseline: float = 1000.0
    disk_baseline: float = 80.0
    established: bool = False
    last_updated: Optional[datetime] = None


class HealthMonitor(
    DeepChecksMixin,
    RecoveryMixin,
    MetricsLoopsMixin,
):
    """ health monitoring service"""

    def __init__(self):
        self.services: Dict[str, ServiceHealth] = {}
        self.redis_client: Optional[redis.Redis] = None
        self.session: Optional[httpx.AsyncClient] = None
        self.baseline = PerformanceBaseline()

        # Monitoring configuration
        self.check_interval = 30  # seconds
        self.deep_check_interval = 300  # 5 minutes
        self.metrics_retention_hours = 24
        self.alert_thresholds = {
            'cpu_percent': 85.0,
            'memory_percent': 90.0,
            'disk_usage_percent': 90.0,
            'response_time_ms': 5000.0,
            'consecutive_failures': 3
        }

        # Performance tracking
        self.metrics_history = deque(maxlen=1000)
        self.health_history = deque(maxlen=500)
        self.alerts = deque(maxlen=100)

        # Recovery mechanisms
        self.recovery_strategies = {
            'redis': self._recover_redis,
            'qdrant': self._recover_qdrant,
            'llm': self._recover_llm,
            'flaresolverr': self._recover_flaresolverr,
            'aspnet': self._recover_aspnet
        }

        # Service definitions
        self._initialize_service_definitions()

        # Background tasks
        self._monitoring_task = None
        self._deep_check_task = None
        self._cleanup_task = None

    def _initialize_service_definitions(self):
        """Initialize service health monitoring definitions"""
        services_config = {
            'redis': {
                'service_type': ServiceType.CACHE,
                'url': config.get('REDIS_URL'),
                'health_endpoint': None,  # Direct connection check
                'max_recovery_attempts': 5
            },
            'qdrant': {
                'service_type': ServiceType.VECTOR_DB,
                'url': config.get('QDRANT_URL'),
                'health_endpoint': '/',
                'max_recovery_attempts': 3
            },
            # Only monitor LLM if it's actually available (optional service)
            # Will be added during initialize() if service responds
            'aspnet': {
                'service_type': ServiceType.HTTP_API,
                'url': config.get('ASPNET_BASE_URL'),
                'health_endpoint': '/health',
                'max_recovery_attempts': 2
            }
        }

        # Add FlareSolverr if configured
        flaresolverr_url = config.get('FLARESOLVERR_URL')
        if flaresolverr_url:
            services_config['flaresolverr'] = {
                'service_type': ServiceType.BROWSER,
                'url': flaresolverr_url,
                'health_endpoint': '/health',
                'max_recovery_attempts': 3
            }

        # Initialize service health objects
        for name, conf in services_config.items():
            self.services[name] = ServiceHealth(
                name=name,
                service_type=conf['service_type'],
                status=health_status.Unknown,
                max_recovery_attempts=conf.get('max_recovery_attempts', 3)
            )

    async def initialize(self) -> bool:
        """Initialize the health monitoring service"""
        try:
            # Initialize HTTP session
            self.session = get_client(HttpClientKind.Internal)

            # Initialize Redis client for metrics storage
            try:
                self.redis_client = redis.from_url(
                    config.get('REDIS_URL'),
                    decode_responses=True
                )
                await self.redis_client.ping()
                logger.info("✅ Redis connection established for health monitoring")
            except Exception as e:
                logger.warning(f"Redis not available for health monitoring: {e}")
                self.redis_client = None

            # Check if LLM is available and add to monitoring if it is
            llm_url = config.get('LLM_URL')
            if llm_url:
                try:
                    response = await self.session.get(
                        f"{llm_url}/v1/models",
                        timeout=httpx.Timeout(
                            connect=5.0, read=5.0, write=5.0, pool=5.0,
                        ),
                    )
                    if response.status_code == 200:
                        self.services['llm'] = ServiceHealth(
                            name='llm',
                            service_type=ServiceType.LLM,
                            status=health_status.Unknown,
                            max_recovery_attempts=3
                        )
                        logger.info("✅ LLM service detected and added to monitoring")
                    else:
                        logger.info("ℹ️  LLM service not available - skipping health monitoring")
                except Exception as e:
                    logger.info(f"LLM service not available - skipping health monitoring: {type(e).__name__}")

            # Start monitoring tasks (including baseline establishment in background)
            self._monitoring_task = asyncio.create_task(self._monitoring_loop())
            self._deep_check_task = asyncio.create_task(self._deep_check_loop())
            self._cleanup_task = asyncio.create_task(self._cleanup_loop())
            self._baseline_task = asyncio.create_task(self._establish_baseline())

            logger.info("✅ Health monitoring service initialized")
            return True

        except Exception as e:
            logger.error(f"Failed to initialize health monitoring service: {e}")
            return False

    async def get_health_status(self, check_type: str = "basic") -> Dict[str, Any]:
        """
        Get health status

        Args:
        check_type: "basic", "detailed", or "deep"
        """
        try:
            if check_type == "deep":
                await self._perform_deep_health_checks()
            elif check_type == "detailed":
                await self._perform_detailed_health_checks()
            else:
                await self._perform_basic_health_checks()

            # Calculate overall health
            overall_status = self._calculate_overall_health()

            # Get system metrics
            system_metrics = await self._collect_system_metrics()

            # Get service statuses
            service_statuses = {
                name: {
                    'status': service.status_code,
                    'response_time_ms': service.response_time_ms,
                    'last_check': service.last_check.isoformat() if service.last_check else None,
                    'error_message': service.error_message,
                    'consecutive_failures': service.consecutive_failures,
                    'recovery_attempts': service.recovery_attempts,
                    'details': service.details
                }
                for name, service in self.services.items()
            }

            # Get recent alerts
            recent_alerts = list(self.alerts)[-10:]  # Last 10 alerts

            health_report = {
                'overall_status': overall_status,
                'check_type': check_type,
                'timestamp': datetime.now(timezone.utc).isoformat(),
                'system_metrics': {
                    'cpu_percent': system_metrics.cpu_percent,
                    'memory_percent': system_metrics.memory_percent,
                    'memory_used_gb': system_metrics.memory_used_gb,
                    'disk_usage_percent': system_metrics.disk_usage_percent,
                    'disk_free_gb': system_metrics.disk_free_gb,
                    'load_average': system_metrics.load_average,
                    'uptime_seconds': system_metrics.uptime_seconds,
                    'active_connections': system_metrics.active_connections,
                    'swap_percent': system_metrics.swap_percent
                },
                'services': service_statuses,
                'performance_baseline': {
                    'established': self.baseline.established,
                    'cpu_baseline': self.baseline.cpu_baseline,
                    'memory_baseline': self.baseline.memory_baseline,
                    'response_time_baseline': self.baseline.response_time_baseline,
                    'last_updated': self.baseline.last_updated.isoformat() if self.baseline.last_updated else None
                },
                'alerts': [
                    {
                        'timestamp': alert['timestamp'],
                        'level': alert['level'],
                        'message': alert['message'],
                        'component': alert['component']
                    }
                    for alert in recent_alerts
                ],
                'healthy_services': len([s for s in self.services.values() if s.status_code == health_status.Healthy]),
                'total_services': len(self.services),
                'degraded_services': len([s for s in self.services.values() if s.status_code == health_status.Degraded]),
                'unhealthy_services': len([s for s in self.services.values() if s.status_code == health_status.Unhealthy])
            }

            # Store health report in Redis if available
            if self.redis_client:
                await self._store_health_report(health_report)

            return health_report

        except Exception as e:
            logger.error(f"Failed to get health status: {e}")
            return {
                'overall_status': health_status.Unknown,
                'error': str(e),
                'timestamp': datetime.now(timezone.utc).isoformat()
            }

    async def shutdown(self):
        """Shutdown the health monitoring service"""
        try:
            logger.info("🛑 Shutting down health monitoring service")

            # Cancel background tasks
            if self._monitoring_task:
                self._monitoring_task.cancel()
            if self._deep_check_task:
                self._deep_check_task.cancel()
            if self._cleanup_task:
                self._cleanup_task.cancel()

            # Close connections
            # session is shared; lifecycle owned by transport.http_pool.close_all()
            if self.redis_client:
                await self.redis_client.close()

            logger.info("✅ Health monitoring service shut down")

        except Exception as e:
            logger.error(f"Error during health monitor shutdown: {e}")


# Global health monitor instance
health_monitor = HealthMonitor()


def get_health_monitor() -> HealthMonitor:
    """Get the global health monitor instance"""
    return health_monitor


async def initialize_health_monitor() -> bool:
    """Initialize the health monitoring service"""
    return await health_monitor.initialize()


__all__ = [
    "ServiceType",
    "ServiceHealth",
    "SystemMetrics",
    "PerformanceBaseline",
    "HealthMonitor",
    "health_monitor",
    "get_health_monitor",
    "initialize_health_monitor",
]
