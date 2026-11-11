"""
Tests for remaining API routes that don't have dedicated test files.

This module covers:
- Vision endpoints (vision_endpoints.py)
- LLM endpoints (llm_endpoints.py)
- Crawl4AI API (crawl4ai_api.py)
- Monitoring routes (monitoring_routes.py)

Follows pytest patterns with FastAPI TestClient for testing.
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch, MagicMock
from fastapi.testclient import TestClient
from fastapi import FastAPI

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


# Test App Setup

# Create test apps for each router
def create_test_app_with_router(router):
    """Helper to create a test app with a specific router."""
    test_app = FastAPI()
    test_app.include_router(router)
    return TestClient(test_app)


# Vision Endpoints Tests

class TestVisionEndpoints:
    """Tests for vision_endpoints.py"""

    @pytest.fixture(autouse=True)
    def setup_vision_mocks(self):
        """Set up mocks for vision tests.

        vision_endpoints now reads ``get_config().llm`` instead of the
        deleted ``get_llm_config()`` getter. The fixture exposes a
        BootstrapPayload-shaped mock with the LLM section nested.
        """
        llm = Mock()
        llm.llm_url = "http://localhost:1234"
        llm.timeout_seconds = 120
        self.mock_llm_config = MagicMock()
        self.mock_llm_config.llm = llm

    def test_vision_health_initializing(self):
        """Test vision health endpoint returns initializing when not ready."""
        with patch('api.vision_endpoints.get_config') as mock_config:
            mock_config.return_value = self.mock_llm_config

            from api.vision_endpoints import router
            client = create_test_app_with_router(router)

            # Patch the module-level wrapper function directly
            with patch('api.vision_endpoints._is_initialization_complete', return_value=False):
                response = client.get("/vision/health")

                assert response.status_code == 200
                data = response.json()
                assert data["ready"] is False

    def test_vision_health_initialized(self):
        """Test vision health endpoint returns ready when initialized."""
        with patch('api.vision_endpoints.get_config') as mock_config:
            mock_config.return_value = self.mock_llm_config

            from api.vision_endpoints import router
            client = create_test_app_with_router(router)

            mock_vision_client = Mock()
            mock_vision_client.model = "llava:7b"
            mock_vision_client.base_url = "http://localhost:1234"
            mock_vision_client.health_check = AsyncMock(return_value=True)

            # Patch the module-level wrapper function directly
            with patch('api.vision_endpoints._is_initialization_complete', return_value=True), \
                 patch('api.vision_endpoints.get_vision_client', return_value=mock_vision_client):

                response = client.get("/vision/health")

                assert response.status_code == 200
                data = response.json()
                assert data["ready"] is True
                assert "model" in data

    def test_vision_models_endpoint(self):
        """Test listing available vision models.

        /vision/models now aggregates vision-capable workers from the
        transport router snapshot, not via a direct httpx probe to the
        vision client's base_url.
        """
        with patch('api.vision_endpoints.get_config') as mock_config:
            mock_config.return_value = self.mock_llm_config

            from api.vision_endpoints import router
            client = create_test_app_with_router(router)

            mock_vision_client = Mock()
            mock_vision_client.base_url = "http://localhost:1234"
            mock_vision_client.model = "llava:7b"

            mock_router = MagicMock()
            mock_router.snapshot.return_value = {
                "workers": [
                    {
                        "name": "llava-server",
                        "server_id": 1,
                        "url": "http://localhost:1234",
                        "capabilities": ["VISION", "CHAT"],
                        "circuit_state": "CLOSED",
                    },
                ]
            }

            with patch('api.vision_endpoints.get_vision_client', return_value=mock_vision_client), \
                 patch('api.vision_endpoints.get_active_router', return_value=mock_router):

                response = client.get("/vision/models")

                assert response.status_code == 200
                data = response.json()
                assert data["success"] is True
                assert "models" in data
                assert len(data["models"]) == 1
                assert data["models"][0]["server"] == "llava-server"

    def test_analyze_image_download_failure(self):
        """Test image analysis when download fails."""
        with patch('api.vision_endpoints.get_config') as mock_config:
            mock_config.return_value = self.mock_llm_config

            from api.vision_endpoints import router
            client = create_test_app_with_router(router)

            mock_vision_client = Mock()
            mock_vision_client.download_image = AsyncMock(return_value=None)

            with patch('api.vision_endpoints.get_vision_client', return_value=mock_vision_client):
                response = client.post(
                    "/vision/analyze-image",
                    json={"image_url": "https://invalid-url.com/image.jpg"}
                )

                assert response.status_code == 200
                data = response.json()
                assert data["success"] is False
                assert "error" in data

    def test_analyze_listing_images_empty_request(self):
        """Test batch image analysis with empty images list."""
        with patch('api.vision_endpoints.get_config') as mock_config:
            mock_config.return_value = self.mock_llm_config

            from api.vision_endpoints import router
            client = create_test_app_with_router(router)

            mock_vision_client = Mock()

            mock_lb = AsyncMock()
            mock_lb.acquire = AsyncMock(return_value=None)

            with patch('api.vision_endpoints.get_vision_client', return_value=mock_vision_client), \
                 patch('api.vision_endpoints.get_load_balancer', return_value=mock_lb):

                response = client.post(
                    "/vision/analyze-listing-images",
                    json={"listing_id": 123, "images": []}
                )

                assert response.status_code == 200
                data = response.json()
                assert data["total_images"] == 0


# LLM Endpoints Tests
#
# The former TestLLMEndpoints class was removed. It exercised a legacy
# ``llm_client`` / ``get_llm_config`` / ``get_llm_client_with_warmup``
# architecture that no longer exists — ``api/llm_endpoints.py`` now
# dispatches through ``transport._chat_simple`` and reads config via
# ``config.get_config().llm``. Route-level coverage for these endpoints
# lives in the dedicated ``tests/test_llm_*`` suites. Request-validation
# smoke tests (422 on missing fields) remain below in
# ``TestRequestValidation``.


# Monitoring Routes Tests

class TestMonitoringRoutes:
    """Tests for monitoring_routes.py"""

    @pytest.fixture(autouse=True)
    def setup_monitoring_mocks(self):
        """Set up mocks for monitoring tests."""
        self.mock_monitoring_service = AsyncMock()
        self.mock_monitoring_service.get_error_statistics = AsyncMock(return_value={
            "total_errors": 5,
            "errors_by_type": {"timeout": 3, "connection": 2}
        })
        self.mock_monitoring_service.get_performance_metrics = AsyncMock(return_value={
            "current_system_metrics": {"cpu_percent": 45.0},
            "current_application_metrics": {"requests_per_second": 10.0}
        })
        self.mock_monitoring_service.get_component_health = AsyncMock(return_value={
            "llm": {"status": "healthy"},
            "qdrant": {"status": "healthy"}
        })
        self.mock_monitoring_service.record_error = AsyncMock()
        self.mock_monitoring_service.record_request = AsyncMock()

    def test_get_error_statistics(self):
        """Test error statistics endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        with patch('api.monitoring_routes_pkg.errors_performance.get_monitoring_service', return_value=self.mock_monitoring_service):
            response = client.get("/monitoring/errors?time_window=3600")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "data" in data

    def test_get_performance_metrics(self):
        """Test performance metrics endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        with patch('api.monitoring_routes_pkg.errors_performance.get_monitoring_service', return_value=self.mock_monitoring_service):
            response = client.get("/monitoring/performance?time_window_hours=1")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    def test_report_error(self):
        """Test error reporting endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        with patch('api.monitoring_routes_pkg.errors_performance.get_monitoring_service', return_value=self.mock_monitoring_service):
            response = client.post(
                "/monitoring/errors/report",
                json={
                    "error_type": "ConnectionError",
                    "message": "Failed to connect",
                    "component": "llm_client",
                    "severity": "ERROR"
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    def test_monitoring_health_initializing(self):
        """Test monitoring health when service is initializing."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        # Patch the module-level wrapper function directly
        with patch('api.monitoring_routes_pkg.health_basic._is_initialization_complete', return_value=False):
            response = client.get("/monitoring/health")

            assert response.status_code == 200
            data = response.json()
            assert data["ready"] is False

    def test_monitoring_health_ready(self):
        """Test monitoring health when service is ready."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_health_monitor = AsyncMock()
        mock_health_monitor.get_health_status = AsyncMock(return_value={
            "overall": "healthy",
            "services": {}
        })

        # Patch the module-level wrapper function directly
        with patch('api.monitoring_routes_pkg.health_basic._is_initialization_complete', return_value=True), \
             patch('api.monitoring_routes_pkg.health_basic.get_health_monitor', return_value=mock_health_monitor):

            response = client.get("/monitoring/health?check_type=basic")

            assert response.status_code == 200
            data = response.json()
            assert data["ready"] is True

    def test_get_logs(self):
        """Test logs retrieval endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        self.mock_monitoring_service.get_error_statistics = AsyncMock(return_value={
            "recent_errors": [
                {"timestamp": "2024-01-01T00:00:00", "severity": "ERROR", "message": "Test", "component": "test"}
            ]
        })

        with patch('api.monitoring_routes_pkg.health_basic.get_monitoring_service', return_value=self.mock_monitoring_service):
            response = client.get("/monitoring/logs?level=ERROR&limit=50")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "data" in data

    def test_record_request_metrics(self):
        """Test request metrics recording endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        with patch('api.monitoring_routes_pkg.errors_performance.get_monitoring_service', return_value=self.mock_monitoring_service):
            response = client.post(
                "/monitoring/request-metrics?response_time_ms=150.0&success=true"
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    def test_metrics_summary(self):
        """Test metrics summary endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        with patch('api.monitoring_routes_pkg.errors_performance.get_monitoring_service', return_value=self.mock_monitoring_service):
            response = client.get("/monitoring/metrics/summary")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "data" in data

    def test_detailed_health(self):
        """Test detailed health status endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_checker = AsyncMock()
        mock_checker.check_llm = AsyncMock(return_value=Mock(
            status=Mock(name="HEALTHY"),
            message="OK",
            response_time_ms=50.0
        ))
        mock_checker.check_qdrant = AsyncMock(return_value=Mock(
            status=Mock(name="HEALTHY"),
            message="OK",
            response_time_ms=30.0
        ))
        mock_checker.check_redis = AsyncMock(return_value=Mock(
            status=Mock(name="HEALTHY"),
            message="OK",
            response_time_ms=20.0
        ))
        mock_checker.check_flaresolverr = AsyncMock(return_value=Mock(
            status=Mock(name="HEALTHY"),
            message="OK",
            response_time_ms=100.0
        ))
        mock_checker.close = AsyncMock()

        mock_config = Mock()
        mock_config.get = Mock(side_effect=lambda key: {
            'LLM_URL': 'http://localhost:1234',
            'QDRANT_URL': 'http://localhost:6333',
            'REDIS_URL': 'redis://localhost:6379',
            'FLARESOLVERR_URL': 'http://localhost:8191'
        }.get(key))

        # config and ServiceHealthChecker are imported inside the function, so patch at source
        with patch('api.monitoring_routes_pkg.health_basic.get_monitoring_service', return_value=self.mock_monitoring_service), \
             patch('config.config', mock_config), \
             patch('utils.service_health.ServiceHealthChecker', return_value=mock_checker):

            response = client.get("/monitoring/health/detailed")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "components" in data

    def test_circuit_breaker_status(self):
        """Test circuit breaker status endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_aspnet_client = Mock()
        mock_aspnet_client.get_circuit_breaker_status = Mock(return_value={
            "state": "closed",
            "failure_count": 0
        })

        # get_aspnet_client is imported inside the function, so patch at source
        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet_client):
            response = client.get("/monitoring/circuit-breakers")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    def test_health_alerts(self):
        """Test health alerts endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_health_monitor = AsyncMock()
        mock_health_monitor.get_alerts = AsyncMock(return_value=[
            {"alert_type": "high_cpu", "timestamp": "2024-01-01T00:00:00"}
        ])

        with patch('api.monitoring_routes_pkg.health_extras.get_health_monitor', return_value=mock_health_monitor):
            response = client.get("/monitoring/health/alerts?hours=24")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "data" in data

    def test_force_service_recovery(self):
        """Test force service recovery endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_health_monitor = AsyncMock()
        mock_health_monitor.force_service_recovery = AsyncMock(return_value={
            "success": True,
            "service": "llm",
            "message": "Recovery initiated"
        })

        with patch('api.monitoring_routes_pkg.health_extras.get_health_monitor', return_value=mock_health_monitor):
            response = client.post("/monitoring/health/recovery/llm")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    def test_get_trace_not_found(self):
        """Test getting trace by ID when not found."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_tracer = AsyncMock()
        mock_tracer.get_trace = AsyncMock(return_value=None)

        # get_distributed_tracer is imported inside the function, so patch at source
        with patch('middleware.request_tracing.get_distributed_tracer', return_value=mock_tracer):
            response = client.get("/monitoring/tracing/nonexistent-trace-id")

            assert response.status_code == 404

    def test_get_traces_by_correlation_id(self):
        """Test getting traces by correlation ID."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_tracer = AsyncMock()
        mock_tracer.get_trace_by_correlation_id = AsyncMock(return_value=[
            {"trace_id": "trace-1", "operation": "scrape"},
            {"trace_id": "trace-2", "operation": "extract"}
        ])

        # get_distributed_tracer is imported inside the function, so patch at source
        with patch('middleware.request_tracing.get_distributed_tracer', return_value=mock_tracer):
            response = client.get("/monitoring/tracing/correlation/test-correlation-id")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert data["data"]["trace_count"] == 2


# Crawl4AI API Tests

class TestCrawl4AIAPI:
    """Tests for crawl4ai_api.py"""

    @pytest.fixture(autouse=True)
    def setup_crawl4ai_mocks(self):
        """Set up mocks for Crawl4AI tests."""
        self.mock_engine = AsyncMock()
        self.mock_engine.scrape_single = AsyncMock()
        self.mock_engine.scrape_batch = AsyncMock()
        self.mock_engine.discover_urls = AsyncMock(return_value=["https://example.com/boat1", "https://example.com/boat2"])
        self.mock_engine.create_session = AsyncMock()

        self.mock_aspnet_client = AsyncMock()
        self.mock_aspnet_client.report_scraping_started = AsyncMock()
        self.mock_aspnet_client.report_scraping_completed = AsyncMock()
        self.mock_aspnet_client.report_scraping_failed = AsyncMock()
        self.mock_aspnet_client._format_links_for_aspnet = Mock(return_value={"internal": [], "external": []})

    def test_scrape_single_engine_not_initialized(self):
        """Test scrape endpoint when engine failed to initialize returns 503."""
        from api.crawl4ai_api import router
        client = create_test_app_with_router(router)

        with patch('api.crawl4ai_api.engine', None):
            response = client.post(
                "/api/v1/scrape",
                json={
                    "url": "https://example.com",
                    "run_id": 1,
                    "scraper_id": 1,
                    "config": {}
                }
            )

            # Engine not initialized should return 503 Service Unavailable
            assert response.status_code == 503, f"Expected 503 when engine is None, got {response.status_code}"
            data = response.json()
            assert "detail" in data or "error" in data, "Error response should contain error details"

    def test_discover_urls_basic_mode(self):
        """Test URL discovery in basic mode."""
        from api.crawl4ai_api import router
        client = create_test_app_with_router(router)

        mock_engine = AsyncMock()
        mock_engine.discover_urls = AsyncMock(return_value=[
            "https://example.com/boat1",
            "https://example.com/boat2"
        ])

        with patch('api.crawl4ai_api.engine', mock_engine):
            response = client.post(
                "/api/v1/discover",
                json={
                    "domain": "example.com",
                    "discovery_mode": "basic"
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert data["total_discovered"] == 2

    def test_discover_urls_invalid_mode(self):
        """Test URL discovery with invalid mode."""
        from api.crawl4ai_api import router
        client = create_test_app_with_router(router)

        mock_engine = AsyncMock()

        with patch('api.crawl4ai_api.engine', mock_engine):
            response = client.post(
                "/api/v1/discover",
                json={
                    "domain": "example.com",
                    "discovery_mode": "invalid_mode"
                }
            )

            assert response.status_code == 400

    # test_discover_legacy_endpoint removed: the /api/v1/discover-legacy route
    # was deleted in commit 0a695149 (pre-dates this cleanup). /api/v1/discover
    # is now the canonical URL discovery endpoint.


# Edge Cases and Error Handling Tests

class TestEdgeCasesAndErrorHandling:
    """Tests for edge cases and error handling across all APIs."""

    # test_llm_generate_text_returns_response removed along with
    # TestLLMEndpoints — the llm_client / get_llm_client_with_warmup
    # shim it mocked no longer exists.

    def test_monitoring_error_statistics_exception(self):
        """Test monitoring error statistics handles exceptions."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_service = AsyncMock()
        mock_service.get_error_statistics = AsyncMock(side_effect=Exception("Database error"))

        with patch('api.monitoring_routes_pkg.errors_performance.get_monitoring_service', return_value=mock_service):
            response = client.get("/monitoring/errors")

            assert response.status_code == 500

    def test_vision_health_returns_ok(self):
        """Test vision health returns OK status."""
        with patch('api.vision_endpoints.get_config') as mock_config:
            mock_llm_config = Mock()
            mock_llm_config.llm_url = "http://localhost:1234"
            mock_llm_config.timeout_seconds = 120
            mock_config.return_value = mock_llm_config

            from api.vision_endpoints import router
            client = create_test_app_with_router(router)

            mock_vision_client = Mock()
            mock_vision_client.health_check = AsyncMock(return_value=True)
            mock_vision_client.model = "llava:7b"
            mock_vision_client.base_url = "http://localhost:1234"

            # Patch the module-level wrapper function directly
            with patch('api.vision_endpoints._is_initialization_complete', return_value=True), \
                 patch('api.vision_endpoints.get_vision_client', return_value=mock_vision_client):

                response = client.get("/vision/health")

                # Should return 200
                assert response.status_code == 200

    # test_llm_extract_data_invalid_json_response removed — see note
    # above TestLLMEndpoints deletion.

    def test_monitoring_production_hardening_status(self):
        """Test production hardening status endpoint."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        mock_aspnet_client = Mock()
        mock_aspnet_client.get_circuit_breaker_status = Mock(return_value={"state": "closed"})

        mock_optimizer = Mock()

        # Create mock for domain_rate_limiter
        mock_rate_limiter = Mock()
        mock_rate_limiter.get_stats = Mock(return_value={})

        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet_client), \
             patch('optimization.production_optimizer.get_production_optimizer', return_value=mock_optimizer), \
             patch('middleware.security_headers.get_security_metrics', return_value={}), \
             patch('middleware.request_tracing.get_distributed_tracer', return_value=Mock(redis_client=None)), \
             patch('middleware.rate_limiter.domain_rate_limiter', mock_rate_limiter):

            response = client.get("/monitoring/production-hardening")

            # Endpoint may return 200 with success or error data
            assert response.status_code in [200, 500]


# Request Validation Tests

class TestRequestValidation:
    """Tests for request validation across APIs."""

    def test_vision_analyze_image_missing_url(self):
        """Test vision analyze image rejects missing URL."""
        with patch('api.vision_endpoints.get_config') as mock_config:
            mock_llm_config = Mock()
            mock_llm_config.llm_url = "http://localhost:1234"
            mock_llm_config.timeout_seconds = 120
            mock_config.return_value = mock_llm_config

            from api.vision_endpoints import router
            client = create_test_app_with_router(router)

            response = client.post("/vision/analyze-image", json={})

            assert response.status_code == 422  # Validation error

    def test_llm_generate_text_missing_prompt(self):
        """Test LLM generate text rejects missing prompt."""
        from api.llm_endpoints import router
        client = create_test_app_with_router(router)

        response = client.post("/generate-text", json={"max_tokens": 100})

        assert response.status_code == 422

    def test_monitoring_report_error_missing_fields(self):
        """Test monitoring report error rejects missing fields."""
        from api.monitoring_routes import router
        client = create_test_app_with_router(router)

        response = client.post("/monitoring/errors/report", json={"message": "Test"})

        assert response.status_code == 422

    def test_llm_analyze_boat_condition_missing_description(self):
        """Test boat condition analysis rejects missing description."""
        from api.llm_endpoints import router
        client = create_test_app_with_router(router)

        response = client.post(
            "/analyze-boat-condition",
            json={"image_urls": ["https://example.com/image.jpg"]}
        )

        assert response.status_code == 422

    def test_llm_market_prediction_missing_fields(self):
        """Test market prediction rejects missing required fields."""
        from api.llm_endpoints import router
        client = create_test_app_with_router(router)

        response = client.post(
            "/market-prediction",
            json={"make": "Catalina"}  # Missing model, year, price
        )

        assert response.status_code == 422


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
