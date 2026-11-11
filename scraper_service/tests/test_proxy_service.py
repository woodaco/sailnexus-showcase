"""
Tests for the Proxy Service module.

These tests verify the proxy management functionality including:
- Proxy service initialization
- Proxy rotation logic
- Metrics tracking (success/failure rates)
- Proxy validation
- Pool management
- Session-proxy coordination
- Edge cases: empty pool, all proxies failed, proxy timeout
"""

import pytest
import asyncio
import sys
import os
from unittest.mock import Mock, AsyncMock, patch, MagicMock
from datetime import datetime, timedelta

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from integrations.proxy_service import (
    ProxyService,
    ProxySessionMetrics,
    get_proxy_service,
    get_proxy_service_async,
    get_current_proxy_url,
    is_proxy_enabled,
    record_proxy_request,
)
from config import (
    ProxyProviderConfigSchema,
)


# Helpers


def _patch_get_config(scraper_config, proxy_providers):
    """Patch integrations.proxy_service.get_config to expose the two
    sections ProxyService reads from the BootstrapPayload.
    """
    cfg = MagicMock()
    cfg.scraper_service = scraper_config
    cfg.proxy_providers = list(proxy_providers)
    return patch('integrations.proxy_service.get_config', return_value=cfg)


# Fixtures

@pytest.fixture
def proxy_service():
    """Create a fresh ProxyService instance for each test."""
    # Reset global instance for isolation
    import integrations.proxy_service as ps_module
    ps_module._proxy_service = None
    return ProxyService()


@pytest.fixture
def sample_proxy_provider():
    """Provide a sample proxy provider configuration."""
    return ProxyProviderConfigSchema(
        id=1,
        provider_type="iproyal",
        name="IPRoyal Residential",
        is_enabled=True,
        username="test_user",
        password="test_pass",
        proxy_host="proxy.iproyal.com",
        proxy_port=12321,
        protocol="http",
        country="US",
        session_type="rotating",
        session_duration_minutes=10,
        proxy_url="http://test_user:test_pass@proxy.iproyal.com:12321",
        max_requests_per_minute=100,
        max_concurrent_connections=10,
        connection_timeout_seconds=30
    )


@pytest.fixture
def sample_proxy_providers():
    """Provide multiple proxy provider configurations for rotation tests."""
    common = dict(
        session_duration_minutes=10,
        max_requests_per_minute=100,
        max_concurrent_connections=10,
        connection_timeout_seconds=30,
    )
    return [
        ProxyProviderConfigSchema(
            id=1,
            provider_type="iproyal",
            name="IPRoyal Residential",
            is_enabled=True,
            username="user1",
            password="pass1",
            proxy_host="proxy.iproyal.com",
            proxy_port=12321,
            protocol="http",
            country="US",
            session_type="rotating",
            proxy_url="http://user1:pass1@proxy.iproyal.com:12321",
            **common,
        ),
        ProxyProviderConfigSchema(
            id=2,
            provider_type="brightdata",
            name="BrightData Residential",
            is_enabled=True,
            username="user2",
            password="pass2",
            proxy_host="proxy.brightdata.com",
            proxy_port=22225,
            protocol="http",
            country="US",
            session_type="rotating",
            proxy_url="http://user2:pass2@proxy.brightdata.com:22225",
            **common,
        ),
        ProxyProviderConfigSchema(
            id=3,
            provider_type="oxylabs",
            name="Oxylabs Residential",
            is_enabled=True,
            username="user3",
            password="pass3",
            proxy_host="proxy.oxylabs.io",
            proxy_port=7777,
            protocol="http",
            country="US",
            session_type="rotating",
            proxy_url="http://user3:pass3@proxy.oxylabs.io:7777",
            **common,
        )
    ]


@pytest.fixture
def mock_scraper_config():
    """Create a mock scraper service configuration."""
    mock = Mock()
    mock.enable_proxies = True
    mock.proxy_provider = "iproyal"
    return mock


@pytest.fixture
def mock_scraper_config_disabled():
    """Create a mock scraper service configuration with proxies disabled."""
    mock = Mock()
    mock.enable_proxies = False
    mock.proxy_provider = ""
    return mock


# Tests for ProxySessionMetrics Dataclass

class TestProxySessionMetrics:
    """Tests for ProxySessionMetrics dataclass."""

    def test_default_values(self):
        """Test default metric values."""
        metrics = ProxySessionMetrics(
            provider_id=1,
            provider_type="iproyal",
            session_id="test_session"
        )

        assert metrics.provider_id == 1
        assert metrics.provider_type == "iproyal"
        assert metrics.session_id == "test_session"
        assert metrics.request_count == 0
        assert metrics.success_count == 0
        assert metrics.failure_count == 0
        assert metrics.total_response_time_ms == 0.0
        assert metrics.last_error is None
        assert metrics.last_error_at is None
        assert isinstance(metrics.created_at, datetime)

    def test_metrics_tracking(self):
        """Test metrics can be updated."""
        metrics = ProxySessionMetrics(
            provider_id=1,
            provider_type="iproyal",
            session_id="test_session"
        )

        metrics.request_count = 10
        metrics.success_count = 8
        metrics.failure_count = 2
        metrics.total_response_time_ms = 5000.0

        assert metrics.request_count == 10
        assert metrics.success_count == 8
        assert metrics.failure_count == 2
        assert metrics.total_response_time_ms == 5000.0

    def test_error_tracking(self):
        """Test error tracking in metrics."""
        metrics = ProxySessionMetrics(
            provider_id=1,
            provider_type="iproyal",
            session_id="test_session"
        )

        error_time = datetime.now()
        metrics.last_error = "Connection timeout"
        metrics.last_error_at = error_time

        assert metrics.last_error == "Connection timeout"
        assert metrics.last_error_at == error_time


# Tests for ProxyService Initialization

class TestProxyServiceInitialization:
    """Tests for ProxyService initialization."""

    def test_service_default_state(self, proxy_service):
        """Test that service initializes with correct default state."""
        assert proxy_service._initialized is False
        assert proxy_service._enabled is False
        assert proxy_service._active_provider is None
        assert proxy_service._all_providers == []
        assert proxy_service._current_session_metrics is None
        assert proxy_service._flaresolverr_session_id is None
        assert proxy_service._consecutive_errors == 0

    def test_service_default_configuration(self, proxy_service):
        """Test default configuration values."""
        assert proxy_service._metrics_flush_interval == 60
        assert proxy_service._rotation_after_requests == 50
        assert proxy_service._rotation_after_errors == 5

    @pytest.mark.asyncio
    async def test_initialize_with_proxies_disabled(self, proxy_service, mock_scraper_config_disabled):
        """Test initialization when proxies are disabled in config."""
        with _patch_get_config(mock_scraper_config_disabled, []):
            result = await proxy_service.initialize()

            assert result is False
            assert proxy_service._initialized is True
            assert proxy_service._enabled is False

    @pytest.mark.asyncio
    async def test_initialize_with_no_providers(self, proxy_service, mock_scraper_config):
        """Test initialization when no proxy providers are configured."""
        with _patch_get_config(mock_scraper_config, []):
            result = await proxy_service.initialize()

            assert result is False
            assert proxy_service._initialized is True
            assert proxy_service._enabled is False

    @pytest.mark.asyncio
    async def test_initialize_with_preferred_provider(
        self, proxy_service, mock_scraper_config, sample_proxy_providers
    ):
        """Test initialization selects preferred provider from config."""
        mock_scraper_config.proxy_provider = "brightdata"

        with _patch_get_config(mock_scraper_config, sample_proxy_providers):
            result = await proxy_service.initialize()

            assert result is True
            assert proxy_service._enabled is True
            assert proxy_service._active_provider.provider_type == "brightdata"

    @pytest.mark.asyncio
    async def test_initialize_falls_back_to_first_provider(
        self, proxy_service, mock_scraper_config, sample_proxy_providers
    ):
        """Test initialization falls back to first provider if preferred not found."""
        mock_scraper_config.proxy_provider = "nonexistent"

        with _patch_get_config(mock_scraper_config, sample_proxy_providers):
            result = await proxy_service.initialize()

            assert result is True
            assert proxy_service._active_provider == sample_proxy_providers[0]

    @pytest.mark.asyncio
    async def test_initialize_creates_session_metrics(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test that initialization creates session metrics."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            result = await proxy_service.initialize()

            assert result is True
            assert proxy_service._current_session_metrics is not None
            assert proxy_service._current_session_metrics.provider_id == sample_proxy_provider.id
            assert proxy_service._current_session_metrics.provider_type == sample_proxy_provider.provider_type

    @pytest.mark.asyncio
    async def test_initialize_handles_exception(self, proxy_service):
        """Test initialization handles exceptions gracefully.

        ``initialize`` catches ``(AttributeError, KeyError, ValueError)``;
        we raise ``AttributeError`` to model the realistic "bootstrap
        snapshot missing a field" failure.
        """
        with patch('integrations.proxy_service.get_config',
                   side_effect=AttributeError("Connection error")):
            result = await proxy_service.initialize()

            assert result is False
            assert proxy_service._enabled is False
            assert proxy_service._initialized is True


# Tests for Proxy URL Retrieval

class TestProxyUrlRetrieval:
    """Tests for proxy URL retrieval."""

    @pytest.mark.asyncio
    async def test_get_proxy_url_uninitialized(self, proxy_service, mock_scraper_config, sample_proxy_provider):
        """Test get_proxy_url initializes service if needed."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            url = await proxy_service.get_proxy_url()

            assert proxy_service._initialized is True
            assert url == sample_proxy_provider.proxy_url

    @pytest.mark.asyncio
    async def test_get_proxy_url_when_disabled(self, proxy_service, mock_scraper_config_disabled):
        """Test get_proxy_url returns None when proxies disabled."""
        with _patch_get_config(mock_scraper_config_disabled, []):
            url = await proxy_service.get_proxy_url()

            assert url is None

    @pytest.mark.asyncio
    async def test_get_proxy_url_for_httpx(self, proxy_service, mock_scraper_config, sample_proxy_provider):
        """Test get_proxy_url_for_httpx returns correct format."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            proxy_url = await proxy_service.get_proxy_url_for_httpx()

            assert proxy_url is not None
            assert isinstance(proxy_url, str)
            assert proxy_url == sample_proxy_provider.proxy_url

    @pytest.mark.asyncio
    async def test_get_proxy_url_for_httpx_when_disabled(self, proxy_service, mock_scraper_config_disabled):
        """Test get_proxy_url_for_httpx returns None when disabled."""
        with _patch_get_config(mock_scraper_config_disabled, []):
            proxy_dict = await proxy_service.get_proxy_url_for_httpx()

            assert proxy_dict is None


# Tests for Metrics Tracking

class TestMetricsTracking:
    """Tests for request metrics tracking."""

    @pytest.mark.asyncio
    async def test_record_successful_request(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test recording a successful request updates metrics."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            await proxy_service.record_request(success=True, response_time_ms=150.0)

            metrics = proxy_service._current_session_metrics
            assert metrics.request_count == 1
            assert metrics.success_count == 1
            assert metrics.failure_count == 0
            assert metrics.total_response_time_ms == 150.0
            assert proxy_service._consecutive_errors == 0

    @pytest.mark.asyncio
    async def test_record_failed_request(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test recording a failed request updates metrics."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            await proxy_service.record_request(
                success=False,
                response_time_ms=5000.0,
                error_message="Connection timeout"
            )

            metrics = proxy_service._current_session_metrics
            assert metrics.request_count == 1
            assert metrics.success_count == 0
            assert metrics.failure_count == 1
            assert metrics.last_error == "Connection timeout"
            assert metrics.last_error_at is not None
            assert proxy_service._consecutive_errors == 1

    @pytest.mark.asyncio
    async def test_consecutive_errors_reset_on_success(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test that consecutive errors counter resets on success."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            # Record some failures
            await proxy_service.record_request(success=False, error_message="Error 1")
            await proxy_service.record_request(success=False, error_message="Error 2")
            assert proxy_service._consecutive_errors == 2

            # Record a success
            await proxy_service.record_request(success=True, response_time_ms=100.0)
            assert proxy_service._consecutive_errors == 0

    @pytest.mark.asyncio
    async def test_record_request_without_initialization(self, proxy_service):
        """Test recording request without session metrics does nothing."""
        # Not initialized, so no metrics
        await proxy_service.record_request(success=True, response_time_ms=100.0)
        # Should not raise, just do nothing


# Tests for Proxy Rotation

class TestProxyRotation:
    """Tests for proxy rotation logic."""

    @pytest.fixture(autouse=True)
    def _stub_global_fetcher(self):
        """Skip real AntiBotFetcher build during rotation tests — its build
        path tries to spin up FlareSolverr/StrategyLearner with real network."""
        with patch(
            'integrations.anti_bot.get_global_fetcher',
            new_callable=AsyncMock,
            return_value=None,
        ):
            yield

    @pytest.mark.asyncio
    async def test_rotation_after_consecutive_errors(
        self, proxy_service, mock_scraper_config, sample_proxy_providers
    ):
        """Test rotation occurs after too many consecutive errors."""
        with _patch_get_config(mock_scraper_config, sample_proxy_providers):
            await proxy_service.initialize()

            original_provider = proxy_service._active_provider

            # Record enough failures to trigger rotation
            for _ in range(proxy_service._rotation_after_errors):
                await proxy_service.record_request(
                    success=False,
                    error_message="Connection error"
                )

            # Provider should have changed
            assert proxy_service._active_provider != original_provider

    @pytest.mark.asyncio
    async def test_rotation_after_request_limit(
        self, proxy_service, mock_scraper_config, sample_proxy_providers
    ):
        """Test rotation occurs after reaching request limit."""
        with _patch_get_config(mock_scraper_config, sample_proxy_providers):
            await proxy_service.initialize()

            # Reduce limit for test
            proxy_service._rotation_after_requests = 5

            original_provider = proxy_service._active_provider

            # Record enough requests to trigger rotation
            for _ in range(proxy_service._rotation_after_requests):
                await proxy_service.record_request(success=True, response_time_ms=100.0)

            # Provider should have changed
            assert proxy_service._active_provider != original_provider

    @pytest.mark.asyncio
    async def test_no_rotation_with_single_provider(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test no rotation possible with only one provider."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            result = await proxy_service.rotate_provider()

            assert result is False
            assert proxy_service._active_provider == sample_proxy_provider

    @pytest.mark.asyncio
    async def test_rotate_provider_resets_metrics(
        self, proxy_service, mock_scraper_config, sample_proxy_providers
    ):
        """Test rotation resets session metrics."""
        with _patch_get_config(mock_scraper_config, sample_proxy_providers):
            await proxy_service.initialize()

            # Record some requests
            await proxy_service.record_request(success=True, response_time_ms=100.0)
            await proxy_service.record_request(success=False, error_message="Error")
            proxy_service._consecutive_errors = 3

            old_provider_id = proxy_service._current_session_metrics.provider_id
            old_request_count = proxy_service._current_session_metrics.request_count

            # Wait a bit to ensure timestamp changes for session ID
            await asyncio.sleep(0.01)

            result = await proxy_service.rotate_provider()

            assert result is True
            # New session metrics should have different provider
            assert proxy_service._current_session_metrics.provider_id != old_provider_id
            # Request count should be reset
            assert proxy_service._current_session_metrics.request_count == 0
            assert old_request_count > 0  # Verify we had requests before
            assert proxy_service._consecutive_errors == 0


# Tests for Session Management

class TestSessionManagement:
    """Tests for session-proxy coordination."""

    def test_register_session(self, proxy_service):
        """Test registering a session with proxy."""
        proxy_service.register_session("session_123", "http://proxy:8080")

        assert "session_123" in proxy_service._proxy_session_map
        assert proxy_service._proxy_session_map["session_123"] == "http://proxy:8080"

    def test_register_session_ignores_empty(self, proxy_service):
        """Test registering with empty values is ignored."""
        proxy_service.register_session("", "http://proxy:8080")
        proxy_service.register_session("session_123", "")
        proxy_service.register_session("", "")
        proxy_service.register_session(None, "http://proxy:8080")

        assert len(proxy_service._proxy_session_map) == 0

    def test_unregister_session(self, proxy_service):
        """Test unregistering a session."""
        proxy_service._proxy_session_map["session_123"] = "http://proxy:8080"

        proxy_service.unregister_session("session_123")

        assert "session_123" not in proxy_service._proxy_session_map

    def test_unregister_nonexistent_session(self, proxy_service):
        """Test unregistering a nonexistent session does not raise."""
        proxy_service.unregister_session("nonexistent")
        # Should not raise

    def test_get_sessions_for_proxy(self, proxy_service):
        """Test getting all sessions using a specific proxy."""
        proxy_url = "http://proxy:8080"
        proxy_service._proxy_session_map = {
            "session_1": proxy_url,
            "session_2": proxy_url,
            "session_3": "http://other:9090"
        }

        sessions = proxy_service.get_sessions_for_proxy(proxy_url)

        assert len(sessions) == 2
        assert "session_1" in sessions
        assert "session_2" in sessions
        assert "session_3" not in sessions

    def test_get_sessions_for_proxy_empty(self, proxy_service):
        """Test getting sessions for unused proxy returns empty list."""
        sessions = proxy_service.get_sessions_for_proxy("http://unused:1234")

        assert sessions == []


# Tests for Status Reporting

class TestStatusReporting:
    """Tests for proxy service status reporting."""

    @pytest.mark.asyncio
    async def test_get_status_uninitialized(self, proxy_service):
        """Test getting status when uninitialized."""
        status = await proxy_service.get_status()

        assert status["initialized"] is False
        assert status["enabled"] is False
        assert status["active_provider"] is None
        assert status["metrics"] is None

    @pytest.mark.asyncio
    async def test_get_status_initialized(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test getting status when initialized."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            # Record some activity
            await proxy_service.record_request(success=True, response_time_ms=100.0)
            await proxy_service.record_request(success=True, response_time_ms=200.0)
            await proxy_service.record_request(success=False, error_message="Error")

            status = await proxy_service.get_status()

            assert status["initialized"] is True
            assert status["enabled"] is True
            assert status["active_provider"]["id"] == sample_proxy_provider.id
            assert status["active_provider"]["type"] == sample_proxy_provider.provider_type
            assert status["metrics"]["request_count"] == 3
            assert status["metrics"]["success_count"] == 2
            assert status["metrics"]["failure_count"] == 1
            assert status["metrics"]["success_rate"] == pytest.approx(2/3)
            assert status["metrics"]["avg_response_time_ms"] == 100.0

    @pytest.mark.asyncio
    async def test_get_status_lists_all_providers(
        self, proxy_service, mock_scraper_config, sample_proxy_providers
    ):
        """Test status lists all available providers."""
        with _patch_get_config(mock_scraper_config, sample_proxy_providers):
            await proxy_service.initialize()

            status = await proxy_service.get_status()

            assert len(status["all_providers"]) == 3
            provider_types = [p["type"] for p in status["all_providers"]]
            assert "iproyal" in provider_types
            assert "brightdata" in provider_types
            assert "oxylabs" in provider_types


# Tests for Configuration Refresh

class TestConfigurationRefresh:
    """Tests for configuration refresh functionality."""

    @pytest.mark.asyncio
    async def test_refresh_configuration(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test refreshing configuration reloads from database."""
        cfg = MagicMock()
        cfg.scraper_service = mock_scraper_config
        cfg.proxy_providers = [sample_proxy_provider]
        with patch('integrations.proxy_service.get_config', return_value=cfg) as mock_get_config:
            await proxy_service.initialize()

            # Refresh should re-initialize (another get_config call)
            await proxy_service.refresh_configuration()

            # get_config should have been called at least twice
            # (once for initialize, once for refresh->initialize)
            assert mock_get_config.call_count >= 2


# Tests for Shutdown

class TestShutdown:
    """Tests for proxy service shutdown."""

    @pytest.mark.asyncio
    async def test_shutdown_flushes_metrics(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test shutdown flushes final metrics without raising."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            # Record some activity
            await proxy_service.record_request(success=True, response_time_ms=100.0)

            # Should log metrics and complete without error
            await proxy_service.shutdown()


# Tests for Global Functions

class TestGlobalFunctions:
    """Tests for global proxy service functions."""

    def test_get_proxy_service_returns_singleton(self):
        """Test get_proxy_service returns singleton instance."""
        import integrations.proxy_service as ps_module
        ps_module._proxy_service = None

        service1 = get_proxy_service()
        service2 = get_proxy_service()

        assert service1 is service2

    @pytest.mark.asyncio
    async def test_get_proxy_service_async_initializes(self, mock_scraper_config, sample_proxy_provider):
        """Test get_proxy_service_async initializes the service."""
        import integrations.proxy_service as ps_module
        ps_module._proxy_service = None

        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            service = await get_proxy_service_async()

            assert service.is_initialized is True

    @pytest.mark.asyncio
    async def test_get_current_proxy_url_convenience(self, mock_scraper_config, sample_proxy_provider):
        """Test get_current_proxy_url convenience function."""
        import integrations.proxy_service as ps_module
        ps_module._proxy_service = None

        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            url = await get_current_proxy_url()

            assert url == sample_proxy_provider.proxy_url

    @pytest.mark.asyncio
    async def test_is_proxy_enabled_convenience(self, mock_scraper_config, sample_proxy_provider):
        """Test is_proxy_enabled convenience function."""
        import integrations.proxy_service as ps_module
        ps_module._proxy_service = None

        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            enabled = await is_proxy_enabled()

            assert enabled is True

    @pytest.mark.asyncio
    async def test_record_proxy_request_convenience(self, mock_scraper_config, sample_proxy_provider):
        """Test record_proxy_request convenience function."""
        import integrations.proxy_service as ps_module
        ps_module._proxy_service = None

        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await get_proxy_service_async()  # Initialize

            await record_proxy_request(success=True, response_time_ms=100.0)

            service = get_proxy_service()
            assert service._current_session_metrics.request_count == 1


# Tests for Edge Cases

class TestEdgeCases:
    """Tests for edge cases and error conditions."""

    @pytest.mark.asyncio
    async def test_empty_proxy_pool(self, proxy_service, mock_scraper_config):
        """Test behavior when proxy pool is empty."""
        with _patch_get_config(mock_scraper_config, []):
            result = await proxy_service.initialize()

            assert result is False
            assert proxy_service.is_enabled is False

            url = await proxy_service.get_proxy_url()
            assert url is None

    @pytest.mark.asyncio
    async def test_metrics_flush_on_interval(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test metrics flush path runs on interval without raising."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            # Set last flush time in the past
            proxy_service._last_metrics_flush = datetime.now() - timedelta(seconds=120)

            # Record a request, which should trigger flush path
            await proxy_service.record_request(success=True, response_time_ms=100.0)

            # Flush timestamp should have been updated
            assert (datetime.now() - proxy_service._last_metrics_flush).total_seconds() < 5

    @pytest.mark.asyncio
    async def test_is_enabled_property(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test is_enabled property reflects correct state."""
        assert proxy_service.is_enabled is False

        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            assert proxy_service.is_enabled is True

    @pytest.mark.asyncio
    async def test_is_initialized_property(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test is_initialized property reflects correct state."""
        assert proxy_service.is_initialized is False

        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            assert proxy_service.is_initialized is True

    @pytest.mark.asyncio
    async def test_get_active_provider_initializes_if_needed(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test get_active_provider initializes service if needed."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            provider = await proxy_service.get_active_provider()

            assert proxy_service.is_initialized is True
            assert provider == sample_proxy_provider

    @pytest.mark.asyncio
    async def test_rotation_destroys_flaresolverr_sessions(
        self, proxy_service, mock_scraper_config, sample_proxy_providers
    ):
        """Test rotation destroys associated FlareSolverr sessions."""
        # rotate_provider now delegates to AntiBotFetcher's SessionPool,
        # StrategyLearner, and CircuitBreakerRegistry via get_global_fetcher.
        # Mock that boundary so the test doesn't require a real fetcher.
        mock_pool = AsyncMock()
        mock_pool.cleanup_for_proxy = AsyncMock(return_value=2)
        mock_learner = AsyncMock()
        mock_learner.clear_for_proxy = AsyncMock(return_value=2)
        mock_circuit = AsyncMock()
        mock_circuit.reset_all_geo_blocks = AsyncMock()
        mock_fetcher = MagicMock()
        mock_fetcher._pool = mock_pool
        mock_fetcher._learner = mock_learner
        mock_fetcher._circuit = mock_circuit

        with _patch_get_config(mock_scraper_config, sample_proxy_providers):
            with patch('integrations.anti_bot.get_global_fetcher',
                       new_callable=AsyncMock, return_value=mock_fetcher):
                await proxy_service.initialize()

                # Register some sessions
                proxy_url = await proxy_service.get_proxy_url()
                proxy_service.register_session("session_1", proxy_url)
                proxy_service.register_session("session_2", proxy_url)

                # Rotate provider
                await proxy_service.rotate_provider()

                # Legacy session map should be cleared
                assert "session_1" not in proxy_service._proxy_session_map
                assert "session_2" not in proxy_service._proxy_session_map
                # AntiBot components should have been invalidated
                mock_pool.cleanup_for_proxy.assert_awaited()
                mock_learner.clear_for_proxy.assert_awaited()
                mock_circuit.reset_all_geo_blocks.assert_awaited()

    @pytest.mark.asyncio
    async def test_metrics_not_flushed_when_no_requests(
        self, proxy_service, mock_scraper_config, sample_proxy_provider
    ):
        """Test metrics flush short-circuits when there are no requests."""
        with _patch_get_config(mock_scraper_config, [sample_proxy_provider]):
            await proxy_service.initialize()

            # Force flush with no requests; should just return without raising
            await proxy_service._flush_metrics()


# Tests for FlareSolverr Integration

class TestFlareSolverrIntegration:
    """Tests for FlareSolverr session creation with proxy."""

    @pytest.mark.asyncio
    async def test_create_flaresolverr_session_when_disabled(self, proxy_service):
        """Test FlareSolverr session creation returns None when disabled."""
        proxy_service._enabled = False

        session_id = await proxy_service.create_flaresolverr_session_with_proxy()

        assert session_id is None

    @pytest.mark.asyncio
    async def test_create_flaresolverr_session_no_proxy_url(
        self, proxy_service, mock_scraper_config
    ):
        """Test FlareSolverr session creation returns None when no proxy URL."""
        with _patch_get_config(mock_scraper_config, []):
            await proxy_service.initialize()

            session_id = await proxy_service.create_flaresolverr_session_with_proxy()

            assert session_id is None

    @pytest.mark.asyncio
    async def test_get_flaresolverr_session_id(self, proxy_service):
        """Test getting FlareSolverr session ID."""
        proxy_service._flaresolverr_session_id = "test_session_123"

        session_id = await proxy_service.get_flaresolverr_session_id()

        assert session_id == "test_session_123"


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
