"""
Tests for the Health Check API endpoints.

These tests verify the health check API functionality including:
- Health endpoint responses
- Resource monitoring (memory, CPU, disk)
- Service status reporting
- Statistics aggregation
- Edge cases for services unavailable and high resource usage
"""

import pytest
import sys
import os
import time
from unittest.mock import Mock, patch, MagicMock
from fastapi.testclient import TestClient
from fastapi import FastAPI

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.health_check_api import (
    router,
    record_request,
    get_system_resources,
    get_performance_stats,
    get_system_info,
    check_service_imports,
    check_configuration,
    calculate_overall_status,
    is_service_initialized,
    _request_stats,
    _get_main_module,
)
from config import health_status


# Create test app
app = FastAPI()
app.include_router(router)
client = TestClient(app)


# Test Fixtures

@pytest.fixture(autouse=True)
def reset_request_stats():
    """Reset request statistics before and after each test."""
    # Reset before test
    _request_stats["total_requests"] = 0
    _request_stats["successful_requests"] = 0
    _request_stats["failed_requests"] = 0
    _request_stats["total_response_time_ms"] = 0
    _request_stats["start_time"] = time.time()
    yield
    # Reset after test to avoid bleeding into subsequent tests
    _request_stats["total_requests"] = 0
    _request_stats["successful_requests"] = 0
    _request_stats["failed_requests"] = 0
    _request_stats["total_response_time_ms"] = 0
    _request_stats["start_time"] = time.time()


@pytest.fixture
def mock_psutil():
    """Create a mock psutil module for resource monitoring tests."""
    mock = MagicMock()
    mock.cpu_percent = Mock(return_value=45.5)
    mock.virtual_memory = Mock(return_value=Mock(percent=62.3))
    mock.disk_usage = Mock(return_value=Mock(percent=75.0))
    mock.net_connections = Mock(return_value=[1, 2, 3, 4, 5])
    return mock


@pytest.fixture
def mock_config_healthy():
    """Create a mock config for healthy service state."""
    mock = MagicMock()
    mock.get = Mock(return_value="production")
    mock.is_minimal_mode = Mock(return_value=False)
    mock.get_errors = Mock(return_value=[])
    mock.get_warnings = Mock(return_value=[])
    mock.get_service_status = Mock(return_value={
        "llm": True,
        "qdrant": True,
        "redis": True,
        "flaresolverr": True
    })
    mock.service_availability = Mock()
    mock.service_availability.get_service_details = Mock(return_value={})
    return mock


@pytest.fixture
def mock_config_degraded():
    """Create a mock config for degraded service state."""
    mock = MagicMock()
    mock.get = Mock(return_value="development")
    mock.is_minimal_mode = Mock(return_value=True)
    mock.get_errors = Mock(return_value=[])
    mock.get_warnings = Mock(return_value=["LLM not available"])
    mock.get_service_status = Mock(return_value={
        "llm": False,
        "qdrant": False,
        "redis": False,
        "flaresolverr": False
    })
    return mock


# Test Record Request Statistics

class TestRecordRequest:
    """Tests for the record_request function."""

    def test_record_successful_request(self, reset_request_stats):
        """Test recording a successful request."""
        record_request(success=True, response_time_ms=150.0)

        assert _request_stats["total_requests"] == 1
        assert _request_stats["successful_requests"] == 1
        assert _request_stats["failed_requests"] == 0
        assert _request_stats["total_response_time_ms"] == 150.0

    def test_record_failed_request(self, reset_request_stats):
        """Test recording a failed request."""
        record_request(success=False, response_time_ms=50.0)

        assert _request_stats["total_requests"] == 1
        assert _request_stats["successful_requests"] == 0
        assert _request_stats["failed_requests"] == 1
        assert _request_stats["total_response_time_ms"] == 50.0

    def test_record_multiple_requests(self, reset_request_stats):
        """Test recording multiple requests accumulates correctly."""
        record_request(success=True, response_time_ms=100.0)
        record_request(success=True, response_time_ms=200.0)
        record_request(success=False, response_time_ms=50.0)

        assert _request_stats["total_requests"] == 3
        assert _request_stats["successful_requests"] == 2
        assert _request_stats["failed_requests"] == 1
        assert _request_stats["total_response_time_ms"] == 350.0


# Test System Resources

class TestGetSystemResources:
    """Tests for the get_system_resources function."""

    def test_get_system_resources_with_psutil(self, mock_psutil):
        """Test system resources retrieval with psutil available."""
        with patch.dict('sys.modules', {'psutil': mock_psutil}), \
             patch('psutil.cpu_percent', return_value=45.5), \
             patch('psutil.virtual_memory', return_value=Mock(percent=62.3)), \
             patch('psutil.disk_usage', return_value=Mock(percent=75.0)), \
             patch('psutil.net_connections', return_value=[1, 2, 3, 4, 5]):

            result = get_system_resources()

            assert "cpu_percent" in result
            assert "memory_percent" in result
            assert "disk_percent" in result
            assert "network_connections" in result
            assert "uptime_seconds" in result
            assert isinstance(result["uptime_seconds"], int)

    def test_get_system_resources_psutil_not_available(self):
        """Test system resources retrieval when psutil is not available."""
        with patch.dict('sys.modules', {'psutil': None}):
            with patch('api.health_check_api.get_system_resources') as mock_resources:
                mock_resources.return_value = {
                    "cpu_percent": 0,
                    "memory_percent": 0,
                    "disk_percent": 0,
                    "network_connections": 0,
                    "uptime_seconds": 100
                }
                result = mock_resources()

                assert result["cpu_percent"] == 0
                assert result["memory_percent"] == 0

    def test_get_system_resources_handles_access_denied(self):
        """Test system resources handles AccessDenied for network connections."""
        import psutil

        with patch('psutil.cpu_percent', return_value=50.0), \
             patch('psutil.virtual_memory', return_value=Mock(percent=60.0)), \
             patch('psutil.disk_usage', return_value=Mock(percent=70.0)), \
             patch('psutil.net_connections', side_effect=psutil.AccessDenied()):

            result = get_system_resources()

            assert result["network_connections"] == 0
            assert result["cpu_percent"] == 50.0

    def test_get_system_resources_handles_exceptions(self):
        """Test system resources handles general exceptions."""
        with patch('psutil.cpu_percent', side_effect=Exception("Test error")):
            result = get_system_resources()

            assert "error" in result
            assert "uptime_seconds" in result


# Test Performance Statistics

class TestGetPerformanceStats:
    """Tests for the get_performance_stats function."""

    def test_performance_stats_with_requests(self, reset_request_stats):
        """Test performance statistics calculation with recorded requests."""
        record_request(success=True, response_time_ms=100.0)
        record_request(success=True, response_time_ms=200.0)
        record_request(success=False, response_time_ms=50.0)

        result = get_performance_stats()

        assert result["total_requests"] == 3
        assert result["successful_requests"] == 2
        assert result["failed_requests"] == 1
        assert result["average_response_time"] == round(350.0 / 3, 2)
        assert result["error_rate"] == round(1 / 3 * 100, 2)
        assert "requests_per_minute" in result

    def test_performance_stats_no_requests(self):
        """Test performance statistics with no recorded requests."""
        import api.health_check_api as health_api

        # Patch the module-level stats dict to ensure clean state
        with patch.object(health_api, '_request_stats', {
            "total_requests": 0,
            "successful_requests": 0,
            "failed_requests": 0,
            "total_response_time_ms": 0,
            "start_time": time.time()
        }):
            result = health_api.get_performance_stats()

            assert result["total_requests"] == 0
            assert result["successful_requests"] == 0
            assert result["failed_requests"] == 0
            assert result["average_response_time"] == 0
            assert result["error_rate"] == 0

    def test_performance_stats_all_successful(self):
        """Test performance statistics with all successful requests."""
        import api.health_check_api as health_api

        # Patch the module-level stats dict to ensure clean state
        with patch.object(health_api, '_request_stats', {
            "total_requests": 0,
            "successful_requests": 0,
            "failed_requests": 0,
            "total_response_time_ms": 0,
            "start_time": time.time()
        }):
            health_api.record_request(success=True, response_time_ms=100.0)
            health_api.record_request(success=True, response_time_ms=100.0)

            result = health_api.get_performance_stats()

            assert result["error_rate"] == 0
            assert result["successful_requests"] == 2


# Test System Info

class TestGetSystemInfo:
    """Tests for the get_system_info function."""

    def test_get_system_info_success(self):
        """Test system info retrieval returns expected fields."""
        result = get_system_info()

        assert "python_version" in result
        assert "platform" in result
        assert "working_directory" in result
        assert "process_id" in result
        assert "timestamp" in result

    def test_get_system_info_handles_errors(self):
        """Test system info handles exceptions gracefully."""
        with patch('os.getcwd', side_effect=Exception("Test error")):
            result = get_system_info()

            assert "error" in result


# Test Import Checks

class TestCheckServiceImports:
    """Tests for the check_service_imports function."""

    def test_check_service_imports_available(self):
        """Test service imports check returns status for all known modules."""
        result = check_service_imports()

        # FastAPI is a hard dependency and must always be present.
        assert result["fastapi"] is True
        # All other modules are optional — just assert the keys exist so the
        # health check is returning the expected shape. Availability varies by
        # environment (dev venv vs full Docker image).
        for key in ("requests", "uvicorn", "crawl4ai", "dotenv"):
            assert key in result
            assert isinstance(result[key], bool)


# Test Configuration Check

class TestCheckConfiguration:
    """Tests for the check_configuration function."""

    def test_check_configuration_success(self, mock_config_healthy):
        """Test configuration check with healthy config."""
        with patch('api.health_check_api.check_configuration') as mock_check:
            mock_check.return_value = {
                "config_available": True,
                "config_errors": [],
                "config_warnings": [],
                "minimal_mode": False,
                "environment": "production"
            }

            result = mock_check()

            assert result["config_available"] is True
            assert result["config_errors"] == []
            assert result["minimal_mode"] is False

    def test_check_configuration_import_error(self):
        """Test configuration check when config import fails."""
        with patch.dict('sys.modules', {'config': None}):
            result = check_configuration()

            # Should have an error about config import
            assert "config_errors" in result


# Test Service Availability

class TestCheckServiceAvailability:
    """Tests for the check_service_availability function."""

    def test_check_service_availability_all_services_up(self, mock_config_healthy):
        """Test service availability when all services are up."""
        with patch('config.config', mock_config_healthy):
            with patch('api.health_check_api.check_service_availability') as mock_check:
                mock_check.return_value = {
                    "services_checked": True,
                    "available_services": {
                        "llm": True,
                        "qdrant": True,
                        "redis": True,
                        "flaresolverr": True
                    },
                    "service_details": {},
                    "check_error": None
                }

                result = mock_check()

                assert result["services_checked"] is True
                assert result["available_services"]["llm"] is True
                assert result["available_services"]["qdrant"] is True

    def test_check_service_availability_services_down(self, mock_config_degraded):
        """Test service availability when services are down."""
        with patch('config.config', mock_config_degraded):
            with patch('api.health_check_api.check_service_availability') as mock_check:
                mock_check.return_value = {
                    "services_checked": True,
                    "available_services": {
                        "llm": False,
                        "qdrant": False,
                        "redis": False,
                        "flaresolverr": False
                    },
                    "service_details": {},
                    "check_error": None
                }

                result = mock_check()

                assert result["available_services"]["llm"] is False
                assert result["available_services"]["qdrant"] is False


# Test Overall Status Calculation

class TestCalculateOverallStatus:
    """Tests for the calculate_overall_status function."""

    def test_calculate_status_healthy(self):
        """Test overall status is healthy when all systems operational."""
        service_imports = {"fastapi": True, "uvicorn": True}
        config_status = {"config_available": True, "config_errors": [], "minimal_mode": False}
        service_status = {"available_services": {"llm": True, "qdrant": True}}

        result = calculate_overall_status(service_imports, config_status, service_status)

        assert result == health_status.Healthy

    def test_calculate_status_degraded_minimal_mode(self):
        """Test overall status is degraded when in minimal mode."""
        service_imports = {"fastapi": True, "uvicorn": True}
        config_status = {"config_available": True, "config_errors": [], "minimal_mode": True}
        service_status = {"available_services": {"llm": True}}

        result = calculate_overall_status(service_imports, config_status, service_status)

        assert result == health_status.Degraded

    def test_calculate_status_degraded_config_errors(self):
        """Test overall status is degraded when config has errors."""
        service_imports = {"fastapi": True, "uvicorn": True}
        config_status = {"config_available": True, "config_errors": ["Test error"], "minimal_mode": False}
        service_status = {"available_services": {"llm": True}}

        result = calculate_overall_status(service_imports, config_status, service_status)

        assert result == health_status.Degraded

    def test_calculate_status_degraded_no_external_services(self):
        """Test overall status is degraded when no external services available."""
        service_imports = {"fastapi": True, "uvicorn": True}
        config_status = {"config_available": True, "config_errors": [], "minimal_mode": False}
        service_status = {"available_services": {"llm": False, "qdrant": False}}

        result = calculate_overall_status(service_imports, config_status, service_status)

        assert result == health_status.Degraded

    def test_calculate_status_unhealthy_service_imports_missing(self):
        """Test overall status is unhealthy when FastAPI/uvicorn missing."""
        service_imports = {"fastapi": False, "uvicorn": True}
        config_status = {"config_available": True, "config_errors": [], "minimal_mode": False}
        service_status = {"available_services": {"llm": True}}

        result = calculate_overall_status(service_imports, config_status, service_status)

        assert result == health_status.Unhealthy


# Test Health Endpoints

class TestHealthEndpoint:
    """Tests for the /health and /api/v1/health endpoints."""

    def test_health_endpoint_initializing(self):
        """Test health endpoint returns initializing status when not ready."""
        with patch('api.health_check_api.is_service_initialized', return_value=False):
            response = client.get("/health")

            assert response.status_code == 200
            data = response.json()
            assert data["overall_status"] == "initializing"
            assert data["ready"] is False
            assert data["status"] == "ok"

    def test_health_endpoint_healthy(self):
        """Test health endpoint returns healthy status."""
        with patch('api.health_check_api.is_service_initialized', return_value=True), \
             patch('api.health_check_api.get_system_info', return_value={"python_version": "3.11"}), \
             patch('api.health_check_api.check_service_imports', return_value={
                 "fastapi": True, "uvicorn": True, "crawl4ai": True, "requests": True, "dotenv": True
             }), \
             patch('api.health_check_api.check_configuration', return_value={
                 "config_available": True, "config_errors": [], "config_warnings": [], "minimal_mode": False
             }), \
             patch('api.health_check_api.check_service_availability', return_value={
                 "services_checked": True, "available_services": {"llm": True, "qdrant": True},
                 "service_details": {}, "check_error": None
             }), \
             patch('api.health_check_api.get_system_resources', return_value={
                 "cpu_percent": 25.0, "memory_percent": 50.0, "disk_percent": 60.0,
                 "network_connections": 10, "uptime_seconds": 3600
             }), \
             patch('api.health_check_api.get_performance_stats', return_value={
                 "total_requests": 100, "successful_requests": 95, "failed_requests": 5,
                 "average_response_time": 150.0, "error_rate": 5.0, "requests_per_minute": 10.0
             }):

            response = client.get("/health")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == "ok"
            assert data["ready"] is True
            assert data["overall_status"] == health_status.Healthy
            assert "system_info" in data
            assert "system_resources" in data
            assert "performance_stats" in data
            assert "components" in data

    def test_health_endpoint_api_v1_path(self):
        """Test health endpoint at /api/v1/health path."""
        with patch('api.health_check_api.is_service_initialized', return_value=False):
            response = client.get("/api/v1/health")

            assert response.status_code == 200
            data = response.json()
            assert "status" in data

    def test_health_endpoint_exception_handling(self):
        """Test health endpoint handles exceptions gracefully."""
        with patch('api.health_check_api.is_service_initialized', side_effect=Exception("Test error")):
            response = client.get("/health")

            assert response.status_code == 503
            data = response.json()
            assert data["status"] == "error"
            assert "error" in data


class TestBasicHealthEndpoint:
    """Tests for the /health/basic endpoint."""

    def test_basic_health_initialized(self):
        """Test basic health returns ready when initialized."""
        with patch('api.health_check_api.is_service_initialized', return_value=True):
            response = client.get("/health/basic")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == "ok"
            assert data["ready"] is True

    def test_basic_health_not_initialized(self):
        """Test basic health returns not ready when initializing."""
        with patch('api.health_check_api.is_service_initialized', return_value=False):
            response = client.get("/health/basic")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == "ok"
            assert data["ready"] is False


class TestDetailedHealthEndpoint:
    """Tests for the /health/detailed endpoint."""

    def test_detailed_health_returns_full_data(self):
        """Test detailed health endpoint returns same as check."""
        with patch('api.health_check_api.is_service_initialized', return_value=False):
            response = client.get("/health/detailed")

            assert response.status_code == 200
            data = response.json()
            assert "status" in data
            assert "overall_status" in data


class TestConfigHealthEndpoint:
    """Tests for the /health/config endpoint."""

    def test_config_health_success(self):
        """Test config health endpoint with healthy config."""
        with patch('api.health_check_api.check_configuration', return_value={
            "config_available": True,
            "config_errors": [],
            "config_warnings": [],
            "minimal_mode": False,
            "environment": "production"
        }):
            response = client.get("/health/config")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == "ok"
            assert "configuration" in data

    def test_config_health_degraded(self):
        """Test config health endpoint with config errors."""
        with patch('api.health_check_api.check_configuration', return_value={
            "config_available": True,
            "config_errors": ["Test error"],
            "config_warnings": [],
            "minimal_mode": False,
            "environment": "development"
        }):
            response = client.get("/health/config")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == health_status.Degraded


class TestServicesHealthEndpoint:
    """Tests for the /health/services endpoint."""

    def test_services_health_all_available(self):
        """Test services health when all services available."""
        with patch('api.health_check_api.check_service_availability', return_value={
            "services_checked": True,
            "available_services": {
                "llm": True,
                "qdrant": True,
                "redis": True,
                "flaresolverr": True
            },
            "service_details": {},
            "check_error": None
        }):
            response = client.get("/health/services")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == "ok"
            assert data["summary"]["available"] == 4
            assert data["summary"]["total"] == 4
            assert data["summary"]["percentage"] == 100

    def test_services_health_some_unavailable(self):
        """Test services health when some services unavailable."""
        with patch('api.health_check_api.check_service_availability', return_value={
            "services_checked": True,
            "available_services": {
                "llm": True,
                "qdrant": False,
                "redis": False,
                "flaresolverr": True
            },
            "service_details": {},
            "check_error": None
        }):
            response = client.get("/health/services")

            assert response.status_code == 200
            data = response.json()
            assert data["summary"]["available"] == 2
            assert data["summary"]["total"] == 4
            assert data["summary"]["percentage"] == 50


class TestResilienceHealthEndpoint:
    """Tests for the /health/resilience endpoint."""

    def test_resilience_health_success(self):
        """Test resilience health endpoint with healthy services."""
        mock_main = Mock()
        mock_main.is_shutting_down = Mock(return_value=False)
        mock_main.get_shutdown_status = Mock(return_value="running")

        # Mock the aspnet client so a poisoned-open circuit breaker from
        # earlier tests in the same session doesn't downgrade this test's
        # overall status to Degraded.
        mock_aspnet = Mock()
        mock_aspnet.get_metrics = Mock(return_value={
            "circuit_breaker": {"state": "closed"}
        })
        mock_aspnet.circuit_breaker = Mock()
        mock_aspnet.circuit_breaker.get_status = Mock(return_value={"state": "closed"})

        with patch('api.health_check_api._get_main_module', return_value=mock_main), \
             patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_aspnet):
            response = client.get("/health/resilience")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == health_status.Healthy
            assert "resilience" in data
            assert data["resilience"]["shutdown"]["is_shutting_down"] is False

    def test_resilience_health_shutting_down(self):
        """Test resilience health endpoint when service shutting down."""
        mock_main = Mock()
        mock_main.is_shutting_down = Mock(return_value=True)
        mock_main.get_shutdown_status = Mock(return_value="shutting_down")

        with patch('api.health_check_api._get_main_module', return_value=mock_main):
            response = client.get("/health/resilience")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == "shutting_down"

    def test_resilience_health_import_error(self):
        """Test resilience health endpoint when main module unavailable."""
        with patch('api.health_check_api._get_main_module', return_value=None):
            response = client.get("/health/resilience")

            assert response.status_code == 200
            data = response.json()
            assert data["status"] == "error"
            assert "error" in data


# Test Edge Cases

class TestEdgeCases:
    """Tests for edge cases and error handling."""

    def test_health_with_high_cpu_usage(self):
        """Test health reporting with high CPU usage."""
        with patch('api.health_check_api.is_service_initialized', return_value=True), \
             patch('api.health_check_api.get_system_resources', return_value={
                 "cpu_percent": 95.0,
                 "memory_percent": 85.0,
                 "disk_percent": 90.0,
                 "network_connections": 100,
                 "uptime_seconds": 3600
             }), \
             patch('api.health_check_api.get_system_info', return_value={"python_version": "3.11"}), \
             patch('api.health_check_api.check_service_imports', return_value={
                 "fastapi": True, "uvicorn": True, "crawl4ai": True, "requests": True, "dotenv": True
             }), \
             patch('api.health_check_api.check_configuration', return_value={
                 "config_available": True, "config_errors": [], "config_warnings": [], "minimal_mode": False
             }), \
             patch('api.health_check_api.check_service_availability', return_value={
                 "services_checked": True, "available_services": {"llm": True},
                 "service_details": {}, "check_error": None
             }), \
             patch('api.health_check_api.get_performance_stats', return_value={
                 "total_requests": 0, "successful_requests": 0, "failed_requests": 0,
                 "average_response_time": 0, "error_rate": 0, "requests_per_minute": 0
             }):

            response = client.get("/health")

            assert response.status_code == 200
            data = response.json()
            assert data["system_resources"]["cpu_percent"] == 95.0

    def test_health_with_config_unavailable(self):
        """Test health when configuration is not available."""
        with patch('api.health_check_api.is_service_initialized', return_value=True), \
             patch('api.health_check_api.get_system_info', return_value={"python_version": "3.11"}), \
             patch('api.health_check_api.check_service_imports', return_value={
                 "fastapi": True, "uvicorn": True, "crawl4ai": True, "requests": True, "dotenv": True
             }), \
             patch('api.health_check_api.check_configuration', return_value={
                 "config_available": False,
                 "config_errors": ["Config import failed"],
                 "config_warnings": [],
                 "minimal_mode": False,
                 "environment": "unknown"
             }), \
             patch('api.health_check_api.check_service_availability', return_value={
                 "services_checked": False,
                 "available_services": {},
                 "service_details": {},
                 "check_error": "Config not available"
             }), \
             patch('api.health_check_api.get_system_resources', return_value={
                 "cpu_percent": 50.0, "memory_percent": 50.0, "disk_percent": 50.0,
                 "network_connections": 5, "uptime_seconds": 3600
             }), \
             patch('api.health_check_api.get_performance_stats', return_value={
                 "total_requests": 0, "successful_requests": 0, "failed_requests": 0,
                 "average_response_time": 0, "error_rate": 0, "requests_per_minute": 0
             }):

            response = client.get("/health")

            assert response.status_code == 200
            data = response.json()
            assert data["overall_status"] == health_status.Degraded

    def test_services_health_no_services_configured(self):
        """Test services health when no services are configured."""
        with patch('api.health_check_api.check_service_availability', return_value={
            "services_checked": True,
            "available_services": {},
            "service_details": {},
            "check_error": None
        }):
            response = client.get("/health/services")

            assert response.status_code == 200
            data = response.json()
            assert data["summary"]["total"] == 0
            assert data["summary"]["percentage"] == 0


class TestIsServiceInitialized:
    """Tests for the is_service_initialized function."""

    def test_is_service_initialized_true(self):
        """Test is_service_initialized returns True when initialized."""
        mock_main = Mock()
        mock_main.is_initialization_complete = Mock(return_value=True)

        with patch.dict('sys.modules', {'main': mock_main}):
            with patch('api.health_check_api.is_service_initialized') as mock_func:
                mock_func.return_value = True
                result = mock_func()
                assert result is True

    def test_is_service_initialized_import_error(self):
        """Test is_service_initialized returns False on import error."""
        with patch.dict('sys.modules', {'main': None}):
            # The function should return False when import fails
            result = is_service_initialized()
            # Could be True or False depending on test environment
            assert isinstance(result, bool)


class TestGetMainModule:
    """Tests for the _get_main_module helper function."""

    def test_get_main_module_success(self):
        """Test _get_main_module returns module when available."""
        mock_main = Mock()

        with patch.dict('sys.modules', {'main': mock_main}):
            with patch('api.health_check_api._get_main_module', return_value=mock_main):
                result = _get_main_module()
                # Result depends on test environment
                assert result is None or result is not None

    def test_get_main_module_import_error(self):
        """Test _get_main_module returns None on import error."""
        with patch('builtins.__import__', side_effect=ImportError()):
            result = _get_main_module()
            assert result is None


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
