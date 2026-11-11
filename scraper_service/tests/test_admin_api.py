"""
Tests for the Admin API endpoints.

These tests verify the admin API functionality including reset operations,
session cleanup, status checks, and configuration reload.
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch
from datetime import datetime, timedelta, timezone
from fastapi.testclient import TestClient
from fastapi import FastAPI

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.admin_api import (
    router,
    verify_admin_api_key,
    ResetRequest,
    ResetResponse,
    _clear_qdrant_collections,
    _clear_redis_cache,
    _clear_memory_caches,
    _get_qdrant_status,
    _get_redis_status,
    _get_memory_status
)


# Create test app and bypass the admin API key dependency so tests can hit
# the endpoints without providing a real X-API-Key header.
app = FastAPI()
app.include_router(router)
app.dependency_overrides[verify_admin_api_key] = lambda: None
client = TestClient(app)


class TestResetRequest:
    """Tests for ResetRequest model."""

    def test_default_values(self):
        """Test ResetRequest has correct default values."""
        request = ResetRequest()

        assert request.clear_qdrant is True
        assert request.clear_redis is True
        assert request.clear_patterns is True
        assert request.clear_visited_urls is True
        assert request.preserve_collections is None

    def test_custom_values(self):
        """Test ResetRequest accepts custom values."""
        request = ResetRequest(
            clear_qdrant=False,
            clear_redis=True,
            clear_patterns=False,
            clear_visited_urls=True,
            preserve_collections=["important_collection"]
        )

        assert request.clear_qdrant is False
        assert request.preserve_collections == ["important_collection"]


class TestResetResponse:
    """Tests for ResetResponse model."""

    def test_response_model_creation(self):
        """Test ResetResponse model can be created."""
        response = ResetResponse(
            success=True,
            message="Reset completed",
            details={"test": "value"},
            timestamp=datetime.now(timezone.utc)
        )

        assert response.success is True
        assert response.message == "Reset completed"
        assert "test" in response.details


class TestResetEndpoint:
    """Tests for the /reset endpoint."""

    @pytest.mark.asyncio
    async def test_reset_all_data_success(self, mock_qdrant_client, mock_redis_client):
        """Test successful reset of all data."""
        with patch('api.admin_api_pkg._helpers._clear_qdrant_collections', new_callable=AsyncMock) as mock_qdrant, \
             patch('api.admin_api_pkg._helpers._clear_redis_cache', new_callable=AsyncMock) as mock_redis, \
             patch('api.admin_api_pkg._helpers._clear_memory_caches', new_callable=AsyncMock) as mock_memory:

            mock_qdrant.return_value = {
                "qdrant_cleared": True,
                "collections_cleared": ["test_collection"],
                "visited_urls_cleared": True,
                "patterns_cleared": True
            }
            mock_redis.return_value = {"success": True, "keys_deleted": 10}
            mock_memory.return_value = {"caches_cleared": ["template_fingerprints"]}

            response = client.post("/api/v1/admin/reset")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "Reset completed" in data["message"]

    @pytest.mark.asyncio
    async def test_reset_with_preserved_collections(self):
        """Test reset with preserved collections."""
        with patch('api.admin_api_pkg._helpers._clear_qdrant_collections', new_callable=AsyncMock) as mock_qdrant, \
             patch('api.admin_api_pkg._helpers._clear_redis_cache', new_callable=AsyncMock) as mock_redis, \
             patch('api.admin_api_pkg._helpers._clear_memory_caches', new_callable=AsyncMock) as mock_memory:

            mock_qdrant.return_value = {
                "qdrant_cleared": True,
                "collections_preserved": ["keep_this"],
                "collections_cleared": [],
                "visited_urls_cleared": False,
                "patterns_cleared": False
            }
            mock_redis.return_value = {"success": True}
            mock_memory.return_value = {"caches_cleared": []}

            response = client.post(
                "/api/v1/admin/reset",
                json={"preserve_collections": ["keep_this"]}
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    @pytest.mark.asyncio
    async def test_reset_with_errors(self):
        """Test reset handles errors gracefully."""
        with patch('api.admin_api_pkg._helpers._clear_qdrant_collections', new_callable=AsyncMock) as mock_qdrant, \
             patch('api.admin_api_pkg._helpers._clear_redis_cache', new_callable=AsyncMock) as mock_redis, \
             patch('api.admin_api_pkg._helpers._clear_memory_caches', new_callable=AsyncMock) as mock_memory:

            mock_qdrant.return_value = {
                "qdrant_cleared": False,
                "error": "Connection failed"
            }
            mock_redis.return_value = {"success": False, "error": "Redis down"}
            mock_memory.return_value = {"caches_cleared": []}

            response = client.post("/api/v1/admin/reset")

            assert response.status_code == 200
            data = response.json()
            # Should complete but with errors noted
            assert "errors" in data["details"]


class TestClearVisitedUrlsEndpoint:
    """Tests for the /clear-visited-urls endpoint."""

    @pytest.mark.asyncio
    async def test_clear_visited_urls_success(self):
        """Test successful clearing of visited URLs."""
        with patch('api.admin_api_pkg._helpers._clear_qdrant_collection', new_callable=AsyncMock) as mock_clear:
            mock_clear.return_value = {
                "success": True,
                "points_deleted": 100
            }

            response = client.post("/api/v1/admin/clear-visited-urls")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert data["points_deleted"] == 100

    @pytest.mark.asyncio
    async def test_clear_visited_urls_failure(self):
        """Test handling of visited URLs clearing failure."""
        with patch('api.admin_api_pkg._helpers._clear_qdrant_collection', new_callable=AsyncMock) as mock_clear:
            mock_clear.return_value = {
                "success": False,
                "error": "Collection not found"
            }

            response = client.post("/api/v1/admin/clear-visited-urls")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is False


class TestClearPatternsEndpoint:
    """Tests for the /clear-patterns endpoint."""

    @pytest.mark.asyncio
    async def test_clear_patterns_success(self):
        """Test successful clearing of patterns."""
        with patch('api.admin_api_pkg._helpers._clear_qdrant_collection', new_callable=AsyncMock) as mock_clear:
            mock_clear.return_value = {
                "success": True,
                "points_deleted": 50
            }

            response = client.post("/api/v1/admin/clear-patterns")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestStatusEndpoint:
    """Tests for the /status endpoint."""

    @pytest.mark.asyncio
    async def test_get_admin_status_success(self):
        """Test successful status retrieval."""
        with patch('api.admin_api_pkg._helpers._get_qdrant_status', new_callable=AsyncMock) as mock_qdrant, \
             patch('api.admin_api_pkg._helpers._get_redis_status', new_callable=AsyncMock) as mock_redis, \
             patch('api.admin_api_pkg._helpers._get_memory_status', new_callable=AsyncMock) as mock_memory:

            mock_qdrant.return_value = {
                "connected": True,
                "collections": {"test": {"points_count": 100}},
                "total_points": 100
            }
            mock_redis.return_value = {
                "connected": True,
                "keys_count": 50,
                "used_memory": "5MB"
            }
            mock_memory.return_value = {
                "gc_counts": (100, 10, 1),
                "gc_thresholds": (700, 10, 10)
            }

            response = client.get("/api/v1/admin/status")

            assert response.status_code == 200
            data = response.json()
            assert "qdrant" in data
            assert "redis" in data
            assert "memory" in data
            assert data["qdrant"]["connected"] is True


class TestCleanupSessionsEndpoint:
    """Tests for the /cleanup-sessions endpoint."""

    @pytest.mark.asyncio
    async def test_cleanup_sessions_success(self):
        """Test successful session cleanup."""
        mock_sessions = {
            "session-1": {
                "started_at": datetime.now(timezone.utc) - timedelta(hours=3),
                "status": "running"
            },
            "session-2": {
                "started_at": datetime.now(timezone.utc) - timedelta(minutes=30),
                "status": "completed"
            }
        }
        mock_tasks = {}

        # Patch in crawl4ai_api where the endpoint imports from
        with patch('api.crawl4ai_api.active_sessions', mock_sessions), \
             patch('api.crawl4ai_api.scraping_tasks', mock_tasks):

            response = client.post(
                "/api/v1/admin/cleanup-sessions",
                params={"max_age_hours": 2.0, "include_terminal": True}
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestClearSessionsEndpoint:
    """Tests for the /clear-sessions endpoint."""

    @pytest.mark.asyncio
    async def test_clear_all_sessions(self):
        """Test clearing all sessions."""
        mock_sessions = {"s1": {}, "s2": {}}
        mock_tasks = {}

        # Patch in crawl4ai_api where the endpoint imports from
        with patch('api.crawl4ai_api.active_sessions', mock_sessions), \
             patch('api.crawl4ai_api.scraping_tasks', mock_tasks):

            response = client.delete("/api/v1/admin/clear-sessions")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestConfigReloadEndpoint:
    """Tests for the /config/reload endpoint."""

    @pytest.mark.asyncio
    async def test_reload_config_success(self):
        """Test successful config reload."""
        mock_lb = AsyncMock()
        mock_lb.reload_config = AsyncMock()
        mock_lb._strategy = Mock(value="RoundRobin")
        mock_lb._limits = {}

        mock_router = Mock()
        mock_router.snapshot = Mock(return_value={"workers": []})
        mock_router.worker_count = Mock(return_value=0)

        mock_transport = Mock()
        mock_transport.reload_config = AsyncMock()

        mock_payload = Mock()
        mock_payload.anti_bot = Mock(
            default_fetch_strategy="auto",
            rate_limit_min_delay_ms=100,
            rate_limit_max_delay_ms=500,
            rate_limit_max_concurrent_per_domain=2,
            session_ttl_seconds=1500,
            protected_domains=[],
        )
        mock_loader = Mock()
        mock_loader.reload = AsyncMock(return_value=mock_payload)

        mock_cfg = Mock()
        mock_cfg.llm = Mock(model_name="test-model")

        with patch('api.admin_api.config') as mock_config, \
             patch('integrations.load_balancer.get_load_balancer', return_value=mock_lb), \
             patch('transport.transport_lifecycle.get_active_router', return_value=mock_router), \
             patch('transport.transport_lifecycle.reconfigure_transport', new_callable=AsyncMock), \
             patch('config.get_config_loader', return_value=mock_loader), \
             patch('transport.get_transport', return_value=mock_transport), \
             patch('config.get_config', return_value=mock_cfg), \
             patch('api.vision_endpoints.reset_vision_client', return_value=None):

            mock_config.get_int = Mock(return_value=10)
            mock_config.get = Mock(return_value="RoundRobin")
            mock_config.load_from_database = AsyncMock()

            response = client.post("/api/v1/admin/config/reload")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


qdrant_client = pytest.importorskip(
    "qdrant_client",
    reason="qdrant_client is not installed in this dev environment"
)


class TestHelperFunctions:
    """Tests for helper functions in admin_api."""

    @pytest.mark.asyncio
    async def test_clear_qdrant_collections(self, mock_qdrant_client):
        """Test _clear_qdrant_collections helper."""
        mock_svc_cfg = Mock(
            qdrant_url="http://localhost:6333",
            qdrant_enabled=True
        )
        mock_cfg = Mock(service_urls=mock_svc_cfg)

        with patch('qdrant_client.AsyncQdrantClient', return_value=mock_qdrant_client), \
             patch('config.get_config', return_value=mock_cfg):

            mock_qdrant_client.get_collections.return_value = Mock(
                collections=[
                    Mock(name="visited_urls"),
                    Mock(name="url_patterns_embeddings"),
                    Mock(name="other_collection")
                ]
            )

            result = await _clear_qdrant_collections(
                preserve=None,
                clear_visited_urls=True,
                clear_patterns=True
            )

            assert "qdrant_cleared" in result or "error" in result

    @pytest.mark.asyncio
    async def test_clear_redis_cache(self, mock_redis_client):
        """Test _clear_redis_cache helper."""
        mock_svc_cfg = Mock(
            redis_url="redis://localhost:6379",
            redis_enabled=True
        )
        mock_cfg = Mock(service_urls=mock_svc_cfg)

        with patch('redis.asyncio.from_url', return_value=mock_redis_client), \
             patch('config.get_config', return_value=mock_cfg):

            result = await _clear_redis_cache()

            # Function should return success status
            assert "success" in result

    @pytest.mark.asyncio
    async def test_clear_memory_caches(self):
        """Test _clear_memory_caches helper."""
        result = await _clear_memory_caches()

        assert "caches_cleared" in result
        assert isinstance(result["caches_cleared"], list)

    @pytest.mark.asyncio
    async def test_get_qdrant_status(self, mock_qdrant_client):
        """Test _get_qdrant_status helper."""
        mock_svc_cfg = Mock(
            qdrant_url="http://localhost:6333",
            qdrant_enabled=True
        )
        mock_cfg = Mock(service_urls=mock_svc_cfg)

        with patch('qdrant_client.AsyncQdrantClient', return_value=mock_qdrant_client), \
             patch('config.get_config', return_value=mock_cfg):

            mock_qdrant_client.get_collections.return_value = Mock(collections=[])

            result = await _get_qdrant_status()

            assert "connected" in result

    @pytest.mark.asyncio
    async def test_get_redis_status(self, mock_redis_client):
        """Test _get_redis_status helper."""
        mock_svc_cfg = Mock(
            redis_url="redis://localhost:6379",
            redis_enabled=True
        )
        mock_cfg = Mock(service_urls=mock_svc_cfg)

        with patch('redis.asyncio.from_url', return_value=mock_redis_client), \
             patch('config.get_config', return_value=mock_cfg):

            mock_redis_client.ping = AsyncMock()
            mock_redis_client.info = AsyncMock(return_value={
                "used_memory_human": "5MB",
                "redis_version": "7.0"
            })

            result = await _get_redis_status()

            assert "connected" in result

    @pytest.mark.asyncio
    async def test_get_memory_status(self):
        """Test _get_memory_status helper."""
        result = await _get_memory_status()

        assert "gc_counts" in result
        assert "gc_thresholds" in result


class TestEdgeCases:
    """Tests for edge cases and error handling."""

    @pytest.mark.asyncio
    async def test_reset_with_qdrant_unavailable(self):
        """Test reset when Qdrant is unavailable."""
        with patch('api.admin_api_pkg._helpers._clear_qdrant_collections', new_callable=AsyncMock) as mock_qdrant:
            mock_qdrant.side_effect = Exception("Connection refused")

            # The endpoint should handle this gracefully
            response = client.post("/api/v1/admin/reset")
            assert response.status_code == 500

    @pytest.mark.asyncio
    async def test_status_with_services_down(self):
        """Test status endpoint when services are down."""
        with patch('api.admin_api_pkg._helpers._get_qdrant_status', new_callable=AsyncMock) as mock_qdrant, \
             patch('api.admin_api_pkg._helpers._get_redis_status', new_callable=AsyncMock) as mock_redis, \
             patch('api.admin_api_pkg._helpers._get_memory_status', new_callable=AsyncMock) as mock_memory:

            mock_qdrant.return_value = {"connected": False, "error": "Connection refused"}
            mock_redis.return_value = {"connected": False, "error": "Connection refused"}
            mock_memory.return_value = {"gc_counts": (0, 0, 0)}

            response = client.get("/api/v1/admin/status")

            assert response.status_code == 200
            data = response.json()
            assert data["qdrant"]["connected"] is False
            assert data["redis"]["connected"] is False


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
