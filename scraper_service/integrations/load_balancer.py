"""
Load Balancer for All Operations
 load balancing with strategy support for scraping, LLM, image processing, and semantic operations.
"""
import asyncio
import logging
import time
import uuid
from dataclasses import dataclass, field
from typing import Dict, Optional, Any
from enum import Enum
from collections import deque

logger = logging.getLogger(__name__)


class OperationType(Enum):
    """Types of operations that can be load balanced.
    NOTE: LLM concurrency is managed by llm_server_balancer (per-server caps).
    There is no OperationType.LLM — it was deleted in the concurrency unification refactor.
    """
    SCRAPING = "scraping"
    IMAGE_DOWNLOAD = "image_download"
    IMAGE_PROCESSING = "image_processing"
    IMAGE_VISION = "image_vision"
    SEMANTIC = "semantic"
    VECTOR = "vector"
    HTTP = "http"
    DATABASE = "database"


class Strategy(Enum):
    """Load balancing strategies matching backend SystemSettings"""
    ROUND_ROBIN = "RoundRobin"
    WEIGHTED_ROUND_ROBIN = "WeightedRoundRobin"
    LEAST_CONNECTIONS = "LeastConnections"
    RESOURCE_BASED = "ResourceBased"
    PERFORMANCE = "Performance"

    @classmethod
    def from_string(cls, value: str) -> 'Strategy':
        """Convert string to enum"""
        if not value:
            return cls.ROUND_ROBIN
        for s in cls:
            if s.value.lower() == value.lower():
                return s
        return cls.ROUND_ROBIN


@dataclass
class OperationMetrics:
    """Metrics for an operation type"""
    total: int = 0
    success: int = 0
    failed: int = 0
    total_duration_ms: float = 0.0
    active: int = 0
    queued: int = 0
    last_request_time: float = 0.0
    recent_durations: deque = field(default_factory=lambda: deque(maxlen=100))
    recent_successes: deque = field(default_factory=lambda: deque(maxlen=100))

    @property
    def success_rate(self) -> float:
        if self.total == 0:
            return 1.0
        return self.success / self.total

    @property
    def avg_duration_ms(self) -> float:
        if not self.recent_durations:
            return 0.0
        return sum(self.recent_durations) / len(self.recent_durations)

    @property
    def recent_success_rate(self) -> float:
        if not self.recent_successes:
            return 1.0
        return sum(self.recent_successes) / len(self.recent_successes)


class Slot:
    """Context manager for load balanced operations"""

    def __init__(self, balancer: 'LoadBalancer', op_type: OperationType, request_id: str):
        self.balancer = balancer
        self.op_type = op_type
        self.request_id = request_id
        self.start_time = time.time()
        self._success: Optional[bool] = None

    async def __aenter__(self):
        return self

    async def __aexit__(self, exc_type, exc_val, exc_tb):
        duration_ms = (time.time() - self.start_time) * 1000
        # If not explicitly marked, success is determined by whether an exception occurred
        success = self._success if self._success is not None else (exc_type is None)
        await self.balancer._release(self.op_type, success, duration_ms)

    def mark_success(self):
        self._success = True

    def mark_failure(self):
        self._success = False


class LoadBalancer:
    """
    load balancer for all long-running operations.
    Supports multiple strategies and operation-specific concurrency limits.
    """

    _instance: Optional['LoadBalancer'] = None
    _initialized: bool = False

    def __new__(cls):
        if cls._instance is None:
            cls._instance = super().__new__(cls)
        return cls._instance

    def __init__(self):
        if self._initialized:
            return
        self._initialized = True

        self._lock = asyncio.Lock()
        self._strategy = Strategy.ROUND_ROBIN
        self._config_loaded = False

        # Default concurrency limits per operation type
        self._limits: Dict[OperationType, int] = {
            OperationType.SCRAPING: 10,
            OperationType.IMAGE_DOWNLOAD: 20,
            OperationType.IMAGE_PROCESSING: 5,
            OperationType.IMAGE_VISION: 3,
            OperationType.SEMANTIC: 3,
            OperationType.VECTOR: 5,
            OperationType.HTTP: 50,
            OperationType.DATABASE: 20,
        }

        # Semaphores created on first use
        self._semaphores: Dict[OperationType, asyncio.Semaphore] = {}

        # Metrics per operation type
        self._metrics: Dict[OperationType, OperationMetrics] = {
            op: OperationMetrics() for op in OperationType
        }

        # Round-robin counters for weighted strategy
        self._rr_counters: Dict[OperationType, int] = {op: 0 for op in OperationType}

        logger.info("LoadBalancer initialized")

    async def load_config(self):
        """Load configuration from system settings"""
        if self._config_loaded:
            return

        try:
            from config import config, get_config

            settings = get_config().system_settings

            # Set strategy from system settings. Pydantic delivers this as
            # a plain string (not an enum), so str() is a no-op for strings
            # and calls __str__ on enum-like values if a future schema
            # change produces one. The old.value attribute access was
            # crashing every boot with AttributeError.
            self._strategy = Strategy.from_string(str(settings.load_balancing_strategy))

            # LLM concurrency is managed exclusively by llm_server_balancer (per-server caps).
            # OperationType.LLM is deleted from load_balancer.
            self._limits[OperationType.SCRAPING] = config.get_int('MAX_CONCURRENT_SCRAPERS', 10)
            self._limits[OperationType.IMAGE_DOWNLOAD] = config.get_int('MAX_CONCURRENT_DOWNLOADS', 20)
            self._limits[OperationType.IMAGE_PROCESSING] = config.get_int('MAX_CONCURRENT_PROCESSING', 5)
            self._limits[OperationType.IMAGE_VISION] = config.get_int('MAX_CONCURRENT_VISION_ANALYSIS', 3)
            self._limits[OperationType.SEMANTIC] = config.get_int('MAX_CONCURRENT_REQUESTS', 3)
            self._limits[OperationType.VECTOR] = config.get_int('MAX_CONCURRENT_REQUESTS', 5)

            # Create semaphores with loaded limits
            for op_type, limit in self._limits.items():
                self._semaphores[op_type] = asyncio.Semaphore(limit)

            self._config_loaded = True
            logger.info(f"LoadBalancer configured: strategy={self._strategy.value}, limits={self._get_limits_dict()}")

        except Exception as e:
            logger.warning(f"Failed to load config: {e}, using defaults")
            self._ensure_semaphores()
            self._config_loaded = True

    def _ensure_semaphores(self):
        """Ensure semaphores exist for all operation types"""
        for op_type, limit in self._limits.items():
            if op_type not in self._semaphores:
                self._semaphores[op_type] = asyncio.Semaphore(limit)

    def _get_limits_dict(self) -> Dict[str, int]:
        """Get limits as a simple dict for logging"""
        return {op.value: limit for op, limit in self._limits.items()}

    async def acquire(
        self,
        op_type: OperationType,
        priority: int = 5,
        estimated_duration_ms: float = 5000,
        timeout: float = 30.0,
        request_id: Optional[str] = None
    ) -> Optional[Slot]:
        """
        Acquire a slot for an operation.
        Returns a Slot context manager if acquired, None if timed out.

        Args:
        op_type: Type of operation
        priority: Priority 1-10 (1=highest, 10=lowest)
        estimated_duration_ms: Estimated operation duration
        timeout: Max time to wait for slot
        request_id: Optional request ID for tracking
        """
        await self.load_config()

        if request_id is None:
            request_id = str(uuid.uuid4())[:8]

        if op_type not in self._semaphores:
            self._semaphores[op_type] = asyncio.Semaphore(self._limits.get(op_type, 5))

        semaphore = self._semaphores[op_type]
        metrics = self._metrics[op_type]

        # Track queued
        async with self._lock:
            metrics.queued += 1

        try:
            # Calculate effective timeout based on strategy
            effective_timeout = self._calculate_timeout(op_type, priority, estimated_duration_ms, timeout)

            # Try to acquire
            try:
                await asyncio.wait_for(semaphore.acquire(), timeout=effective_timeout)
            except asyncio.TimeoutError:
                async with self._lock:
                    metrics.queued -= 1
                logger.warning(f"LoadBalancer timeout for {op_type.value} request {request_id}")
                return None

            # Acquired successfully
            async with self._lock:
                metrics.queued -= 1
                metrics.active += 1
                metrics.total += 1
                metrics.last_request_time = time.time()

            logger.debug(f"Acquired {op_type.value} slot {request_id} "
                        f"(active={metrics.active}/{self._limits[op_type]})")

            return Slot(self, op_type, request_id)

        except Exception as e:
            async with self._lock:
                metrics.queued -= 1
            logger.error(f"Error acquiring slot: {e}")
            return None

    def _calculate_timeout(
        self,
        op_type: OperationType,
        priority: int,
        estimated_duration_ms: float,
        timeout: float
    ) -> float:
        """Calculate effective timeout based on strategy"""
        metrics = self._metrics[op_type]
        max_concurrent = self._limits.get(op_type, 5)
        load_factor = metrics.active / max_concurrent if max_concurrent > 0 else 0

        # Calculate base timeout from strategy
        calculated_timeout = timeout

        if self._strategy == Strategy.ROUND_ROBIN:
            # Simple round robin - fixed timeout
            calculated_timeout = timeout

        elif self._strategy == Strategy.WEIGHTED_ROUND_ROBIN:
            # Higher priority (lower value) = longer timeout
            weight = max(1, 11 - priority)  # priority 1 -> weight 10, priority 10 -> weight 1
            calculated_timeout = timeout * (weight / 10)

        elif self._strategy == Strategy.LEAST_CONNECTIONS:
            # Lower active = full timeout, high active = reduced
            if load_factor < 0.5:
                calculated_timeout = timeout
            elif load_factor < 0.8:
                calculated_timeout = timeout * 0.75
            else:
                calculated_timeout = timeout * 0.5

        elif self._strategy == Strategy.RESOURCE_BASED:
            # Consider estimated duration - shorter operations get priority when loaded
            if load_factor > 0.7:
                duration_factor = 1.0 - min(1.0, estimated_duration_ms / 30000)
                calculated_timeout = timeout * (0.5 + duration_factor * 0.5)
            else:
                calculated_timeout = timeout

        elif self._strategy == Strategy.PERFORMANCE:
            # Reduce timeout if recent success rate is low
            success_rate = metrics.recent_success_rate
            if success_rate < 0.5:
                calculated_timeout = timeout * 0.3
            elif success_rate < 0.8:
                calculated_timeout = timeout * 0.7
            else:
                calculated_timeout = timeout

        # Enforce minimum timeout floor to prevent cascade failures
        if op_type in (OperationType.IMAGE_VISION, OperationType.SEMANTIC):
            min_timeout = 30.0  # Vision/semantic need more time
        else:
            min_timeout = 10.0

        return max(min_timeout, calculated_timeout)

    async def _release(self, op_type: OperationType, success: bool, duration_ms: float):
        """Release a slot and record metrics"""
        if op_type not in self._semaphores:
            return

        self._semaphores[op_type].release()

        async with self._lock:
            metrics = self._metrics[op_type]
            metrics.active = max(0, metrics.active - 1)

            if success:
                metrics.success += 1
                metrics.total_duration_ms += duration_ms
            else:
                metrics.failed += 1

            # Track recent history for performance-based strategy
            metrics.recent_durations.append(duration_ms)
            metrics.recent_successes.append(1 if success else 0)

    def set_limit(self, op_type: OperationType, limit: int):
        """Update concurrency limit for an operation type"""
        if limit < 1:
            limit = 1
        self._limits[op_type] = limit
        self._semaphores[op_type] = asyncio.Semaphore(limit)
        logger.info(f"Updated {op_type.value} limit to {limit}")

    def set_strategy(self, strategy: Strategy):
        """Update load balancing strategy"""
        self._strategy = strategy
        logger.info(f"Updated strategy to {strategy.value}")

    async def reload_config(self):
        """
        Reload configuration from system settings.
        Invalidates all caches and recreates semaphores with new limits.
        """
        logger.info("LoadBalancer: Reloading configuration...")

        # CRITICAL: Invalidate the system_settings_config_provider cache first
        # Otherwise load_config() will get stale cached values
        try:
            from .system_settings_config_provider import invalidate_cache as invalidate_system_settings
            invalidate_system_settings()
            logger.debug("LoadBalancer: Invalidated system_settings cache")
        except Exception as e:
            logger.warning(f"LoadBalancer: Could not invalidate system_settings cache: {e}")

        # Reset our own loaded flag
        self._config_loaded = False

        # Reload config (will fetch fresh values from API)
        await self.load_config()

        logger.info(f"LoadBalancer: Reloaded - strategy={self._strategy.value}, limits={self._get_limits_dict()}")

    def get_metrics(self, op_type: Optional[OperationType] = None) -> Dict[str, Any]:
        """Get load balancer metrics"""
        if op_type:
            m = self._metrics.get(op_type, OperationMetrics())
            return {
                'operation': op_type.value,
                'strategy': self._strategy.value,
                'limit': self._limits.get(op_type, 0),
                'active': m.active,
                'queued': m.queued,
                'total': m.total,
                'success': m.success,
                'failed': m.failed,
                'success_rate': round(m.success_rate, 3),
                'avg_duration_ms': round(m.avg_duration_ms, 2),
                'recent_success_rate': round(m.recent_success_rate, 3)
            }

        # Return all metrics
        return {
            'strategy': self._strategy.value,
            'operations': {
                op.value: {
                    'limit': self._limits.get(op, 0),
                    'active': self._metrics[op].active,
                    'queued': self._metrics[op].queued,
                    'total': self._metrics[op].total,
                    'success_rate': round(self._metrics[op].success_rate, 3),
                    'avg_duration_ms': round(self._metrics[op].avg_duration_ms, 2)
                }
                for op in OperationType
            }
        }

    def get_status(self) -> Dict[str, Any]:
        """Get current load balancer status"""
        return {
            'strategy': self._strategy.value,
            'config_loaded': self._config_loaded,
            'operations': {
                op.value: {
                    'limit': self._limits.get(op, 0),
                    'active': self._metrics[op].active,
                    'queued': self._metrics[op].queued,
                    'available': self._limits.get(op, 0) - self._metrics[op].active
                }
                for op in OperationType
            }
        }


# Global instance accessor
_load_balancer: Optional[LoadBalancer] = None


def get_load_balancer() -> LoadBalancer:
    """Get the global load balancer instance"""
    global _load_balancer
    if _load_balancer is None:
        _load_balancer = LoadBalancer()
    return _load_balancer


# Decorator for easy use
def with_load_balancing(
    op_type: OperationType,
    priority: int = 5,
    estimated_duration_ms: float = 5000,
    timeout: float = 180.0  # 3 minutes default - LLM operations are slow
):
    """Decorator to add load balancing to async functions"""
    def decorator(func):
        async def wrapper(*args, **kwargs):
            lb = get_load_balancer()
            slot = await lb.acquire(
                op_type=op_type,
                priority=priority,
                estimated_duration_ms=estimated_duration_ms,
                timeout=timeout
            )
            if slot is None:
                raise TimeoutError(f"Could not acquire load balancer slot for {op_type.value}")

            async with slot:
                result = await func(*args, **kwargs)
                slot.mark_success()
                return result
        return wrapper
    return decorator
