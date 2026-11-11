"""
tests for middleware/request_tracing.py

Tests cover:
- RequestTracingMiddleware dispatch, correlation ID generation, trace ID creation
- DistributedTracer child span creation, span finishing, trace retrieval
- Context variable management (correlation_id_var, request_id_var, trace_id_var)
- Module-level functions (get_current_trace_context, get_distributed_tracer)
- Duration calculation helpers
"""

import uuid
import json
import pytest
from unittest.mock import AsyncMock, Mock, patch
from datetime import datetime, timedelta, timezone

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from middleware.request_tracing import (
    RequestTracingMiddleware,
    DistributedTracer,
    correlation_id_var,
    request_id_var,
    trace_id_var,
    get_current_trace_context,
    get_distributed_tracer,
    distributed_tracer,
)


# Helpers

def _make_request(path="/api/v1/test", method="GET", headers=None, client_host="127.0.0.1"):
    """Create a mock FastAPI Request with state support."""
    req = Mock()
    req.url = Mock()
    req.url.path = path
    req.url = Mock(path=path)
    req.url.__str__ = Mock(return_value=f"http://localhost{path}")
    req.method = method
    req.headers = headers or {}
    req.query_params = {}
    req.client = Mock()
    req.client.host = client_host
    req.state = Mock(spec=[])
    return req


# RequestTracingMiddleware Tests

class TestRequestTracingMiddleware:
    """Tests for the RequestTracingMiddleware."""

    @pytest.mark.asyncio
    async def test_dispatch_sets_correlation_id_on_state(self):
        """Dispatch should set correlation_id on request state."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request()
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert hasattr(req.state, 'correlation_id')
        assert req.state.correlation_id is not None

    @pytest.mark.asyncio
    async def test_dispatch_sets_request_id_on_state(self):
        """Dispatch should set a unique request_id on request state."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request()
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert hasattr(req.state, 'request_id')

    @pytest.mark.asyncio
    async def test_dispatch_sets_trace_id_on_state(self):
        """Dispatch should set trace_id on request state."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request()
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert hasattr(req.state, 'trace_id')

    @pytest.mark.asyncio
    async def test_dispatch_adds_tracing_headers_to_response(self):
        """Response should contain X-Correlation-ID, X-Request-ID, X-Trace-ID."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request()
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert "X-Correlation-ID" in response.headers
        assert "X-Request-ID" in response.headers
        assert "X-Trace-ID" in response.headers

    @pytest.mark.asyncio
    async def test_dispatch_uses_incoming_correlation_id(self):
        """When X-Correlation-ID is in the request, it should be preserved."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        existing_id = "my-correlation-123"
        req = _make_request(headers={"X-Correlation-ID": existing_id})
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert req.state.correlation_id == existing_id

    @pytest.mark.asyncio
    async def test_dispatch_uses_request_id_header_as_correlation_fallback(self):
        """X-Request-ID header should be used as correlation ID if X-Correlation-ID absent."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request(headers={"X-Request-ID": "fallback-req-id"})
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert req.state.correlation_id == "fallback-req-id"

    @pytest.mark.asyncio
    async def test_dispatch_uses_incoming_trace_id(self):
        """When X-Trace-ID is in the request, it should be preserved."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request(headers={"X-Trace-ID": "external-trace-42"})
        response = Mock(headers={}, status_code=200)
        call_next = AsyncMock(return_value=response)
        await mw.dispatch(req, call_next)
        assert req.state.trace_id == "external-trace-42"

    @pytest.mark.asyncio
    async def test_dispatch_handles_exception_and_reraises(self):
        """When call_next raises, the span should record the error and re-raise."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        mw.redis_client = None  # no Redis
        req = _make_request()
        call_next = AsyncMock(side_effect=ValueError("boom"))
        with pytest.raises(ValueError, match="boom"):
            await mw.dispatch(req, call_next)

    def test_get_or_create_correlation_id_generates_uuid(self):
        """Without any headers, a UUID should be generated."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request(headers={})
        cid = mw._get_or_create_correlation_id(req)
        # Should be a valid UUID
        uuid.UUID(cid)

    def test_get_or_create_trace_id_format(self):
        """Generated trace IDs should follow service_name-prefix-timestamp pattern."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request(headers={})
        tid = mw._get_or_create_trace_id(req, "abcdef12-3456")
        assert tid.startswith("python-scraper-abcdef12")

    def test_create_span_structure(self):
        """Created span should contain expected keys."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request(path="/api/test", method="POST")
        span = mw._create_span(req, "corr-1", "req-1", "trace-1")
        assert span['trace_id'] == "trace-1"
        assert span['span_id'] == "req-1"
        assert span['correlation_id'] == "corr-1"
        assert span['method'] == "POST"
        assert span['path'] == "/api/test"
        assert 'start_time' in span
        assert 'tags' in span

    def test_get_client_ip_forwarded_for(self):
        """X-Forwarded-For header should be used."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request(headers={"X-Forwarded-For": "1.2.3.4, 5.6.7.8"})
        assert mw._get_client_ip(req) == "1.2.3.4"

    def test_get_client_ip_real_ip(self):
        """X-Real-IP should be used when Forwarded-For absent."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request(headers={"X-Real-IP": "10.10.10.10"})
        assert mw._get_client_ip(req) == "10.10.10.10"

    def test_get_client_ip_no_client(self):
        """Should return 'unknown' when client is None."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        req = _make_request()
        req.client = None
        assert mw._get_client_ip(req) == "unknown"

    @pytest.mark.asyncio
    async def test_store_span_no_redis_noop(self):
        """Storing span without Redis client should be a no-op."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        mw.redis_client = None
        # Should not raise
        await mw._store_span({"span_id": "test", "trace_id": "t", "correlation_id": "c", "start_time": "now"})

    @pytest.mark.asyncio
    async def test_store_span_with_redis(self):
        """Storing span with Redis should call hset and sadd."""
        app = Mock()
        with patch.object(RequestTracingMiddleware, '_ensure_redis_initialized'):
            mw = RequestTracingMiddleware(app)
        mock_redis = AsyncMock()
        mw.redis_client = mock_redis
        span = {
            "span_id": "s1", "trace_id": "t1", "correlation_id": "c1",
            "start_time": datetime.now(timezone.utc).isoformat(), "service_name": "test"
        }
        await mw._store_span(span)
        mock_redis.hset.assert_awaited()
        mock_redis.sadd.assert_awaited()
        mock_redis.expire.assert_awaited()


# DistributedTracer Tests

class TestDistributedTracer:
    """Tests for the DistributedTracer utility class."""

    @pytest.mark.asyncio
    async def test_create_child_span_no_parent(self):
        """Without parent context, create_child_span should return empty dict."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        tracer._redis_initialized = True  # skip lazy redis init
        # Clear context
        trace_id_var.set(None)
        correlation_id_var.set(None)
        result = await tracer.create_child_span("test_op")
        assert result == {}

    @pytest.mark.asyncio
    async def test_create_child_span_with_parent(self):
        """With parent context set, create_child_span should build a proper span."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        tracer._redis_initialized = True  # skip lazy redis init
        trace_id_var.set("parent-trace")
        correlation_id_var.set("parent-corr")
        request_id_var.set("parent-req")
        span = await tracer.create_child_span("child_op", {"key": "val"})
        assert span['trace_id'] == "parent-trace"
        assert span['correlation_id'] == "parent-corr"
        assert span['parent_span_id'] == "parent-req"
        assert span['operation_name'] == "child_op"
        assert span['tags'] == {"key": "val"}
        # Cleanup
        trace_id_var.set(None)
        correlation_id_var.set(None)
        request_id_var.set(None)

    @pytest.mark.asyncio
    async def test_finish_span_empty(self):
        """Finishing an empty span should be a no-op."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        await tracer.finish_span({})  # Should not raise

    @pytest.mark.asyncio
    async def test_finish_span_sets_end_time_and_duration(self):
        """Finishing a span should set end_time and duration_ms."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        span = {
            'span_id': 's1',
            'trace_id': 't1',
            'start_time': datetime.now(timezone.utc).isoformat(),
            'service_name': 'test'
        }
        await tracer.finish_span(span, status='success')
        assert 'end_time' in span
        assert span['status'] == 'success'
        assert 'duration_ms' in span

    @pytest.mark.asyncio
    async def test_finish_span_with_error(self):
        """Finishing a span with error should record the error string."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        span = {
            'span_id': 's2', 'trace_id': 't2',
            'start_time': datetime.now(timezone.utc).isoformat(), 'service_name': 'test'
        }
        await tracer.finish_span(span, status='error', error='something failed')
        assert span['error'] == 'something failed'
        assert span['status'] == 'error'

    @pytest.mark.asyncio
    async def test_get_trace_no_redis(self):
        """get_trace without Redis should return empty dict."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        result = await tracer.get_trace("some-trace-id")
        assert result == {}

    @pytest.mark.asyncio
    async def test_get_trace_with_redis(self):
        """get_trace should retrieve spans from Redis and return structured result."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        mock_redis = AsyncMock()
        tracer.redis_client = mock_redis
        mock_redis.smembers.return_value = {"span-1", "span-2"}
        span1 = json.dumps({"span_id": "span-1", "start_time": "2024-01-01T00:00:00"})
        span2 = json.dumps({"span_id": "span-2", "start_time": "2024-01-01T00:00:01"})
        mock_redis.hget.side_effect = [span1, span2]
        result = await tracer.get_trace("t1")
        assert result['trace_id'] == "t1"
        assert result['span_count'] == 2
        assert len(result['spans']) == 2

    @pytest.mark.asyncio
    async def test_get_trace_empty_spans(self):
        """get_trace with no span IDs should return empty dict."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        mock_redis = AsyncMock()
        tracer.redis_client = mock_redis
        mock_redis.smembers.return_value = set()
        result = await tracer.get_trace("empty-trace")
        assert result == {}

    @pytest.mark.asyncio
    async def test_get_trace_by_correlation_no_redis(self):
        """get_trace_by_correlation_id without Redis returns empty list."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        result = await tracer.get_trace_by_correlation_id("corr-1")
        assert result == []

    def test_calculate_total_duration_empty(self):
        """Empty spans list should return 0.0."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        assert tracer._calculate_total_duration([]) == 0.0

    def test_calculate_total_duration_with_spans(self):
        """Should calculate duration between earliest start and latest end."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        now = datetime.now(timezone.utc)
        spans = [
            {"start_time": now.isoformat(), "end_time": (now + timedelta(seconds=2)).isoformat()},
            {"start_time": (now + timedelta(seconds=1)).isoformat(), "end_time": (now + timedelta(seconds=5)).isoformat()},
        ]
        duration = tracer._calculate_total_duration(spans)
        assert 4900 < duration < 5100  # ~5000ms

    def test_calculate_total_duration_no_end_times(self):
        """Spans without end_time should return 0.0."""
        tracer = DistributedTracer.__new__(DistributedTracer)
        tracer.redis_client = None
        spans = [{"start_time": datetime.now(timezone.utc).isoformat()}]
        assert tracer._calculate_total_duration(spans) == 0.0


# Module-level functions

class TestModuleFunctions:
    """Tests for module-level utility functions."""

    def test_get_current_trace_context(self):
        """get_current_trace_context should return the current context vars."""
        correlation_id_var.set("ctx-corr")
        request_id_var.set("ctx-req")
        trace_id_var.set("ctx-trace")
        ctx = get_current_trace_context()
        assert ctx['correlation_id'] == "ctx-corr"
        assert ctx['request_id'] == "ctx-req"
        assert ctx['trace_id'] == "ctx-trace"
        # Cleanup
        correlation_id_var.set(None)
        request_id_var.set(None)
        trace_id_var.set(None)

    def test_get_current_trace_context_defaults(self):
        """Default context vars should be None."""
        correlation_id_var.set(None)
        request_id_var.set(None)
        trace_id_var.set(None)
        ctx = get_current_trace_context()
        assert ctx['correlation_id'] is None
        assert ctx['request_id'] is None

    def test_get_distributed_tracer_returns_singleton(self):
        """get_distributed_tracer should return the global instance."""
        result = get_distributed_tracer()
        assert result is distributed_tracer
