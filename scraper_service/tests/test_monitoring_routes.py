"""
tests for monitoring_routes API endpoints.
Tests health checks, error statistics, performance metrics, and service health monitoring.
"""

import pytest
from unittest.mock import patch, AsyncMock, MagicMock
from fastapi import FastAPI
from fastapi.testclient import TestClient

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.monitoring_routes import router


@pytest.fixture
def mock_monitoring_service():
    """Create a mock monitoring service."""
    mock = AsyncMock()
    mock.get_error_statistics = AsyncMock(return_value={
        "total_errors": 5,
        "errors_by_type": {"timeout": 3, "parse_error": 2},
        "recent_errors": [
            {"timestamp": "2025-01-01T00:00:00", "severity": "ERROR", "component": "scraper", "message": "Timeout", "type": "timeout"},
            {"timestamp": "2025-01-01T00:01:00", "severity": "WARNING", "component": "parser", "message": "Parse failed", "type": "parse_error"},
        ]
    })
    mock.get_performance_metrics = AsyncMock(return_value={
        "current_system_metrics": {
            "cpu_percent": 45.0,
            "memory_percent": 62.0,
            "disk_usage_percent": 55.0,
            "uptime_seconds": 3600.0
        },
        "current_application_metrics": {
            "requests_per_second": 10.0,
            "average_response_time_ms": 150.0,
            "error_count": 2,
            "cache_hit_rate": 0.75
        }
    })
    mock.record_error = AsyncMock()
    mock.record_request = AsyncMock()
    mock.get_component_health = AsyncMock(return_value={
        "scraper": {"status": "Healthy"},
        "database": {"status": "Healthy"},
        "cache": {"status": "Degraded"}
    })
    return mock


@pytest.fixture
def mock_health_monitor():
    """Create a mock health monitor."""
    mock = AsyncMock()
    mock.get_health_status = AsyncMock(return_value={
        "overall_status": "Healthy",
        "services": {
            "llm": {"status": "Healthy"},
            "redis": {"status": "Healthy"},
            "qdrant": {"status": "Unhealthy"}
        },
        "system_metrics": {
            "cpu_percent": 40.0,
            "memory_percent": 60.0,
            "disk_usage_percent": 50.0,
            "uptime_seconds": 7200.0
        },
        "performance_baseline": {
            "established": True,
            "cpu_baseline": 35.0,
            "memory_baseline": 55.0
        },
        "alerts": []
    })
    mock.get_performance_metrics = AsyncMock(return_value={"cpu_avg": 42.0})
    mock.get_alerts = AsyncMock(return_value=[])
    mock.force_service_recovery = AsyncMock(return_value={"success": True, "message": "Recovered"})
    return mock


@pytest.fixture
def app(mock_monitoring_service, mock_health_monitor):
    """Create a FastAPI app with mocked dependencies."""
    app = FastAPI()
    app.include_router(router)
    return app


@pytest.fixture
def client(app, mock_monitoring_service, mock_health_monitor):
    """Create a test client with patches applied."""
    with patch("api.monitoring_routes_pkg.errors_performance.get_monitoring_service", return_value=mock_monitoring_service), patch("api.monitoring_routes_pkg.health_basic.get_monitoring_service", return_value=mock_monitoring_service), \
         patch("api.monitoring_routes_pkg.health_extras.get_health_monitor", return_value=mock_health_monitor), patch("api.monitoring_routes_pkg.health_basic.get_health_monitor", return_value=mock_health_monitor), \
         patch("api.monitoring_routes_pkg.health_basic._is_initialization_complete", return_value=True):
        yield TestClient(app)


@pytest.fixture
def client_not_initialized(app, mock_monitoring_service, mock_health_monitor):
    """Create a test client where initialization is not complete."""
    with patch("api.monitoring_routes_pkg.errors_performance.get_monitoring_service", return_value=mock_monitoring_service), patch("api.monitoring_routes_pkg.health_basic.get_monitoring_service", return_value=mock_monitoring_service), \
         patch("api.monitoring_routes_pkg.health_extras.get_health_monitor", return_value=mock_health_monitor), patch("api.monitoring_routes_pkg.health_basic.get_health_monitor", return_value=mock_health_monitor), \
         patch("api.monitoring_routes_pkg.health_basic._is_initialization_complete", return_value=False):
        yield TestClient(app)


# GET /monitoring/errors tests

class TestGetErrorStatistics:
    def test_returns_error_stats(self, client):
        """Verify error statistics endpoint returns data."""
        response = client.get("/monitoring/errors")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_custom_time_window(self, client, mock_monitoring_service):
        """Verify custom time window is passed to service."""
        response = client.get("/monitoring/errors?time_window=7200")
        assert response.status_code == 200
        mock_monitoring_service.get_error_statistics.assert_called_with(7200)

    def test_service_error_returns_500(self, client, mock_monitoring_service):
        """Verify service errors return 500."""
        mock_monitoring_service.get_error_statistics.side_effect = Exception("DB error")
        response = client.get("/monitoring/errors")
        assert response.status_code == 500


# GET /monitoring/performance tests

class TestGetPerformanceMetrics:
    def test_returns_performance_data(self, client):
        """Verify performance metrics endpoint returns data."""
        response = client.get("/monitoring/performance")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_custom_hours(self, client, mock_monitoring_service):
        """Verify custom time window hours parameter is passed."""
        response = client.get("/monitoring/performance?time_window_hours=24")
        assert response.status_code == 200
        mock_monitoring_service.get_performance_metrics.assert_called_with(24)

    def test_service_error_returns_500(self, client, mock_monitoring_service):
        """Verify service errors return 500."""
        mock_monitoring_service.get_performance_metrics.side_effect = Exception("error")
        response = client.get("/monitoring/performance")
        assert response.status_code == 500


# POST /monitoring/errors/report tests

class TestReportError:
    def test_report_error_success(self, client, mock_monitoring_service):
        """Verify error reporting succeeds."""
        payload = {
            "error_type": "timeout",
            "message": "Request timed out",
            "component": "scraper",
            "severity": "ERROR",
            "context": {"url": "https://example.com"}
        }
        response = client.post("/monitoring/errors/report", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["message"] == "Error reported successfully"

    def test_report_error_minimal(self, client, mock_monitoring_service):
        """Verify error reporting with minimal fields."""
        payload = {
            "error_type": "unknown",
            "message": "Something failed",
            "component": "api"
        }
        response = client.post("/monitoring/errors/report", json=payload)
        assert response.status_code == 200

    def test_report_error_missing_fields(self, client):
        """Verify missing required fields return 422."""
        response = client.post("/monitoring/errors/report", json={"error_type": "test"})
        assert response.status_code == 422

    def test_report_error_service_failure(self, client, mock_monitoring_service):
        """Verify service failure returns 500."""
        mock_monitoring_service.record_error.side_effect = Exception("storage error")
        payload = {"error_type": "test", "message": "msg", "component": "api"}
        response = client.post("/monitoring/errors/report", json=payload)
        assert response.status_code == 500


# GET /monitoring/health tests

class TestGetSystemHealth:
    def test_health_returns_200_when_ready(self, client):
        """Verify health check returns 200 with ready=True."""
        response = client.get("/monitoring/health")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["ready"] is True

    def test_health_detailed_check(self, client):
        """Verify detailed health check is passed."""
        response = client.get("/monitoring/health?check_type=detailed")
        assert response.status_code == 200

    def test_health_not_initialized(self, client_not_initialized):
        """Verify health returns ready=False when not initialized."""
        response = client_not_initialized.get("/monitoring/health")
        assert response.status_code == 200
        data = response.json()
        assert data["ready"] is False
        assert "initializing" in data.get("message", "").lower()

    def test_health_monitor_error(self, client, mock_health_monitor):
        """Verify health monitor error returns 200 with error info."""
        mock_health_monitor.get_health_status.side_effect = Exception("monitor down")
        response = client.get("/monitoring/health")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is False
        assert data["ready"] is True


# GET /monitoring/logs tests

class TestGetLogs:
    def test_get_error_logs(self, client, mock_monitoring_service):
        """Verify error log retrieval works."""
        response = client.get("/monitoring/logs?level=ERROR")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_get_info_logs(self, client):
        """Verify info log level returns 501 (only ERROR and WARNING are implemented)."""
        response = client.get("/monitoring/logs?level=INFO")
        # Only ERROR/WARNING levels are implemented; INFO returns 501.
        assert response.status_code == 501
        data = response.json()
        assert "not yet implemented" in data.get("detail", "").lower()

    def test_get_warning_logs(self, client, mock_monitoring_service):
        """Verify warning log retrieval works."""
        response = client.get("/monitoring/logs?level=WARNING")
        assert response.status_code == 200

    def test_logs_pagination(self, client, mock_monitoring_service):
        """Verify log pagination parameters are handled."""
        response = client.get("/monitoring/logs?level=ERROR&limit=10&offset=0")
        assert response.status_code == 200
        data = response.json()
        assert data["data"]["limit"] == 10
        assert data["data"]["offset"] == 0


# POST /monitoring/request-metrics tests

class TestRecordRequestMetrics:
    def test_record_success(self, client, mock_monitoring_service):
        """Verify recording request metrics succeeds."""
        response = client.post("/monitoring/request-metrics?response_time_ms=150&success=true")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_record_failure(self, client, mock_monitoring_service):
        """Verify recording failed request metrics works."""
        response = client.post("/monitoring/request-metrics?response_time_ms=5000&success=false")
        assert response.status_code == 200

    def test_missing_response_time(self, client):
        """Verify missing required param returns 422."""
        response = client.post("/monitoring/request-metrics")
        assert response.status_code == 422


# GET /monitoring/metrics/summary tests

class TestGetMetricsSummary:
    def test_returns_summary(self, client):
        """Verify metrics summary returns structured data."""
        response = client.get("/monitoring/metrics/summary")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        summary = data["data"]
        assert "system" in summary
        assert "application" in summary
        assert "errors" in summary
        assert "health" in summary

    def test_service_error(self, client, mock_monitoring_service):
        """Verify service error returns 500."""
        mock_monitoring_service.get_performance_metrics.side_effect = Exception("err")
        response = client.get("/monitoring/metrics/summary")
        assert response.status_code == 500


# Health sub-endpoints tests

class TestHealthSubEndpoints:
    def test_health_performance(self, client):
        """Verify health performance endpoint returns data."""
        response = client.get("/monitoring/health/performance")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_health_alerts(self, client):
        """Verify health alerts endpoint returns data."""
        response = client.get("/monitoring/health/alerts")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_health_services(self, client):
        """Verify health services endpoint returns service info."""
        response = client.get("/monitoring/health/services")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_health_system_resources(self, client):
        """Verify system resources endpoint returns metrics."""
        response = client.get("/monitoring/health/system-resources")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_health_dependencies(self, client):
        """Verify dependencies endpoint categorizes services."""
        response = client.get("/monitoring/health/dependencies")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_health_baseline(self, client):
        """Verify performance baseline endpoint returns data."""
        response = client.get("/monitoring/health/baseline")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_health_summary(self, client, mock_health_monitor):
        """Verify health summary returns data."""
        mock_health_monitor.get_health_status = AsyncMock(return_value={
            "overall_status": "Healthy",
            "services": {"llm": {"status": "Healthy"}},
            "system_metrics": {"cpu_percent": 40, "memory_percent": 60, "disk_usage_percent": 50, "uptime_seconds": 7200},
            "alerts": []
        })
        response = client.get("/monitoring/health/summary")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "service_summary" in data["data"]

    def test_force_recovery(self, client, mock_health_monitor):
        """Verify force recovery endpoint calls the health monitor."""
        response = client.post("/monitoring/health/recovery/redis")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_force_recovery_failure(self, client, mock_health_monitor):
        """Verify force recovery failure is reported."""
        mock_health_monitor.force_service_recovery = AsyncMock(return_value={"success": False, "error": "Cannot recover"})
        response = client.post("/monitoring/health/recovery/redis")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is False


# GET /monitoring/circuit-breakers tests

class TestCircuitBreakers:
    def test_get_circuit_breakers(self, client):
        """Verify circuit breaker status endpoint works."""
        with patch("integrations.aspnet_http_client.get_aspnet_http_client") as mock_get:
            mock_client = MagicMock()
            mock_client.get_circuit_breaker_status.return_value = {"state": "closed", "failures": 0}
            mock_get.return_value = mock_client
            response = client.get("/monitoring/circuit-breakers")
            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


# Tracing endpoints tests

class TestTracingEndpoints:
    def test_get_trace_not_found(self, client):
        """Verify trace not found returns 404."""
        with patch("middleware.request_tracing.get_distributed_tracer") as mock_get:
            mock_tracer = AsyncMock()
            mock_tracer.get_trace = AsyncMock(return_value=None)
            mock_get.return_value = mock_tracer
            response = client.get("/monitoring/tracing/abc123")
            assert response.status_code == 404

    def test_get_trace_found(self, client):
        """Verify existing trace is returned."""
        with patch("middleware.request_tracing.get_distributed_tracer") as mock_get:
            mock_tracer = AsyncMock()
            mock_tracer.get_trace = AsyncMock(return_value={"trace_id": "abc123", "spans": []})
            mock_get.return_value = mock_tracer
            response = client.get("/monitoring/tracing/abc123")
            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    def test_get_traces_by_correlation_id(self, client):
        """Verify traces by correlation ID are returned."""
        with patch("middleware.request_tracing.get_distributed_tracer") as mock_get:
            mock_tracer = AsyncMock()
            mock_tracer.get_trace_by_correlation_id = AsyncMock(return_value=[{"trace_id": "t1"}])
            mock_get.return_value = mock_tracer
            response = client.get("/monitoring/tracing/correlation/corr-123")
            assert response.status_code == 200
            data = response.json()
            assert data["data"]["trace_count"] == 1
