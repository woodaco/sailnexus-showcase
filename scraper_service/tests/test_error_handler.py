"""
tests for middleware/error_handler.py

Tests cover:
- ErrorHandlingMiddleware: dispatch for normal requests, HTTPException, TimeoutError, generic errors
- ErrorHandlingMiddleware: quiet paths, request ID generation, client IP extraction, error tracking
- ScraperErrorHandler: handle_scraper_error for all error types, recovery strategies, stats
"""

import asyncio
import pytest
from unittest.mock import AsyncMock, Mock, patch
from fastapi import HTTPException

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from middleware.error_handler import (
    ErrorHandlingMiddleware,
    ScraperErrorHandler,
)


# Helpers

def _make_request(path="/api/v1/test", method="GET", headers=None, client_host="127.0.0.1"):
    """Create a mock FastAPI Request."""
    req = Mock()
    req.url = Mock()
    req.url.path = path
    req.method = method
    req.headers = headers or {}
    req.query_params = {}
    req.client = Mock()
    req.client.host = client_host
    req.state = Mock(spec=[])
    return req


# ErrorHandlingMiddleware Tests

class TestErrorHandlingMiddleware:
    """Tests for the ErrorHandlingMiddleware."""

    @pytest.mark.asyncio
    async def test_successful_request_passes_through(self):
        """Successful requests should pass through and return the upstream response."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request()
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        resp = await mw.dispatch(req, call_next)
        assert resp is response

    @pytest.mark.asyncio
    async def test_request_id_set_on_state(self):
        """Request ID should be set on request.state."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request()
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert hasattr(req.state, 'request_id')

    @pytest.mark.asyncio
    async def test_http_exception_returns_json(self):
        """HTTPException should be caught and returned as JSON."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request()
        call_next = AsyncMock(side_effect=HTTPException(status_code=404, detail="Not found"))
        resp = await mw.dispatch(req, call_next)
        assert resp.status_code == 404
        # Verify it's a JSONResponse
        assert hasattr(resp, 'body')

    @pytest.mark.asyncio
    async def test_timeout_error_returns_504(self):
        """asyncio.TimeoutError should return 504."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request()
        call_next = AsyncMock(side_effect=asyncio.TimeoutError())
        with patch("middleware.error_handler.log_error_with_context"):
            resp = await mw.dispatch(req, call_next)
        assert resp.status_code == 504

    @pytest.mark.asyncio
    async def test_generic_exception_returns_500(self):
        """Unexpected exceptions should return 500."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request()
        call_next = AsyncMock(side_effect=ValueError("something broke"))
        with patch("middleware.error_handler.log_error_with_context"):
            resp = await mw.dispatch(req, call_next)
        assert resp.status_code == 500

    @pytest.mark.asyncio
    async def test_quiet_path_no_logging(self):
        """Health endpoints should not produce info logs."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request(path="/health")
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        with patch.object(mw.logger, 'info') as mock_info:
            await mw.dispatch(req, call_next)
            # info should NOT be called for quiet paths
            mock_info.assert_not_called()

    @pytest.mark.asyncio
    async def test_non_quiet_path_logs_request(self):
        """Non-quiet paths should have info logging."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request(path="/api/v1/scrape")
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        with patch.object(mw.logger, 'debug') as mock_debug:
            await mw.dispatch(req, call_next)
            assert mock_debug.call_count >= 2  # incoming + completed

    def test_generate_request_id_format(self):
        """Request ID should be an 8-character string."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        rid = mw._generate_request_id()
        assert isinstance(rid, str)
        assert len(rid) == 8

    def test_get_client_ip_forwarded_for(self):
        """X-Forwarded-For should be used for IP."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request(headers={"X-Forwarded-For": "10.0.0.1, 10.0.0.2"})
        assert mw._get_client_ip(req) == "10.0.0.1"

    def test_get_client_ip_real_ip(self):
        """X-Real-IP should be used when Forwarded-For absent."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request(headers={"X-Real-IP": "192.168.10.1"})
        assert mw._get_client_ip(req) == "192.168.10.1"

    def test_get_client_ip_fallback(self):
        """Should fall back to client.host."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request(client_host="172.16.0.1")
        assert mw._get_client_ip(req) == "172.16.0.1"

    def test_get_client_ip_no_client(self):
        """Should return 'unknown' when client is None."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        req = _make_request()
        req.client = None
        assert mw._get_client_ip(req) == "unknown"

    def test_track_error_increments_count(self):
        """Tracking an error should increment the error count."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        mw._track_error("ValueError", "/api/test")
        assert mw.error_counts["ValueError"] == 1
        mw._track_error("ValueError", "/api/test")
        assert mw.error_counts["ValueError"] == 2

    def test_track_error_increments_pattern(self):
        """Tracking should increment the pattern counter."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        mw._track_error("TimeoutError", "/api/scrape")
        assert mw.error_patterns["TimeoutError:/api/scrape"] == 1

    def test_track_error_logs_frequent_pattern(self):
        """Frequent error patterns should trigger a warning log."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        with patch.object(mw.logger, 'warning') as mock_warn:
            for _ in range(6):
                mw._track_error("TestError", "/api/test")
            mock_warn.assert_called()

    def test_get_error_stats(self):
        """get_error_stats should return counts, patterns, and total."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        mw._track_error("A", "/x")
        mw._track_error("B", "/y")
        mw._track_error("B", "/y")
        stats = mw.get_error_stats()
        assert stats["total_errors"] == 3
        assert stats["error_counts"]["A"] == 1
        assert stats["error_counts"]["B"] == 2
        assert "A:/x" in stats["error_patterns"]

    def test_get_error_stats_empty(self):
        """Error stats should be empty when no errors tracked."""
        app = Mock()
        mw = ErrorHandlingMiddleware(app)
        stats = mw.get_error_stats()
        assert stats["total_errors"] == 0

    @pytest.mark.asyncio
    async def test_quiet_paths_include_all_expected(self):
        """All quiet paths should be in the QUIET_PATHS set."""
        expected = {
            '/health', '/api/v1/health', '/health/basic', '/api/v1/llm/health',
            '/metrics', '/ready', '/live',
            '/api/v1/fixtures/status', '/api/v1/fixtures/extraction-progress',
            '/api/v1/fixtures/run-history', '/api/v1/semantic/health',
        }
        assert ErrorHandlingMiddleware.QUIET_PATHS == expected


# ScraperErrorHandler Tests

class TestScraperErrorHandler:
    """Tests for the ScraperErrorHandler."""

    @pytest.mark.asyncio
    async def test_handle_connection_error(self):
        """ConnectionError should return retry strategy."""
        handler = ScraperErrorHandler()
        # Use the built-in ConnectionError (type().__name__ == "ConnectionError")
        error = ConnectionError("connection refused")
        ctx = {"scraper_id": "s1", "url": "http://example.com"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result is not None
        assert result["action"] == "retry"

    @pytest.mark.asyncio
    async def test_handle_timeout_error(self):
        """TimeoutError should return retry with increased timeout."""
        handler = ScraperErrorHandler()

        class TimeoutError(Exception):
            pass

        error = TimeoutError("timed out")
        ctx = {"scraper_id": "s2"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result is not None
        assert result["action"] == "retry"
        assert result["strategy"] == "increase_timeout"

    @pytest.mark.asyncio
    async def test_handle_validation_error(self):
        """ValidationError should return skip action."""
        handler = ScraperErrorHandler()

        class ValidationError(Exception):
            pass

        error = ValidationError("bad data")
        ctx = {"scraper_id": "s3"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result["action"] == "skip"

    @pytest.mark.asyncio
    async def test_handle_auth_error(self):
        """AuthenticationError should return refresh_auth action."""
        handler = ScraperErrorHandler()

        class AuthenticationError(Exception):
            pass

        error = AuthenticationError("unauthorized")
        ctx = {"scraper_id": "s4"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result["action"] == "refresh_auth"

    @pytest.mark.asyncio
    async def test_handle_rate_limit_error(self):
        """RateLimitError should return backoff action."""
        handler = ScraperErrorHandler()

        class RateLimitError(Exception):
            pass

        error = RateLimitError("429")
        ctx = {"scraper_id": "s5"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result["action"] == "backoff"
        assert result["max_delay"] == 300

    @pytest.mark.asyncio
    async def test_handle_blocked_error(self):
        """BlockedError should return switch_proxy action."""
        handler = ScraperErrorHandler()

        class BlockedError(Exception):
            pass

        error = BlockedError("banned")
        ctx = {"scraper_id": "s6"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result["action"] == "switch_proxy"
        assert result["anti_bot_strategy"] == "force_flaresolverr"

    @pytest.mark.asyncio
    async def test_handle_parsing_error(self):
        """ParsingError should return fallback_parser action."""
        handler = ScraperErrorHandler()

        class ParsingError(Exception):
            pass

        error = ParsingError("bad html")
        ctx = {"scraper_id": "s7"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result["action"] == "fallback_parser"
        assert result["parser"] == "llm"

    @pytest.mark.asyncio
    async def test_handle_unknown_error_returns_none(self):
        """Unknown error types should return None (no recovery strategy)."""
        handler = ScraperErrorHandler()
        error = RuntimeError("unknown issue")
        ctx = {"scraper_id": "s8"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        assert result is None

    @pytest.mark.asyncio
    async def test_scraper_errors_tracked(self):
        """Errors should be tracked per scraper and error type."""
        handler = ScraperErrorHandler()
        error = ConnectionError("test")
        ctx = {"scraper_id": "tracker"}
        with patch("middleware.error_handler.log_error_with_context"):
            await handler.handle_scraper_error(error, ctx)
            await handler.handle_scraper_error(error, ctx)
        assert handler.scraper_errors["tracker"]["ConnectionError"] == 2

    @pytest.mark.asyncio
    async def test_no_scraper_id_still_works(self):
        """Errors without scraper_id should still be handled."""
        handler = ScraperErrorHandler()
        error = RuntimeError("test")
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, {})
        # No crash, returns None for unknown
        assert result is None

    def test_get_scraper_error_stats_empty(self):
        """Stats should show zeros when no errors recorded."""
        handler = ScraperErrorHandler()
        stats = handler.get_scraper_error_stats()
        assert stats["total_scrapers_with_errors"] == 0
        assert stats["most_common_errors"] == {}

    def test_get_scraper_error_stats_populated(self):
        """Stats should aggregate errors correctly."""
        handler = ScraperErrorHandler()
        handler.scraper_errors = {
            "s1": {"ConnectionError": 3, "TimeoutError": 1},
            "s2": {"ConnectionError": 2}
        }
        stats = handler.get_scraper_error_stats()
        assert stats["total_scrapers_with_errors"] == 2
        assert stats["most_common_errors"]["ConnectionError"] == 5
        assert stats["most_common_errors"]["TimeoutError"] == 1

    def test_get_most_common_errors_sorted(self):
        """Most common errors should be sorted by count descending."""
        handler = ScraperErrorHandler()
        handler.scraper_errors = {
            "s1": {"A": 1, "B": 5, "C": 3}
        }
        common = handler._get_most_common_errors()
        keys = list(common.keys())
        assert keys[0] == "B"
        assert keys[1] == "C"
        assert keys[2] == "A"

    @pytest.mark.asyncio
    async def test_recovery_strategy_failure_handled(self):
        """When recovery strategy itself fails, error should be logged, not crash."""
        handler = ScraperErrorHandler()
        # Override a strategy to fail
        async def failing_strategy(error, context):
            raise RuntimeError("recovery exploded")
        handler.recovery_strategies["ConnectionError"] = failing_strategy
        error = ConnectionError("test")
        ctx = {"scraper_id": "sfail"}
        with patch("middleware.error_handler.log_error_with_context"):
            result = await handler.handle_scraper_error(error, ctx)
        # Should not raise, returns None after failed recovery
        assert result is None
