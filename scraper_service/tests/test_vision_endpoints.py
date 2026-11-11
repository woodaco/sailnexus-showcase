"""
tests for vision_endpoints API routes.
Tests vision health check, image analysis, batch analysis, model listing,
and the VisionClient class.
"""

import pytest
from unittest.mock import patch, AsyncMock, MagicMock
from fastapi import FastAPI
from fastapi.testclient import TestClient

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.vision_endpoints import (
    router, IMAGE_TYPE_PRIORITY, VisionClient,
    get_vision_client, reset_vision_client, set_vision_request_logger,
)


@pytest.fixture
def mock_vision_client():
    """Create a mock vision client."""
    mock = MagicMock()
    mock.model = "llava:7b"
    mock.base_url = "http://localhost:1234"
    mock.health_check = AsyncMock(return_value=True)
    mock.download_image = AsyncMock(return_value=b"\x89PNG\r\n\x1a\nfakeimage")
    mock.analyze_image = AsyncMock(return_value={
        "success": True,
        "analysis": {
            "image_type": "Exterior",
            "quality_score": 85,
            "description": "Full profile view of sailboat on water",
            "is_primary_candidate": True,
            "confidence": 0.92,
            "details": {"lighting": "good", "focus": "sharp"}
        },
        "model": "llava:7b",
        "processing_time": 1500
    })
    return mock


@pytest.fixture
def mock_load_balancer():
    """Create a mock load balancer."""
    mock = MagicMock()
    slot_mock = AsyncMock()
    slot_mock.__aenter__ = AsyncMock()
    slot_mock.__aexit__ = AsyncMock(return_value=False)
    mock.acquire = AsyncMock(return_value=slot_mock)
    return mock


@pytest.fixture
def app():
    """Create a FastAPI app with the vision router."""
    app = FastAPI()
    app.include_router(router)
    return app


@pytest.fixture
def client(app, mock_vision_client, mock_load_balancer):
    """Create a test client with mocked dependencies."""
    with patch("api.vision_endpoints.get_vision_client", return_value=mock_vision_client), \
         patch("api.vision_endpoints._is_initialization_complete", return_value=True), \
         patch("api.vision_endpoints.get_load_balancer", return_value=mock_load_balancer):
        yield TestClient(app)


@pytest.fixture
def client_not_initialized(app, mock_vision_client):
    """Create a test client where initialization is not complete."""
    with patch("api.vision_endpoints.get_vision_client", return_value=mock_vision_client), \
         patch("api.vision_endpoints._is_initialization_complete", return_value=False):
        yield TestClient(app)


# GET /vision/health tests

class TestVisionHealth:
    def test_health_ready(self, client):
        """Verify health check returns ok when ready."""
        response = client.get("/vision/health")
        assert response.status_code == 200
        data = response.json()
        assert data["ready"] is True
        assert data["vision_model_available"] is True
        assert data["model"] == "llava:7b"

    def test_health_not_initialized(self, client_not_initialized):
        """Verify health returns ready=False when not initialized."""
        response = client_not_initialized.get("/vision/health")
        assert response.status_code == 200
        data = response.json()
        assert data["ready"] is False
        assert "initializing" in data.get("message", "").lower()

    def test_health_model_unavailable(self, client, mock_vision_client):
        """Verify health reports model unavailable when health check fails."""
        mock_vision_client.health_check = AsyncMock(return_value=False)
        response = client.get("/vision/health")
        assert response.status_code == 200
        data = response.json()
        assert data["vision_model_available"] is False


# POST /vision/analyze-image tests

class TestAnalyzeImage:
    def test_analyze_success(self, client):
        """Verify single image analysis returns result."""
        payload = {"image_url": "https://example.com/boat.jpg"}
        response = client.post("/vision/analyze-image", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["result"]["image_type"] == "Exterior"
        assert data["result"]["quality_score"] == 85
        assert data["result"]["is_primary_candidate"] is True

    def test_analyze_with_listing_id(self, client):
        """Verify analysis with optional listing ID."""
        payload = {
            "image_url": "https://example.com/boat.jpg",
            "listing_id": 42
        }
        response = client.post("/vision/analyze-image", json=payload)
        assert response.status_code == 200
        assert response.json()["success"] is True

    def test_analyze_download_failure(self, client, mock_vision_client):
        """Verify download failure returns error."""
        mock_vision_client.download_image = AsyncMock(return_value=None)
        payload = {"image_url": "https://example.com/missing.jpg"}
        response = client.post("/vision/analyze-image", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is False
        assert "download" in data["error"].lower() or "failed" in data["error"].lower()

    def test_analyze_vision_failure(self, client, mock_vision_client):
        """Verify vision analysis failure returns error."""
        mock_vision_client.analyze_image = AsyncMock(return_value={
            "success": False,
            "error": "Analysis timeout"
        })
        payload = {"image_url": "https://example.com/boat.jpg"}
        response = client.post("/vision/analyze-image", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is False
        assert "timeout" in data["error"].lower()

    def test_analyze_missing_url(self, client):
        """Verify missing image_url returns 422."""
        response = client.post("/vision/analyze-image", json={})
        assert response.status_code == 422

    def test_analyze_suggested_order(self, client, mock_vision_client):
        """Verify suggested order uses IMAGE_TYPE_PRIORITY."""
        mock_vision_client.analyze_image = AsyncMock(return_value={
            "success": True,
            "analysis": {
                "image_type": "Engine",
                "quality_score": 70,
                "description": "Engine room view",
                "is_primary_candidate": False,
                "confidence": 0.8,
                "details": {}
            }
        })
        payload = {"image_url": "https://example.com/engine.jpg"}
        response = client.post("/vision/analyze-image", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["result"]["suggested_order"] == IMAGE_TYPE_PRIORITY["Engine"]

    def test_analyze_exception_returns_error(self, client, mock_vision_client):
        """Verify exception during analysis returns error without crashing."""
        mock_vision_client.download_image = AsyncMock(side_effect=Exception("network error"))
        payload = {"image_url": "https://example.com/boat.jpg"}
        response = client.post("/vision/analyze-image", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is False


# POST /vision/analyze-listing-images tests

class TestAnalyzeListingImages:
    def test_batch_analyze_success(self, client):
        """Verify batch analysis returns results for all images."""
        payload = {
            "listing_id": 1,
            "images": [
                {"url": "https://example.com/exterior.jpg"},
                {"url": "https://example.com/cabin.jpg"}
            ]
        }
        response = client.post("/vision/analyze-listing-images", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["listing_id"] == 1
        assert data["total_images"] == 2
        assert data["analyzed_count"] == 2

    def test_batch_empty_images(self, client):
        """Verify batch with empty images list succeeds."""
        payload = {"listing_id": 1, "images": []}
        response = client.post("/vision/analyze-listing-images", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["total_images"] == 0

    def test_batch_missing_listing_id(self, client):
        """Verify missing listing_id returns 422."""
        response = client.post("/vision/analyze-listing-images", json={"images": []})
        assert response.status_code == 422

    def test_batch_missing_url_in_image(self, client, mock_load_balancer):
        """Verify image without URL is reported as failure."""
        payload = {
            "listing_id": 1,
            "images": [{"content_hash": "abc123"}]
        }
        response = client.post("/vision/analyze-listing-images", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["failed_count"] >= 1

    def test_batch_partial_failure(self, client, mock_vision_client, mock_load_balancer):
        """Verify batch handles mix of success and failure."""
        call_count = 0

        async def download_side_effect(url):
            nonlocal call_count
            call_count += 1
            if call_count == 1:
                return b"imagedata"
            return None

        mock_vision_client.download_image = AsyncMock(side_effect=download_side_effect)
        payload = {
            "listing_id": 1,
            "images": [
                {"url": "https://example.com/good.jpg"},
                {"url": "https://example.com/bad.jpg"}
            ]
        }
        response = client.post("/vision/analyze-listing-images", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["analyzed_count"] + data["failed_count"] == 2


# GET /vision/models tests

class TestListVisionModels:
    def test_list_models_success(self, client, mock_vision_client):
        """Verify models listing aggregates vision-capable workers from the router snapshot."""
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
                {
                    "name": "text-only",
                    "server_id": 2,
                    "url": "http://localhost:5678",
                    "capabilities": ["CHAT"],
                    "circuit_state": "CLOSED",
                },
            ]
        }
        with patch("api.vision_endpoints.get_active_router", return_value=mock_router):
            response = client.get("/vision/models")
            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            # Only vision-capable worker should appear
            assert len(data["models"]) == 1
            assert data["models"][0]["server"] == "llava-server"

    def test_list_models_no_router(self, client, mock_vision_client):
        """Verify error response when router is not initialized."""
        with patch("api.vision_endpoints.get_active_router", return_value=None):
            response = client.get("/vision/models")
            assert response.status_code == 200
            data = response.json()
            assert data["success"] is False


# IMAGE_TYPE_PRIORITY tests

class TestImageTypePriority:
    def test_exterior_highest_priority(self):
        """Verify Exterior has the highest priority (lowest number)."""
        assert IMAGE_TYPE_PRIORITY["Exterior"] == 1

    def test_unknown_lowest_priority(self):
        """Verify Unknown has the lowest priority."""
        assert IMAGE_TYPE_PRIORITY["Unknown"] == max(IMAGE_TYPE_PRIORITY.values())

    def test_all_standard_types_present(self):
        """Verify all expected image types are in priority map."""
        expected = {"Exterior", "Cockpit", "Salon", "Cabin", "Galley", "Head", "Engine", "Sails", "Details", "Unknown"}
        assert set(IMAGE_TYPE_PRIORITY.keys()) == expected


# VisionClient setup / config / reset tests

class TestVisionClientSetup:
    """Tests for VisionClient initialization, model source, reset, and logger persistence."""

    def _make_mock_llm_config(self, vision_model_name="llava:7b", llm_url="http://localhost:1234", servers=None):
        """Helper to create a mock BootstrapPayload-shaped config.

        vision_endpoints reads ``get_config().llm``; the returned object
        must therefore expose the LLM fields under ``.llm``.
        """
        llm = MagicMock()
        llm.vision_model_name = vision_model_name
        llm.llm_url = llm_url
        llm.timeout_seconds = 120
        llm.servers = servers or []
        bootstrap = MagicMock()
        bootstrap.llm = llm
        return bootstrap

    def test_model_from_db_config(self):
        """Verify vision_model_name from DB config is used as the model."""
        mock_cfg = self._make_mock_llm_config(vision_model_name="llava:13b")
        with patch("api.vision_client.get_config", return_value=mock_cfg):
            client = VisionClient()
            assert client.model == "llava:13b"

    def test_model_fallback_when_empty(self):
        """Verify env var fallback when DB vision_model_name is empty."""
        mock_cfg = self._make_mock_llm_config(vision_model_name="")
        with patch("api.vision_client.get_config", return_value=mock_cfg), \
             patch("api.vision_client.config") as mock_config:
            mock_config.get.return_value = "bakllava:7b"
            client = VisionClient()
            assert client.model == "bakllava:7b"

    def test_model_fallback_when_none(self):
        """Verify env var fallback when DB vision_model_name is None."""
        mock_cfg = self._make_mock_llm_config(vision_model_name=None)
        with patch("api.vision_client.get_config", return_value=mock_cfg), \
             patch("api.vision_client.config") as mock_config:
            mock_config.get.return_value = "llava:7b"
            client = VisionClient()
            assert client.model == "llava:7b"

    # test_server_info_extracted / test_server_info_none_when_no_match
    # were removed. VisionClient no longer stores ``_server_id`` or
    # ``_server_name`` — server attribution happens inside the transport
    # layer via the load balancer slot, not on the vision client object.

    def test_singleton_reset(self):
        """Verify reset_vision_client causes a fresh instance on next call."""
        import api.vision_endpoints as mod

        # Clear any singleton left behind by other tests in the suite.
        reset_vision_client()

        mock_cfg = self._make_mock_llm_config(vision_model_name="llava:7b")
        with patch("api.vision_client.get_config", return_value=mock_cfg):
            # Create initial singleton
            client1 = get_vision_client()
            assert client1.model == "llava:7b"

            # Reset
            reset_vision_client()

            # Change config and get new instance
            mock_cfg2 = self._make_mock_llm_config(vision_model_name="llava:13b")
            with patch("api.vision_client.get_config", return_value=mock_cfg2):
                client2 = get_vision_client()
                assert client2.model == "llava:13b"
                assert client2 is not client1

        # Clean up module state
        mod._vision_client = None

    def test_logger_persists_across_reset(self):
        """Verify module-level logger survives singleton reset."""
        import api.vision_endpoints as mod

        mock_logger = MagicMock()
        mock_cfg = self._make_mock_llm_config()

        with patch("api.vision_client.get_config", return_value=mock_cfg):
            # Set logger
            set_vision_request_logger(mock_logger)

            # Create client — should have logger
            client1 = get_vision_client()
            assert client1._request_logger is mock_logger

            # Reset singleton
            reset_vision_client()

            # New client should also have logger
            client2 = get_vision_client()
            assert client2._request_logger is mock_logger
            assert client2 is not client1

        # Clean up module state
        mod._vision_client = None
        mod._vision_request_logger = None
