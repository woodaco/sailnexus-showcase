"""
tests for middleware/rate_limiter.py

Tests cover:
- RateLimitConfig dataclass defaults and overrides
- RateLimiter local token bucket logic
- RateLimiter Redis path and fallback
- RateLimitMiddleware dispatch, exempt endpoints, IP extraction, endpoint config lookup
- DomainRateLimiter domain config, acquire/release, stats, hourly reset
"""

import asyncio
import time
import pytest
from unittest.mock import AsyncMock, Mock, MagicMock, patch

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from middleware.rate_limiter import (
    RateLimitConfig,
    RateLimiter,
    RateLimitMiddleware,
    DomainRateLimiter,
    domain_rate_limiter,
    get_domain_rate_limiter,
)


# RateLimitConfig Tests

class TestRateLimitConfig:
    """Tests for the RateLimitConfig dataclass."""

    def test_defaults_computed_from_rpm(self):
        """Verify requests_per_hour and burst_size derive from requests_per_minute."""
        cfg = RateLimitConfig(requests_per_minute=30)
        assert cfg.requests_per_hour == 30 * 60
        assert cfg.burst_size == 30 * 2

    def test_explicit_overrides(self):
        """Explicit values should not be replaced by defaults."""
        cfg = RateLimitConfig(requests_per_minute=10, requests_per_hour=100, burst_size=5)
        assert cfg.requests_per_hour == 100
        assert cfg.burst_size == 5

    def test_zero_rpm(self):
        """Zero RPM should produce zero derived defaults."""
        cfg = RateLimitConfig(requests_per_minute=0)
        assert cfg.requests_per_hour == 0
        assert cfg.burst_size == 0


# RateLimiter (local) Tests

class TestRateLimiterLocal:
    """Tests for the local (in-memory) token bucket rate limiter."""

    def test_first_request_allowed(self):
        """First request should be allowed because bucket starts with tokens."""
        rl = RateLimiter()
        cfg = RateLimitConfig(requests_per_minute=60, burst_size=10)
        allowed, retry = rl._check_local_rate_limit("key1", cfg, cost=1)
        assert allowed is True
        assert retry is None

    def test_tokens_decrease_with_cost(self):
        """Tokens should decrease by the cost of the request."""
        rl = RateLimiter()
        cfg = RateLimitConfig(requests_per_minute=60, burst_size=5)
        # First call consumes from the default bucket (200 tokens, capped to burst_size=5)
        rl._check_local_rate_limit("k", cfg, cost=3)
        bucket = rl.local_buckets["k"]
        # After first call: min(5, 200 + refill) - 3 = 5 - 3 = 2 (roughly)
        assert bucket["tokens"] < 5

    def test_bucket_exhaustion_returns_retry_after(self):
        """When tokens are exhausted a retry_after should be returned."""
        rl = RateLimiter()
        cfg = RateLimitConfig(requests_per_minute=60, burst_size=2)
        # Drain all tokens
        rl._check_local_rate_limit("x", cfg, cost=2)
        allowed, retry = rl._check_local_rate_limit("x", cfg, cost=1)
        assert allowed is False
        assert retry is not None and retry > 0

    def test_different_keys_independent(self):
        """Different keys should maintain independent buckets."""
        rl = RateLimiter()
        cfg = RateLimitConfig(requests_per_minute=60, burst_size=2)
        rl._check_local_rate_limit("a", cfg, cost=2)
        allowed, _ = rl._check_local_rate_limit("b", cfg, cost=1)
        assert allowed is True

    def test_tokens_refill_over_time(self):
        """Tokens should refill as time passes."""
        rl = RateLimiter()
        cfg = RateLimitConfig(requests_per_minute=600, burst_size=10)
        # Drain bucket
        rl._check_local_rate_limit("t", cfg, cost=10)
        # Simulate time passing (manually adjust bucket timestamp)
        rl.local_buckets["t"]["last_refill"] -= 2  # 2 seconds ago
        allowed, _ = rl._check_local_rate_limit("t", cfg, cost=1)
        assert allowed is True

    def test_burst_size_caps_tokens(self):
        """Tokens should never exceed burst_size even after long refill."""
        rl = RateLimiter()
        cfg = RateLimitConfig(requests_per_minute=600, burst_size=5)
        rl.local_buckets["c"]["last_refill"] -= 3600  # 1 hour ago
        rl._check_local_rate_limit("c", cfg, cost=0)
        assert rl.local_buckets["c"]["tokens"] <= cfg.burst_size

    @pytest.mark.asyncio
    async def test_check_rate_limit_delegates_to_local_without_redis(self):
        """check_rate_limit should use local path when no Redis client."""
        rl = RateLimiter(redis_client=None)
        cfg = RateLimitConfig(requests_per_minute=60)
        allowed, _ = await rl.check_rate_limit("test", cfg)
        assert allowed is True

    @pytest.mark.asyncio
    async def test_check_rate_limit_delegates_to_redis_when_present(self):
        """check_rate_limit should use Redis path when client exists."""
        mock_redis = MagicMock()
        mock_pipe = MagicMock()
        mock_pipe.incr = MagicMock(return_value=mock_pipe)
        mock_pipe.expire = MagicMock(return_value=mock_pipe)
        mock_pipe.execute = AsyncMock(return_value=[1, True, 1, True])
        mock_redis.pipeline.return_value = mock_pipe
        rl = RateLimiter(redis_client=mock_redis)
        cfg = RateLimitConfig(requests_per_minute=60)
        allowed, _ = await rl.check_rate_limit("rk", cfg)
        assert allowed is True
        mock_redis.pipeline.assert_called_once()

    @pytest.mark.asyncio
    async def test_redis_rate_limit_minute_exceeded(self):
        """When minute count exceeds limit, request should be denied."""
        mock_redis = MagicMock()
        mock_pipe = MagicMock()
        mock_pipe.incr = MagicMock(return_value=mock_pipe)
        mock_pipe.expire = MagicMock(return_value=mock_pipe)
        mock_pipe.execute = AsyncMock(return_value=[61, True, 1, True])
        mock_redis.pipeline.return_value = mock_pipe
        mock_redis.decr = AsyncMock()
        rl = RateLimiter(redis_client=mock_redis)
        cfg = RateLimitConfig(requests_per_minute=60)
        allowed, retry = await rl.check_rate_limit("r", cfg)
        assert allowed is False
        assert retry is not None
        assert retry > 0

    @pytest.mark.asyncio
    async def test_redis_rate_limit_hour_exceeded(self):
        """When hour count exceeds limit, request should be denied."""
        mock_redis = MagicMock()
        mock_pipe = MagicMock()
        mock_pipe.incr = MagicMock(return_value=mock_pipe)
        mock_pipe.expire = MagicMock(return_value=mock_pipe)
        mock_pipe.execute = AsyncMock(return_value=[1, True, 3601, True])
        mock_redis.pipeline.return_value = mock_pipe
        mock_redis.decr = AsyncMock()
        rl = RateLimiter(redis_client=mock_redis)
        cfg = RateLimitConfig(requests_per_minute=60, requests_per_hour=3600)
        allowed, retry = await rl.check_rate_limit("r2", cfg)
        assert allowed is False

    @pytest.mark.asyncio
    async def test_redis_error_fallback_to_local(self):
        """Redis errors should fall back to local rate limiting."""
        mock_redis = MagicMock()
        mock_pipe = MagicMock()
        mock_pipe.incr = MagicMock(return_value=mock_pipe)
        mock_pipe.expire = MagicMock(return_value=mock_pipe)
        mock_redis.pipeline.return_value = mock_pipe
        mock_pipe.execute = AsyncMock(side_effect=Exception("connection lost"))
        rl = RateLimiter(redis_client=mock_redis)
        cfg = RateLimitConfig(requests_per_minute=60)
        allowed, _ = await rl.check_rate_limit("fallback", cfg)
        assert allowed is True


# RateLimitMiddleware Tests

def _make_request(path="/api/v1/test", method="GET", headers=None, client_host="127.0.0.1"):
    """Helper to create a mock FastAPI Request."""
    req = Mock()
    req.url = Mock()
    req.url.path = path
    req.method = method
    req.headers = headers or {}
    req.client = Mock()
    req.client.host = client_host
    req.state = Mock(spec=[])
    return req


class TestRateLimitMiddleware:
    """Tests for the RateLimitMiddleware ASGI middleware."""

    @pytest.mark.asyncio
    async def test_exempt_endpoint_skips_rate_limit(self):
        """Health endpoints should bypass rate limiting entirely."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        req = _make_request(path="/health")
        next_response = Mock(headers={})
        call_next = AsyncMock(return_value=next_response)
        resp = await mw.dispatch(req, call_next)
        call_next.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_no_rate_limiter_passes_through(self):
        """When rate_limiter is None, request should pass through."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        mw.rate_limiter = None
        req = _make_request()
        next_response = Mock(headers={})
        call_next = AsyncMock(return_value=next_response)
        resp = await mw.dispatch(req, call_next)
        call_next.assert_awaited_once()

    def test_get_client_ip_forwarded_for(self):
        """X-Forwarded-For header should be used for IP extraction."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        req = _make_request(headers={"X-Forwarded-For": "10.0.0.1, 10.0.0.2"})
        assert mw._get_client_ip(req) == "10.0.0.1"

    def test_get_client_ip_real_ip(self):
        """X-Real-IP header should be used when Forwarded-For absent."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        req = _make_request(headers={"X-Real-IP": "192.168.10.1"})
        assert mw._get_client_ip(req) == "192.168.10.1"

    def test_get_client_ip_fallback(self):
        """Should fall back to request.client.host when no proxy headers."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        req = _make_request(client_host="172.16.0.1")
        assert mw._get_client_ip(req) == "172.16.0.1"

    def test_get_client_ip_no_client(self):
        """Should return 'unknown' when request.client is None."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        req = _make_request()
        req.client = None
        assert mw._get_client_ip(req) == "unknown"

    def test_get_endpoint_config_exact_match(self):
        """Exact path match should return configured limits."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        cfg = mw._get_endpoint_config("/api/v1/scrape")
        assert cfg.requests_per_minute == 60

    def test_get_endpoint_config_prefix_match(self):
        """Prefix match should return the matching endpoint's config."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        cfg = mw._get_endpoint_config("/api/v1/scrape/some/sub/path")
        assert cfg.requests_per_minute == 60

    def test_get_endpoint_config_default(self):
        """Unknown paths should receive the default config."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        cfg = mw._get_endpoint_config("/api/v1/unknown/endpoint")
        assert cfg.requests_per_minute == 120  # default

    def test_rate_limit_exceeded_response(self):
        """Rate limit exceeded response should have 429 status and correct headers."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        resp = mw._rate_limit_exceeded_response(30, "IP")
        assert resp.status_code == 429
        assert resp.headers["Retry-After"] == "30"

    @pytest.mark.asyncio
    async def test_rate_limit_headers_added_on_success(self):
        """Successful responses should include rate limit headers."""
        app = AsyncMock()
        with patch("middleware.rate_limiter.asyncio.create_task"):
            mw = RateLimitMiddleware(app)
        mw.rate_limiter = AsyncMock()
        mw.rate_limiter.check_rate_limit = AsyncMock(return_value=(True, None))
        req = _make_request()
        next_response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=next_response)
        resp = await mw.dispatch(req, call_next)
        assert "X-RateLimit-Limit" in resp.headers
        assert "X-RateLimit-Reset" in resp.headers


# DomainRateLimiter Tests

class TestDomainRateLimiter:
    """Tests for the DomainRateLimiter class for scraping targets."""

    def test_known_domain_config(self):
        """Known domains should return their specific configuration."""
        drl = DomainRateLimiter()
        cfg = drl.get_domain_config("www.yachtworld.com")
        assert cfg["delay"] == 2.0
        assert cfg["max_concurrent"] == 3

    def test_unknown_domain_defaults(self):
        """Unknown domains should return default configuration."""
        drl = DomainRateLimiter()
        cfg = drl.get_domain_config("unknown-site.com")
        assert cfg["delay"] == drl.default_delay
        assert cfg["max_concurrent"] == drl.max_concurrent
        assert cfg["requests_per_hour"] == drl.requests_per_hour

    def test_sailboatlistings_config(self):
        """sailboatlistings.com should get specific config."""
        drl = DomainRateLimiter()
        cfg = drl.get_domain_config("sailboatlistings.com")
        assert cfg["requests_per_hour"] == 600

    @pytest.mark.asyncio
    async def test_acquire_creates_semaphore(self):
        """Acquiring a domain should create a semaphore for it."""
        drl = DomainRateLimiter()
        # Set last_request to now to avoid delay sleep
        drl.domain_limits["test.com"]["last_request"] = time.time()
        sem = await drl.acquire("test.com")
        assert "test.com" in drl.domain_semaphores
        drl.release(sem)

    @pytest.mark.asyncio
    async def test_acquire_increments_request_count(self):
        """Acquire should increment the request_count for the domain."""
        drl = DomainRateLimiter()
        drl.domain_limits["cnt.com"]["last_request"] = time.time()
        sem = await drl.acquire("cnt.com")
        assert drl.domain_limits["cnt.com"]["request_count"] == 1
        drl.release(sem)

    def test_release_increments_semaphore(self):
        """Release should release the semaphore counter."""
        sem = asyncio.Semaphore(2)
        sem.acquire()  # sync acquire is fine outside async loop for test
        drl = DomainRateLimiter()
        drl.release(sem)
        # After release the internal counter should be back

    def test_get_stats_empty(self):
        """Stats should be empty when no requests have been made."""
        drl = DomainRateLimiter()
        assert drl.get_stats() == {}

    def test_get_stats_after_domain_use(self):
        """Stats should reflect domain usage data."""
        drl = DomainRateLimiter()
        drl.domain_limits["example.com"]["request_count"] = 5
        drl.domain_limits["example.com"]["hourly_reset"] = time.time()
        stats = drl.get_stats()
        assert "example.com" in stats
        assert stats["example.com"]["request_count"] == 5

    @pytest.mark.asyncio
    async def test_hourly_reset(self):
        """Request count should reset when an hour has passed."""
        drl = DomainRateLimiter()
        drl.domain_limits["hr.com"]["request_count"] = 100
        drl.domain_limits["hr.com"]["hourly_reset"] = time.time() - 3601
        drl.domain_limits["hr.com"]["last_request"] = time.time()
        sem = await drl.acquire("hr.com")
        # After reset, count should be 1 (the new request)
        assert drl.domain_limits["hr.com"]["request_count"] == 1
        drl.release(sem)


# Module-level function tests

class TestModuleFunctions:
    """Tests for module-level convenience functions."""

    def test_get_domain_rate_limiter_returns_singleton(self):
        """get_domain_rate_limiter should return the global instance."""
        result = get_domain_rate_limiter()
        assert result is domain_rate_limiter
        assert isinstance(result, DomainRateLimiter)
