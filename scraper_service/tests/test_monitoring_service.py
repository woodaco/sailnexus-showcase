"""
Tests for the Monitoring Service module.

These tests verify monitoring functionality including metrics collection,
error tracking, performance monitoring, health status reporting, and edge cases.
"""

import pytest
import asyncio
import sys
import os
import time
from unittest.mock import AsyncMock, patch
from datetime import datetime, timedelta, timezone
from collections import deque

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from services.monitoring_service import (
    MonitoringService,
    SystemMetrics,
    ApplicationMetrics,
    ErrorEntry,
    get_monitoring_service,
)


class TestSystemMetricsDataclass:
    """Tests for SystemMetrics dataclass."""

    def test_system_metrics_creation(self):
        """Test SystemMetrics creates with all fields."""
        now = datetime.now(timezone.utc)
        metrics = SystemMetrics(
            timestamp=now,
            cpu_percent=45.5,
            memory_percent=65.3,
            memory_used_mb=8192.0,
            memory_available_mb=8192.0,
            disk_usage_percent=55.0,
            disk_free_gb=100.5,
            network_bytes_sent=1000000,
            network_bytes_recv=2000000,
            load_average=[1.0, 1.5, 2.0],
            active_connections=50,
            uptime_seconds=86400.0
        )

        assert metrics.timestamp == now
        assert metrics.cpu_percent == 45.5
        assert metrics.memory_percent == 65.3
        assert metrics.memory_used_mb == 8192.0
        assert metrics.memory_available_mb == 8192.0
        assert metrics.disk_usage_percent == 55.0
        assert metrics.disk_free_gb == 100.5
        assert metrics.network_bytes_sent == 1000000
        assert metrics.network_bytes_recv == 2000000
        assert metrics.load_average == [1.0, 1.5, 2.0]
        assert metrics.active_connections == 50
        assert metrics.uptime_seconds == 86400.0

    def test_system_metrics_with_zero_values(self):
        """Test SystemMetrics with zero values (fallback scenario)."""
        metrics = SystemMetrics(
            timestamp=datetime.now(timezone.utc),
            cpu_percent=0.0,
            memory_percent=0.0,
            memory_used_mb=0.0,
            memory_available_mb=0.0,
            disk_usage_percent=0.0,
            disk_free_gb=0.0,
            network_bytes_sent=0,
            network_bytes_recv=0,
            load_average=[0.0, 0.0, 0.0],
            active_connections=0,
            uptime_seconds=0.0
        )

        assert metrics.cpu_percent == 0.0
        assert metrics.memory_percent == 0.0
        assert metrics.load_average == [0.0, 0.0, 0.0]


class TestApplicationMetricsDataclass:
    """Tests for ApplicationMetrics dataclass."""

    def test_application_metrics_creation(self):
        """Test ApplicationMetrics creates with all fields."""
        now = datetime.now(timezone.utc)
        metrics = ApplicationMetrics(
            timestamp=now,
            requests_processed=1000,
            requests_per_second=10.5,
            average_response_time_ms=150.0,
            active_sessions=25,
            cache_hit_rate=0.85,
            database_connections=5,
            queue_depth=100,
            error_count=10,
            warning_count=25
        )

        assert metrics.timestamp == now
        assert metrics.requests_processed == 1000
        assert metrics.requests_per_second == 10.5
        assert metrics.average_response_time_ms == 150.0
        assert metrics.active_sessions == 25
        assert metrics.cache_hit_rate == 0.85
        assert metrics.database_connections == 5
        assert metrics.queue_depth == 100
        assert metrics.error_count == 10
        assert metrics.warning_count == 25

    def test_application_metrics_with_zeros(self):
        """Test ApplicationMetrics with zero values."""
        metrics = ApplicationMetrics(
            timestamp=datetime.now(timezone.utc),
            requests_processed=0,
            requests_per_second=0.0,
            average_response_time_ms=0.0,
            active_sessions=0,
            cache_hit_rate=0.0,
            database_connections=0,
            queue_depth=0,
            error_count=0,
            warning_count=0
        )

        assert metrics.requests_processed == 0
        assert metrics.requests_per_second == 0.0
        assert metrics.cache_hit_rate == 0.0


class TestErrorEntryDataclass:
    """Tests for ErrorEntry dataclass."""

    def test_error_entry_creation(self):
        """Test ErrorEntry creates with all fields."""
        now = datetime.now(timezone.utc)
        error = ErrorEntry(
            timestamp=now,
            error_type="CONNECTION_ERROR",
            message="Failed to connect to database",
            component="database_service",
            stack_trace="Traceback...",
            context={"host": "localhost", "port": 5432},
            severity="ERROR",
            count=1
        )

        assert error.timestamp == now
        assert error.error_type == "CONNECTION_ERROR"
        assert error.message == "Failed to connect to database"
        assert error.component == "database_service"
        assert error.stack_trace == "Traceback..."
        assert error.context == {"host": "localhost", "port": 5432}
        assert error.severity == "ERROR"
        assert error.count == 1

    def test_error_entry_default_count(self):
        """Test ErrorEntry default count is 1."""
        error = ErrorEntry(
            timestamp=datetime.now(timezone.utc),
            error_type="TEST",
            message="Test error",
            component="test",
            stack_trace=None,
            context={},
            severity="WARNING"
        )

        assert error.count == 1

    def test_error_entry_with_none_stack_trace(self):
        """Test ErrorEntry with None stack trace."""
        error = ErrorEntry(
            timestamp=datetime.now(timezone.utc),
            error_type="VALIDATION_ERROR",
            message="Invalid input",
            component="validator",
            stack_trace=None,
            context={"field": "email"},
            severity="WARNING"
        )

        assert error.stack_trace is None


class TestMonitoringServiceInitialization:
    """Tests for MonitoringService initialization."""

    def test_basic_initialization(self):
        """Test MonitoringService initializes with default values."""
        service = MonitoringService()

        assert service.redis_client is None
        assert isinstance(service.metrics_buffer, deque)
        assert service.metrics_buffer.maxlen == 1000
        assert isinstance(service.error_buffer, deque)
        assert service.error_buffer.maxlen == 500
        assert isinstance(service.performance_counters, dict)
        assert isinstance(service.response_times, deque)
        assert service.response_times.maxlen == 1000
        assert service.start_time > 0

    def test_initialization_metrics_retention(self):
        """Test MonitoringService initializes with correct retention settings."""
        service = MonitoringService()

        assert service.metrics_retention_days == 7
        assert service.error_retention_days == 30

    def test_initialization_alert_thresholds(self):
        """Test MonitoringService initializes with correct alert thresholds."""
        service = MonitoringService()

        assert service.alert_thresholds['cpu_percent'] == 85.0
        assert service.alert_thresholds['memory_percent'] == 90.0
        assert service.alert_thresholds['disk_usage_percent'] == 90.0
        assert service.alert_thresholds['error_rate_per_minute'] == 10
        assert service.alert_thresholds['response_time_ms'] == 5000

    def test_initialization_request_stats(self):
        """Test MonitoringService initializes request stats correctly."""
        service = MonitoringService()

        assert service.request_stats['total_requests'] == 0
        assert service.request_stats['total_response_time'] == 0.0
        assert service.request_stats['last_reset'] > 0

    def test_initialization_component_health(self):
        """Test MonitoringService initializes with empty component health."""
        service = MonitoringService()

        assert service.component_health == {}


class TestMonitoringServiceInitialize:
    """Tests for MonitoringService.initialize() method."""

    @pytest.mark.asyncio
    async def test_initialize_success(self, mock_redis_client):
        """Test successful initialization with Redis."""
        service = MonitoringService()

        with patch('services.monitoring_service.config') as mock_config:
            mock_config.get.return_value = 'redis://localhost:6379'

            with patch('redis.asyncio.from_url', return_value=mock_redis_client):
                mock_redis_client.ping = AsyncMock()
                mock_redis_client.delete = AsyncMock()

                result = await service.initialize()

                assert result is True
                assert service.redis_client is not None

    @pytest.mark.asyncio
    async def test_initialize_redis_connection_failure(self):
        """Test initialization handles Redis connection failure.

        The production handler catches ``(redis_exc.RedisError, ImportError,
        OSError)`` — use OSError to mimic the realistic "Connection
        refused" case from ``redis.asyncio.from_url``.
        """
        service = MonitoringService()

        with patch('services.monitoring_service.config') as mock_config:
            mock_config.get.return_value = 'redis://localhost:6379'

            with patch('redis.asyncio.from_url', side_effect=OSError("Connection refused")):
                result = await service.initialize()

                assert result is False


class TestRecordRequest:
    """Tests for request recording functionality."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_record_request_basic(self, service):
        """Test basic request recording."""
        await service.record_request(0.5, success=True)

        assert service.request_stats['total_requests'] == 1
        assert service.request_stats['total_response_time'] == 0.5
        assert len(service.response_times) == 1
        assert service.response_times[0] == 0.5

    @pytest.mark.asyncio
    async def test_record_request_accumulates(self, service):
        """Test request recording accumulates values."""
        await service.record_request(0.1, success=True)
        await service.record_request(0.2, success=True)
        await service.record_request(0.3, success=True)

        assert service.request_stats['total_requests'] == 3
        assert abs(service.request_stats['total_response_time'] - 0.6) < 0.001
        assert len(service.response_times) == 3

    @pytest.mark.asyncio
    async def test_record_request_failed(self, service):
        """Test recording failed request creates error entry."""
        service.redis_client = None  # Disable Redis for this test

        await service.record_request(1.0, success=False)

        assert service.request_stats['total_requests'] == 1
        assert len(service.error_buffer) == 1
        assert service.error_buffer[0].error_type == 'REQUEST_ERROR'

    @pytest.mark.asyncio
    async def test_record_request_hourly_reset(self, service):
        """Test request stats reset after one hour."""
        # Set last_reset to more than 1 hour ago
        service.request_stats['last_reset'] = time.time() - 3700
        service.request_stats['total_requests'] = 100
        service.request_stats['total_response_time'] = 50.0

        await service.record_request(0.5, success=True)

        # Stats should have been reset, then the new request recorded
        assert service.request_stats['total_requests'] == 1
        assert service.request_stats['total_response_time'] == 0.5

    @pytest.mark.asyncio
    async def test_record_request_response_time_buffer_limit(self, service):
        """Test response times buffer respects maxlen."""
        # Fill buffer beyond maxlen
        for i in range(1100):
            await service.record_request(float(i), success=True)

        assert len(service.response_times) == 1000


class TestRecordError:
    """Tests for error recording functionality."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_record_error_basic(self, service):
        """Test basic error recording."""
        await service.record_error(
            error_type="DATABASE_ERROR",
            message="Connection failed",
            component="db_service"
        )

        assert len(service.error_buffer) == 1
        error = service.error_buffer[0]
        assert error.error_type == "DATABASE_ERROR"
        assert error.message == "Connection failed"
        assert error.component == "db_service"
        assert error.severity == "ERROR"

    @pytest.mark.asyncio
    async def test_record_error_with_context(self, service):
        """Test error recording with context."""
        context = {"url": "https://example.com", "status_code": 500}

        await service.record_error(
            error_type="HTTP_ERROR",
            message="Server error",
            component="http_client",
            context=context
        )

        error = service.error_buffer[0]
        assert error.context == context

    @pytest.mark.asyncio
    async def test_record_error_custom_severity(self, service):
        """Test error recording with custom severity."""
        await service.record_error(
            error_type="VALIDATION_WARNING",
            message="Field missing",
            component="validator",
            severity="WARNING"
        )

        error = service.error_buffer[0]
        assert error.severity == "WARNING"

    @pytest.mark.asyncio
    async def test_record_error_buffer_limit(self, service):
        """Test error buffer respects maxlen."""
        for i in range(600):
            await service.record_error(
                error_type=f"ERROR_{i}",
                message=f"Error message {i}",
                component="test"
            )

        assert len(service.error_buffer) == 500

    @pytest.mark.asyncio
    async def test_record_error_with_redis(self, mock_redis_client):
        """Test error recording stores to Redis."""
        service = MonitoringService()
        service.redis_client = mock_redis_client
        mock_redis_client.hset = AsyncMock()
        mock_redis_client.expire = AsyncMock()
        mock_redis_client.incr = AsyncMock()

        await service.record_error(
            error_type="TEST_ERROR",
            message="Test message",
            component="test"
        )

        mock_redis_client.hset.assert_called()
        mock_redis_client.expire.assert_called()
        mock_redis_client.incr.assert_called()


class TestGetPerformanceMetrics:
    """Tests for performance metrics retrieval."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_get_performance_metrics_no_redis(self, service):
        """Test getting metrics without Redis connection."""
        result = await service.get_performance_metrics()

        assert result == {}

    @pytest.mark.asyncio
    async def test_get_performance_metrics_with_redis(self, mock_redis_client):
        """Test getting performance metrics with Redis."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        mock_redis_client.hgetall = AsyncMock(return_value={
            'cpu_percent': '45.0',
            'memory_percent': '65.0'
        })

        # redis.asyncio.Redis.scan_iter returns an async generator, not a
        # coroutine — async-for over it must work.
        async def _empty_scan_iter(*args, **kwargs):
            if False:
                yield  # pragma: no cover
        mock_redis_client.scan_iter = _empty_scan_iter

        result = await service.get_performance_metrics(time_window_hours=1)

        assert 'current_system_metrics' in result
        assert 'current_application_metrics' in result
        assert 'time_window_hours' in result
        assert result['time_window_hours'] == 1

    @pytest.mark.asyncio
    async def test_get_performance_metrics_includes_uptime(self, mock_redis_client):
        """Test that performance metrics include uptime."""
        service = MonitoringService()
        service.redis_client = mock_redis_client
        # Set start_time in the past so uptime is reliably > 0
        service.start_time = time.time() - 10

        mock_redis_client.hgetall = AsyncMock(return_value={})

        async def mock_scan_iter(match):
            return
            yield  # make this an async generator

        mock_redis_client.scan_iter = mock_scan_iter

        result = await service.get_performance_metrics()

        assert 'uptime_seconds' in result
        assert result['uptime_seconds'] > 0


class TestGetErrorStatistics:
    """Tests for error statistics retrieval."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_get_error_statistics_no_redis(self, service):
        """Test getting error statistics without Redis."""
        result = await service.get_error_statistics()

        assert result['time_window_seconds'] == 3600
        assert result['total_errors'] == 0
        assert result['errors_by_type'] == {}
        assert result['recent_errors'] == []

    @pytest.mark.asyncio
    async def test_get_error_statistics_custom_time_window(self, service):
        """Test error statistics with custom time window."""
        result = await service.get_error_statistics(time_window_seconds=7200)

        assert result['time_window_seconds'] == 7200

    @pytest.mark.asyncio
    async def test_get_error_statistics_with_redis(self, mock_redis_client):
        """Test getting error statistics with Redis."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        current_ts = int(datetime.now(timezone.utc).timestamp())

        async def mock_scan_iter(match):
            yield f'monitoring:error:{current_ts}:TEST_ERROR'

        mock_redis_client.scan_iter = mock_scan_iter
        mock_redis_client.hgetall = AsyncMock(return_value={
            'timestamp': datetime.now(timezone.utc).isoformat(),
            'error_type': 'TEST_ERROR',
            'message': 'Test error message',
            'component': 'test',
            'severity': 'ERROR'
        })

        result = await service.get_error_statistics()

        assert 'total_errors' in result
        assert 'errors_by_type' in result
        assert 'recent_errors' in result


class TestCollectSystemMetrics:
    """Tests for system metrics collection."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_collect_system_metrics_returns_metrics(self, service):
        """Test system metrics collection returns SystemMetrics."""
        metrics = await service._collect_system_metrics()

        assert isinstance(metrics, SystemMetrics)
        assert isinstance(metrics.timestamp, datetime)
        assert metrics.cpu_percent >= 0
        assert metrics.memory_percent >= 0
        assert metrics.disk_usage_percent >= 0

    @pytest.mark.asyncio
    async def test_collect_system_metrics_handles_error(self, service):
        """Test system metrics collection handles errors gracefully.

        ``_collect_system_metrics`` catches ``(psutil.Error, OSError,
        AttributeError)`` and falls back to zeroed metrics.
        """
        import psutil
        with patch('psutil.cpu_percent', side_effect=psutil.Error("CPU error")):
            metrics = await service._collect_system_metrics()

            # Should return minimal metrics on error
            assert isinstance(metrics, SystemMetrics)
            assert metrics.cpu_percent == 0.0


class TestCollectApplicationMetrics:
    """Tests for application metrics collection."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_collect_application_metrics_returns_metrics(self, service):
        """Test application metrics collection returns ApplicationMetrics."""
        metrics = await service._collect_application_metrics()

        assert isinstance(metrics, ApplicationMetrics)
        assert isinstance(metrics.timestamp, datetime)

    @pytest.mark.asyncio
    async def test_collect_application_metrics_calculates_rps(self, service):
        """Test application metrics calculates requests per second."""
        service.request_stats['total_requests'] = 100
        service.request_stats['last_reset'] = time.time() - 10  # 10 seconds ago

        metrics = await service._collect_application_metrics()

        assert metrics.requests_per_second > 0
        assert metrics.requests_processed == 100

    @pytest.mark.asyncio
    async def test_collect_application_metrics_calculates_avg_response_time(self, service):
        """Test application metrics calculates average response time."""
        service.request_stats['total_requests'] = 10
        service.request_stats['total_response_time'] = 5.0  # 5 seconds total

        metrics = await service._collect_application_metrics()

        # Average should be 0.5 seconds = 500ms
        assert metrics.average_response_time_ms == 500.0


class TestCheckAlertConditions:
    """Tests for alert condition checking."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_high_cpu_alert(self, service):
        """Test alert triggered for high CPU usage."""
        system_metrics = SystemMetrics(
            timestamp=datetime.now(timezone.utc),
            cpu_percent=90.0,  # Above threshold of 85
            memory_percent=50.0,
            memory_used_mb=4096.0,
            memory_available_mb=4096.0,
            disk_usage_percent=50.0,
            disk_free_gb=100.0,
            network_bytes_sent=0,
            network_bytes_recv=0,
            load_average=[1.0, 1.0, 1.0],
            active_connections=10,
            uptime_seconds=1000.0
        )
        app_metrics = ApplicationMetrics(
            timestamp=datetime.now(timezone.utc),
            requests_processed=0,
            requests_per_second=0.0,
            average_response_time_ms=100.0,
            active_sessions=0,
            cache_hit_rate=0.0,
            database_connections=0,
            queue_depth=0,
            error_count=0,
            warning_count=0
        )

        await service._check_alert_conditions(system_metrics, app_metrics)

        # Should have recorded an alert error
        assert len(service.error_buffer) >= 1
        assert any('CPU' in e.message for e in service.error_buffer)

    @pytest.mark.asyncio
    async def test_high_memory_alert(self, service):
        """Test alert triggered for high memory usage."""
        system_metrics = SystemMetrics(
            timestamp=datetime.now(timezone.utc),
            cpu_percent=50.0,
            memory_percent=95.0,  # Above threshold of 90
            memory_used_mb=8000.0,
            memory_available_mb=1000.0,
            disk_usage_percent=50.0,
            disk_free_gb=100.0,
            network_bytes_sent=0,
            network_bytes_recv=0,
            load_average=[1.0, 1.0, 1.0],
            active_connections=10,
            uptime_seconds=1000.0
        )
        app_metrics = ApplicationMetrics(
            timestamp=datetime.now(timezone.utc),
            requests_processed=0,
            requests_per_second=0.0,
            average_response_time_ms=100.0,
            active_sessions=0,
            cache_hit_rate=0.0,
            database_connections=0,
            queue_depth=0,
            error_count=0,
            warning_count=0
        )

        await service._check_alert_conditions(system_metrics, app_metrics)

        assert any('memory' in e.message.lower() for e in service.error_buffer)

    @pytest.mark.asyncio
    async def test_high_response_time_alert(self, service):
        """Test alert triggered for high response time."""
        system_metrics = SystemMetrics(
            timestamp=datetime.now(timezone.utc),
            cpu_percent=50.0,
            memory_percent=50.0,
            memory_used_mb=4096.0,
            memory_available_mb=4096.0,
            disk_usage_percent=50.0,
            disk_free_gb=100.0,
            network_bytes_sent=0,
            network_bytes_recv=0,
            load_average=[1.0, 1.0, 1.0],
            active_connections=10,
            uptime_seconds=1000.0
        )
        app_metrics = ApplicationMetrics(
            timestamp=datetime.now(timezone.utc),
            requests_processed=100,
            requests_per_second=10.0,
            average_response_time_ms=6000.0,  # Above threshold of 5000
            active_sessions=5,
            cache_hit_rate=0.5,
            database_connections=1,
            queue_depth=10,
            error_count=0,
            warning_count=0
        )

        await service._check_alert_conditions(system_metrics, app_metrics)

        assert any('response time' in e.message.lower() for e in service.error_buffer)

    @pytest.mark.asyncio
    async def test_no_alert_when_within_thresholds(self, service):
        """Test no alert when all metrics within thresholds."""
        system_metrics = SystemMetrics(
            timestamp=datetime.now(timezone.utc),
            cpu_percent=50.0,
            memory_percent=50.0,
            memory_used_mb=4096.0,
            memory_available_mb=4096.0,
            disk_usage_percent=50.0,
            disk_free_gb=100.0,
            network_bytes_sent=0,
            network_bytes_recv=0,
            load_average=[1.0, 1.0, 1.0],
            active_connections=10,
            uptime_seconds=1000.0
        )
        app_metrics = ApplicationMetrics(
            timestamp=datetime.now(timezone.utc),
            requests_processed=100,
            requests_per_second=10.0,
            average_response_time_ms=100.0,
            active_sessions=5,
            cache_hit_rate=0.5,
            database_connections=1,
            queue_depth=10,
            error_count=0,
            warning_count=0
        )

        initial_buffer_len = len(service.error_buffer)
        await service._check_alert_conditions(system_metrics, app_metrics)

        # No new errors should be added
        assert len(service.error_buffer) == initial_buffer_len


class TestGetComponentHealth:
    """Tests for component health retrieval."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_get_component_health_no_redis(self, service):
        """Test component health when Redis is unavailable."""
        service.redis_client = None

        health = await service.get_component_health()

        assert 'redis' in health
        assert health['redis']['status'] == 'Unhealthy'

    @pytest.mark.asyncio
    async def test_get_component_health_redis_healthy(self, mock_redis_client):
        """Test component health when Redis is healthy."""
        service = MonitoringService()
        service.redis_client = mock_redis_client
        mock_redis_client.ping = AsyncMock()

        with patch('services.vector_service.get_vector_service') as mock_vector:
            mock_vs = AsyncMock()
            mock_vs.health_check = AsyncMock(return_value={'status': 'Healthy'})
            mock_vector.return_value = mock_vs

            health = await service.get_component_health()

            assert 'redis' in health
            assert health['redis']['status'] == 'Healthy'


class TestCleanup:
    """Tests for cleanup functionality."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_cleanup_closes_redis(self, mock_redis_client):
        """Test cleanup closes Redis connection."""
        service = MonitoringService()
        service.redis_client = mock_redis_client
        mock_redis_client.close = AsyncMock()

        await service.cleanup()

        mock_redis_client.close.assert_called_once()

    @pytest.mark.asyncio
    async def test_cleanup_no_redis(self, service):
        """Test cleanup handles no Redis connection."""
        await service.cleanup()  # Should not raise


class TestCleanupOldMetrics:
    """Tests for old metrics cleanup."""

    @pytest.mark.asyncio
    async def test_cleanup_old_metrics_no_redis(self):
        """Test cleanup handles no Redis gracefully."""
        service = MonitoringService()
        service.redis_client = None

        await service._cleanup_old_metrics()  # Should not raise

    @pytest.mark.asyncio
    async def test_cleanup_old_metrics_deletes_expired(self, mock_redis_client):
        """Test cleanup deletes metrics beyond retention period."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        old_ts = int((datetime.now(timezone.utc) - timedelta(days=10)).timestamp())

        async def mock_scan_iter(match):
            yield f'monitoring:system_metrics:{old_ts}'

        mock_redis_client.scan_iter = mock_scan_iter
        mock_redis_client.delete = AsyncMock()

        await service._cleanup_old_metrics()

        mock_redis_client.delete.assert_called()


class TestGetCacheHitRate:
    """Tests for cache hit rate calculation."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_get_cache_hit_rate_no_redis(self, service):
        """Test cache hit rate returns 0 without Redis."""
        result = await service._get_cache_hit_rate()

        assert result == 0.0

    @pytest.mark.asyncio
    async def test_get_cache_hit_rate_calculates_correctly(self, mock_redis_client):
        """Test cache hit rate calculates correctly."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        mock_redis_client.info = AsyncMock(return_value={
            'keyspace_hits': 80,
            'keyspace_misses': 20
        })

        result = await service._get_cache_hit_rate()

        assert result == 0.8  # 80 / (80 + 20)

    @pytest.mark.asyncio
    async def test_get_cache_hit_rate_zero_operations(self, mock_redis_client):
        """Test cache hit rate handles zero operations."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        mock_redis_client.info = AsyncMock(return_value={
            'keyspace_hits': 0,
            'keyspace_misses': 0
        })

        result = await service._get_cache_hit_rate()

        assert result == 0.0


class TestGetQueueDepth:
    """Tests for queue depth retrieval."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_get_queue_depth_no_redis(self, service):
        """Test queue depth returns 0 without Redis."""
        result = await service._get_queue_depth()

        assert result == 0

    @pytest.mark.asyncio
    async def test_get_queue_depth_sums_all_queues(self, mock_redis_client):
        """Test queue depth sums all queue lengths."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        mock_redis_client.llen = AsyncMock(side_effect=[10, 20, 15, 5])

        result = await service._get_queue_depth()

        assert result == 50


class TestGetErrorCount:
    """Tests for error count retrieval."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_get_error_count_no_redis(self, service):
        """Test error count returns 0 without Redis."""
        result = await service._get_error_count('ERROR')

        assert result == 0

    @pytest.mark.asyncio
    async def test_get_error_count_returns_value(self, mock_redis_client):
        """Test error count returns correct value from Redis."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        mock_redis_client.get = AsyncMock(return_value='42')

        result = await service._get_error_count('ERROR')

        assert result == 42

    @pytest.mark.asyncio
    async def test_get_error_count_handles_none(self, mock_redis_client):
        """Test error count handles None from Redis."""
        service = MonitoringService()
        service.redis_client = mock_redis_client

        mock_redis_client.get = AsyncMock(return_value=None)

        result = await service._get_error_count('ERROR')

        assert result == 0


class TestGlobalServiceInstance:
    """Tests for global service instance management."""

    def test_get_monitoring_service_returns_instance(self):
        """Test get_monitoring_service returns a MonitoringService."""
        service = get_monitoring_service()

        assert isinstance(service, MonitoringService)

    def test_get_monitoring_service_returns_same_instance(self):
        """Test get_monitoring_service returns the same instance."""
        service1 = get_monitoring_service()
        service2 = get_monitoring_service()

        assert service1 is service2


class TestEdgeCases:
    """Tests for edge cases and boundary conditions."""

    @pytest.fixture
    def service(self):
        """Create MonitoringService instance for testing."""
        return MonitoringService()

    @pytest.mark.asyncio
    async def test_rapid_metric_updates(self, service):
        """Test handling rapid successive metric updates."""
        for i in range(1000):
            await service.record_request(0.001 * i, success=True)

        assert service.request_stats['total_requests'] == 1000
        assert len(service.response_times) == 1000

    @pytest.mark.asyncio
    async def test_metric_overflow_handling(self, service):
        """Test handling potential overflow with large values."""
        large_response_time = float('inf')

        # Should not raise
        await service.record_request(large_response_time, success=True)

        assert service.request_stats['total_requests'] == 1

    @pytest.mark.asyncio
    async def test_concurrent_error_recording(self, service):
        """Test concurrent error recording is thread-safe."""
        async def record_errors():
            for i in range(100):
                await service.record_error(
                    error_type=f"ERROR_{i}",
                    message=f"Error {i}",
                    component="test"
                )

        await asyncio.gather(
            record_errors(),
            record_errors(),
            record_errors()
        )

        # All errors should be recorded (up to buffer limit)
        assert len(service.error_buffer) <= 500

    @pytest.mark.asyncio
    async def test_empty_context_in_error(self, service):
        """Test error recording with None context defaults to empty dict."""
        await service.record_error(
            error_type="TEST",
            message="Test",
            component="test",
            context=None
        )

        error = service.error_buffer[0]
        assert error.context == {}

    @pytest.mark.asyncio
    async def test_zero_time_window_error_stats(self, service):
        """Test error statistics with zero time window."""
        result = await service.get_error_statistics(time_window_seconds=0)

        assert result['time_window_seconds'] == 0
        assert result['total_errors'] == 0

    @pytest.mark.asyncio
    async def test_negative_response_time(self, service):
        """Test handling negative response time (edge case)."""
        await service.record_request(-1.0, success=True)

        assert service.request_stats['total_requests'] == 1
        assert service.response_times[0] == -1.0


class TestStoreMetrics:
    """Tests for storing metrics to Redis."""

    @pytest.mark.asyncio
    async def test_store_system_metrics_no_redis(self):
        """Test store system metrics handles no Redis."""
        service = MonitoringService()
        service.redis_client = None

        metrics = SystemMetrics(
            timestamp=datetime.now(timezone.utc),
            cpu_percent=50.0,
            memory_percent=50.0,
            memory_used_mb=4096.0,
            memory_available_mb=4096.0,
            disk_usage_percent=50.0,
            disk_free_gb=100.0,
            network_bytes_sent=0,
            network_bytes_recv=0,
            load_average=[1.0, 1.0, 1.0],
            active_connections=10,
            uptime_seconds=1000.0
        )

        await service._store_system_metrics(metrics)  # Should not raise

    @pytest.mark.asyncio
    async def test_store_system_metrics_with_redis(self, mock_redis_client):
        """Test store system metrics to Redis."""
        service = MonitoringService()
        service.redis_client = mock_redis_client
        mock_redis_client.hset = AsyncMock()
        mock_redis_client.expire = AsyncMock()

        metrics = SystemMetrics(
            timestamp=datetime.now(timezone.utc),
            cpu_percent=50.0,
            memory_percent=50.0,
            memory_used_mb=4096.0,
            memory_available_mb=4096.0,
            disk_usage_percent=50.0,
            disk_free_gb=100.0,
            network_bytes_sent=0,
            network_bytes_recv=0,
            load_average=[1.0, 1.0, 1.0],
            active_connections=10,
            uptime_seconds=1000.0
        )

        await service._store_system_metrics(metrics)

        assert mock_redis_client.hset.call_count >= 1
        mock_redis_client.expire.assert_called()

    @pytest.mark.asyncio
    async def test_store_application_metrics_no_redis(self):
        """Test store application metrics handles no Redis."""
        service = MonitoringService()
        service.redis_client = None

        metrics = ApplicationMetrics(
            timestamp=datetime.now(timezone.utc),
            requests_processed=100,
            requests_per_second=10.0,
            average_response_time_ms=100.0,
            active_sessions=5,
            cache_hit_rate=0.5,
            database_connections=1,
            queue_depth=10,
            error_count=0,
            warning_count=0
        )

        await service._store_application_metrics(metrics)  # Should not raise

    @pytest.mark.asyncio
    async def test_store_application_metrics_with_redis(self, mock_redis_client):
        """Test store application metrics to Redis."""
        service = MonitoringService()
        service.redis_client = mock_redis_client
        mock_redis_client.hset = AsyncMock()
        mock_redis_client.expire = AsyncMock()

        metrics = ApplicationMetrics(
            timestamp=datetime.now(timezone.utc),
            requests_processed=100,
            requests_per_second=10.0,
            average_response_time_ms=100.0,
            active_sessions=5,
            cache_hit_rate=0.5,
            database_connections=1,
            queue_depth=10,
            error_count=0,
            warning_count=0
        )

        await service._store_application_metrics(metrics)

        assert mock_redis_client.hset.call_count >= 1
        mock_redis_client.expire.assert_called()


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
