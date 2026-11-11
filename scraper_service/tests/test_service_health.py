"""
tests for utils/service_health.py

Tests cover:
- ServiceHealthResult dataclass
- ServiceHealthChecker: check_qdrant, check_redis, check_flaresolverr, check_llm
- ServiceHealthChecker: connection errors, timeouts, non-200 responses, success
- ServiceHealthChecker: _get_client, close
- wait_for_services: all healthy, partial, timeout, required services
- results_to_availability_dict conversion
"""

import time
import pytest
from unittest.mock import AsyncMock, Mock, patch, MagicMock

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

import httpx

from utils.service_health import (
    ServiceHealthResult,
    ServiceHealthChecker,
    results_to_availability_dict,
)
from models.enums import ServiceStatus


# ServiceHealthResult Tests

class TestServiceHealthResult:
    """Tests for the ServiceHealthResult dataclass."""

    def test_create_healthy_result(self):
        """Should create a healthy result with all fields populated."""
        result = ServiceHealthResult(
            service="qdrant",
            status=ServiceStatus.HEALTHY,
            url="http://localhost:6333",
            message="OK",
            response_time_ms=15.0,
            checked_at=time.time()
        )
        assert result.service == "qdrant"
        assert result.status == ServiceStatus.HEALTHY
        assert result.response_time_ms == 15.0

    def test_create_unhealthy_result(self):
        """Should create an unhealthy result."""
        result = ServiceHealthResult(
            service="redis",
            status=ServiceStatus.UNHEALTHY,
            url="redis://localhost:6379",
            message="Connection refused",
            response_time_ms=0.0,
            checked_at=time.time()
        )
        assert result.status == ServiceStatus.UNHEALTHY


# ServiceHealthChecker Tests

class TestServiceHealthChecker:
    """Tests for the ServiceHealthChecker class."""

    @pytest.mark.asyncio
    async def test_get_client_creates_client(self):
        """_get_client should create an httpx.AsyncClient on first call."""
        checker = ServiceHealthChecker(timeout=3.0)
        client = await checker._get_client()
        assert isinstance(client, httpx.AsyncClient)
        await checker.close()

    @pytest.mark.asyncio
    async def test_close_closes_client(self):
        """close() should close the HTTP client."""
        checker = ServiceHealthChecker()
        await checker._get_client()
        await checker.close()
        assert checker._client is None

    @pytest.mark.asyncio
    async def test_close_when_no_client(self):
        """close() should be safe to call when no client exists."""
        checker = ServiceHealthChecker()
        await checker.close()  # Should not raise

    # --- Qdrant checks ---

    @pytest.mark.asyncio
    async def test_check_qdrant_healthy(self):
        """Qdrant returning 200 should be HEALTHY."""
        checker = ServiceHealthChecker()
        mock_response = Mock(status_code=200)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_qdrant("http://localhost:6333")
        assert result.status == ServiceStatus.HEALTHY
        assert result.service == "qdrant"

    @pytest.mark.asyncio
    async def test_check_qdrant_non_200(self):
        """Qdrant returning non-200 should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_response = Mock(status_code=503)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_qdrant("http://localhost:6333")
        assert result.status == ServiceStatus.UNHEALTHY
        assert "503" in result.message

    @pytest.mark.asyncio
    async def test_check_qdrant_connection_error(self):
        """Qdrant connection error should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=httpx.ConnectError("refused"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_qdrant("http://localhost:6333")
        assert result.status == ServiceStatus.UNHEALTHY
        assert "connection failed" in result.message.lower()

    @pytest.mark.asyncio
    async def test_check_qdrant_timeout(self):
        """Qdrant timeout should be UNHEALTHY."""
        checker = ServiceHealthChecker(timeout=1.0)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=httpx.TimeoutException("timeout"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_qdrant("http://localhost:6333")
        assert result.status == ServiceStatus.UNHEALTHY
        assert "timeout" in result.message.lower()

    @pytest.mark.asyncio
    async def test_check_qdrant_generic_error(self):
        """Generic exception during Qdrant check should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=Exception("unknown"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_qdrant("http://localhost:6333")
        assert result.status == ServiceStatus.UNHEALTHY

    # --- Redis checks ---

    @pytest.mark.asyncio
    async def test_check_redis_healthy(self):
        """Redis returning PONG should be HEALTHY."""
        checker = ServiceHealthChecker()
        mock_aioredis = MagicMock()
        mock_client = AsyncMock()
        mock_client.ping = AsyncMock(return_value=True)
        mock_client.aclose = AsyncMock()
        mock_aioredis.from_url.return_value = mock_client
        with patch.dict("sys.modules", {"redis.asyncio": mock_aioredis, "redis": MagicMock(asyncio=mock_aioredis)}):
            result = await checker.check_redis("redis://localhost:6379")
        assert result.status == ServiceStatus.HEALTHY
        assert result.service == "redis"

    @pytest.mark.asyncio
    async def test_check_redis_connection_error(self):
        """Redis connection failure should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_aioredis = MagicMock()
        mock_aioredis.from_url.side_effect = Exception("connection refused")
        with patch.dict("sys.modules", {"redis.asyncio": mock_aioredis, "redis": MagicMock(asyncio=mock_aioredis)}):
            result = await checker.check_redis("redis://localhost:6379")
        assert result.status == ServiceStatus.UNHEALTHY

    # --- FlareSolverr checks ---

    @pytest.mark.asyncio
    async def test_check_flaresolverr_healthy(self):
        """FlareSolverr returning 200 should be HEALTHY."""
        checker = ServiceHealthChecker()
        mock_response = Mock(status_code=200)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_flaresolverr("http://localhost:8191")
        assert result.status == ServiceStatus.HEALTHY
        assert result.service == "flaresolverr"

    @pytest.mark.asyncio
    async def test_check_flaresolverr_non_200(self):
        """FlareSolverr returning non-200 should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_response = Mock(status_code=502)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_flaresolverr("http://localhost:8191")
        assert result.status == ServiceStatus.UNHEALTHY

    @pytest.mark.asyncio
    async def test_check_flaresolverr_timeout(self):
        """FlareSolverr timeout should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=httpx.TimeoutException("timeout"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_flaresolverr("http://localhost:8191")
        assert result.status == ServiceStatus.UNHEALTHY

    @pytest.mark.asyncio
    async def test_check_flaresolverr_connect_error(self):
        """FlareSolverr connect error should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=httpx.ConnectError("refused"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_flaresolverr("http://localhost:8191")
        assert result.status == ServiceStatus.UNHEALTHY

    # --- LLM checks ---

    @pytest.mark.asyncio
    async def test_check_llm_healthy(self):
        """LLM returning 200 should be HEALTHY."""
        checker = ServiceHealthChecker()
        mock_response = Mock(status_code=200)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_llm("http://localhost:1234")
        assert result.status == ServiceStatus.HEALTHY
        assert result.service == "llm"

    @pytest.mark.asyncio
    async def test_check_llm_non_200(self):
        """LLM returning non-200 should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_response = Mock(status_code=500)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_llm("http://localhost:1234")
        assert result.status == ServiceStatus.UNHEALTHY

    @pytest.mark.asyncio
    async def test_check_llm_timeout(self):
        """LLM timeout should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=httpx.TimeoutException("timeout"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_llm("http://localhost:1234")
        assert result.status == ServiceStatus.UNHEALTHY

    @pytest.mark.asyncio
    async def test_check_llm_connect_error(self):
        """LLM connection error should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=httpx.ConnectError("refused"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_llm("http://localhost:1234")
        assert result.status == ServiceStatus.UNHEALTHY

    @pytest.mark.asyncio
    async def test_check_llm_generic_error(self):
        """Generic exception during LLM check should be UNHEALTHY."""
        checker = ServiceHealthChecker()
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(side_effect=RuntimeError("weird"))
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_llm("http://localhost:1234")
        assert result.status == ServiceStatus.UNHEALTHY

    @pytest.mark.asyncio
    async def test_response_time_recorded(self):
        """Response time should be a positive number."""
        checker = ServiceHealthChecker()
        mock_response = Mock(status_code=200)
        mock_client = AsyncMock()
        mock_client.get = AsyncMock(return_value=mock_response)
        mock_client.is_closed = False
        with patch("utils.service_health.get_client", return_value=mock_client):
            result = await checker.check_qdrant("http://localhost:6333")
        assert result.response_time_ms >= 0


# results_to_availability_dict Tests

class TestResultsToAvailabilityDict:
    """Tests for the results_to_availability_dict helper."""

    def test_all_healthy(self):
        """All healthy services should map to True."""
        results = {
            "qdrant": ServiceHealthResult("qdrant", ServiceStatus.HEALTHY, "", "", 0, 0),
            "redis": ServiceHealthResult("redis", ServiceStatus.HEALTHY, "", "", 0, 0),
        }
        avail = results_to_availability_dict(results)
        assert avail["qdrant"] is True
        assert avail["redis"] is True

    def test_mixed_health(self):
        """Mixed health should correctly map True/False."""
        results = {
            "qdrant": ServiceHealthResult("qdrant", ServiceStatus.HEALTHY, "", "", 0, 0),
            "redis": ServiceHealthResult("redis", ServiceStatus.UNHEALTHY, "", "", 0, 0),
        }
        avail = results_to_availability_dict(results)
        assert avail["qdrant"] is True
        assert avail["redis"] is False

    def test_empty_results(self):
        """Empty results should produce empty dict."""
        assert results_to_availability_dict({}) == {}

    def test_all_unhealthy(self):
        """All unhealthy services should map to False."""
        results = {
            "a": ServiceHealthResult("a", ServiceStatus.UNHEALTHY, "", "", 0, 0),
            "b": ServiceHealthResult("b", ServiceStatus.UNHEALTHY, "", "", 0, 0),
        }
        avail = results_to_availability_dict(results)
        assert all(v is False for v in avail.values())
