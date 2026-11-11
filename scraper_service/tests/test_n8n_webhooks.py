"""
tests for n8n_webhooks API routes.
Tests workflow triggers, status checks, and execution functions.
"""

import pytest
from unittest.mock import patch, AsyncMock, MagicMock
from fastapi import FastAPI
from fastapi.testclient import TestClient

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.n8n_webhooks import (
    router,
    analyze_error_for_recovery,
    send_workflow_callback,
)


@pytest.fixture
def mock_vector_service():
    """Mock vector service."""
    mock = AsyncMock()
    mock.get_collection_stats = AsyncMock(return_value={"collections": 3, "total_points": 1000})
    mock.find_similar_urls = AsyncMock(return_value=[])
    mock.cleanup_old_embeddings = AsyncMock(return_value=5)
    return mock


@pytest.fixture
def app():
    """Create a FastAPI app with the n8n router."""
    app = FastAPI()
    app.include_router(router)
    return app


@pytest.fixture
def client(app, mock_vector_service):
    """Create a test client with mocked services.

    Enrichment is no longer in-process — it runs out-of-band via the Redis
    ``enrichment:requests`` stream, so there's nothing to mock for it here.
    """
    with patch("api.n8n_webhooks.get_vector_service", return_value=mock_vector_service), \
         patch("api.n8n_webhooks.get_aspnet_client", return_value=AsyncMock()):
        yield TestClient(app)


# POST /webhook/discovery tests

class TestDiscoveryWorkflow:
    def test_trigger_discovery(self, client):
        """Verify discovery workflow can be triggered."""
        payload = {
            "website_url": "https://sailboatlistings.com",
            "data_type": "sailboat_listings",
            "max_pages": 50,
            "include_enrichment": True
        }
        response = client.post("/api/v1/n8n/webhook/discovery", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert "workflow_id" in data
        assert "discovery_" in data["workflow_id"]

    def test_trigger_discovery_minimal(self, client):
        """Verify discovery with minimal fields."""
        payload = {"website_url": "https://example.com"}
        response = client.post("/api/v1/n8n/webhook/discovery", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True

    def test_trigger_discovery_missing_url(self, client):
        """Verify missing URL returns validation error."""
        response = client.post("/api/v1/n8n/webhook/discovery", json={})
        assert response.status_code == 422

    def test_discovery_has_estimated_completion(self, client):
        """Verify estimated completion is included."""
        payload = {"website_url": "https://example.com"}
        response = client.post("/api/v1/n8n/webhook/discovery", json=payload)
        data = response.json()
        assert "estimated_completion" in data

    def test_discovery_with_callback(self, client):
        """Verify workflow accepts callback URL."""
        payload = {
            "website_url": "https://example.com",
            "webhook_callback": "https://n8n.example.com/webhook/callback"
        }
        response = client.post("/api/v1/n8n/webhook/discovery", json=payload)
        assert response.status_code == 200


# POST /webhook/enrichment tests

class TestEnrichmentWorkflow:
    def test_trigger_enrichment(self, client):
        """Verify enrichment workflow can be triggered."""
        payload = {
            "listings": [
                {"title": "Catalina 34", "price": 75000, "make": "Catalina"},
                {"title": "Hunter 33", "price": 55000, "make": "Hunter"}
            ],
            "batch_size": 10
        }
        response = client.post("/api/v1/n8n/webhook/enrichment", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["listings_count"] == 2

    def test_trigger_enrichment_empty_listings(self, client):
        """Verify enrichment with empty listings list."""
        payload = {"listings": []}
        response = client.post("/api/v1/n8n/webhook/enrichment", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["listings_count"] == 0

    def test_trigger_enrichment_missing_field(self, client):
        """Verify missing required field returns 422."""
        response = client.post("/api/v1/n8n/webhook/enrichment", json={})
        assert response.status_code == 422


# POST /webhook/maintenance tests

class TestMaintenanceWorkflow:
    def test_trigger_maintenance(self, client):
        """Verify maintenance workflow can be triggered."""
        payload = {"tasks": ["cleanup", "optimize", "health_check"]}
        response = client.post("/api/v1/n8n/webhook/maintenance", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["tasks"] == ["cleanup", "optimize", "health_check"]

    def test_maintenance_empty_tasks(self, client):
        """Verify maintenance with empty tasks list."""
        payload = {"tasks": []}
        response = client.post("/api/v1/n8n/webhook/maintenance", json=payload)
        assert response.status_code == 200

    def test_maintenance_missing_tasks(self, client):
        """Verify missing tasks field returns 422."""
        response = client.post("/api/v1/n8n/webhook/maintenance", json={})
        assert response.status_code == 422


# POST /webhook/error-recovery tests

class TestErrorRecoveryWorkflow:
    def test_trigger_error_recovery(self, client):
        """Verify error recovery workflow can be triggered."""
        payload = {
            "error_type": "timeout",
            "context": {"url": "https://example.com", "scraper_id": 5}
        }
        response = client.post("/api/v1/n8n/webhook/error-recovery", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["success"] is True
        assert data["error_type"] == "timeout"
        assert "recovery_strategy" in data

    def test_error_recovery_parse_error(self, client):
        """Verify parse error gets alternative approach strategy."""
        payload = {"error_type": "parse_error", "context": {}}
        response = client.post("/api/v1/n8n/webhook/error-recovery", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["recovery_strategy"]["type"] == "alternative_approach"

    def test_error_recovery_unknown_type(self, client):
        """Verify unknown error type gets manual intervention strategy."""
        payload = {"error_type": "completely_unknown", "context": {}}
        response = client.post("/api/v1/n8n/webhook/error-recovery", json=payload)
        assert response.status_code == 200
        data = response.json()
        assert data["recovery_strategy"]["type"] == "manual_intervention"


# GET /status/{workflow_id} tests

class TestWorkflowStatus:
    def test_get_status(self, client):
        """Verify workflow status endpoint reports 501 (not yet implemented)."""
        # Workflow status tracking requires a tracking database and is
        # explicitly marked not-implemented in production.
        response = client.get("/api/v1/n8n/status/workflow-123")
        assert response.status_code == 501
        data = response.json()
        assert "not yet implemented" in data.get("detail", "").lower()


# GET /workflows/stats tests

class TestWorkflowStatistics:
    def test_get_stats(self, client):
        """Verify workflow statistics returns data."""
        response = client.get("/api/v1/n8n/workflows/stats")
        assert response.status_code == 200
        data = response.json()
        assert "system_status" in data
        assert "workflow_counts" in data
        assert data["system_status"] == "operational"


# analyze_error_for_recovery tests

class TestAnalyzeErrorForRecovery:
    @pytest.mark.asyncio
    async def test_timeout_recovery(self):
        """Verify timeout errors get retry strategy."""
        with patch("api.n8n_webhooks.get_vector_service", return_value=None):
            result = await analyze_error_for_recovery("timeout", {"url": "https://example.com"})
            assert result["type"] == "retry"

    @pytest.mark.asyncio
    async def test_connection_error_recovery(self):
        """Verify connection errors get retry strategy."""
        with patch("api.n8n_webhooks.get_vector_service", return_value=None):
            result = await analyze_error_for_recovery("connection_error", {})
            assert result["type"] == "retry"

    @pytest.mark.asyncio
    async def test_extraction_failed_recovery(self):
        """Verify extraction failures get alternative approach."""
        with patch("api.n8n_webhooks.get_vector_service", return_value=None):
            result = await analyze_error_for_recovery("extraction_failed", {})
            assert result["type"] == "alternative_approach"

    @pytest.mark.asyncio
    async def test_unknown_error_recovery(self):
        """Verify unknown errors get manual intervention."""
        with patch("api.n8n_webhooks.get_vector_service", return_value=None):
            result = await analyze_error_for_recovery("weird_error", {})
            assert result["type"] == "manual_intervention"

    @pytest.mark.asyncio
    async def test_vector_service_available(self):
        """Verify vector service is used when available."""
        mock_vs = AsyncMock()
        mock_vs.find_similar_urls = AsyncMock(return_value=[{"url": "similar.com"}])
        with patch("api.n8n_webhooks.get_vector_service", return_value=mock_vs):
            result = await analyze_error_for_recovery("timeout", {"url": "https://example.com"})
            assert result["type"] == "retry"


# send_workflow_callback tests

class TestSendWorkflowCallback:
    @pytest.mark.asyncio
    async def test_successful_callback(self):
        """Verify callback sends POST to URL."""
        with patch("httpx.AsyncClient") as mock_cls:
            mock_client = AsyncMock()
            mock_response = MagicMock()
            mock_response.status_code = 200
            mock_client.post = AsyncMock(return_value=mock_response)
            mock_cls.return_value.__aenter__ = AsyncMock(return_value=mock_client)
            mock_cls.return_value.__aexit__ = AsyncMock(return_value=False)
            await send_workflow_callback("https://callback.example.com", {"status": "done"})

    @pytest.mark.asyncio
    async def test_failed_callback_no_crash(self):
        """Verify callback failure does not raise."""
        with patch("httpx.AsyncClient") as mock_cls:
            mock_client = AsyncMock()
            mock_client.post = AsyncMock(side_effect=Exception("Network error"))
            mock_cls.return_value.__aenter__ = AsyncMock(return_value=mock_client)
            mock_cls.return_value.__aexit__ = AsyncMock(return_value=False)
            # Should not raise
            await send_workflow_callback("https://callback.example.com", {"status": "done"})
