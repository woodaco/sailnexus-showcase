"""
tests for optimization_routes API endpoints.
Tests optimization system status, control, quality prediction, testing endpoints,
and infrastructure status endpoints.
"""

import pytest
from unittest.mock import patch, AsyncMock, MagicMock, PropertyMock
from datetime import datetime, timezone
from fastapi import FastAPI
from fastapi.testclient import TestClient

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.optimization_routes import router


@pytest.fixture
def mock_optimizer():
    """Create a mock production optimizer."""
    mock = MagicMock()
    mock.get_optimization_status.return_value = {"running": True, "strategy": "balanced"}
    mock.start_optimization = AsyncMock(return_value=True)
    mock.stop_optimization = AsyncMock()
    mock.optimization_metrics = {"total_optimizations": 10}
    mock.performance_baselines = {"cpu": 35.0}
    mock.resource_history = [1, 2, 3]
    mock.optimization_actions = [{"action": "scale"}]
    mock.tuning_parameters = {
        "scraper": {"concurrency": {"current": 5, "min": 1, "max": 20}}
    }

    # Config mock
    config_mock = MagicMock()
    config_mock.strategy = MagicMock()
    config_mock.strategy.value = "balanced"
    config_mock.performance_mode = MagicMock()
    config_mock.performance_mode.value = "normal"
    config_mock.max_cpu_percent = 80.0
    config_mock.max_memory_percent = 85.0
    config_mock.target_response_time = 200.0
    config_mock.target_throughput = 50.0
    mock.current_config = config_mock

    # Sub-component mocks
    mock.load_balancer = AsyncMock()
    mock.load_balancer.get_stats = AsyncMock(return_value={"active_connections": 5})
    mock.connection_pool = AsyncMock()
    mock.connection_pool.get_stats = AsyncMock(return_value={"pool_size": 10})
    mock.cache_manager = AsyncMock()
    mock.cache_manager.get_stats = AsyncMock(return_value={"entries": 100})
    mock.cache_manager.clear_cache = AsyncMock(return_value=42)

    return mock


@pytest.fixture
def mock_predictor():
    """Create a mock quality predictor."""
    mock = AsyncMock()
    prediction = MagicMock()
    prediction.predicted_quality = 0.85
    prediction.confidence_score = 0.92
    prediction.quality_breakdown = {}
    prediction.recommended_threshold = 0.7
    prediction.processing_priority = 1
    prediction.should_process = True
    prediction.recommended_strategy = "standard"
    prediction.fallback_strategies = ["fallback_a"]
    prediction.model_used = MagicMock()
    prediction.model_used.value = "gradient_boost"
    prediction.features_used = ["url_depth", "domain_age"]
    prediction.prediction_time = datetime.now(timezone.utc)
    mock.predict_quality = AsyncMock(return_value=prediction)
    mock.get_prediction_metrics.return_value = {"total_predictions": 100}
    mock.learn_from_result = AsyncMock()
    return mock


@pytest.fixture
def mock_vector_service():
    """Create a mock vector service."""
    mock = AsyncMock()
    mock.health_check = AsyncMock(return_value={"healthy": True})
    mock.get_performance_metrics = AsyncMock(return_value={"avg_query_time_ms": 5.0})
    mock.get_collection_stats = AsyncMock(return_value={"collections": 3})
    mock.cleanup_old_embeddings = AsyncMock(return_value=15)
    return mock


@pytest.fixture
def mock_test_suite():
    """Create a mock test suite."""
    mock = MagicMock()
    mock.get_test_metrics.return_value = {
        "total_test_suites": 5,
        "total_tests_run": 200,
        "tests_passed": 190,
        "tests_failed": 10,
        "success_rate": 95.0,
        "recent_test_runs": 3,
        "critical_failures": 1
    }
    mock.test_results = {}
    mock.run_all_tests = AsyncMock(return_value=[])
    return mock


@pytest.fixture
def app():
    """Create a FastAPI app with the optimization router."""
    app = FastAPI()
    app.include_router(router)
    return app


@pytest.fixture
def client(app, mock_optimizer, mock_predictor, mock_vector_service, mock_test_suite):
    """Create a test client with mocked dependencies."""
    with patch("optimization.production_optimizer.get_production_optimizer", return_value=mock_optimizer), \
         patch("ml.quality_predictor.get_quality_predictor", return_value=mock_predictor), \
         patch("services.vector_service.get_vector_service", return_value=mock_vector_service), \
         patch("testing.platform_test_runner.get_test_suite", return_value=mock_test_suite), \
         patch("api.optimization_routes.config") as mock_config:
        mock_config.is_development.return_value = True
        mock_config.is_test_mode.return_value = True
        yield TestClient(app)


@pytest.fixture
def client_production(app, mock_optimizer):
    """Create a test client where testing access is denied (production mode)."""
    with patch("optimization.production_optimizer.get_production_optimizer", return_value=mock_optimizer), \
         patch("api.optimization_routes.config") as mock_config:
        mock_config.is_development.return_value = False
        mock_config.is_test_mode.return_value = False
        yield TestClient(app)


# GET /optimization/status tests

class TestGetOptimizationStatus:
    def test_returns_status(self, client):
        """Verify optimization status endpoint returns data."""
        response = client.get("/optimization/status")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data
        assert "timestamp" in data

    def test_status_error_returns_500(self, client, mock_optimizer):
        """Verify optimizer error returns 500."""
        mock_optimizer.get_optimization_status.side_effect = Exception("error")
        response = client.get("/optimization/status")
        assert response.status_code == 500


# POST /optimization/start tests

class TestStartOptimization:
    def test_start_success(self, client):
        """Verify optimization can be started."""
        response = client.post("/optimization/start")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "started" in data["message"].lower()

    def test_start_failure(self, client, mock_optimizer):
        """Verify failed start returns appropriate message."""
        mock_optimizer.start_optimization = AsyncMock(return_value=False)
        response = client.post("/optimization/start")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is False

    def test_start_error_returns_500(self, client, mock_optimizer):
        """Verify start error returns 500."""
        mock_optimizer.start_optimization = AsyncMock(side_effect=Exception("boom"))
        response = client.post("/optimization/start")
        assert response.status_code == 500


# POST /optimization/stop tests

class TestStopOptimization:
    def test_stop_success(self, client):
        """Verify optimization can be stopped."""
        response = client.post("/optimization/stop")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "stopped" in data["message"].lower()

    def test_stop_error_returns_500(self, client, mock_optimizer):
        """Verify stop error returns 500."""
        mock_optimizer.stop_optimization = AsyncMock(side_effect=Exception("error"))
        response = client.post("/optimization/stop")
        assert response.status_code == 500


# PUT /optimization/config tests

class TestUpdateConfig:
    def test_update_numeric_fields(self, client):
        """Verify numeric config fields can be updated."""
        payload = {
            "max_cpu_percent": 90.0,
            "max_memory_percent": 95.0,
            "target_response_time": 100.0,
            "target_throughput": 75.0
        }
        response = client.put("/optimization/config", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "new_config" in data

    def test_update_empty_body(self, client):
        """Verify empty update body succeeds with no changes."""
        response = client.put("/optimization/config", json={})
        assert response.status_code == 200

    def test_update_invalid_strategy(self, client, mock_optimizer):
        """Verify invalid strategy returns 400."""
        # The mock's OptimizationStrategy constructor raises ValueError
        with patch("optimization.production_optimizer.OptimizationStrategy", side_effect=ValueError("Invalid")):
            response = client.put("/optimization/config", json={"strategy": "invalid_strategy"})
            assert response.status_code in (400, 500)

    def test_update_error_returns_500(self, client, mock_optimizer):
        """Verify config update error returns 500."""
        mock_optimizer.current_config = None  # This will cause AttributeError
        response = client.put("/optimization/config", json={"max_cpu_percent": 50.0})
        assert response.status_code == 500


# GET /optimization/metrics tests

class TestGetMetrics:
    def test_returns_metrics(self, client):
        """Verify metrics endpoint returns structured data."""
        response = client.get("/optimization/metrics")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_metrics_error_returns_500(self, client, mock_optimizer):
        """Verify metrics error returns 500."""
        type(mock_optimizer).optimization_metrics = PropertyMock(side_effect=Exception("err"))
        response = client.get("/optimization/metrics")
        assert response.status_code == 500


# POST /optimization/predict-quality tests

class TestPredictQuality:
    def test_predict_success(self, client):
        """Verify quality prediction returns structured data."""
        payload = {
            "url": "https://example.com/boat",
            "content": "<html>boat listing</html>"
        }
        response = client.post("/optimization/predict-quality", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data
        assert "predicted_quality" in data["data"]

    def test_predict_with_metadata(self, client):
        """Verify prediction with optional metadata."""
        payload = {
            "url": "https://example.com",
            "content": "content",
            "metadata": {"source": "test"}
        }
        response = client.post("/optimization/predict-quality", json=payload)
        assert response.status_code == 200

    def test_predict_missing_fields(self, client):
        """Verify missing required fields return 422."""
        response = client.post("/optimization/predict-quality", json={"url": "https://example.com"})
        assert response.status_code == 422

    def test_predict_error_returns_500(self, client, mock_predictor):
        """Verify prediction error returns 500."""
        mock_predictor.predict_quality = AsyncMock(side_effect=Exception("model error"))
        response = client.post("/optimization/predict-quality", json={
            "url": "https://example.com", "content": "test"
        })
        assert response.status_code == 500


# GET /optimization/predictor/metrics tests

class TestPredictorMetrics:
    def test_returns_predictor_metrics(self, client, mock_predictor):
        """Verify predictor metrics endpoint returns data."""
        # get_prediction_metrics is called synchronously in the endpoint, so use MagicMock return
        mock_predictor.get_prediction_metrics = MagicMock(return_value={"total_predictions": 100})
        response = client.get("/optimization/predictor/metrics")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True


# POST /optimization/predictor/learn tests

class TestPredictorLearn:
    def test_learn_success(self, client):
        """Verify learning data is recorded."""
        response = client.post(
            "/optimization/predictor/learn?url=https://example.com&predicted_quality=0.8&actual_quality=0.9"
        )
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True


# GET /optimization/testing/status tests

class TestTestingStatus:
    def test_returns_testing_status(self, client):
        """Verify testing status returns data in dev mode."""
        response = client.get("/optimization/testing/status")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_testing_blocked_in_production(self, client_production):
        """Verify testing endpoints are blocked in production."""
        response = client_production.get("/optimization/testing/status")
        assert response.status_code == 404


# POST /optimization/testing/run-suite tests

class TestRunTestSuite:
    def test_run_all_tests(self, client):
        """Verify test suite can be triggered."""
        response = client.post("/optimization/testing/run-suite")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "test_run_id" in data

    def test_run_blocked_in_production(self, client_production):
        """Verify test suite is blocked in production."""
        response = client_production.post("/optimization/testing/run-suite")
        assert response.status_code == 404


# GET /optimization/testing/results tests

class TestTestResults:
    def test_returns_results(self, client):
        """Verify test results endpoint returns data."""
        response = client.get("/optimization/testing/results")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_results_blocked_in_production(self, client_production):
        """Verify test results are blocked in production."""
        response = client_production.get("/optimization/testing/results")
        assert response.status_code == 404


# Infrastructure status endpoints tests

class TestInfrastructureStatus:
    def test_load_balancer_status(self, client):
        """Verify load balancer status returns data."""
        response = client.get("/optimization/load-balancer/status")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_connection_pool_status(self, client):
        """Verify connection pool status returns data."""
        response = client.get("/optimization/connection-pool/status")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_cache_status(self, client):
        """Verify cache status returns data."""
        response = client.get("/optimization/cache/status")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_cache_clear(self, client):
        """Verify cache clear returns count."""
        response = client.post("/optimization/cache/clear")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["data"]["cleared_entries"] == 42

    def test_cache_clear_specific_type(self, client):
        """Verify cache clear with specific type."""
        response = client.post("/optimization/cache/clear?cache_type=scraper")
        assert response.status_code == 200
        data = response.json()
        assert data["data"]["cache_type"] == "scraper"

    def test_vector_service_status(self, client):
        """Verify vector service status returns data."""
        response = client.get("/optimization/vector-service/status")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "data" in data

    def test_vector_service_cleanup(self, client):
        """Verify vector cleanup returns count."""
        response = client.post("/optimization/vector-service/cleanup?days_old=60")
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["data"]["cleaned_embeddings"] == 15
        assert data["data"]["days_threshold"] == 60
