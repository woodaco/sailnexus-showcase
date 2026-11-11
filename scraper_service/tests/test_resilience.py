"""
tests for utils/resilience.py

Tests cover:
- RequestContext: correlation ID get/set/clear, context retrieval
- correlation_context async context manager
- CircuitState enum
- CircuitBreakerConfig defaults
- CircuitBreaker: state transitions, metrics, record_success/failure/rejection
- RetryConfig defaults
- RetryPolicy: delay calculation, should_retry logic
- ResilientExecutor: execute with retries, circuit breaker integration, fallback, timeout
- GracefulShutdown: track_request, initiate_shutdown, callbacks
- ShutdownInProgressError
- CircuitBreakerOpenError
- Decorators: with_resilience, with_correlation
- Global: get_shutdown_coordinator
"""

import asyncio
import pytest

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from utils.resilience import (
    RequestContext,
    correlation_context,
    CircuitState,
    CircuitBreakerConfig,
    CircuitBreaker,
    RetryConfig,
    RetryPolicy,
    ResilientExecutor,
    CircuitBreakerOpenError,
    GracefulShutdown,
    ShutdownInProgressError,
    get_shutdown_coordinator,
    with_resilience,
    with_correlation,
)


# RequestContext Tests

class TestRequestContext:
    """Tests for the RequestContext class-level context storage."""

    def setup_method(self):
        """Clear context between tests."""
        RequestContext.clear()

    def test_get_correlation_id_generates_new(self):
        """get_correlation_id should generate a new ID if none exists."""
        cid = RequestContext.get_correlation_id()
        assert isinstance(cid, str)
        assert len(cid) == 12  # uuid4()[:12]

    def test_set_and_get_correlation_id(self):
        """Setting a correlation ID should be retrievable."""
        RequestContext.set_correlation_id("my-test-id")
        assert RequestContext.get_correlation_id() == "my-test-id"

    def test_clear_removes_context(self):
        """clear() should remove all context data."""
        RequestContext.set_correlation_id("test")
        RequestContext.clear()
        # After clear, a new ID should be generated
        cid = RequestContext.get_correlation_id()
        assert cid != "test"

    def test_get_context_includes_timestamp(self):
        """get_context should include correlation_id and timestamp."""
        RequestContext.set_correlation_id("ctx-id")
        ctx = RequestContext.get_context()
        assert ctx['correlation_id'] == "ctx-id"
        assert 'timestamp' in ctx


# correlation_context Tests

class TestCorrelationContext:
    """Tests for the correlation_context async context manager."""

    @pytest.mark.asyncio
    async def test_sets_correlation_id(self):
        """Context manager should set the correlation ID."""
        async with correlation_context("explicit-id") as ctx:
            assert ctx['correlation_id'] == "explicit-id"

    @pytest.mark.asyncio
    async def test_generates_id_when_none_provided(self):
        """Context manager should generate an ID if none given."""
        RequestContext.clear()
        async with correlation_context() as ctx:
            assert 'correlation_id' in ctx
            assert isinstance(ctx['correlation_id'], str)

    @pytest.mark.asyncio
    async def test_clears_context_after_exit(self):
        """Context should be cleared after exiting the context manager."""
        async with correlation_context("temp-id"):
            pass
        # After exit, context is cleared
        assert RequestContext._context == {}


# CircuitState & CircuitBreakerConfig Tests

class TestCircuitStateAndConfig:
    """Tests for CircuitState enum and CircuitBreakerConfig."""

    def test_circuit_state_values(self):
        """CircuitState should have closed, open, half_open."""
        assert CircuitState.CLOSED.value == "closed"
        assert CircuitState.OPEN.value == "open"
        assert CircuitState.HALF_OPEN.value == "half_open"

    def test_config_defaults(self):
        """Default config should have sensible values."""
        cfg = CircuitBreakerConfig()
        assert cfg.failure_threshold == 5
        assert cfg.success_threshold == 2
        assert cfg.recovery_timeout == 60.0
        assert cfg.timeout == 30.0
        assert cfg.name == "default"


# CircuitBreaker Tests

class TestCircuitBreaker:
    """Tests for the CircuitBreaker."""

    def test_initial_state_closed(self):
        """Circuit should start CLOSED."""
        cb = CircuitBreaker()
        assert cb.state == CircuitState.CLOSED

    def test_can_execute_when_closed(self):
        """Should allow execution when CLOSED."""
        cb = CircuitBreaker()
        assert cb.can_execute() is True

    def test_opens_after_failure_threshold(self):
        """Circuit should OPEN after failure_threshold failures."""
        cfg = CircuitBreakerConfig(failure_threshold=3)
        cb = CircuitBreaker(cfg)
        for _ in range(3):
            cb.record_failure()
        assert cb.state == CircuitState.OPEN
        assert cb.can_execute() is False

    def test_stays_closed_below_threshold(self):
        """Circuit should stay CLOSED below threshold."""
        cfg = CircuitBreakerConfig(failure_threshold=5)
        cb = CircuitBreaker(cfg)
        for _ in range(4):
            cb.record_failure()
        assert cb.state == CircuitState.CLOSED

    def test_success_resets_failure_count(self):
        """Success in CLOSED state should reset failure count."""
        cfg = CircuitBreakerConfig(failure_threshold=5)
        cb = CircuitBreaker(cfg)
        cb.record_failure()
        cb.record_failure()
        cb.record_success()
        assert cb._failure_count == 0

    def test_transition_to_half_open_after_timeout(self):
        """OPEN circuit should transition to HALF_OPEN after recovery_timeout."""
        cfg = CircuitBreakerConfig(failure_threshold=1, recovery_timeout=0)
        cb = CircuitBreaker(cfg)
        cb.record_failure()
        assert cb._state == CircuitState.OPEN
        # Since recovery_timeout=0, state property should transition
        assert cb.state == CircuitState.HALF_OPEN

    def test_half_open_closes_after_success_threshold(self):
        """HALF_OPEN should close after success_threshold successes."""
        cfg = CircuitBreakerConfig(failure_threshold=1, recovery_timeout=0, success_threshold=2)
        cb = CircuitBreaker(cfg)
        cb.record_failure()
        # Force to HALF_OPEN
        _ = cb.state
        cb.record_success()
        assert cb._state == CircuitState.HALF_OPEN  # Not yet enough
        cb.record_success()
        assert cb._state == CircuitState.CLOSED

    def test_half_open_reopens_on_failure(self):
        """HALF_OPEN should reopen on failure."""
        cfg = CircuitBreakerConfig(failure_threshold=1, recovery_timeout=0)
        cb = CircuitBreaker(cfg)
        cb.record_failure()
        _ = cb.state  # Transition to HALF_OPEN
        cb.record_failure()
        assert cb._state == CircuitState.OPEN

    def test_record_rejection_metric(self):
        """record_rejection should increment total_rejections."""
        cb = CircuitBreaker()
        cb.record_rejection()
        assert cb._total_rejections == 1

    def test_get_metrics(self):
        """get_metrics should return a metrics dict."""
        cfg = CircuitBreakerConfig(name="test-cb")
        cb = CircuitBreaker(cfg)
        cb.record_success()
        cb.record_failure()
        metrics = cb.get_metrics()
        assert metrics['name'] == "test-cb"
        assert metrics['total_successes'] == 1
        assert metrics['total_failures'] == 1
        assert 'state' in metrics
        assert 'failure_count' in metrics

    def test_not_open_before_recovery_timeout(self):
        """OPEN circuit should NOT transition before recovery timeout."""
        cfg = CircuitBreakerConfig(failure_threshold=1, recovery_timeout=9999)
        cb = CircuitBreaker(cfg)
        cb.record_failure()
        assert cb.state == CircuitState.OPEN  # Stays OPEN


# RetryPolicy Tests

class TestRetryPolicy:
    """Tests for the RetryPolicy."""

    def test_default_config(self):
        """Default RetryConfig should have standard values."""
        cfg = RetryConfig()
        assert cfg.max_retries == 3
        assert cfg.base_delay == 1.0
        assert cfg.max_delay == 30.0

    def test_get_delay_exponential(self):
        """Delay should increase exponentially with attempt number."""
        policy = RetryPolicy(RetryConfig(base_delay=1.0, exponential_base=2.0, jitter=0.0))
        assert policy.get_delay(0) == 1.0
        assert policy.get_delay(1) == 2.0
        assert policy.get_delay(2) == 4.0

    def test_get_delay_capped_at_max(self):
        """Delay should never exceed max_delay."""
        policy = RetryPolicy(RetryConfig(base_delay=1.0, exponential_base=2.0, max_delay=5.0, jitter=0.0))
        assert policy.get_delay(10) == 5.0

    def test_get_delay_with_jitter(self):
        """Jitter should add variation to the delay."""
        policy = RetryPolicy(RetryConfig(base_delay=10.0, jitter=0.5))
        delays = [policy.get_delay(0) for _ in range(100)]
        # With 50% jitter, delays should vary
        assert min(delays) != max(delays)

    def test_should_retry_within_limit(self):
        """Should retry when within max_retries and exception is retryable."""
        policy = RetryPolicy(RetryConfig(max_retries=3, retryable_exceptions=(ValueError,)))
        assert policy.should_retry(0, ValueError("test")) is True
        assert policy.should_retry(2, ValueError("test")) is True

    def test_should_not_retry_at_limit(self):
        """Should not retry when at max_retries."""
        policy = RetryPolicy(RetryConfig(max_retries=3))
        assert policy.should_retry(3, ValueError("test")) is False

    def test_should_not_retry_non_retryable(self):
        """Should not retry non-retryable exception types."""
        policy = RetryPolicy(RetryConfig(retryable_exceptions=(ValueError,)))
        assert policy.should_retry(0, TypeError("test")) is False


# ResilientExecutor Tests

class TestResilientExecutor:
    """Tests for the ResilientExecutor."""

    def setup_method(self):
        RequestContext.clear()

    @pytest.mark.asyncio
    async def test_execute_success(self):
        """Successful execution should return the result."""
        executor = ResilientExecutor(timeout=5.0)
        async def ok_func():
            return "result"
        result = await executor.execute(ok_func)
        assert result == "result"

    @pytest.mark.asyncio
    async def test_execute_with_retries(self):
        """Should retry and eventually succeed."""
        call_count = 0

        async def flaky():
            nonlocal call_count
            call_count += 1
            if call_count < 3:
                raise ValueError("fail")
            return "ok"

        executor = ResilientExecutor(
            retry_policy=RetryPolicy(RetryConfig(max_retries=3, base_delay=0.01, jitter=0.0)),
            timeout=5.0
        )
        result = await executor.execute(flaky)
        assert result == "ok"
        assert call_count == 3

    @pytest.mark.asyncio
    async def test_execute_with_fallback(self):
        """Should use fallback when all retries fail."""
        async def always_fails():
            raise ValueError("nope")

        executor = ResilientExecutor(
            retry_policy=RetryPolicy(RetryConfig(max_retries=1, base_delay=0.01, jitter=0.0)),
            timeout=5.0
        )
        result = await executor.execute(always_fails, fallback=lambda: "default")
        assert result == "default"

    @pytest.mark.asyncio
    async def test_execute_circuit_breaker_open_uses_fallback(self):
        """When circuit is open, should use fallback."""
        cb = CircuitBreaker(CircuitBreakerConfig(failure_threshold=1, recovery_timeout=9999))
        cb.record_failure()

        executor = ResilientExecutor(circuit_breaker=cb, timeout=5.0)

        async def func():
            return "should not reach"

        result = await executor.execute(func, fallback=lambda: "fb")
        assert result == "fb"

    @pytest.mark.asyncio
    async def test_execute_circuit_breaker_open_raises(self):
        """When circuit is open and no fallback, should raise CircuitBreakerOpenError."""
        cb = CircuitBreaker(CircuitBreakerConfig(failure_threshold=1, recovery_timeout=9999))
        cb.record_failure()

        executor = ResilientExecutor(circuit_breaker=cb, timeout=5.0)

        async def func():
            return "never"

        with pytest.raises(CircuitBreakerOpenError):
            await executor.execute(func)

    @pytest.mark.asyncio
    async def test_execute_timeout(self):
        """Timeout should be handled and retried."""
        call_count = 0

        async def slow():
            nonlocal call_count
            call_count += 1
            await asyncio.sleep(10)

        executor = ResilientExecutor(
            retry_policy=RetryPolicy(RetryConfig(max_retries=1, base_delay=0.01, jitter=0.0)),
            timeout=0.05
        )
        with pytest.raises(asyncio.TimeoutError):
            await executor.execute(slow)
        assert call_count == 2  # Initial + 1 retry


# GracefulShutdown Tests

class TestGracefulShutdown:
    """Tests for the GracefulShutdown coordinator."""

    def test_initial_state(self):
        """Should start not shutting down with zero in-flight requests."""
        gs = GracefulShutdown()
        assert gs.is_shutting_down is False
        assert gs.in_flight_count == 0

    @pytest.mark.asyncio
    async def test_track_request_increments(self):
        """track_request should increment in-flight count."""
        gs = GracefulShutdown()
        async with gs.track_request():
            assert gs.in_flight_count == 1
        assert gs.in_flight_count == 0

    @pytest.mark.asyncio
    async def test_track_request_during_shutdown_raises(self):
        """Starting a new request during shutdown should raise."""
        gs = GracefulShutdown()
        gs._shutdown_event.set()
        with pytest.raises(ShutdownInProgressError):
            async with gs.track_request():
                pass

    @pytest.mark.asyncio
    async def test_initiate_shutdown_sets_event(self):
        """initiate_shutdown should set the shutdown event."""
        gs = GracefulShutdown(timeout=0.1)
        await gs.initiate_shutdown()
        assert gs.is_shutting_down is True

    @pytest.mark.asyncio
    async def test_shutdown_runs_callbacks(self):
        """Shutdown should run registered callbacks."""
        gs = GracefulShutdown(timeout=0.1)
        callback_called = False

        def my_callback():
            nonlocal callback_called
            callback_called = True

        gs.register_callback(my_callback)
        await gs.initiate_shutdown()
        assert callback_called is True

    @pytest.mark.asyncio
    async def test_shutdown_runs_async_callbacks(self):
        """Async callbacks should also be called during shutdown."""
        gs = GracefulShutdown(timeout=0.1)
        called = False

        async def async_cb():
            nonlocal called
            called = True

        gs.register_callback(async_cb)
        await gs.initiate_shutdown()
        assert called is True

    def test_get_status(self):
        """get_status should return shutdown state information."""
        gs = GracefulShutdown(timeout=15.0)
        status = gs.get_status()
        assert status['is_shutting_down'] is False
        assert status['in_flight_count'] == 0
        assert status['timeout'] == 15.0


# Decorator Tests

class TestDecorators:
    """Tests for the with_resilience and with_correlation decorators."""

    @pytest.mark.asyncio
    async def test_with_resilience_success(self):
        """with_resilience decorated function should work normally."""
        @with_resilience(timeout=5.0, name="test_func")
        async def my_func():
            return "decorated"

        result = await my_func()
        assert result == "decorated"

    @pytest.mark.asyncio
    async def test_with_resilience_fallback(self):
        """with_resilience should use fallback on failure."""
        @with_resilience(
            timeout=5.0,
            retry_config=RetryConfig(max_retries=0),
            fallback=lambda: "fallback_val"
        )
        async def fails():
            raise ValueError("fail")

        result = await fails()
        assert result == "fallback_val"

    @pytest.mark.asyncio
    async def test_with_correlation_sets_context(self):
        """with_correlation should set up a correlation context."""
        RequestContext.clear()

        @with_correlation
        async def my_func():
            return RequestContext.get_correlation_id()

        cid = await my_func()
        assert isinstance(cid, str)
        assert len(cid) > 0


# Global function Tests

class TestGlobalFunctions:
    """Tests for module-level functions."""

    def test_get_shutdown_coordinator_singleton(self):
        """get_shutdown_coordinator should return a GracefulShutdown instance."""
        coord = get_shutdown_coordinator()
        assert isinstance(coord, GracefulShutdown)
        # Should return same instance on second call
        assert get_shutdown_coordinator() is coord
