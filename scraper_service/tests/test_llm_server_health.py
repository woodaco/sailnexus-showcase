"""
Tests for the LLM Server Health Monitoring module.

These tests verify the health monitoring functionality including:
- Health check execution
- Monitoring lifecycle (start/stop)
- Health status tracking
- Failure detection and recovery
- Edge cases: timeout, connection errors, intermittent failures
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from transport.server_health_monitor import (
    ServerHealthStatus,
    ServerMetrics,
    LlmServerHealthChecker,
    LlmServerHealthMonitor,
    get_llm_health_monitor,
    start_llm_health_monitoring,
    stop_llm_health_monitoring,
)


# ServerHealthStatus Tests

class TestServerHealthStatus:
    """Tests for ServerHealthStatus enum."""

    def test_all_status_values_exist(self):
        """Test that all expected health statuses exist."""
        expected_statuses = ["UNKNOWN", "HEALTHY", "DEGRADED", "UNHEALTHY", "OFFLINE", "MAINTENANCE"]

        for status in expected_statuses:
            assert hasattr(ServerHealthStatus, status)

    def test_status_values(self):
        """Test health status integer values."""
        assert ServerHealthStatus.UNKNOWN.value == 0
        assert ServerHealthStatus.HEALTHY.value == 1
        assert ServerHealthStatus.DEGRADED.value == 2
        assert ServerHealthStatus.UNHEALTHY.value == 3
        assert ServerHealthStatus.OFFLINE.value == 4
        assert ServerHealthStatus.MAINTENANCE.value == 5

    def test_from_string_valid(self):
        """Test converting valid strings to enum."""
        assert ServerHealthStatus.from_string("HEALTHY") == ServerHealthStatus.HEALTHY
        assert ServerHealthStatus.from_string("DEGRADED") == ServerHealthStatus.DEGRADED
        assert ServerHealthStatus.from_string("OFFLINE") == ServerHealthStatus.OFFLINE

    def test_from_string_case_insensitive(self):
        """Test that from_string is case insensitive."""
        assert ServerHealthStatus.from_string("healthy") == ServerHealthStatus.HEALTHY
        assert ServerHealthStatus.from_string("Healthy") == ServerHealthStatus.HEALTHY
        assert ServerHealthStatus.from_string("HEALTHY") == ServerHealthStatus.HEALTHY

    def test_from_string_invalid(self):
        """Test from_string returns UNKNOWN for invalid input."""
        assert ServerHealthStatus.from_string("InvalidStatus") == ServerHealthStatus.UNKNOWN
        assert ServerHealthStatus.from_string("") == ServerHealthStatus.UNKNOWN
        assert ServerHealthStatus.from_string(None) == ServerHealthStatus.UNKNOWN

    def test_to_backend_value(self):
        """Test conversion to backend integer value."""
        assert ServerHealthStatus.HEALTHY.to_backend_value() == 1
        assert ServerHealthStatus.OFFLINE.to_backend_value() == 4


# ServerMetrics Tests

class TestServerMetrics:
    """Tests for ServerMetrics dataclass."""

    def test_default_values(self):
        """Test default metric values."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")

        assert metrics.server_id == 1
        assert metrics.url == "http://localhost:1234"
        assert metrics.is_reachable is False
        assert metrics.response_time_ms == 0.0
        assert metrics.consecutive_failures == 0
        assert metrics.health_status == ServerHealthStatus.UNKNOWN
        assert metrics.loaded_models == []
        assert metrics.model_loading is False
        assert metrics.expected_model_available is True

    def test_success_rate_no_history(self):
        """Test success rate with no history returns default."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")

        # No failures, so should be 1.0
        assert metrics.success_rate == 1.0

        # With failures, should be 0.0
        metrics.consecutive_failures = 1
        assert metrics.success_rate == 0.0

    def test_success_rate_with_history(self):
        """Test success rate calculation from recent history."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.recent_successes.extend([1, 1, 0, 1, 0])  # 3/5 = 0.6

        assert metrics.success_rate == 0.6

    def test_avg_response_time_no_history(self):
        """Test average response time with no history."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.response_time_ms = 100.0

        assert metrics.avg_response_time == 100.0

    def test_avg_response_time_with_history(self):
        """Test average response time calculation."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.recent_response_times.extend([100, 200, 300])  # avg = 200

        assert metrics.avg_response_time == 200.0

    def test_load_score_calculation(self):
        """Test load score calculation."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.cpu_percent = 50.0
        metrics.memory_percent = 40.0
        metrics.queue_depth = 2
        metrics.active_requests = 1
        metrics.response_time_ms = 1000.0

        # Expected: 50*0.3 + 40*0.2 + (3*10)*0.3 + (1000/50)*0.2 = 15 + 8 + 9 + 4 = 36
        assert 30 <= metrics.load_score <= 40

    def test_load_score_with_none_values(self):
        """Test load score calculation handles None values."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        # cpu_percent and memory_percent are None by default

        # Should not raise and should return a valid score
        score = metrics.load_score
        assert score >= 0
        assert score <= 100

    def test_record_success(self):
        """Test recording a successful health check."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.consecutive_failures = 3

        metrics.record_success(150.0)

        assert metrics.is_reachable is True
        assert metrics.response_time_ms == 150.0
        assert metrics.consecutive_failures == 0
        assert metrics.last_success is not None
        assert metrics.last_check is not None
        assert 1 in metrics.recent_successes
        assert 150.0 in metrics.recent_response_times

    def test_record_failure(self):
        """Test recording a failed health check."""
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.consecutive_failures = 2

        metrics.record_failure()

        assert metrics.is_reachable is False
        assert metrics.consecutive_failures == 3
        assert metrics.last_failure is not None
        assert metrics.last_check is not None
        assert 0 in metrics.recent_successes

    def test_to_dict(self):
        """Test conversion to dictionary."""
        metrics = ServerMetrics(
            server_id=1,
            url="http://localhost:1234",
            server_name="test-server",
            tags=["gpu", "fast"]
        )
        metrics.is_reachable = True
        metrics.response_time_ms = 100.5
        metrics.health_status = ServerHealthStatus.HEALTHY

        result = metrics.to_dict()

        assert result['server_id'] == 1
        assert result['url'] == "http://localhost:1234"
        assert result['is_reachable'] is True
        assert result['response_time_ms'] == 100.5
        assert result['health_status'] == 'HEALTHY'
        assert result['health_status_value'] == 1
        assert result['server_name'] == 'test-server'
        assert result['tags'] == ['gpu', 'fast']


# LlmServerHealthChecker Tests

class TestLlmServerHealthChecker:
    """Tests for LlmServerHealthChecker class."""

    def test_default_configuration(self):
        """Test default checker configuration."""
        checker = LlmServerHealthChecker()

        assert checker.connect_timeout == 5.0
        assert checker.read_timeout == 30.0
        assert checker.degraded_response_time_ms == 5000
        assert checker.unhealthy_failure_threshold == 3

    def test_custom_configuration(self):
        """Test custom checker configuration."""
        checker = LlmServerHealthChecker(connect_timeout=10.0, read_timeout=60.0)

        assert checker.connect_timeout == 10.0
        assert checker.read_timeout == 60.0

    @pytest.mark.asyncio
    async def test_check_server_health_connection_error(self):
        """Test health check with connection error."""
        checker = LlmServerHealthChecker()

        with patch('httpx.AsyncClient') as mock_client:
            mock_client.return_value.__aenter__ = AsyncMock(side_effect=Exception("Connection refused"))
            mock_client.return_value.__aexit__ = AsyncMock()

            metrics = await checker.check_server_health(
                server_id=1,
                url="http://localhost:1234"
            )

            assert metrics.is_reachable is False
            assert metrics.health_status == ServerHealthStatus.UNHEALTHY
            assert metrics.consecutive_failures == 1

    @pytest.mark.asyncio
    async def test_check_server_health_timeout(self):
        """Test health check with timeout error."""
        import httpx

        checker = LlmServerHealthChecker()

        with patch('transport.server_health.checker.get_client') as mock_get_client:
            mock_client = AsyncMock()
            mock_client.get.side_effect = httpx.TimeoutException("Request timed out")
            mock_get_client.return_value = mock_client

            metrics = await checker.check_server_health(
                server_id=1,
                url="http://localhost:1234"
            )

            assert metrics.is_reachable is False
            assert metrics.health_status == ServerHealthStatus.OFFLINE

    @pytest.mark.asyncio
    async def test_check_server_health_success(self):
        """Test successful health check."""
        checker = LlmServerHealthChecker()

        with patch('transport.server_health.checker.get_client') as mock_get_client:
            mock_client = AsyncMock()

            # Mock /v1/models response (connectivity check)
            mock_connectivity_response = Mock()
            mock_connectivity_response.status_code = 200
            mock_connectivity_response.json.return_value = {
                'data': [{'id': 'llama3:latest'}, {'id': 'mistral:latest'}]
            }

            # Mock /v1/models response (model availability check)
            mock_models_response = Mock()
            mock_models_response.status_code = 200
            mock_models_response.json.return_value = {
                'data': [{'id': 'llama3:latest'}, {'id': 'mistral:latest'}]
            }

            # Mock /api/ps response (running models check)
            mock_ps_response = Mock()
            mock_ps_response.status_code = 200
            mock_ps_response.json.return_value = {
                'models': [{'name': 'llama3:latest', 'status': 'running'}]
            }

            # Mock /api/version response for Ollama detection
            mock_version_response = Mock()
            mock_version_response.status_code = 404  # Not Ollama

            mock_client.get.side_effect = [
                mock_connectivity_response,
                mock_models_response,
                mock_version_response,  # Ollama detection for _check_running_models
                mock_ps_response
            ]
            mock_get_client.return_value = mock_client

            metrics = await checker.check_server_health(
                server_id=1,
                url="http://localhost:1234",
                expected_model="llama3"
            )

            assert metrics.is_reachable is True
            assert metrics.health_status == ServerHealthStatus.HEALTHY
            assert metrics.llm_version == 'local'
            assert 'llama3:latest' in metrics.loaded_models
            assert metrics.expected_model_available is True

    @pytest.mark.asyncio
    async def test_check_server_health_model_not_available(self):
        """Test health check when expected model is not available."""
        checker = LlmServerHealthChecker()

        with patch('transport.server_health.checker.get_client') as mock_get_client:
            mock_client = AsyncMock()

            # Mock /v1/models response (connectivity check)
            mock_connectivity_response = Mock()
            mock_connectivity_response.status_code = 200
            mock_connectivity_response.json.return_value = {
                'data': [{'id': 'mistral:latest'}]
            }

            # Mock /v1/models response (model availability) - no llama3 model
            mock_models_response = Mock()
            mock_models_response.status_code = 200
            mock_models_response.json.return_value = {
                'data': [{'id': 'mistral:latest'}]
            }

            # Mock /api/ps response (running models check)
            mock_ps_response = Mock()
            mock_ps_response.status_code = 200
            mock_ps_response.json.return_value = {'models': []}

            # Mock /api/version response for Ollama detection
            mock_version_response = Mock()
            mock_version_response.status_code = 404  # Not Ollama

            mock_client.get.side_effect = [
                mock_connectivity_response,
                mock_models_response,
                mock_version_response,  # Ollama detection for _check_running_models
                mock_ps_response
            ]
            mock_get_client.return_value = mock_client

            metrics = await checker.check_server_health(
                server_id=1,
                url="http://localhost:1234",
                expected_model="llama3"
            )

            assert metrics.is_reachable is True
            assert metrics.expected_model_available is False
            # Server is degraded because expected model is not available
            assert metrics.health_status == ServerHealthStatus.DEGRADED

    @pytest.mark.asyncio
    async def test_check_server_health_model_loading(self):
        """Ollama server reports model loading; context detection is skipped.

        Ollama's /api/show and /api/ps report either the training-time
        ceiling or a stale runtime value — neither reflects what the next
        request will actually allocate. The health monitor deliberately
        skips context detection for Ollama. The effective context comes
        from the per-model override or the global LlmConfiguration, not
        from probing the daemon.
        """
        checker = LlmServerHealthChecker()

        with patch('transport.server_health.checker.get_client') as mock_get_client:
            mock_client = AsyncMock()

            mock_connectivity_response = Mock()
            mock_connectivity_response.status_code = 200
            mock_connectivity_response.json.return_value = {
                'data': [{'id': 'llama3:latest'}]
            }

            mock_models_response = Mock()
            mock_models_response.status_code = 200
            mock_models_response.json.return_value = {
                'data': [{'id': 'llama3:latest'}]
            }

            # Ollama /api/version — cached once for _check_running_models.
            mock_version_response = Mock()
            mock_version_response.status_code = 200
            mock_version_response.json.return_value = {'version': '0.1.0'}

            # /api/ps is Ollama-specific; returns the loading model so the
            # monitor sets model_loading=True.
            mock_ps_response = Mock()
            mock_ps_response.status_code = 200
            mock_ps_response.json.return_value = {
                'models': [{'name': 'llama3:latest', 'status': 'loading model'}]
            }

            # /props: no llama-server here, the call fails. With Ollama
            # detection removed, nothing writes detected_context_window.
            mock_props_response = Mock()
            mock_props_response.status_code = 404

            mock_client.get.side_effect = [
                mock_connectivity_response,
                mock_models_response,
                mock_version_response,   # _is_ollama_server probe (cached)
                mock_ps_response,        # _check_running_models
                mock_props_response,     # _detect_context_fallbacks /props
            ]
            mock_get_client.return_value = mock_client

            checker._ollama_cache.clear()

            metrics = await checker.check_server_health(
                server_id=1,
                url="http://localhost:1234",
                expected_model="llama3"
            )

            assert metrics.is_reachable is True
            assert metrics.model_loading is True
            assert metrics.health_status == ServerHealthStatus.DEGRADED
            # No detection for Ollama — effective context comes from config.
            assert metrics.detected_context_window is None
            assert metrics.context_window_source is None

    @pytest.mark.asyncio
    async def test_check_server_health_llama_props_detects_context(self):
        """llama-server /props reports the launch --ctx-size authoritatively.

        This is the single detection path for fixed-context servers —
        /props returns default_generation_settings.n_ctx, the value the
        server was launched with. We never fall back to /slots (which
        reports per-slot context and misleads when --parallel > 1).
        """
        checker = LlmServerHealthChecker()

        with patch('transport.server_health.checker.get_client') as mock_get_client:
            mock_client = AsyncMock()

            mock_connectivity_response = Mock()
            mock_connectivity_response.status_code = 200
            mock_connectivity_response.json.return_value = {
                'data': [{'id': 'Qwen3.5-9B-Q4_K_M'}]
            }

            mock_models_response = Mock()
            mock_models_response.status_code = 200
            mock_models_response.json.return_value = {
                'data': [{'id': 'Qwen3.5-9B-Q4_K_M'}]
            }

            # Not Ollama — /api/version returns no 'version' key.
            mock_version_response = Mock()
            mock_version_response.status_code = 404

            # /props returns the launch --ctx-size.
            mock_props_response = Mock()
            mock_props_response.status_code = 200
            mock_props_response.json.return_value = {
                'default_generation_settings': {'n_ctx': 131072}
            }

            mock_client.get.side_effect = [
                mock_connectivity_response,
                mock_models_response,
                mock_version_response,  # Not Ollama → skip /api/ps
                mock_props_response,    # /props → n_ctx=131072
            ]
            mock_get_client.return_value = mock_client

            checker._ollama_cache.clear()

            metrics = await checker.check_server_health(
                server_id=1,
                url="http://localhost:8080",
                expected_model="Qwen3.5-9B-Q4_K_M"
            )

            assert metrics.is_reachable is True
            assert metrics.detected_context_window == 131072
            assert metrics.context_window_source == "llama_props"

    def test_determine_health_status_offline(self):
        """Test health status determination for offline server."""
        checker = LlmServerHealthChecker()
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.is_reachable = False

        status = checker._determine_health_status(metrics)

        assert status == ServerHealthStatus.OFFLINE

    def test_determine_health_status_unhealthy_failures(self):
        """Test health status determination with consecutive failures."""
        checker = LlmServerHealthChecker()
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.is_reachable = True
        metrics.consecutive_failures = 5

        status = checker._determine_health_status(metrics)

        assert status == ServerHealthStatus.UNHEALTHY

    def test_determine_health_status_degraded_success_rate(self):
        """Test health status determination with low success rate."""
        checker = LlmServerHealthChecker()
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.is_reachable = True
        metrics.consecutive_failures = 0
        # 7/10 = 0.7 success rate
        metrics.recent_successes.extend([1, 1, 0, 1, 1, 1, 0, 1, 0, 1])

        status = checker._determine_health_status(metrics)

        assert status == ServerHealthStatus.DEGRADED

    def test_determine_health_status_degraded_response_time(self):
        """Test health status determination with slow response time."""
        checker = LlmServerHealthChecker()
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.is_reachable = True
        metrics.consecutive_failures = 0
        metrics.response_time_ms = 6000  # > 5000ms threshold
        metrics.expected_model_available = True

        status = checker._determine_health_status(metrics)

        assert status == ServerHealthStatus.DEGRADED

    def test_determine_health_status_healthy(self):
        """Test health status determination for healthy server."""
        checker = LlmServerHealthChecker()
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.is_reachable = True
        metrics.consecutive_failures = 0
        metrics.response_time_ms = 100
        metrics.expected_model_available = True
        metrics.model_loading = False

        status = checker._determine_health_status(metrics)

        assert status == ServerHealthStatus.HEALTHY


# LlmServerHealthMonitor Tests

class TestLlmServerHealthMonitor:
    """Tests for LlmServerHealthMonitor class."""

    def test_default_configuration(self):
        """Test default monitor configuration."""
        monitor = LlmServerHealthMonitor()

        assert monitor.check_interval == 30.0
        assert monitor.backend_report_interval == 60.0
        assert monitor._is_running is False
        assert monitor._expected_model is None

    def test_custom_configuration(self):
        """Test custom monitor configuration."""
        monitor = LlmServerHealthMonitor(
            check_interval=15.0,
            backend_report_interval=30.0
        )

        assert monitor.check_interval == 15.0
        assert monitor.backend_report_interval == 30.0

    @pytest.mark.asyncio
    async def test_start_monitoring(self):
        """Test starting health monitoring."""
        monitor = LlmServerHealthMonitor(check_interval=1.0, backend_report_interval=1.0)

        servers = [
            {'id': 1, 'url': 'http://localhost:1234', 'name': 'server1', 'tags': 'gpu'},
            {'id': 2, 'url': 'http://localhost:11435', 'name': 'server2', 'tags': 'cpu'}
        ]

        try:
            await monitor.start(servers, expected_model="llama3")

            assert monitor._is_running is True
            assert monitor._expected_model == "llama3"
            assert len(monitor._servers) == 2
            assert 1 in monitor._servers
            assert 2 in monitor._servers
            assert len(monitor._metrics) == 2
        finally:
            await monitor.stop()

    @pytest.mark.asyncio
    async def test_start_already_running(self):
        """Test starting monitor when already running."""
        monitor = LlmServerHealthMonitor(check_interval=1.0, backend_report_interval=1.0)

        servers = [{'id': 1, 'url': 'http://localhost:1234', 'name': 'server1'}]

        try:
            await monitor.start(servers)
            await monitor.start(servers)  # Should not raise, just warn

            assert monitor._is_running is True
        finally:
            await monitor.stop()

    @pytest.mark.asyncio
    async def test_stop_monitoring(self):
        """Test stopping health monitoring."""
        monitor = LlmServerHealthMonitor(check_interval=1.0, backend_report_interval=1.0)

        servers = [{'id': 1, 'url': 'http://localhost:1234', 'name': 'server1'}]

        await monitor.start(servers)
        assert monitor._is_running is True

        await monitor.stop()

        assert monitor._is_running is False

    @pytest.mark.asyncio
    async def test_stop_when_not_running(self):
        """Test stopping monitor when not running."""
        monitor = LlmServerHealthMonitor()

        # Should not raise
        await monitor.stop()

        assert monitor._is_running is False

    @pytest.mark.asyncio
    async def test_wait_for_first_check_success(self):
        """Test waiting for first health check to complete."""
        monitor = LlmServerHealthMonitor(check_interval=0.1, backend_report_interval=1.0)

        servers = [{'id': 1, 'url': 'http://localhost:1234', 'name': 'server1'}]

        with patch.object(monitor._checker, 'check_server_health', new_callable=AsyncMock) as mock_check, \
             patch.object(monitor, '_report_metrics_to_backend', new_callable=AsyncMock):
            mock_check.return_value = ServerMetrics(
                server_id=1,
                url="http://localhost:1234",
                health_status=ServerHealthStatus.HEALTHY
            )

            try:
                await monitor.start(servers)
                result = await monitor.wait_for_first_check(timeout=5.0)

                assert result is True
            finally:
                await monitor.stop()

    @pytest.mark.asyncio
    async def test_wait_for_first_check_timeout(self):
        """Test timeout when waiting for first health check."""
        monitor = LlmServerHealthMonitor(check_interval=100.0, backend_report_interval=100.0)

        # Don't start monitoring, so first check will never complete
        result = await monitor.wait_for_first_check(timeout=0.1)

        assert result is False

    def test_get_metrics_existing_server(self):
        """Test getting metrics for existing server."""
        monitor = LlmServerHealthMonitor()
        monitor._metrics[1] = ServerMetrics(
            server_id=1,
            url="http://localhost:1234",
            health_status=ServerHealthStatus.HEALTHY
        )

        metrics = monitor.get_metrics(1)

        assert metrics is not None
        assert metrics.server_id == 1

    def test_get_metrics_nonexistent_server(self):
        """Test getting metrics for nonexistent server."""
        monitor = LlmServerHealthMonitor()

        metrics = monitor.get_metrics(999)

        assert metrics is None

    def test_get_all_metrics(self):
        """Test getting all server metrics."""
        monitor = LlmServerHealthMonitor()
        monitor._metrics[1] = ServerMetrics(server_id=1, url="http://localhost:1234")
        monitor._metrics[2] = ServerMetrics(server_id=2, url="http://localhost:11435")

        all_metrics = monitor.get_all_metrics()

        assert len(all_metrics) == 2
        assert 1 in all_metrics
        assert 2 in all_metrics

    def test_get_healthy_servers(self):
        """Test getting list of healthy servers."""
        monitor = LlmServerHealthMonitor()

        # Healthy server
        metrics1 = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics1.health_status = ServerHealthStatus.HEALTHY
        metrics1.is_reachable = True
        monitor._metrics[1] = metrics1

        # Degraded server (should be included)
        metrics2 = ServerMetrics(server_id=2, url="http://localhost:11435")
        metrics2.health_status = ServerHealthStatus.DEGRADED
        metrics2.is_reachable = True
        monitor._metrics[2] = metrics2

        # Offline server (should NOT be included)
        metrics3 = ServerMetrics(server_id=3, url="http://localhost:11436")
        metrics3.health_status = ServerHealthStatus.OFFLINE
        metrics3.is_reachable = False
        monitor._metrics[3] = metrics3

        healthy = monitor.get_healthy_servers()

        assert len(healthy) == 2
        assert any(m.server_id == 1 for m in healthy)
        assert any(m.server_id == 2 for m in healthy)

    def test_check_model_ready_true(self):
        """Test check_model_ready when model is loaded and ready."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.loaded_models = ['llama3:latest', 'mistral:latest']
        metrics.model_loading = False
        monitor._metrics[1] = metrics

        result = monitor.check_model_ready(1, "llama3")

        assert result is True

    def test_check_model_ready_false_not_loaded(self):
        """Test check_model_ready when model is not loaded."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.loaded_models = ['mistral:latest']
        metrics.model_loading = False
        monitor._metrics[1] = metrics

        result = monitor.check_model_ready(1, "llama3")

        assert result is False

    def test_check_model_ready_false_loading(self):
        """Test check_model_ready when model is currently loading."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.loaded_models = ['llama3:latest']
        metrics.model_loading = True
        monitor._metrics[1] = metrics

        result = monitor.check_model_ready(1, "llama3")

        assert result is False

    def test_set_server_maintenance(self):
        """Test setting server maintenance mode."""
        monitor = LlmServerHealthMonitor()
        monitor._metrics[1] = ServerMetrics(server_id=1, url="http://localhost:1234")

        # Enable maintenance
        monitor.set_server_maintenance(1, True)
        assert monitor._metrics[1].health_status == ServerHealthStatus.MAINTENANCE

        # Disable maintenance
        monitor.set_server_maintenance(1, False)
        assert monitor._metrics[1].health_status == ServerHealthStatus.UNKNOWN

    def test_report_generation_failure_timeout(self):
        """Test reporting generation failure with timeout."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.health_status = ServerHealthStatus.HEALTHY
        metrics.consecutive_failures = 0
        monitor._metrics[1] = metrics

        monitor.report_generation_failure(1, "timeout", 30000.0)

        # Timeout should immediately degrade healthy server
        assert monitor._metrics[1].health_status == ServerHealthStatus.DEGRADED
        assert monitor._metrics[1].consecutive_failures == 1

    def test_report_generation_failure_multiple_timeouts(self):
        """Test reporting multiple timeout failures."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.health_status = ServerHealthStatus.DEGRADED
        metrics.consecutive_failures = 2
        monitor._metrics[1] = metrics

        monitor.report_generation_failure(1, "timeout", 30000.0)

        # Multiple timeouts while degraded should make unhealthy
        assert monitor._metrics[1].health_status == ServerHealthStatus.UNHEALTHY
        assert monitor._metrics[1].consecutive_failures == 3

    def test_report_generation_failure_error(self):
        """Test reporting generation failure with error."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.health_status = ServerHealthStatus.HEALTHY
        metrics.consecutive_failures = 0
        monitor._metrics[1] = metrics

        # Single error should not degrade
        monitor.report_generation_failure(1, "error", 5000.0)
        assert monitor._metrics[1].health_status == ServerHealthStatus.HEALTHY

        # Multiple errors should degrade
        monitor.report_generation_failure(1, "error", 5000.0)
        monitor.report_generation_failure(1, "error", 5000.0)
        assert monitor._metrics[1].health_status == ServerHealthStatus.DEGRADED

    def test_report_generation_failure_unknown_server(self):
        """Test reporting failure for unknown server."""
        monitor = LlmServerHealthMonitor()

        # Should not raise
        monitor.report_generation_failure(999, "timeout", 30000.0)

    def test_report_generation_success(self):
        """Test reporting generation success."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.health_status = ServerHealthStatus.DEGRADED
        metrics.consecutive_failures = 0
        monitor._metrics[1] = metrics

        monitor.report_generation_success(1, 1000.0)

        # Should recover to healthy
        assert monitor._metrics[1].health_status == ServerHealthStatus.HEALTHY
        assert 1000.0 in monitor._metrics[1].recent_response_times

    def test_report_generation_success_unknown_server(self):
        """Test reporting success for unknown server."""
        monitor = LlmServerHealthMonitor()

        # Should not raise
        monitor.report_generation_success(999, 1000.0)

    def test_update_server_list(self):
        """Test updating server list."""
        monitor = LlmServerHealthMonitor()

        # Initial servers
        monitor._servers[1] = {'id': 1, 'url': 'http://localhost:1234'}
        monitor._metrics[1] = ServerMetrics(server_id=1, url="http://localhost:1234")
        monitor._servers[2] = {'id': 2, 'url': 'http://localhost:11435'}
        monitor._metrics[2] = ServerMetrics(server_id=2, url="http://localhost:11435")

        # Update - remove server 2, add server 3
        new_servers = [
            {'id': 1, 'url': 'http://localhost:1234', 'name': 'server1'},
            {'id': 3, 'url': 'http://localhost:11436', 'name': 'server3'}
        ]

        monitor.update_server_list(new_servers)

        assert 1 in monitor._servers
        assert 2 not in monitor._servers
        assert 3 in monitor._servers
        assert 1 in monitor._metrics
        assert 2 not in monitor._metrics
        assert 3 in monitor._metrics

    def test_get_status(self):
        """Test getting monitor status."""
        monitor = LlmServerHealthMonitor(check_interval=30.0, backend_report_interval=60.0)
        monitor._expected_model = "llama3"

        # Add some servers
        metrics1 = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics1.health_status = ServerHealthStatus.HEALTHY
        monitor._metrics[1] = metrics1
        monitor._servers[1] = {'id': 1}

        metrics2 = ServerMetrics(server_id=2, url="http://localhost:11435")
        metrics2.health_status = ServerHealthStatus.DEGRADED
        monitor._metrics[2] = metrics2
        monitor._servers[2] = {'id': 2}

        metrics3 = ServerMetrics(server_id=3, url="http://localhost:11436")
        metrics3.health_status = ServerHealthStatus.OFFLINE
        monitor._metrics[3] = metrics3
        monitor._servers[3] = {'id': 3}

        status = monitor.get_status()

        assert status['is_running'] is False
        assert status['check_interval'] == 30.0
        assert status['report_interval'] == 60.0
        assert status['expected_model'] == "llama3"
        assert status['server_count'] == 3
        assert status['healthy_count'] == 1
        assert status['degraded_count'] == 1
        assert status['unhealthy_count'] == 1
        assert len(status['servers']) == 3

    def test_get_expected_model(self):
        """Test getting expected model."""
        monitor = LlmServerHealthMonitor()
        monitor._expected_model = "llama3"

        assert monitor.get_expected_model() == "llama3"


# Global Function Tests

class TestGlobalFunctions:
    """Tests for global health monitoring functions."""

    def test_get_llm_health_monitor_returns_instance(self):
        """Test that get_llm_health_monitor returns monitor instance."""
        import transport.server_health_monitor as health_module
        health_module._llm_health_monitor = None

        monitor = get_llm_health_monitor()

        assert monitor is not None
        assert isinstance(monitor, LlmServerHealthMonitor)

    def test_get_llm_health_monitor_returns_same_instance(self):
        """Test that get_llm_health_monitor returns same instance."""
        import transport.server_health_monitor as health_module
        health_module._llm_health_monitor = None

        monitor1 = get_llm_health_monitor()
        monitor2 = get_llm_health_monitor()

        assert monitor1 is monitor2

    @pytest.mark.asyncio
    async def test_start_llm_health_monitoring(self):
        """Test starting global health monitoring."""
        import transport.server_health_monitor as health_module
        health_module._llm_health_monitor = None

        servers = [{'id': 1, 'url': 'http://localhost:1234', 'name': 'server1'}]

        try:
            await start_llm_health_monitoring(
                servers=servers,
                expected_model="llama3",
                check_interval=1.0
            )

            monitor = get_llm_health_monitor()
            assert monitor._is_running is True
            assert monitor._expected_model == "llama3"
        finally:
            await stop_llm_health_monitoring()

    @pytest.mark.asyncio
    async def test_stop_llm_health_monitoring(self):
        """Test stopping global health monitoring."""
        import transport.server_health_monitor as health_module
        health_module._llm_health_monitor = None

        servers = [{'id': 1, 'url': 'http://localhost:1234', 'name': 'server1'}]

        await start_llm_health_monitoring(servers=servers, check_interval=1.0)
        monitor = get_llm_health_monitor()

        await stop_llm_health_monitoring()

        assert monitor._is_running is False


# Integration Tests - Monitor Loop Behavior

class TestMonitorLoopBehavior:
    """Tests for monitoring loop behavior and edge cases."""

    @pytest.mark.asyncio
    async def test_check_all_servers_disabled_server_skipped(self):
        """Test that disabled servers are skipped during health checks."""
        monitor = LlmServerHealthMonitor(check_interval=0.1, backend_report_interval=100.0)

        # Add a disabled server
        monitor._servers[1] = {'id': 1, 'url': 'http://localhost:1234', 'is_enabled': False}
        monitor._metrics[1] = ServerMetrics(server_id=1, url="http://localhost:1234")

        with patch.object(monitor._checker, 'check_server_health', new_callable=AsyncMock) as mock_check:
            mock_check.return_value = ServerMetrics(server_id=1, url="http://localhost:1234")

            await monitor._check_all_servers()

            # Health check should not be called for disabled server
            mock_check.assert_not_called()

    @pytest.mark.asyncio
    async def test_check_all_servers_maintenance_server_skipped(self):
        """Test that servers in maintenance mode are skipped."""
        monitor = LlmServerHealthMonitor(check_interval=0.1, backend_report_interval=100.0)

        # Add a server in maintenance
        monitor._servers[1] = {'id': 1, 'url': 'http://localhost:1234', 'is_enabled': True}
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.health_status = ServerHealthStatus.MAINTENANCE
        monitor._metrics[1] = metrics

        with patch.object(monitor._checker, 'check_server_health', new_callable=AsyncMock) as mock_check:
            mock_check.return_value = ServerMetrics(server_id=1, url="http://localhost:1234")

            await monitor._check_all_servers()

            # Health check should not be called for maintenance server
            mock_check.assert_not_called()

    @pytest.mark.asyncio
    async def test_check_all_servers_preserves_failure_count(self):
        """Test that consecutive failures are preserved across checks."""
        monitor = LlmServerHealthMonitor(check_interval=0.1, backend_report_interval=100.0)

        # Add a server with existing failures
        monitor._servers[1] = {'id': 1, 'url': 'http://localhost:1234', 'is_enabled': True}
        existing_metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        existing_metrics.consecutive_failures = 2
        monitor._metrics[1] = existing_metrics

        with patch.object(monitor._checker, 'check_server_health', new_callable=AsyncMock) as mock_check:
            # Simulate another failure
            new_metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
            new_metrics.is_reachable = False
            mock_check.return_value = new_metrics

            await monitor._check_all_servers()

            # Consecutive failures should be incremented
            assert monitor._metrics[1].consecutive_failures == 3

    @pytest.mark.asyncio
    async def test_report_metrics_to_backend(self):
        """Test reporting metrics to ASP.NET backend."""
        monitor = LlmServerHealthMonitor()

        # Add a server with metrics
        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        metrics.health_status = ServerHealthStatus.HEALTHY
        monitor._metrics[1] = metrics

        mock_client = AsyncMock()
        mock_client.report_llm_server_health = AsyncMock(return_value=True)

        # Patch where it's imported from (inside the method)
        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_client):
            await monitor._report_metrics_to_backend()

            mock_client.report_llm_server_health.assert_called_once()

    @pytest.mark.asyncio
    async def test_report_metrics_to_backend_no_client(self):
        """Test reporting metrics when ASP.NET client is unavailable."""
        monitor = LlmServerHealthMonitor()

        metrics = ServerMetrics(server_id=1, url="http://localhost:1234")
        monitor._metrics[1] = metrics

        # Patch where it's imported from (inside the method)
        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=None):
            # Should not raise
            await monitor._report_metrics_to_backend()


class TestContextWindowDetection:
    """Tests for per-server context window detection and effective context window."""

    def test_server_metrics_context_fields_default_none(self):
        """Verify new context window fields default to None."""
        m = ServerMetrics(server_id=1, url="http://localhost:1234")
        assert m.detected_context_window is None
        assert m.context_window_source is None

    def test_server_metrics_to_dict_includes_context(self):
        """Verify to_dict serializes context window fields."""
        m = ServerMetrics(server_id=1, url="http://localhost:1234")
        m.detected_context_window = 131072
        m.context_window_source = "server_args"
        d = m.to_dict()
        assert d["detected_context_window"] == 131072
        assert d["context_window_source"] == "server_args"

    # get_effective_context_window was deleted — per-worker budget
    # derivation now lives in server_config_resolver.resolve_context_window,
    # invoked by ExtractionBudgetBuilder.build(worker, ...) inside
    # QueuedServerWorker._prepare_request. The health monitor no longer
    # participates in budget math; the tests for the old aggregator
    # were removed along with the function.

    # test_check_models_detects_ctx_from_server_args was removed.
    # ``_check_models`` deliberately does NOT parse ``--ctx-size`` from
    # ``/v1/models.status.args`` anymore (see comment in
    # transport/server_health_monitor.py). Router/llama-swap setups
    # advertise the per-model template args there, not the live n_ctx.
    # The authoritative path is now ``/props`` via ``_probe_llama_props``.


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
