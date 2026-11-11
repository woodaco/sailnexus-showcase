"""
Request Tracing Middleware for Distributed Tracing

Implements correlation IDs, request tracking, and distributed tracing
for monitoring request flows across services.
"""

import time
import uuid
import json
import logging
from typing import Dict, Optional, Any
from datetime import datetime, timezone
from contextvars import ContextVar

from fastapi import Request
from starlette.middleware.base import BaseHTTPMiddleware
from starlette.types import ASGIApp

try:
    import redis.asyncio as redis
    REDIS_AVAILABLE = True
except ImportError:
    REDIS_AVAILABLE = False

from config import config
from utils.resilience import RequestContext as ResilienceRequestContext

logger = logging.getLogger(__name__)

# Trace data retention in Redis (24h).
TRACE_TTL_SECONDS: int = 86400
# Service identity broadcast in spans.
SERVICE_NAME: str = "python-scraper"
SERVICE_VERSION: str = "2.0.0"
# Milliseconds per second (for duration math from time.time()).
MS_PER_SECOND: int = 1000
# Header names — declared once to avoid string-literal drift.
HEADER_CORRELATION_ID: str = "X-Correlation-ID"
HEADER_REQUEST_ID: str = "X-Request-ID"
HEADER_TRACE_ID: str = "X-Trace-ID"

# Number of correlation-id characters embedded in a generated trace id.
# Keeps the trace id short while still being human-distinguishable.
TRACE_ID_CORRELATION_PREFIX_LEN: int = 8

# Context variables for tracing
correlation_id_var: ContextVar[Optional[str]] = ContextVar('correlation_id', default=None)
request_id_var: ContextVar[Optional[str]] = ContextVar('request_id', default=None)
trace_id_var: ContextVar[Optional[str]] = ContextVar('trace_id', default=None)


class RequestTracingMiddleware(BaseHTTPMiddleware):
    """Middleware for request tracing and correlation"""
    
    def __init__(self, app: ASGIApp):
        super().__init__(app)
        self.redis_client = None
        self.service_name = SERVICE_NAME
        self.version = SERVICE_VERSION
        
        # Redis initialization deferred to first request (no event loop in __init__)
        self._redis_initialized = False

    async def _ensure_redis_initialized(self):
        """Lazily initialize Redis on first async call"""
        if self._redis_initialized:
            return
        self._redis_initialized = True
        if REDIS_AVAILABLE:
            try:
                redis_url = config.get('REDIS_URL')
                if redis_url:
                    await self._setup_redis(redis_url)
            except Exception as e:
                logger.error(f"Failed to setup Redis for tracing: {e}")
    
    async def _setup_redis(self, redis_url: str):
        """Setup Redis connection asynchronously"""
        try:
            from config.redis_client import create_async_redis
            self.redis_client = create_async_redis(redis_url, decode_responses=True)
            await self.redis_client.ping()
            logger.info("✅ Request tracing initialized with Redis backend")
        except Exception as e:
            logger.error(f"Redis tracing setup failed: {e}")
    
    async def dispatch(self, request: Request, call_next):
        """Add tracing context to requests"""
        # Lazily initialize Redis on first request
        await self._ensure_redis_initialized()

        # Generate or extract trace identifiers
        correlation_id = self._get_or_create_correlation_id(request)
        request_id = str(uuid.uuid4())
        trace_id = self._get_or_create_trace_id(request, correlation_id)

        # Set context variables (ContextVars for async request context)
        correlation_id_var.set(correlation_id)
        request_id_var.set(request_id)
        trace_id_var.set(trace_id)

        # ALSO set the ResilienceRequestContext for inter-service resilience patterns
        # This allows circuit breakers, retries, and other resilience patterns to log with correlation IDs
        ResilienceRequestContext.set_correlation_id(correlation_id)

        # Add to request state
        request.state.correlation_id = correlation_id
        request.state.request_id = request_id
        request.state.trace_id = trace_id

        # Create span for this request
        span = self._create_span(request, correlation_id, request_id, trace_id)
        
        # Process request
        start_time = time.time()

        try:
            response = await call_next(request)

            # Record successful completion
            span['status'] = 'success'
            span['status_code'] = response.status_code
            span['duration_ms'] = (time.time() - start_time) * MS_PER_SECOND

            # Add tracing headers to response
            response.headers[HEADER_CORRELATION_ID] = correlation_id
            response.headers[HEADER_REQUEST_ID] = request_id
            response.headers[HEADER_TRACE_ID] = trace_id

            # Store span data
            await self._store_span(span)

            return response

        except Exception as e:
            # Record error
            span['status'] = 'error'
            span['error'] = str(e)
            span['duration_ms'] = (time.time() - start_time) * MS_PER_SECOND

            # Store span data
            await self._store_span(span)

            raise

        finally:
            # Clear the ResilienceRequestContext at the end of the request
            ResilienceRequestContext.clear()
    
    def _get_or_create_correlation_id(self, request: Request) -> str:
        """Get or create correlation ID"""
        # Check headers for existing correlation ID
        correlation_id = request.headers.get(HEADER_CORRELATION_ID)
        if not correlation_id:
            correlation_id = request.headers.get(HEADER_REQUEST_ID)
        if not correlation_id:
            correlation_id = str(uuid.uuid4())

        return correlation_id

    def _get_or_create_trace_id(self, request: Request, correlation_id: str) -> str:
        """Get or create trace ID"""
        # Check for existing trace ID
        trace_id = request.headers.get(HEADER_TRACE_ID)
        if not trace_id:
            trace_id = (
                f"{self.service_name}-"
                f"{correlation_id[:TRACE_ID_CORRELATION_PREFIX_LEN]}-"
                f"{int(time.time())}"
            )
        
        return trace_id
    
    def _create_span(self, request: Request, correlation_id: str, request_id: str, trace_id: str) -> Dict[str, Any]:
        """Create a span for the request"""
        return {
            'trace_id': trace_id,
            'span_id': request_id,
            'correlation_id': correlation_id,
            'service_name': self.service_name,
            'service_version': self.version,
            'operation_name': f"{request.method} {request.url.path}",
            'start_time': datetime.now(timezone.utc).isoformat(),
            'method': request.method,
            'url': str(request.url),
            'path': request.url.path,
            'query_params': dict(request.query_params),
            'headers': dict(request.headers),
            'user_agent': request.headers.get('user-agent'),
            'client_ip': self._get_client_ip(request),
            'tags': {
                'http.method': request.method,
                'http.url': str(request.url),
                'service.name': self.service_name,
                'service.version': self.version
            }
        }
    
    def _get_client_ip(self, request: Request) -> str:
        """Get client IP address"""
        forwarded_for = request.headers.get("X-Forwarded-For")
        if forwarded_for:
            return forwarded_for.split(",")[0].strip()
        
        real_ip = request.headers.get("X-Real-IP")
        if real_ip:
            return real_ip
        
        return request.client.host if request.client else "unknown"
    
    async def _store_span(self, span: Dict[str, Any]):
        """Store span data in Redis"""
        if not self.redis_client:
            return
        
        try:
            # Store individual span
            span_key = f"trace:span:{span['span_id']}"
            await self.redis_client.hset(span_key, mapping={
                'data': json.dumps(span),
                'timestamp': span['start_time'],
                'trace_id': span['trace_id'],
                'service': self.service_name
            })
            
            # Set expiration (24 hours)
            await self.redis_client.expire(span_key, TRACE_TTL_SECONDS)
            
            # Add to trace index
            trace_key = f"trace:spans:{span['trace_id']}"
            await self.redis_client.sadd(trace_key, span['span_id'])
            await self.redis_client.expire(trace_key, TRACE_TTL_SECONDS)
            
            # Add to correlation index
            correlation_key = f"trace:correlation:{span['correlation_id']}"
            await self.redis_client.sadd(correlation_key, span['span_id'])
            await self.redis_client.expire(correlation_key, TRACE_TTL_SECONDS)
            
        except Exception as e:
            logger.error(f"Failed to store span: {e}")


class DistributedTracer:
    """Distributed tracing utilities"""

    def __init__(self) -> None:
        self.redis_client = None
        self._redis_initialized = False

    async def _ensure_redis_initialized(self) -> None:
        """Lazily initialize Redis on first async call"""
        if self._redis_initialized:
            return
        self._redis_initialized = True
        if REDIS_AVAILABLE:
            try:
                redis_url = config.get('REDIS_URL')
                if redis_url:
                    await self._setup_redis(redis_url)
            except Exception as e:
                logger.error(f"Failed to setup Redis for tracer: {e}")

    async def _setup_redis(self, redis_url: str) -> None:
        """Setup Redis connection asynchronously"""
        try:
            from config.redis_client import create_async_redis
            self.redis_client = create_async_redis(redis_url, decode_responses=True)
            await self.redis_client.ping()
        except Exception as e:
            logger.error(f"Redis tracer setup failed: {e}")
    
    async def create_child_span(self, operation_name: str, tags: Optional[Dict[str, Any]] = None) -> Dict[str, Any]:
        """Create a child span for the current trace"""
        await self._ensure_redis_initialized()
        parent_trace_id = trace_id_var.get()
        parent_correlation_id = correlation_id_var.get()
        
        if not parent_trace_id or not parent_correlation_id:
            logger.warning("No parent trace context found")
            return {}
        
        child_span = {
            'trace_id': parent_trace_id,
            'span_id': str(uuid.uuid4()),
            'parent_span_id': request_id_var.get(),
            'correlation_id': parent_correlation_id,
            'service_name': SERVICE_NAME,
            'operation_name': operation_name,
            'start_time': datetime.now(timezone.utc).isoformat(),
            'tags': tags or {}
        }
        
        return child_span
    
    async def finish_span(self, span: Dict[str, Any], status: str = 'success', error: Optional[str] = None):
        """Finish and store a span"""
        if not span:
            return
        
        span['end_time'] = datetime.now(timezone.utc).isoformat()
        span['status'] = status
        if error:
            span['error'] = error
        
        # Calculate duration
        start_time = datetime.fromisoformat(span['start_time'])
        end_time = datetime.fromisoformat(span['end_time'])
        span['duration_ms'] = (end_time - start_time).total_seconds() * MS_PER_SECOND

        await self._store_span(span)
    
    async def _store_span(self, span: Dict[str, Any]):
        """Store span data"""
        if not self.redis_client:
            return
        
        try:
            span_key = f"trace:span:{span['span_id']}"
            await self.redis_client.hset(span_key, mapping={
                'data': json.dumps(span),
                'timestamp': span['start_time'],
                'trace_id': span['trace_id'],
                'service': span['service_name']
            })
            await self.redis_client.expire(span_key, TRACE_TTL_SECONDS)
            
        except Exception as e:
            logger.error(f"Failed to store child span: {e}")
    
    async def get_trace(self, trace_id: str) -> Dict[str, Any]:
        """Get complete trace by trace ID"""
        if not self.redis_client:
            return {}
        
        try:
            # Get all span IDs for this trace
            trace_key = f"trace:spans:{trace_id}"
            span_ids = await self.redis_client.smembers(trace_key)
            
            if not span_ids:
                return {}
            
            # Get all spans
            spans = []
            for span_id in span_ids:
                span_key = f"trace:span:{span_id}"
                span_data = await self.redis_client.hget(span_key, 'data')
                if span_data:
                    spans.append(json.loads(span_data))
            
            # Sort spans by start time
            spans.sort(key=lambda x: x.get('start_time', ''))
            
            return {
                'trace_id': trace_id,
                'spans': spans,
                'span_count': len(spans),
                'total_duration_ms': self._calculate_total_duration(spans)
            }
            
        except Exception as e:
            logger.error(f"Failed to get trace {trace_id}: {e}")
            return {}
    
    def _calculate_total_duration(self, spans: list) -> float:
        """Calculate total duration of a trace"""
        if not spans:
            return 0.0
        
        try:
            start_times = [datetime.fromisoformat(span.get('start_time', '')) for span in spans if span.get('start_time')]
            end_times = [datetime.fromisoformat(span.get('end_time', '')) for span in spans if span.get('end_time')]
            
            if start_times and end_times:
                earliest = min(start_times)
                latest = max(end_times)
                return (latest - earliest).total_seconds() * MS_PER_SECOND
            
        except (ValueError, KeyError, TypeError) as e:
            logger.debug(f"Failed to calculate trace duration: {e}")

        return 0.0
    
    async def get_trace_by_correlation_id(self, correlation_id: str) -> list:
        """Get all traces by correlation ID"""
        if not self.redis_client:
            return []
        
        try:
            correlation_key = f"trace:correlation:{correlation_id}"
            span_ids = await self.redis_client.smembers(correlation_key)
            
            traces: Dict[str, list] = {}
            for span_id in span_ids:
                span_key = f"trace:span:{span_id}"
                span_data = await self.redis_client.hget(span_key, 'data')
                if span_data:
                    span = json.loads(span_data)
                    trace_id = span.get('trace_id')
                    if trace_id not in traces:
                        traces[trace_id] = []
                    traces[trace_id].append(span)
            
            return [{'trace_id': trace_id, 'spans': spans} for trace_id, spans in traces.items()]
            
        except Exception as e:
            logger.error(f"Failed to get traces for correlation {correlation_id}: {e}")
            return []


# Global tracer instance
distributed_tracer = DistributedTracer()


def get_current_trace_context() -> Dict[str, str]:
    """Get current trace context"""
    return {
        'correlation_id': correlation_id_var.get(),
        'request_id': request_id_var.get(),
        'trace_id': trace_id_var.get()
    }


def get_distributed_tracer() -> DistributedTracer:
    """Get the global distributed tracer"""
    return distributed_tracer


async def trace_operation(operation_name: str, tags: Optional[Dict[str, Any]] = None):
    """Decorator for tracing operations"""
    def decorator(func):
        async def wrapper(*args, **kwargs):
            tracer = get_distributed_tracer()
            span = await tracer.create_child_span(operation_name, tags)
            
            try:
                result = await func(*args, **kwargs)
                await tracer.finish_span(span, 'success')
                return result
            except Exception as e:
                await tracer.finish_span(span, 'error', str(e))
                raise
        
        return wrapper
    return decorator