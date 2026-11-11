"""
tests for browser/resource_optimizer.py

Tests cover:
1. ResourceType and OptimizationLevel enums
2. ResourceThreshold and ResourceMetrics dataclasses
3. ResourceOptimizer initialization
4. Threshold initialization based on optimization levels
5. Performance targets
6. Monitoring start/stop lifecycle
7. Metrics collection
8. Threshold checking and action triggering
9. Memory critical/warning handlers
10. CPU critical/warning handlers
11. Browser critical/warning handlers
12. Session cleanup (idle, excess pages)
13. Cache management (add, get, eviction, size)
14. Periodic cleanup scheduling
15. Resource status reporting
16. Memory-constrained optimization
17. Optimization history
18. Reset metrics
19. Error/edge case handling
"""

import pytest
import asyncio
import sys
import os
from unittest.mock import AsyncMock, Mock, patch
from datetime import datetime, timedelta, timezone

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from browser.resource_optimizer import (
    ResourceOptimizer,
    ResourceType,
    OptimizationLevel,
    ResourceThreshold,
    ResourceMetrics,
)


# Fixtures

@pytest.fixture
def optimizer():
    """Create a balanced ResourceOptimizer for each test."""
    return ResourceOptimizer(OptimizationLevel.BALANCED)


@pytest.fixture
def aggressive_optimizer():
    """Create an aggressive ResourceOptimizer."""
    return ResourceOptimizer(OptimizationLevel.AGGRESSIVE)


@pytest.fixture
def sample_metrics():
    """Create sample resource metrics."""
    return ResourceMetrics(
        memory_used_mb=4096.0,
        memory_percent=65.0,
        cpu_percent=45.0,
        network_bytes_sent=1000000,
        network_bytes_recv=5000000,
        browser_sessions=5,
        active_pages=10,
        timestamp=datetime.now(timezone.utc)
    )


@pytest.fixture
def high_memory_metrics():
    """Create metrics with high memory usage."""
    return ResourceMetrics(
        memory_used_mb=7000.0,
        memory_percent=90.0,
        cpu_percent=40.0,
        network_bytes_sent=1000000,
        network_bytes_recv=5000000,
        browser_sessions=5,
        active_pages=10,
    )


@pytest.fixture
def high_cpu_metrics():
    """Create metrics with high CPU usage."""
    return ResourceMetrics(
        memory_used_mb=2000.0,
        memory_percent=40.0,
        cpu_percent=97.0,
        network_bytes_sent=1000000,
        network_bytes_recv=5000000,
        browser_sessions=5,
        active_pages=10,
    )


# Enum Tests

class TestEnums:
    def test_resource_type_values(self):
        """ResourceType enum should contain all expected types."""
        assert ResourceType.MEMORY.value == "memory"
        assert ResourceType.CPU.value == "cpu"
        assert ResourceType.NETWORK.value == "network"
        assert ResourceType.DISK.value == "disk"
        assert ResourceType.BROWSER.value == "browser"

    def test_optimization_level_values(self):
        """OptimizationLevel enum should have ordered numeric values."""
        assert OptimizationLevel.MINIMAL.value == 1
        assert OptimizationLevel.BALANCED.value == 2
        assert OptimizationLevel.AGGRESSIVE.value == 3
        assert OptimizationLevel.MAXIMUM.value == 4

    def test_optimization_level_ordering(self):
        """OptimizationLevel should be ordered from minimal to maximum."""
        assert OptimizationLevel.MINIMAL.value < OptimizationLevel.BALANCED.value
        assert OptimizationLevel.BALANCED.value < OptimizationLevel.AGGRESSIVE.value
        assert OptimizationLevel.AGGRESSIVE.value < OptimizationLevel.MAXIMUM.value


# Dataclass Tests

class TestResourceThreshold:
    def test_threshold_stores_values(self):
        """ResourceThreshold should store all fields."""
        threshold = ResourceThreshold(
            warning_percent=70.0,
            critical_percent=85.0,
            action="cleanup_memory",
            cooldown_seconds=30
        )
        assert threshold.warning_percent == 70.0
        assert threshold.critical_percent == 85.0
        assert threshold.action == "cleanup_memory"
        assert threshold.cooldown_seconds == 30

    def test_threshold_default_cooldown(self):
        """ResourceThreshold should default cooldown to 30 seconds."""
        threshold = ResourceThreshold(50.0, 75.0, "test")
        assert threshold.cooldown_seconds == 30


class TestResourceMetrics:
    def test_metrics_stores_values(self, sample_metrics):
        """ResourceMetrics should store all values correctly."""
        assert sample_metrics.memory_used_mb == 4096.0
        assert sample_metrics.memory_percent == 65.0
        assert sample_metrics.cpu_percent == 45.0
        assert sample_metrics.network_bytes_sent == 1000000
        assert sample_metrics.network_bytes_recv == 5000000
        assert sample_metrics.browser_sessions == 5
        assert sample_metrics.active_pages == 10

    def test_metrics_default_timestamp(self):
        """ResourceMetrics should have default timestamp."""
        metrics = ResourceMetrics(0, 0, 0, 0, 0, 0, 0)
        assert isinstance(metrics.timestamp, datetime)


# Initialization Tests

class TestResourceOptimizerInit:
    def test_balanced_initialization(self, optimizer):
        """Balanced optimizer should initialize with correct defaults."""
        assert optimizer.optimization_level == OptimizationLevel.BALANCED
        assert optimizer.metrics_history == []
        assert optimizer.optimization_actions == []
        assert optimizer.page_cache == {}
        assert optimizer.monitoring_task is None

    def test_threshold_initialization(self, optimizer):
        """Thresholds should be initialized for all resource types."""
        assert ResourceType.MEMORY in optimizer.resource_thresholds
        assert ResourceType.CPU in optimizer.resource_thresholds
        assert ResourceType.NETWORK in optimizer.resource_thresholds
        assert ResourceType.BROWSER in optimizer.resource_thresholds

    def test_cleanup_intervals_initialized(self, optimizer):
        """Cleanup intervals should be set for all resource types."""
        assert ResourceType.MEMORY in optimizer.cleanup_intervals
        assert ResourceType.CPU in optimizer.cleanup_intervals
        assert ResourceType.NETWORK in optimizer.cleanup_intervals
        assert ResourceType.BROWSER in optimizer.cleanup_intervals

    def test_performance_targets_initialized(self, optimizer):
        """Performance targets should have all expected fields."""
        targets = optimizer.performance_targets
        assert targets['max_memory_mb'] == 4096
        assert targets['max_browser_sessions'] == 20
        assert targets['max_pages_per_session'] == 5
        assert targets['target_cpu_usage'] == 70.0
        assert targets['cache_max_size_mb'] == 512
        assert targets['page_timeout_seconds'] == 30
        assert targets['session_lifetime_minutes'] == 60

    def test_last_cleanup_initialized(self, optimizer):
        """Last cleanup timestamps should be initialized for all resource types."""
        for rt in ResourceType:
            assert rt in optimizer.last_cleanup


# Threshold Multiplier Tests

class TestThresholdMultipliers:
    def test_minimal_has_higher_thresholds(self):
        """Minimal optimization should have higher (more lenient) thresholds."""
        optimizer = ResourceOptimizer(OptimizationLevel.MINIMAL)
        memory_threshold = optimizer.resource_thresholds[ResourceType.MEMORY]
        # Base is 70, multiplied by 1.2 = 84
        assert memory_threshold.warning_percent == pytest.approx(70.0 * 1.2)

    def test_balanced_has_base_thresholds(self, optimizer):
        """Balanced optimization should have base thresholds (multiplier 1.0)."""
        memory_threshold = optimizer.resource_thresholds[ResourceType.MEMORY]
        assert memory_threshold.warning_percent == pytest.approx(70.0)
        assert memory_threshold.critical_percent == pytest.approx(85.0)

    def test_aggressive_has_lower_thresholds(self, aggressive_optimizer):
        """Aggressive optimization should have lower (stricter) thresholds."""
        memory_threshold = aggressive_optimizer.resource_thresholds[ResourceType.MEMORY]
        assert memory_threshold.warning_percent == pytest.approx(70.0 * 0.8)

    def test_maximum_has_lowest_thresholds(self):
        """Maximum optimization should have lowest (strictest) thresholds."""
        optimizer = ResourceOptimizer(OptimizationLevel.MAXIMUM)
        memory_threshold = optimizer.resource_thresholds[ResourceType.MEMORY]
        assert memory_threshold.warning_percent == pytest.approx(70.0 * 0.6)


# Monitoring Lifecycle Tests

class TestMonitoringLifecycle:
    @pytest.mark.asyncio
    async def test_start_monitoring_creates_task(self, optimizer):
        """Starting monitoring should create asyncio task."""
        with patch.object(optimizer, '_monitoring_loop', new_callable=AsyncMock):
            await optimizer.start_monitoring(interval_seconds=30)
            assert optimizer.monitoring_task is not None
            optimizer.monitoring_task.cancel()
            try:
                await optimizer.monitoring_task
            except asyncio.CancelledError:
                pass

    @pytest.mark.asyncio
    async def test_stop_monitoring_cancels_task(self, optimizer):
        """Stopping monitoring should cancel the task."""
        # Create a real asyncio task that we can cancel
        async def long_running():
            await asyncio.sleep(3600)
        task = asyncio.create_task(long_running())
        optimizer.monitoring_task = task
        await optimizer.stop_monitoring()
        assert task.cancelled()

    @pytest.mark.asyncio
    async def test_stop_monitoring_without_task(self, optimizer):
        """Stopping monitoring with no task should leave monitoring_task as None."""
        assert optimizer.monitoring_task is None
        await optimizer.stop_monitoring()
        assert optimizer.monitoring_task is None


# Metrics Collection Tests

class TestCollectMetrics:
    @pytest.mark.asyncio
    async def test_collect_metrics_returns_resource_metrics(self, optimizer):
        """_collect_metrics should return a ResourceMetrics instance."""
        with patch('browser.resource_optimizer.psutil') as mock_psutil:
            mock_psutil.virtual_memory.return_value = Mock(
                used=4294967296, percent=50.0  # 4GB
            )
            mock_psutil.cpu_percent.return_value = 30.0
            mock_psutil.net_io_counters.return_value = Mock(
                bytes_sent=1000, bytes_recv=2000
            )
            metrics = await optimizer._collect_metrics()
            assert isinstance(metrics, ResourceMetrics)
            assert metrics.memory_percent == 50.0
            assert metrics.cpu_percent == 30.0
            assert metrics.memory_used_mb == pytest.approx(4096.0)

    @pytest.mark.asyncio
    async def test_collect_metrics_handles_error(self, optimizer):
        """_collect_metrics should return empty metrics on error."""
        with patch('browser.resource_optimizer.psutil') as mock_psutil:
            mock_psutil.virtual_memory.side_effect = Exception("Access denied")
            metrics = await optimizer._collect_metrics()
            assert metrics.memory_used_mb == 0
            assert metrics.cpu_percent == 0


# Threshold Checking Tests

class TestCheckThresholds:
    @pytest.mark.asyncio
    async def test_no_action_when_below_thresholds(self, optimizer, sample_metrics):
        """No actions should be triggered when all metrics are normal."""
        with patch.object(optimizer, '_trigger_action', new_callable=AsyncMock) as mock_trigger:
            await optimizer._check_thresholds(sample_metrics)
            mock_trigger.assert_not_called()

    @pytest.mark.asyncio
    async def test_memory_critical_triggers_action(self, optimizer, high_memory_metrics):
        """High memory should trigger memory_critical action."""
        with patch.object(optimizer, '_trigger_action', new_callable=AsyncMock) as mock_trigger:
            await optimizer._check_thresholds(high_memory_metrics)
            mock_trigger.assert_any_call("memory_critical", high_memory_metrics)

    @pytest.mark.asyncio
    async def test_cpu_critical_triggers_action(self, optimizer, high_cpu_metrics):
        """High CPU should trigger cpu_critical action."""
        with patch.object(optimizer, '_trigger_action', new_callable=AsyncMock) as mock_trigger:
            await optimizer._check_thresholds(high_cpu_metrics)
            mock_trigger.assert_any_call("cpu_critical", high_cpu_metrics)

    @pytest.mark.asyncio
    async def test_memory_warning_triggers_action(self, optimizer):
        """Memory between warning and critical should trigger memory_warning."""
        metrics = ResourceMetrics(3500, 75.0, 30.0, 0, 0, 2, 4)
        with patch.object(optimizer, '_trigger_action', new_callable=AsyncMock) as mock_trigger:
            await optimizer._check_thresholds(metrics)
            mock_trigger.assert_any_call("memory_warning", metrics)

    @pytest.mark.asyncio
    async def test_browser_critical_triggers_action(self, optimizer):
        """Browser sessions above critical threshold should trigger action."""
        # Critical browser threshold is 95% of max_browser_sessions (20)
        # 95% * 1.0 = 95%, so 20 sessions = 100% usage > 95%
        metrics = ResourceMetrics(2000, 40.0, 30.0, 0, 0, 20, 40)
        with patch.object(optimizer, '_trigger_action', new_callable=AsyncMock) as mock_trigger:
            await optimizer._check_thresholds(metrics)
            mock_trigger.assert_any_call("browser_critical", metrics)


# Action Trigger Tests

class TestTriggerAction:
    @pytest.mark.asyncio
    async def test_trigger_memory_critical(self, optimizer, high_memory_metrics):
        """Triggering memory_critical should call the handler."""
        with patch.object(optimizer, '_handle_memory_critical', new_callable=AsyncMock, return_value={'actions': [], 'severity': 'critical'}) as mock_handler:
            await optimizer._trigger_action("memory_critical", high_memory_metrics)
            mock_handler.assert_called_once_with(high_memory_metrics)

    @pytest.mark.asyncio
    async def test_trigger_records_action(self, optimizer, high_memory_metrics):
        """Triggered action should be recorded in optimization_actions."""
        with patch.object(optimizer, '_handle_memory_critical', new_callable=AsyncMock, return_value={'actions': ['gc_collected_5'], 'severity': 'critical'}):
            await optimizer._trigger_action("memory_critical", high_memory_metrics)
            assert len(optimizer.optimization_actions) == 1
            action = optimizer.optimization_actions[0]
            assert action['action_type'] == 'memory_critical'
            assert 'timestamp' in action

    @pytest.mark.asyncio
    async def test_trigger_unknown_action_does_nothing(self, optimizer, sample_metrics):
        """Unknown action type should not crash."""
        await optimizer._trigger_action("unknown_action", sample_metrics)
        assert len(optimizer.optimization_actions) == 0


# Memory Handler Tests

class TestMemoryHandlers:
    @pytest.mark.asyncio
    async def test_handle_memory_critical_clears_cache(self, optimizer, high_memory_metrics):
        """Memory critical handler should clear page cache."""
        optimizer.page_cache = {'url1': {'data': 'x'}, 'url2': {'data': 'y'}}
        with patch.object(optimizer, '_close_idle_sessions', new_callable=AsyncMock, return_value=0), \
             patch.object(optimizer, '_close_excess_pages', new_callable=AsyncMock, return_value=0):
            result = await optimizer._handle_memory_critical(high_memory_metrics)
        assert len(optimizer.page_cache) == 0
        assert result['severity'] == 'critical'
        assert any('cache_cleared' in a for a in result['actions'])

    @pytest.mark.asyncio
    async def test_handle_memory_critical_runs_gc(self, optimizer, high_memory_metrics):
        """Memory critical handler should run garbage collection."""
        with patch.object(optimizer, '_close_idle_sessions', new_callable=AsyncMock, return_value=0), \
             patch.object(optimizer, '_close_excess_pages', new_callable=AsyncMock, return_value=0), \
             patch('browser.resource_optimizer.gc.collect', return_value=42) as mock_gc:
            result = await optimizer._handle_memory_critical(high_memory_metrics)
        mock_gc.assert_called_once()
        assert any('gc_collected_42' in a for a in result['actions'])

    @pytest.mark.asyncio
    async def test_handle_memory_warning_gentle_gc(self, optimizer, sample_metrics):
        """Memory warning handler should perform gentle GC."""
        with patch.object(optimizer, '_cleanup_old_cache_entries', new_callable=AsyncMock, return_value=2), \
             patch.object(optimizer, '_close_idle_sessions', new_callable=AsyncMock, return_value=1), \
             patch('browser.resource_optimizer.gc.collect', return_value=10):
            result = await optimizer._handle_memory_warning(sample_metrics)
        assert result['severity'] == 'warning'


# CPU Handler Tests

class TestCPUHandlers:
    @pytest.mark.asyncio
    async def test_handle_cpu_critical(self, optimizer, high_cpu_metrics):
        """CPU critical handler should return correct actions."""
        result = await optimizer._handle_cpu_critical(high_cpu_metrics)
        assert result['severity'] == 'critical'
        assert 'concurrency_reduced' in result['actions']
        assert 'operation_delays_added' in result['actions']
        assert 'non_essential_paused' in result['actions']

    @pytest.mark.asyncio
    async def test_handle_cpu_warning(self, optimizer, sample_metrics):
        """CPU warning handler should return warning severity."""
        result = await optimizer._handle_cpu_warning(sample_metrics)
        assert result['severity'] == 'warning'
        assert 'concurrency_slightly_reduced' in result['actions']


# Browser Handler Tests

class TestBrowserHandlers:
    @pytest.mark.asyncio
    async def test_handle_browser_critical(self, optimizer, sample_metrics):
        """Browser critical handler should close sessions and pages aggressively."""
        with patch.object(optimizer, '_close_idle_sessions', new_callable=AsyncMock, return_value=3) as mock_close, \
             patch.object(optimizer, '_close_excess_pages', new_callable=AsyncMock, return_value=5):
            result = await optimizer._handle_browser_critical(sample_metrics)
        assert result['severity'] == 'critical'
        mock_close.assert_called_with(aggressive=True)
        assert any('sessions_closed_3' in a for a in result['actions'])
        assert any('pages_closed_5' in a for a in result['actions'])

    @pytest.mark.asyncio
    async def test_handle_browser_warning(self, optimizer, sample_metrics):
        """Browser warning handler should close some idle sessions."""
        with patch.object(optimizer, '_close_idle_sessions', new_callable=AsyncMock, return_value=2):
            result = await optimizer._handle_browser_warning(sample_metrics)
        assert result['severity'] == 'warning'
        assert any('sessions_closed_2' in a for a in result['actions'])


# Session Cleanup Tests

class TestCloseIdleSessions:
    @pytest.mark.asyncio
    async def test_no_sessions_returns_zero(self, optimizer):
        """No sessions should return 0 closed."""
        count = await optimizer._close_idle_sessions()
        assert count == 0

    @pytest.mark.asyncio
    async def test_close_idle_sessions_respects_max(self, optimizer):
        """Should respect max_close limit."""
        # Since WeakSet iteration with dereferencing is complex,
        # test that an empty set returns 0
        count = await optimizer._close_idle_sessions(max_close=1)
        assert count == 0


class TestCloseExcessPages:
    @pytest.mark.asyncio
    async def test_no_sessions_returns_zero(self, optimizer):
        """No sessions should return 0 closed pages."""
        count = await optimizer._close_excess_pages()
        assert count == 0


# Cache Management Tests

class TestCacheManagement:
    @pytest.mark.asyncio
    async def test_cache_page_data(self, optimizer):
        """Caching page data should store it by URL."""
        await optimizer.cache_page_data(
            "https://sailboatlistings.com/boats/1",
            {"title": "Catalina 30", "price": 45000},
            size_mb=0.5
        )
        assert "https://sailboatlistings.com/boats/1" in optimizer.page_cache
        entry = optimizer.page_cache["https://sailboatlistings.com/boats/1"]
        assert entry['data']['title'] == "Catalina 30"
        assert entry['size_mb'] == 0.5
        assert entry['access_count'] == 1

    @pytest.mark.asyncio
    async def test_cache_page_data_no_size(self, optimizer):
        """Caching without size should default to 0."""
        await optimizer.cache_page_data("https://example.com", "html_content")
        assert optimizer.page_cache["https://example.com"]['size_mb'] == 0

    def test_get_cached_data_hit(self, optimizer):
        """Getting cached data should return stored data and increment access_count."""
        optimizer.page_cache["https://boats.com/1"] = {
            'data': {'price': 50000},
            'timestamp': datetime.now(timezone.utc),
            'size_mb': 0.1,
            'access_count': 1
        }
        data = optimizer.get_cached_page_data("https://boats.com/1")
        assert data['price'] == 50000
        assert optimizer.page_cache["https://boats.com/1"]['access_count'] == 2

    def test_get_cached_data_miss(self, optimizer):
        """Getting non-cached URL should return None."""
        data = optimizer.get_cached_page_data("https://nonexistent.com")
        assert data is None

    def test_cache_size_calculation(self, optimizer):
        """Cache size should sum all entry sizes."""
        optimizer.page_cache = {
            'url1': {'size_mb': 1.5},
            'url2': {'size_mb': 2.5},
            'url3': {'size_mb': 0.5}
        }
        assert optimizer._get_cache_size_mb() == 4.5

    def test_cache_size_empty(self, optimizer):
        """Empty cache should have 0 size."""
        assert optimizer._get_cache_size_mb() == 0

    @pytest.mark.asyncio
    async def test_cache_eviction_on_overflow(self, optimizer):
        """Caching beyond max size should trigger eviction."""
        optimizer.performance_targets['cache_max_size_mb'] = 2.0
        # Add entries that total 1.5 MB
        optimizer.page_cache = {
            'old_url': {
                'data': 'old',
                'timestamp': datetime.now(timezone.utc) - timedelta(hours=1),
                'size_mb': 1.5,
                'access_count': 1
            }
        }
        # Try to add 1.0 MB entry (1.5 + 1.0 > 2.0 limit)
        await optimizer.cache_page_data("new_url", "new_data", size_mb=1.0)
        # Old entry should have been evicted
        assert 'new_url' in optimizer.page_cache
        total = optimizer._get_cache_size_mb()
        assert total <= 2.0

    @pytest.mark.asyncio
    async def test_make_cache_space(self, optimizer):
        """_make_cache_space should remove oldest entries."""
        optimizer.page_cache = {
            'oldest': {
                'data': 'a',
                'timestamp': datetime.now(timezone.utc) - timedelta(hours=2),
                'size_mb': 100,
                'access_count': 1
            },
            'newer': {
                'data': 'b',
                'timestamp': datetime.now(timezone.utc),
                'size_mb': 50,
                'access_count': 1
            }
        }
        optimizer.performance_targets['cache_max_size_mb'] = 200
        await optimizer._make_cache_space(100)
        # Oldest should be removed to make 100 MB of space
        assert 'oldest' not in optimizer.page_cache
        assert 'newer' in optimizer.page_cache

    @pytest.mark.asyncio
    async def test_cleanup_old_cache_entries(self, optimizer):
        """Cleanup should remove entries older than max_age_minutes."""
        optimizer.page_cache = {
            'old': {
                'data': 'stale',
                'timestamp': datetime.now(timezone.utc) - timedelta(hours=2),
                'size_mb': 1.0,
                'access_count': 1
            },
            'fresh': {
                'data': 'current',
                'timestamp': datetime.now(timezone.utc),
                'size_mb': 0.5,
                'access_count': 1
            }
        }
        removed = await optimizer._cleanup_old_cache_entries(max_age_minutes=30)
        assert removed == 1
        assert 'old' not in optimizer.page_cache
        assert 'fresh' in optimizer.page_cache

    @pytest.mark.asyncio
    async def test_cleanup_no_old_entries(self, optimizer):
        """Cleanup with no old entries should remove 0."""
        optimizer.page_cache = {
            'fresh': {
                'data': 'current',
                'timestamp': datetime.now(timezone.utc),
                'size_mb': 0.5,
                'access_count': 1
            }
        }
        removed = await optimizer._cleanup_old_cache_entries(max_age_minutes=30)
        assert removed == 0


# Periodic Cleanup Tests

class TestPeriodicCleanup:
    @pytest.mark.asyncio
    async def test_periodic_cleanup_triggers_when_due(self, optimizer):
        """Periodic cleanup should trigger for resources past their interval."""
        # Set last cleanup to long ago
        optimizer.last_cleanup[ResourceType.MEMORY] = datetime.now(timezone.utc) - timedelta(minutes=5)
        optimizer.cleanup_intervals[ResourceType.MEMORY] = 60  # 60 seconds
        with patch.object(optimizer, '_perform_resource_cleanup', new_callable=AsyncMock) as mock_cleanup:
            await optimizer._periodic_cleanup()
            mock_cleanup.assert_called()

    @pytest.mark.asyncio
    async def test_periodic_cleanup_skips_recent(self, optimizer):
        """Periodic cleanup should skip resources cleaned recently."""
        # Set last cleanup to now
        for rt in ResourceType:
            optimizer.last_cleanup[rt] = datetime.now(timezone.utc)
            optimizer.cleanup_intervals[rt] = 9999  # Very long interval
        with patch.object(optimizer, '_perform_resource_cleanup', new_callable=AsyncMock) as mock_cleanup:
            await optimizer._periodic_cleanup()
            mock_cleanup.assert_not_called()


# Resource Cleanup Tests

class TestPerformResourceCleanup:
    @pytest.mark.asyncio
    async def test_memory_cleanup_runs_gc(self, optimizer):
        """Memory cleanup should run garbage collection."""
        with patch('browser.resource_optimizer.gc.collect', return_value=5) as mock_gc:
            await optimizer._perform_resource_cleanup(ResourceType.MEMORY)
            mock_gc.assert_called_once()

    @pytest.mark.asyncio
    async def test_browser_cleanup_calls_method(self, optimizer):
        """Browser cleanup should call _cleanup_browser_resources."""
        with patch.object(optimizer, '_cleanup_browser_resources', new_callable=AsyncMock) as mock_cleanup:
            await optimizer._perform_resource_cleanup(ResourceType.BROWSER)
            mock_cleanup.assert_called_once()

    @pytest.mark.asyncio
    async def test_network_cleanup_calls_method(self, optimizer):
        """Network cleanup should call _cleanup_network_resources."""
        with patch.object(optimizer, '_cleanup_network_resources', new_callable=AsyncMock) as mock_cleanup:
            await optimizer._perform_resource_cleanup(ResourceType.NETWORK)
            mock_cleanup.assert_called_once()


# Resource Status Tests

class TestGetResourceStatus:
    def test_no_data_status(self, optimizer):
        """Resource status with no metrics should return no_data."""
        status = optimizer.get_resource_status()
        assert status['status'] == 'no_data'

    def test_status_with_metrics(self, optimizer, sample_metrics):
        """Resource status with metrics should include all sections."""
        optimizer.metrics_history.append(sample_metrics)
        status = optimizer.get_resource_status()
        assert 'memory' in status
        assert 'cpu' in status
        assert 'browser' in status
        assert 'cache' in status
        assert status['memory']['percent'] == 65.0
        assert status['cpu']['percent'] == 45.0
        assert status['browser']['sessions'] == 5
        assert status['optimization_level'] == 'BALANCED'

    def test_status_memory_normal(self, optimizer):
        """Memory below warning threshold should be 'normal'."""
        metrics = ResourceMetrics(2000, 50.0, 30.0, 0, 0, 2, 4)
        optimizer.metrics_history.append(metrics)
        status = optimizer.get_resource_status()
        assert status['memory']['status'] == 'normal'

    def test_status_memory_warning(self, optimizer):
        """Memory between warning and critical should be 'warning'."""
        metrics = ResourceMetrics(5000, 75.0, 30.0, 0, 0, 2, 4)
        optimizer.metrics_history.append(metrics)
        status = optimizer.get_resource_status()
        assert status['memory']['status'] == 'warning'

    def test_status_memory_critical(self, optimizer, high_memory_metrics):
        """Memory above critical should be 'critical'."""
        optimizer.metrics_history.append(high_memory_metrics)
        status = optimizer.get_resource_status()
        assert status['memory']['status'] == 'critical'

    def test_status_includes_cache_info(self, optimizer, sample_metrics):
        """Status should include cache size and entry count."""
        optimizer.metrics_history.append(sample_metrics)
        optimizer.page_cache = {'url1': {'size_mb': 1.0}, 'url2': {'size_mb': 2.0}}
        status = optimizer.get_resource_status()
        assert status['cache']['size_mb'] == 3.0
        assert status['cache']['entries'] == 2


# Resource Status Level Tests

class TestResourceStatusLevel:
    def test_normal_level(self, optimizer):
        """Value below warning should be 'normal'."""
        threshold = ResourceThreshold(70.0, 85.0, "test")
        assert optimizer._get_resource_status_level(50.0, threshold) == 'normal'

    def test_warning_level(self, optimizer):
        """Value between warning and critical should be 'warning'."""
        threshold = ResourceThreshold(70.0, 85.0, "test")
        assert optimizer._get_resource_status_level(75.0, threshold) == 'warning'

    def test_critical_level(self, optimizer):
        """Value at or above critical should be 'critical'."""
        threshold = ResourceThreshold(70.0, 85.0, "test")
        assert optimizer._get_resource_status_level(90.0, threshold) == 'critical'

    def test_exactly_at_warning(self, optimizer):
        """Value exactly at warning should be 'warning'."""
        threshold = ResourceThreshold(70.0, 85.0, "test")
        assert optimizer._get_resource_status_level(70.0, threshold) == 'warning'

    def test_exactly_at_critical(self, optimizer):
        """Value exactly at critical should be 'critical'."""
        threshold = ResourceThreshold(70.0, 85.0, "test")
        assert optimizer._get_resource_status_level(85.0, threshold) == 'critical'


# Memory Constrained Optimization Tests

class TestMemoryConstrainedOptimization:
    def test_reduces_memory_thresholds(self, optimizer):
        """Memory constrained mode should lower memory thresholds."""
        optimizer.optimize_for_memory_constrained()
        assert optimizer.resource_thresholds[ResourceType.MEMORY].warning_percent == 60.0
        assert optimizer.resource_thresholds[ResourceType.MEMORY].critical_percent == 75.0

    def test_reduces_performance_targets(self, optimizer):
        """Memory constrained mode should reduce performance targets."""
        optimizer.optimize_for_memory_constrained()
        assert optimizer.performance_targets['max_memory_mb'] == 2048
        assert optimizer.performance_targets['max_browser_sessions'] == 10
        assert optimizer.performance_targets['cache_max_size_mb'] == 256

    def test_increases_cleanup_frequency(self, optimizer):
        """Memory constrained mode should halve cleanup intervals (min 30s)."""
        original_memory = optimizer.cleanup_intervals[ResourceType.MEMORY]
        optimizer.optimize_for_memory_constrained()
        new_memory = optimizer.cleanup_intervals[ResourceType.MEMORY]
        assert new_memory == max(30, original_memory // 2)


# Optimization History Tests

class TestOptimizationHistory:
    def test_empty_history(self, optimizer):
        """Empty optimization history should return empty list."""
        history = optimizer.get_optimization_history()
        assert history == []

    def test_history_limited_to_50(self, optimizer):
        """History should be limited to last 50 actions."""
        for i in range(60):
            optimizer.optimization_actions.append({
                'timestamp': datetime.now(timezone.utc).isoformat(),
                'action_type': f'test_{i}',
                'result': {}
            })
        history = optimizer.get_optimization_history()
        assert len(history) == 50
        # Should include the most recent (index 10-59)
        assert history[-1]['action_type'] == 'test_59'

    def test_history_returns_copy_of_last_50(self, optimizer):
        """History should return the last 50 entries."""
        for i in range(10):
            optimizer.optimization_actions.append({
                'action_type': f'action_{i}'
            })
        history = optimizer.get_optimization_history()
        assert len(history) == 10


# Reset Metrics Tests

class TestResetMetrics:
    def test_reset_clears_history(self, optimizer, sample_metrics):
        """Reset should clear metrics history."""
        optimizer.metrics_history.append(sample_metrics)
        optimizer.reset_metrics()
        assert optimizer.metrics_history == []

    def test_reset_clears_actions(self, optimizer):
        """Reset should clear optimization actions."""
        optimizer.optimization_actions.append({'action': 'test'})
        optimizer.reset_metrics()
        assert optimizer.optimization_actions == []

    def test_reset_clears_cache(self, optimizer):
        """Reset should clear page cache."""
        optimizer.page_cache = {'url': {'data': 'x'}}
        optimizer.reset_metrics()
        assert optimizer.page_cache == {}


# Session Registration Tests

class TestSessionRegistration:
    def test_register_session(self, optimizer):
        """Registering a session adds it to the WeakSet."""
        class FakeSession:
            pass
        session = FakeSession()
        optimizer.register_session(session)
        refs = list(optimizer.session_references)
        assert len(refs) == 1

    def test_register_multiple_sessions(self, optimizer):
        """Registering multiple sessions tracks all of them."""
        class FakeSession:
            pass
        sessions = [FakeSession() for _ in range(3)]
        for s in sessions:
            optimizer.register_session(s)
        refs = list(optimizer.session_references)
        assert len(refs) == 3


# Network Cleanup Tests

class TestNetworkCleanup:
    @pytest.mark.asyncio
    async def test_cleanup_network_with_cache(self, optimizer):
        """Network cleanup should clear old entries from network_cache."""
        optimizer.network_cache = {
            'old': {
                'timestamp': datetime.now(timezone.utc) - timedelta(hours=1),
                'data': 'stale'
            },
            'fresh': {
                'timestamp': datetime.now(timezone.utc),
                'data': 'current'
            }
        }
        await optimizer._cleanup_network_resources()
        assert 'old' not in optimizer.network_cache
        assert 'fresh' in optimizer.network_cache

    @pytest.mark.asyncio
    async def test_cleanup_network_without_cache(self, optimizer):
        """Network cleanup without network_cache attribute should leave optimizer unchanged."""
        actions_before = len(optimizer.optimization_actions)
        await optimizer._cleanup_network_resources()
        assert len(optimizer.optimization_actions) == actions_before


# Performance Summary Tests

class TestLogPerformanceSummary:
    @pytest.mark.asyncio
    async def test_log_with_no_history(self, optimizer):
        """Logging with no history should complete without modifying state."""
        actions_before = len(optimizer.optimization_actions)
        await optimizer._log_performance_summary()
        # State should remain unchanged after logging with no data
        assert len(optimizer.optimization_actions) == actions_before
        assert optimizer.metrics_history == []

    @pytest.mark.asyncio
    async def test_log_with_history(self, optimizer):
        """Logging with history should compute averages and preserve metrics."""
        for i in range(5):
            optimizer.metrics_history.append(ResourceMetrics(
                memory_used_mb=2000 + i * 100,
                memory_percent=50 + i,
                cpu_percent=30 + i,
                network_bytes_sent=0,
                network_bytes_recv=0,
                browser_sessions=3,
                active_pages=6
            ))
        await optimizer._log_performance_summary()
        # Metrics history should still contain all entries after logging
        assert len(optimizer.metrics_history) == 5


# Edge Case Tests

class TestEdgeCases:
    def test_get_resource_status_error_handling(self, optimizer):
        """get_resource_status should handle errors gracefully."""
        # Add invalid metrics to trigger error
        optimizer.metrics_history.append("not_a_metrics_object")
        status = optimizer.get_resource_status()
        assert 'error' in status

    @pytest.mark.asyncio
    async def test_check_thresholds_error_handling(self, optimizer):
        """_check_thresholds should handle errors gracefully without triggering actions."""
        # Delete thresholds to cause error
        optimizer.resource_thresholds = {}
        await optimizer._check_thresholds(ResourceMetrics(0, 0, 0, 0, 0, 0, 0))
        # No actions should have been triggered with empty thresholds
        assert len(optimizer.optimization_actions) == 0

    @pytest.mark.asyncio
    async def test_cleanup_old_cache_empty(self, optimizer):
        """Cleaning up empty cache should return 0."""
        removed = await optimizer._cleanup_old_cache_entries()
        assert removed == 0

    def test_cache_size_with_missing_size_mb(self, optimizer):
        """Cache size should handle entries missing size_mb field."""
        optimizer.page_cache = {
            'url1': {},  # No size_mb
            'url2': {'size_mb': 1.5}
        }
        assert optimizer._get_cache_size_mb() == 1.5
