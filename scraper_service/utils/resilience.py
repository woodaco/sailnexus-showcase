"""
Resilience utilities for inter-service communication.

Provides:
- Retry with exponential backoff
- Circuit breaker pattern
- Request correlation/tracing
- Timeout handling
- Graceful shutdown coordination
"""

import asyncio
import functools
import logging
import random
import time
import uuid
from contextlib import asynccontextmanager
from dataclasses import dataclass
from datetime import datetime, timezone
from enum import Enum
from typing import Any, Callable, Dict, List, Optional, TypeVar

logger = logging.getLogger(__name__)

# Type variable for generic return type
T = TypeVar('T')

# Module-level tunables (avoid scattered magic numbers)
_CORRELATION_ID_LENGTH = 12
_SHUTDOWN_POLL_INTERVAL_SEC = 0.5


# REQUEST CORRELATION

class RequestContext:
    """Thread-local-like storage for request correlation context."""

    _context: Dict[str, Any] = {}

    @classmethod
    def get_correlation_id(cls) -> str:
        """Get current correlation ID or generate a new one."""
        if 'correlation_id' not in cls._context:
            cls._context['correlation_id'] = str(uuid.uuid4())[:_CORRELATION_ID_LENGTH]
        return cls._context['correlation_id']

    @classmethod
    def set_correlation_id(cls, correlation_id: str) -> None:
        """Set correlation ID (typically from incoming request header)."""
        cls._context['correlation_id'] = correlation_id

    @classmethod
    def clear(cls) -> None:
        """Clear the context (call at end of request)."""
        cls._context.clear()

    @classmethod
    def get_context(cls) -> Dict[str, Any]:
        """Get full context dict for logging."""
        return {
            'correlation_id': cls.get_correlation_id(),
            'timestamp': datetime.now(timezone.utc).isoformat()
        }


@asynccontextmanager
async def correlation_context(correlation_id: Optional[str] = None):
    """Context manager for request correlation.

    Usage:
    async with correlation_context() as ctx:
    # All operations in this block share the same correlation_id
    result = await some_operation()
    """
    if correlation_id:
        RequestContext.set_correlation_id(correlation_id)

    try:
        yield RequestContext.get_context()
    finally:
        RequestContext.clear()


# CIRCUIT BREAKER (Enhanced)

class CircuitState(Enum):
    CLOSED = "closed"       # Normal operation
    OPEN = "open"           # Failing, rejecting requests
    HALF_OPEN = "half_open"  # Testing if service recovered


@dataclass
class CircuitBreakerConfig:
    """Configuration for circuit breaker."""
    failure_threshold: int = 5          # Failures before opening
    success_threshold: int = 2          # Successes to close from half-open
    recovery_timeout: float = 60.0      # Seconds before trying half-open
    timeout: float = 30.0               # Request timeout in seconds
    name: str = "default"               # Name for logging


class CircuitBreaker:
    """Circuit breaker with metrics and correlation support."""

    def __init__(self, config: CircuitBreakerConfig = None):
        self.config = config or CircuitBreakerConfig()
        self._state = CircuitState.CLOSED
        self._failure_count = 0
        self._success_count = 0
        self._last_failure_time: Optional[float] = None
        self._last_success_time: Optional[float] = None
        self._opened_at: Optional[float] = None

        # Metrics
        self._total_requests = 0
        self._total_failures = 0
        self._total_successes = 0
        self._total_rejections = 0

    @property
    def state(self) -> CircuitState:
        """Get current state, transitioning from OPEN to HALF_OPEN if timeout passed."""
        if self._state == CircuitState.OPEN:
            if self._opened_at and (time.time() - self._opened_at) >= self.config.recovery_timeout:
                self._state = CircuitState.HALF_OPEN
                self._success_count = 0
                logger.info(f"Circuit breaker '{self.config.name}' transitioning to HALF_OPEN")
        return self._state

    def can_execute(self) -> bool:
        """Check if a request can be executed."""
        return self.state != CircuitState.OPEN

    def record_success(self) -> None:
        """Record a successful operation."""
        self._total_successes += 1
        self._last_success_time = time.time()

        if self._state == CircuitState.HALF_OPEN:
            self._success_count += 1
            if self._success_count >= self.config.success_threshold:
                self._close()
        elif self._state == CircuitState.CLOSED:
            self._failure_count = 0  # Reset failure count on success

    def record_failure(self) -> None:
        """Record a failed operation."""
        self._total_failures += 1
        self._last_failure_time = time.time()

        if self._state == CircuitState.HALF_OPEN:
            self._open()
        elif self._state == CircuitState.CLOSED:
            self._failure_count += 1
            if self._failure_count >= self.config.failure_threshold:
                self._open()

    def record_rejection(self) -> None:
        """Record a rejected request (circuit open)."""
        self._total_rejections += 1

    def _open(self) -> None:
        """Open the circuit breaker."""
        self._state = CircuitState.OPEN
        self._opened_at = time.time()
        self._failure_count = 0
        logger.warning(
            f"Circuit breaker '{self.config.name}' OPENED after {self.config.failure_threshold} failures. "
            f"Will retry in {self.config.recovery_timeout}s"
        )

    def _close(self) -> None:
        """Close the circuit breaker."""
        self._state = CircuitState.CLOSED
        self._success_count = 0
        self._failure_count = 0
        self._opened_at = None
        logger.info(f"Circuit breaker '{self.config.name}' CLOSED - service recovered")

    def get_metrics(self) -> Dict[str, Any]:
        """Get circuit breaker metrics."""
        return {
            'name': self.config.name,
            'state': self.state.value,
            'total_requests': self._total_requests,
            'total_successes': self._total_successes,
            'total_failures': self._total_failures,
            'total_rejections': self._total_rejections,
            'failure_count': self._failure_count,
            'success_count': self._success_count,
            'last_failure': self._last_failure_time,
            'last_success': self._last_success_time,
            'opened_at': self._opened_at
        }


# RETRY POLICY

@dataclass
class RetryConfig:
    """Configuration for retry policy."""
    max_retries: int = 3
    base_delay: float = 1.0         # Base delay in seconds
    max_delay: float = 30.0         # Maximum delay
    exponential_base: float = 2.0   # Multiplier for exponential backoff
    jitter: float = 0.1             # Random jitter factor (0-1)
    retryable_exceptions: tuple = (Exception,)  # Exceptions that trigger retry


class RetryPolicy:
    """Retry policy with exponential backoff and jitter."""

    def __init__(self, config: RetryConfig = None):
        self.config = config or RetryConfig()

    def get_delay(self, attempt: int) -> float:
        """Calculate delay for given attempt number (0-indexed)."""
        delay = self.config.base_delay * (self.config.exponential_base ** attempt)
        delay = min(delay, self.config.max_delay)

        # Add jitter
        jitter_range = delay * self.config.jitter
        delay += random.uniform(-jitter_range, jitter_range)

        return max(0, delay)

    def should_retry(self, attempt: int, exception: Exception) -> bool:
        """Check if operation should be retried."""
        if attempt >= self.config.max_retries:
            return False
        return isinstance(exception, self.config.retryable_exceptions)


# RESILIENT EXECUTOR

class ResilientExecutor:
    """
    Combines circuit breaker, retry, and timeout for resilient async operations.

    Usage:
    executor = ResilientExecutor(
    circuit_breaker=CircuitBreaker(CircuitBreakerConfig(name="qdrant")),
    retry_policy=RetryPolicy(RetryConfig(max_retries=3))
    )

    result = await executor.execute(
    async_func,
    arg1, arg2,
    fallback=lambda: default_value
    )
    """

    def __init__(
        self,
        circuit_breaker: CircuitBreaker = None,
        retry_policy: RetryPolicy = None,
        timeout: float = 30.0,
        name: str = "resilient_executor"
    ):
        self.circuit_breaker = circuit_breaker or CircuitBreaker()
        self.retry_policy = retry_policy or RetryPolicy()
        self.timeout = timeout
        self.name = name

    async def execute(
        self,
        func: Callable[..., T],
        *args,
        fallback: Callable[[], T] = None,
        **kwargs
    ) -> T:
        """
        Execute an async function with resilience patterns.

        Args:
        func: Async function to execute
        *args: Positional arguments for func
        fallback: Optional fallback function if all retries fail
        **kwargs: Keyword arguments for func

        Returns:
        Result of func or fallback

        Raises:
        Exception if no fallback and all retries fail
        """
        correlation_id = RequestContext.get_correlation_id()

        # Check circuit breaker
        if not self.circuit_breaker.can_execute():
            self.circuit_breaker.record_rejection()
            logger.warning(
                f"[{correlation_id}] Circuit breaker '{self.name}' is OPEN - rejecting request"
            )
            if fallback:
                return fallback()
            raise CircuitBreakerOpenError(f"Circuit breaker '{self.name}' is open")

        self.circuit_breaker._total_requests += 1
        last_exception = None

        for attempt in range(self.retry_policy.config.max_retries + 1):
            try:
                # Execute with timeout
                result = await asyncio.wait_for(
                    func(*args, **kwargs),
                    timeout=self.timeout
                )

                self.circuit_breaker.record_success()

                if attempt > 0:
                    logger.info(
                        f"[{correlation_id}] {self.name} succeeded on attempt {attempt + 1}"
                    )

                return result

            except asyncio.TimeoutError as e:
                last_exception = e
                self.circuit_breaker.record_failure()
                logger.warning(
                    f"[{correlation_id}] {self.name} timeout on attempt {attempt + 1}/{self.retry_policy.config.max_retries + 1}"
                )

            except Exception as e:
                last_exception = e
                self.circuit_breaker.record_failure()

                if not self.retry_policy.should_retry(attempt, e):
                    logger.error(
                        f"[{correlation_id}] {self.name} failed (not retryable): {e}"
                    )
                    break

                logger.warning(
                    f"[{correlation_id}] {self.name} failed on attempt {attempt + 1}: {e}"
                )

            # Wait before retry (unless this was the last attempt)
            if attempt < self.retry_policy.config.max_retries:
                delay = self.retry_policy.get_delay(attempt)
                logger.debug(f"[{correlation_id}] Retrying in {delay:.2f}s...")
                await asyncio.sleep(delay)

        # All retries failed
        if fallback:
            logger.info(f"[{correlation_id}] {self.name} using fallback after all retries failed")
            return fallback()

        raise last_exception or Exception(f"{self.name} failed after all retries")


class CircuitBreakerOpenError(Exception):
    """Raised when circuit breaker is open and request is rejected."""
    pass


# GRACEFUL SHUTDOWN

class GracefulShutdown:
    """
    Coordinates graceful shutdown across services.

    Tracks in-flight requests and waits for them to complete before shutdown.
    """

    def __init__(self, timeout: float = 30.0):
        self._shutdown_event = asyncio.Event()
        self._in_flight_count = 0
        self._lock = asyncio.Lock()
        self._timeout = timeout
        self._shutdown_callbacks: List[Callable] = []

    @property
    def is_shutting_down(self) -> bool:
        """Check if shutdown has been initiated."""
        return self._shutdown_event.is_set()

    @property
    def in_flight_count(self) -> int:
        """Get count of in-flight requests."""
        return self._in_flight_count

    def register_callback(self, callback: Callable) -> None:
        """Register a callback to be called during shutdown."""
        self._shutdown_callbacks.append(callback)

    @asynccontextmanager
    async def track_request(self):
        """Context manager to track in-flight requests.

        Usage:
        async with shutdown_coordinator.track_request():
        await do_work()
        """
        if self.is_shutting_down:
            raise ShutdownInProgressError("Service is shutting down")

        async with self._lock:
            self._in_flight_count += 1

        try:
            yield
        finally:
            async with self._lock:
                self._in_flight_count -= 1

    async def initiate_shutdown(self) -> None:
        """Initiate graceful shutdown."""
        logger.info("Initiating graceful shutdown...")
        self._shutdown_event.set()

        # Run shutdown callbacks
        for callback in self._shutdown_callbacks:
            try:
                if asyncio.iscoroutinefunction(callback):
                    await callback()
                else:
                    callback()
            except Exception as e:
                logger.error(f"Shutdown callback failed: {e}")

        # Wait for in-flight requests
        start_time = time.time()
        while self._in_flight_count > 0:
            if time.time() - start_time > self._timeout:
                logger.warning(
                    f"Shutdown timeout - {self._in_flight_count} requests still in flight"
                )
                break

            logger.info(f"Waiting for {self._in_flight_count} in-flight requests...")
            await asyncio.sleep(_SHUTDOWN_POLL_INTERVAL_SEC)

        logger.info("Graceful shutdown complete")

    def get_status(self) -> Dict[str, Any]:
        """Get shutdown status."""
        return {
            'is_shutting_down': self.is_shutting_down,
            'in_flight_count': self._in_flight_count,
            'timeout': self._timeout
        }


class ShutdownInProgressError(Exception):
    """Raised when trying to start work during shutdown."""
    pass


# GLOBAL INSTANCES

# Global shutdown coordinator (singleton)
_shutdown_coordinator: Optional[GracefulShutdown] = None


def get_shutdown_coordinator() -> GracefulShutdown:
    """Get the global shutdown coordinator."""
    global _shutdown_coordinator
    if _shutdown_coordinator is None:
        _shutdown_coordinator = GracefulShutdown()
    return _shutdown_coordinator


# DECORATOR HELPERS

def with_resilience(
    circuit_breaker: CircuitBreaker = None,
    retry_config: RetryConfig = None,
    timeout: float = 30.0,
    fallback: Callable = None,
    name: str = None
):
    """
    Decorator to add resilience to async functions.

    Usage:
    @with_resilience(
    circuit_breaker=my_circuit_breaker,
    retry_config=RetryConfig(max_retries=3),
    timeout=10.0,
    fallback=lambda: []
    )
    async def fetch_data():
    ...
    """
    def decorator(func):
        executor = ResilientExecutor(
            circuit_breaker=circuit_breaker or CircuitBreaker(),
            retry_policy=RetryPolicy(retry_config) if retry_config else RetryPolicy(),
            timeout=timeout,
            name=name or func.__name__
        )

        @functools.wraps(func)
        async def wrapper(*args, **kwargs):
            return await executor.execute(
                func,
                *args,
                fallback=fallback,
                **kwargs
            )

        return wrapper

    return decorator


def with_correlation(func):
    """
    Decorator to ensure correlation ID exists for the request.

    Usage:
    @with_correlation
    async def handle_request():
    ...
    """
    @functools.wraps(func)
    async def wrapper(*args, **kwargs):
        async with correlation_context():
            return await func(*args, **kwargs)

    return wrapper
