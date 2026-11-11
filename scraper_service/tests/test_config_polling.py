"""
Tests for the Configuration Polling Service.

This module tests the ConfigPollingService class which provides background
polling for configuration changes from the ASP.NET backend as a fallback
mechanism when webhook notifications fail.

Test coverage includes:
1. Polling lifecycle (start/stop)
2. Config refresh intervals
3. Change detection (hash comparison)
4. Callback notifications (LoadBalancer reload)
5. Edge cases: polling errors, rapid restarts, singleton behavior
"""

import pytest
import asyncio
import sys
import os
from datetime import datetime, timezone
from unittest.mock import Mock, AsyncMock, patch, MagicMock

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

# Import directly from the module file to avoid triggering config initialization
import importlib.util
spec = importlib.util.spec_from_file_location(
    "config_polling",
    os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "integrations", "config_polling.py")
)
config_polling_module = importlib.util.module_from_spec(spec)
spec.loader.exec_module(config_polling_module)

ConfigPollingService = config_polling_module.ConfigPollingService
get_config_poller = config_polling_module.get_config_poller
start_config_polling = config_polling_module.start_config_polling
stop_config_polling = config_polling_module.stop_config_polling


# Fixtures

@pytest.fixture
def fresh_poller():
    """Create a fresh ConfigPollingService instance for each test by resetting singleton."""
    # Reset singleton state
    ConfigPollingService._instance = None
    poller = ConfigPollingService()
    poller._initialized = False  # Reset initialized flag
    poller.__init__()  # Re-initialize
    yield poller
    # Cleanup: ensure poller is stopped
    if poller._running:
        poller._running = False
        if poller._task:
            poller._task.cancel()


@pytest.fixture
def reset_global_poller():
    """Reset the global poller before and after tests that use it."""
    original_instance = ConfigPollingService._instance
    original_global = config_polling_module._config_poller
    ConfigPollingService._instance = None
    config_polling_module._config_poller = None
    yield
    ConfigPollingService._instance = original_instance
    config_polling_module._config_poller = original_global


@pytest.fixture
def mock_config():
    """Create a mock config object for testing."""
    mock = Mock()
    mock.get_int = Mock(side_effect=lambda key, default: {
        'MAX_CONCURRENT_SCRAPERS': 10,
        'MAX_CONCURRENT_REQUESTS': 5,
    }.get(key, default))
    mock.get = Mock(side_effect=lambda key, default=None: {
        'LOAD_BALANCING_STRATEGY': 'RoundRobin',
    }.get(key, default))
    mock.load_from_database = AsyncMock()
    return mock


@pytest.fixture
def mock_load_balancer():
    """Create a mock load balancer for testing."""
    mock = Mock()
    mock.reload_config = AsyncMock()
    return mock


# Hash Computation Tests

class TestConfigHashComputation:
    """Tests for configuration hash computation."""

    def test_compute_hash_with_all_keys(self, fresh_poller):
        """Test hash computation includes all important keys."""
        config_values = {
            'MAX_CONCURRENT_SCRAPERS': 10,
            'LOAD_BALANCING_STRATEGY': 'RoundRobin',
            'MAX_CONCURRENT_REQUESTS': 5,

        }

        hash_result = fresh_poller._compute_config_hash(config_values)

        assert hash_result is not None
        assert len(hash_result) == 32  # MD5 hex digest is 32 characters
        assert all(c in '0123456789abcdef' for c in hash_result)

    def test_compute_hash_same_values_same_hash(self, fresh_poller):
        """Test that same config values produce same hash."""
        config_values = {
            'MAX_CONCURRENT_SCRAPERS': 10,
            'LOAD_BALANCING_STRATEGY': 'RoundRobin',
            'MAX_CONCURRENT_REQUESTS': 5,

        }

        hash1 = fresh_poller._compute_config_hash(config_values)
        hash2 = fresh_poller._compute_config_hash(config_values)

        assert hash1 == hash2

    def test_compute_hash_different_values_different_hash(self, fresh_poller):
        """Test that different config values produce different hash."""
        config1 = {
            'MAX_CONCURRENT_SCRAPERS': 10,
            'LOAD_BALANCING_STRATEGY': 'RoundRobin',
            'MAX_CONCURRENT_REQUESTS': 5,

        }
        config2 = {
            'MAX_CONCURRENT_SCRAPERS': 20,  # Changed
            'LOAD_BALANCING_STRATEGY': 'RoundRobin',
            'MAX_CONCURRENT_REQUESTS': 5,

        }

        hash1 = fresh_poller._compute_config_hash(config1)
        hash2 = fresh_poller._compute_config_hash(config2)

        assert hash1 != hash2

    def test_compute_hash_with_missing_keys(self, fresh_poller):
        """Test hash computation handles missing keys gracefully."""
        config_values = {
            'MAX_CONCURRENT_SCRAPERS': 10,
            # Missing other keys
        }

        hash_result = fresh_poller._compute_config_hash(config_values)

        assert hash_result is not None
        assert len(hash_result) == 32

    def test_compute_hash_empty_config(self, fresh_poller):
        """Test hash computation with empty config."""
        config_values = {}

        hash_result = fresh_poller._compute_config_hash(config_values)

        assert hash_result is not None
        assert len(hash_result) == 32

    def test_compute_hash_strategy_change_detected(self, fresh_poller):
        """Test that strategy change is detected via hash."""
        config1 = {
            'LOAD_BALANCING_STRATEGY': 'RoundRobin',
        }
        config2 = {
            'LOAD_BALANCING_STRATEGY': 'Performance',
        }

        hash1 = fresh_poller._compute_config_hash(config1)
        hash2 = fresh_poller._compute_config_hash(config2)

        assert hash1 != hash2


# Polling Lifecycle Tests

class TestPollingLifecycle:
    """Tests for polling service start/stop lifecycle."""

    @pytest.mark.asyncio
    async def test_start_polling(self, fresh_poller):
        """Test starting the polling service."""
        assert fresh_poller._running is False
        assert fresh_poller._task is None

        await fresh_poller.start(poll_interval_seconds=1)

        assert fresh_poller._running is True
        assert fresh_poller._task is not None
        assert fresh_poller._poll_interval_seconds == 1

        # Cleanup
        await fresh_poller.stop()

    @pytest.mark.asyncio
    async def test_start_polling_idempotent(self, fresh_poller):
        """Test that starting an already running poller does nothing."""
        await fresh_poller.start(poll_interval_seconds=1)
        original_task = fresh_poller._task

        await fresh_poller.start(poll_interval_seconds=5)  # Try to start again

        # Should still be the same task
        assert fresh_poller._task is original_task
        assert fresh_poller._poll_interval_seconds == 1  # Original interval preserved

        await fresh_poller.stop()

    @pytest.mark.asyncio
    async def test_stop_polling(self, fresh_poller):
        """Test stopping the polling service."""
        await fresh_poller.start(poll_interval_seconds=1)
        assert fresh_poller._running is True

        await fresh_poller.stop()

        assert fresh_poller._running is False
        assert fresh_poller._task is None

    @pytest.mark.asyncio
    async def test_stop_not_running(self, fresh_poller):
        """Test stopping a poller that isn't running does nothing."""
        assert fresh_poller._running is False

        # Should not raise
        await fresh_poller.stop()

        assert fresh_poller._running is False

    @pytest.mark.asyncio
    async def test_rapid_start_stop(self, fresh_poller):
        """Test rapid start/stop cycles don't cause issues."""
        for _ in range(5):
            await fresh_poller.start(poll_interval_seconds=1)
            assert fresh_poller._running is True
            await fresh_poller.stop()
            assert fresh_poller._running is False

    @pytest.mark.asyncio
    async def test_custom_poll_interval(self, fresh_poller):
        """Test setting custom poll interval."""
        await fresh_poller.start(poll_interval_seconds=120)

        assert fresh_poller._poll_interval_seconds == 120

        await fresh_poller.stop()

    @pytest.mark.asyncio
    async def test_default_poll_interval(self, fresh_poller):
        """Test default poll interval is 60 seconds."""
        assert fresh_poller._poll_interval_seconds == 60


# Poll and Reload Tests

class TestPollAndReload:
    """Tests for the _poll_and_reload method."""

    @pytest.fixture(autouse=True)
    def _stub_transport_self_heal(self):
        """Prevent the poll-loop's transport self-heal and post-reload
        transport rebuild from running the real `reconfigure_transport`
        / `get_transport` paths, which try to build an
        EmbeddingPreprocessor from mocked LLM config values and crash
        on Mock-vs-int comparison."""
        import transport as _transport_pkg
        fake_transport = Mock()
        fake_transport.reload_config = AsyncMock()
        with patch.object(
            _transport_pkg,
            'reconfigure_transport',
            new=AsyncMock(return_value=False),
        ), patch.object(
            _transport_pkg,
            'get_transport',
            new=Mock(return_value=fake_transport),
        ):
            yield

    @pytest.mark.asyncio
    async def test_first_poll_records_hash(self, fresh_poller, mock_config):
        """Test that first poll records the hash without reloading."""
        bootstrap = MagicMock()
        bootstrap.llm = MagicMock(model_name='test-model')

        with patch('config.config', mock_config), \
             patch('config.get_config', return_value=bootstrap), \
             patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=None):
            assert fresh_poller._last_config_hash is None
            initial_reload_count = fresh_poller._reload_count

            await fresh_poller._poll_and_reload()

            assert fresh_poller._last_config_hash is not None
            assert len(fresh_poller._last_config_hash) == 32
            assert fresh_poller._poll_count == 1
            # First poll should NOT trigger a reload
            assert fresh_poller._reload_count == initial_reload_count

    @pytest.mark.asyncio
    async def test_poll_no_change_no_reload(self, fresh_poller):
        """Test that unchanged config doesn't trigger reload."""
        mock_cfg = Mock()
        mock_cfg.get_int = Mock(return_value=10)
        mock_cfg.get = Mock(return_value='RoundRobin')
        mock_cfg.load_from_database = AsyncMock()

        bootstrap = MagicMock()
        bootstrap.llm = MagicMock(model_name='test-model')

        with patch('config.config', mock_cfg), \
             patch('config.get_config', return_value=bootstrap), \
             patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=None):
            # First poll to set initial hash
            await fresh_poller._poll_and_reload()
            assert fresh_poller._reload_count == 0

            # Second poll with same config
            await fresh_poller._poll_and_reload()

            # No reload should have occurred - reload_count must stay at 0
            assert fresh_poller._reload_count == 0
            assert fresh_poller._poll_count == 2
            mock_cfg.load_from_database.assert_not_called()

    @pytest.mark.asyncio
    async def test_poll_detects_config_change(self, fresh_poller):
        """Test that config change is detected and triggers reload."""
        mock_cfg = Mock()
        mock_cfg.get_int = Mock(return_value=10)
        mock_cfg.get = Mock(return_value='RoundRobin')
        mock_cfg.load_from_database = AsyncMock()

        bootstrap = MagicMock()
        bootstrap.llm = MagicMock(model_name='test-model')

        mock_loader = MagicMock()
        mock_loader.reload = AsyncMock(return_value=bootstrap)

        with patch('config.config', mock_cfg), \
             patch('config.get_config', return_value=bootstrap), \
             patch('config.get_config_loader', return_value=mock_loader), \
             patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=None):
            # First poll sets the initial hash
            await fresh_poller._poll_and_reload()
            assert fresh_poller._poll_count == 1
            assert fresh_poller._reload_count == 0

            # Simulate config change by modifying the stored hash so the
            # comparison in _poll_and_reload detects a difference
            fresh_poller._last_config_hash = "different_hash"

            # Second poll should detect change and trigger reload
            await fresh_poller._poll_and_reload()

            assert fresh_poller._poll_count == 2
            # load_from_database should have been called due to hash mismatch
            mock_cfg.load_from_database.assert_called_once()
            # The hash should have been updated to the new computed value
            assert fresh_poller._last_config_hash != "different_hash"

    @pytest.mark.asyncio
    async def test_poll_updates_last_poll_time(self, fresh_poller):
        """Test that polling updates the last poll time."""
        mock_cfg = Mock()
        mock_cfg.get_int = Mock(return_value=10)
        mock_cfg.get = Mock(return_value='RoundRobin')

        bootstrap = MagicMock()
        bootstrap.llm = MagicMock(model_name='test-model')

        with patch('config.config', mock_cfg), \
             patch('config.get_config', return_value=bootstrap), \
             patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=None):
            assert fresh_poller._last_poll_time is None
            before = datetime.now(timezone.utc)

            await fresh_poller._poll_and_reload()

            assert fresh_poller._last_poll_time is not None
            assert isinstance(fresh_poller._last_poll_time, datetime)
            # Verify the poll time is recent (within last 2 seconds)
            assert fresh_poller._last_poll_time >= before

    @pytest.mark.asyncio
    async def test_poll_increments_poll_count(self, fresh_poller):
        """Test that each poll increments the poll count."""
        mock_cfg = Mock()
        mock_cfg.get_int = Mock(return_value=10)
        mock_cfg.get = Mock(return_value='RoundRobin')

        bootstrap = MagicMock()
        bootstrap.llm = MagicMock(model_name='test-model')

        with patch('config.config', mock_cfg), \
             patch('config.get_config', return_value=bootstrap), \
             patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=None):
            assert fresh_poller._poll_count == 0

            await fresh_poller._poll_and_reload()
            assert fresh_poller._poll_count == 1

            await fresh_poller._poll_and_reload()
            assert fresh_poller._poll_count == 2

            await fresh_poller._poll_and_reload()
            assert fresh_poller._poll_count == 3

    @pytest.mark.asyncio
    async def test_poll_handles_exception_gracefully(self, fresh_poller):
        """Test that exceptions in polling don't crash the service."""
        mock_cfg = Mock()
        mock_cfg.get_int = Mock(side_effect=Exception("Config error"))

        initial_running = fresh_poller._running
        initial_reload_count = fresh_poller._reload_count
        with patch('config.config', mock_cfg), \
             patch('config.get_config', side_effect=Exception("LLM config error")), \
             patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=None):
            # Should not raise
            await fresh_poller._poll_and_reload()

            # The poller should still be in its prior state (not crashed/stopped)
            assert fresh_poller._running == initial_running
            # No reload should have happened due to the exception
            assert fresh_poller._reload_count == initial_reload_count


# Status Reporting Tests

class TestStatusReporting:
    """Tests for status reporting functionality."""

    def test_get_status_not_running(self, fresh_poller):
        """Test get_status when poller is not running."""
        status = fresh_poller.get_status()

        assert status['running'] is False
        assert status['poll_interval_seconds'] == 60
        assert status['last_poll_time'] is None
        assert status['poll_count'] == 0
        assert status['reload_count'] == 0
        assert status['last_config_hash'] is None

    @pytest.mark.asyncio
    async def test_get_status_running(self, fresh_poller):
        """Test get_status when poller is running."""
        await fresh_poller.start(poll_interval_seconds=30)

        status = fresh_poller.get_status()

        assert status['running'] is True
        assert status['poll_interval_seconds'] == 30

        await fresh_poller.stop()

    def test_get_status_after_polls(self, fresh_poller):
        """Test get_status reflects poll activity."""
        fresh_poller._poll_count = 5
        fresh_poller._reload_count = 2
        fresh_poller._last_poll_time = datetime.now(timezone.utc)
        fresh_poller._last_config_hash = "abcdef1234567890abcdef1234567890"

        status = fresh_poller.get_status()

        assert status['poll_count'] == 5
        assert status['reload_count'] == 2
        assert status['last_poll_time'] is not None
        assert status['last_config_hash'] == "abcdef12..."  # Truncated

    def test_get_status_hash_truncation(self, fresh_poller):
        """Test that config hash is truncated in status."""
        fresh_poller._last_config_hash = "0123456789abcdef0123456789abcdef"

        status = fresh_poller.get_status()

        assert status['last_config_hash'] == "01234567..."
        assert len(status['last_config_hash']) == 11  # 8 chars + "..."


# Singleton Pattern Tests

class TestSingletonPattern:
    """Tests for singleton pattern implementation."""

    def test_singleton_returns_same_instance(self, reset_global_poller):
        """Test that ConfigPollingService is a singleton."""
        ConfigPollingService._instance = None

        poller1 = ConfigPollingService()
        poller2 = ConfigPollingService()

        assert poller1 is poller2

    def test_get_config_poller_creates_singleton(self, reset_global_poller):
        """Test that get_config_poller creates and returns singleton."""
        ConfigPollingService._instance = None

        poller1 = get_config_poller()
        poller2 = get_config_poller()

        assert poller1 is poller2
        assert isinstance(poller1, ConfigPollingService)

    def test_initialization_only_once(self, reset_global_poller):
        """Test that singleton only initializes once."""
        ConfigPollingService._instance = None

        poller = ConfigPollingService()
        poller._poll_count = 100  # Modify state

        # Create another "instance"
        poller2 = ConfigPollingService()

        # State should be preserved (same instance)
        assert poller2._poll_count == 100


# Convenience Function Tests

class TestConvenienceFunctions:
    """Tests for module-level convenience functions."""

    @pytest.mark.asyncio
    async def test_start_config_polling_function(self, reset_global_poller):
        """Test the start_config_polling convenience function."""
        ConfigPollingService._instance = None

        await start_config_polling(poll_interval_seconds=30)

        poller = get_config_poller()
        assert poller._running is True
        assert poller._poll_interval_seconds == 30

        await stop_config_polling()

    @pytest.mark.asyncio
    async def test_stop_config_polling_function(self, reset_global_poller):
        """Test the stop_config_polling convenience function."""
        ConfigPollingService._instance = None

        await start_config_polling(poll_interval_seconds=30)
        await stop_config_polling()

        poller = get_config_poller()
        assert poller._running is False


# Poll Loop Tests

class TestPollLoop:
    """Tests for the polling loop behavior."""

    @pytest.mark.asyncio
    async def test_poll_loop_runs_continuously(self, fresh_poller):
        """Test that poll loop runs until stopped."""
        poll_calls = []

        async def mock_poll_and_reload():
            poll_calls.append(datetime.now(timezone.utc))
            if len(poll_calls) >= 3:
                fresh_poller._running = False  # Stop after 3 polls

        fresh_poller._poll_and_reload = mock_poll_and_reload
        fresh_poller._poll_interval_seconds = 0.01  # Very short interval for testing

        fresh_poller._running = True
        await fresh_poller._poll_loop()

        assert len(poll_calls) >= 3

    @pytest.mark.asyncio
    async def test_poll_loop_handles_exception_and_continues(self, fresh_poller):
        """Test that poll loop continues after exception."""
        poll_calls = []

        async def mock_poll_and_reload():
            poll_calls.append(datetime.now(timezone.utc))
            if len(poll_calls) == 1:
                raise Exception("Test error")
            if len(poll_calls) >= 3:
                fresh_poller._running = False

        fresh_poller._poll_and_reload = mock_poll_and_reload
        fresh_poller._poll_interval_seconds = 0.01

        fresh_poller._running = True
        await fresh_poller._poll_loop()

        # Loop should have continued after exception
        assert len(poll_calls) >= 3

    @pytest.mark.asyncio
    async def test_poll_loop_respects_running_flag(self, fresh_poller):
        """Test that poll loop stops when _running is False."""
        async def mock_poll_and_reload():
            fresh_poller._running = False

        fresh_poller._poll_and_reload = mock_poll_and_reload
        fresh_poller._poll_interval_seconds = 0.01

        fresh_poller._running = True
        await fresh_poller._poll_loop()

        # Should have stopped
        assert fresh_poller._running is False


# Load Balancer Reload Tests

class TestLoadBalancerReload:
    """Tests for LoadBalancer reload on config change."""

    @pytest.fixture(autouse=True)
    def _stub_transport_self_heal(self):
        """See TestPollAndReload._stub_transport_self_heal."""
        import transport as _transport_pkg
        fake_transport = Mock()
        fake_transport.reload_config = AsyncMock()
        with patch.object(
            _transport_pkg,
            'reconfigure_transport',
            new=AsyncMock(return_value=False),
        ), patch.object(
            _transport_pkg,
            'get_transport',
            new=Mock(return_value=fake_transport),
        ):
            yield

    @pytest.mark.asyncio
    async def test_reload_increments_reload_count(self, fresh_poller):
        """Test that successful reload increments reload count."""
        poll_count = [0]

        def get_int_side_effect(key, default):
            """Return different values after reload to simulate actual config change."""
            if key == 'MAX_CONCURRENT_SCRAPERS':
                return 10 if poll_count[0] == 0 else 20
            return default

        mock_cfg = Mock()
        mock_cfg.get_int = Mock(side_effect=get_int_side_effect)
        mock_cfg.get = Mock(return_value='RoundRobin')
        mock_cfg.load_from_database = AsyncMock()

        mock_lb = Mock()
        mock_lb.reload_config = AsyncMock()

        bootstrap_before = Mock(llm=Mock(model_name='test-model'))
        bootstrap_after = Mock(llm=Mock(model_name='test-model-v2'))
        mock_loader = Mock()
        mock_loader.reload = AsyncMock(return_value=bootstrap_after)

        with patch.dict('sys.modules', {
            'config': Mock(
                config=mock_cfg,
                get_config=Mock(return_value=bootstrap_before),
                get_config_loader=Mock(return_value=mock_loader),
            ),
            'integrations.load_balancer': Mock(get_load_balancer=Mock(return_value=mock_lb)),
            'integrations.llm_config_provider': Mock(
                get_llm_config=Mock(return_value=Mock(model_name='test-model')),
                refresh_llm_config=AsyncMock(return_value=Mock(model_name='test-model')),
            ),
            'integrations.aspnet_client': Mock(
                get_aspnet_client=Mock(return_value=None),
            ),
            # _poll_and_reload._refresh_llm_routes imports from
            # integrations.aspnet_http_client. Without this stub the real
            # singleton (cached across tests) gets used and the read times
            # out on getaddrinfo.
            'integrations.aspnet_http_client': Mock(
                get_aspnet_http_client=Mock(return_value=None),
            ),
        }):
            # First poll to set initial hash
            await fresh_poller._poll_and_reload()
            assert fresh_poller._poll_count == 1
            assert fresh_poller._reload_count == 0
            assert fresh_poller._last_config_hash is not None

            # Simulate config change: set a fake hash so comparison triggers reload,
            # and change the get_int return values so post-reload hash differs
            fresh_poller._last_config_hash = "different_hash"
            poll_count[0] = 1

            # Poll again to trigger reload
            await fresh_poller._poll_and_reload()

            assert fresh_poller._poll_count == 2
            # Reload count must have incremented by exactly 1
            assert fresh_poller._reload_count == 1
            mock_cfg.load_from_database.assert_called_once()
            mock_lb.reload_config.assert_called_once()

    @pytest.mark.asyncio
    async def test_load_balancer_exception_handled(self, fresh_poller):
        """Test that LoadBalancer reload exception is handled gracefully."""
        poll_count = [0]

        def get_int_side_effect(key, default):
            if key == 'MAX_CONCURRENT_SCRAPERS':
                return 10 if poll_count[0] == 0 else 20
            return default

        mock_cfg = Mock()
        mock_cfg.get_int = Mock(side_effect=get_int_side_effect)
        mock_cfg.get = Mock(return_value='RoundRobin')
        mock_cfg.load_from_database = AsyncMock()

        mock_lb = Mock()
        # Use an OSError so it hits the targeted (ImportError, AttributeError,
        # httpx.HTTPError, OSError) handler in _poll_and_reload — the cycle
        # then continues and the hash is allowed to update.
        mock_lb.reload_config = AsyncMock(side_effect=OSError("LB error"))

        bootstrap_before = Mock(llm=Mock(model_name='test-model'))
        bootstrap_after = Mock(llm=Mock(model_name='test-model-v2'))
        mock_loader = Mock()
        mock_loader.reload = AsyncMock(return_value=bootstrap_after)

        with patch.dict('sys.modules', {
            'config': Mock(
                config=mock_cfg,
                get_config=Mock(return_value=bootstrap_before),
                get_config_loader=Mock(return_value=mock_loader),
            ),
            'integrations.load_balancer': Mock(get_load_balancer=Mock(return_value=mock_lb)),
            'integrations.llm_config_provider': Mock(
                get_llm_config=Mock(return_value=Mock(model_name='test-model')),
                refresh_llm_config=AsyncMock(return_value=Mock(model_name='test-model')),
            ),
            'integrations.aspnet_client': Mock(
                get_aspnet_client=Mock(return_value=None),
            ),
            # _poll_and_reload._refresh_llm_routes imports from
            # integrations.aspnet_http_client. Without this stub the real
            # singleton (cached across tests) gets used and the read times
            # out on getaddrinfo.
            'integrations.aspnet_http_client': Mock(
                get_aspnet_http_client=Mock(return_value=None),
            ),
        }):
            # First poll
            await fresh_poller._poll_and_reload()
            assert fresh_poller._poll_count == 1
            assert fresh_poller._reload_count == 0

            # Simulate config change
            fresh_poller._last_config_hash = "different_hash"
            poll_count[0] = 1

            # Should not raise despite LB exception
            await fresh_poller._poll_and_reload()

            # Poller should have continued to poll successfully
            assert fresh_poller._poll_count == 2
            # Reload count should NOT have incremented because LB.reload_config threw
            assert fresh_poller._reload_count == 0
            # The hash should have been updated despite the LB error
            assert fresh_poller._last_config_hash is not None
            assert fresh_poller._last_config_hash != "different_hash"
            # load_from_database was called (the reload was attempted)
            mock_cfg.load_from_database.assert_called_once()


# Edge Cases and Error Handling

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_stop_cancels_running_task(self, fresh_poller):
        """Test that stop properly cancels the running task."""
        # Replace the loop body with a no-op so the spawned task doesn't
        # reach into real backend HTTP / DNS during teardown.
        fresh_poller._poll_and_reload = AsyncMock()
        await fresh_poller.start(poll_interval_seconds=60)

        task = fresh_poller._task
        assert task is not None
        assert not task.done()

        await fresh_poller.stop()

        # Task should be cancelled
        assert fresh_poller._task is None

    @pytest.mark.asyncio
    async def test_concurrent_start_calls(self, fresh_poller):
        """Test handling concurrent start calls."""
        # Replace the loop body with a no-op so the spawned task doesn't
        # reach into real backend HTTP / DNS during teardown.
        fresh_poller._poll_and_reload = AsyncMock()
        # Start multiple times concurrently
        await asyncio.gather(
            fresh_poller.start(poll_interval_seconds=10),
            fresh_poller.start(poll_interval_seconds=20),
            fresh_poller.start(poll_interval_seconds=30),
        )

        # Only one should succeed (first one)
        assert fresh_poller._running is True
        assert fresh_poller._poll_interval_seconds == 10

        await fresh_poller.stop()

    @pytest.mark.asyncio
    async def test_concurrent_stop_calls(self, fresh_poller):
        """Test handling concurrent stop calls."""
        fresh_poller._poll_and_reload = AsyncMock()
        await fresh_poller.start(poll_interval_seconds=10)

        # Stop multiple times concurrently
        await asyncio.gather(
            fresh_poller.stop(),
            fresh_poller.stop(),
            fresh_poller.stop(),
        )

        # Should be cleanly stopped
        assert fresh_poller._running is False
        assert fresh_poller._task is None

    def test_hash_deterministic_across_key_order(self, fresh_poller):
        """Test that hash is deterministic regardless of dict key order."""
        config1 = {
            'MAX_CONCURRENT_SCRAPERS': 10,
            'LOAD_BALANCING_STRATEGY': 'RoundRobin',
            'MAX_CONCURRENT_REQUESTS': 5,

        }
        # Same values, different order
        config2 = {

            'MAX_CONCURRENT_REQUESTS': 5,
            'LOAD_BALANCING_STRATEGY': 'RoundRobin',
            'MAX_CONCURRENT_SCRAPERS': 10,
        }

        hash1 = fresh_poller._compute_config_hash(config1)
        hash2 = fresh_poller._compute_config_hash(config2)

        # Hashes should be the same (keys are sorted internally)
        assert hash1 == hash2

    def test_hash_with_none_values(self, fresh_poller):
        """Test hash computation with None values."""
        config_values = {
            'MAX_CONCURRENT_SCRAPERS': None,
            'LOAD_BALANCING_STRATEGY': None,
        }

        hash_result = fresh_poller._compute_config_hash(config_values)

        assert hash_result is not None
        assert len(hash_result) == 32

    def test_hash_with_special_characters(self, fresh_poller):
        """Test hash computation with special characters in values."""
        config_values = {
            'LOAD_BALANCING_STRATEGY': 'Round=Robin;Special',
        }

        hash_result = fresh_poller._compute_config_hash(config_values)

        assert hash_result is not None
        assert len(hash_result) == 32


# Integration-like Tests

class TestIntegrationScenarios:
    """Tests for integration-like scenarios."""

    @pytest.mark.asyncio
    async def test_full_polling_cycle(self, fresh_poller):
        """Test a complete polling cycle from start to stop."""
        poll_times = []

        async def track_poll():
            poll_times.append(datetime.now(timezone.utc))
            if len(poll_times) >= 2:
                fresh_poller._running = False

        original_poll = fresh_poller._poll_and_reload
        fresh_poller._poll_and_reload = track_poll

        # Start with very short interval
        await fresh_poller.start(poll_interval_seconds=0.01)

        # Wait for loop to complete
        if fresh_poller._task:
            try:
                await asyncio.wait_for(fresh_poller._task, timeout=1.0)
            except asyncio.TimeoutError:
                fresh_poller._running = False
            except asyncio.CancelledError:
                pass

        assert len(poll_times) >= 2

    @pytest.mark.asyncio
    async def test_restart_preserves_state(self, fresh_poller):
        """Test that restart doesn't lose poll count."""
        fresh_poller._poll_count = 10
        fresh_poller._reload_count = 3

        await fresh_poller.start(poll_interval_seconds=60)
        await fresh_poller.stop()

        # State should be preserved
        assert fresh_poller._poll_count == 10
        assert fresh_poller._reload_count == 3

    @pytest.mark.asyncio
    async def test_status_reflects_runtime_state(self, fresh_poller):
        """Test that status accurately reflects runtime state."""
        # Initial state
        status = fresh_poller.get_status()
        assert status['running'] is False
        assert status['poll_count'] == 0

        # After simulated activity
        fresh_poller._poll_count = 5
        fresh_poller._last_poll_time = datetime.now(timezone.utc)
        fresh_poller._last_config_hash = "test_hash_1234567890123456"

        status = fresh_poller.get_status()
        assert status['poll_count'] == 5
        assert status['last_poll_time'] is not None
        assert status['last_config_hash'] is not None


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
