"""
Rate Limiting Middleware for Production Traffic Control

Implements per-endpoint, per-IP, and global rate limiting with
Redis backend for distributed rate limiting across multiple instances.
"""

import asyncio
import time
import logging
from typing import Dict, Optional, Tuple
from collections import defaultdict
from dataclasses import dataclass

from fastapi import Request
from fastapi.responses import JSONResponse
from starlette.middleware.base import BaseHTTPMiddleware
from starlette.types import ASGIApp

try:
    import redis.asyncio as redis
    REDIS_AVAILABLE = True
except ImportError:
    REDIS_AVAILABLE = False

from config import config

logger = logging.getLogger(__name__)

# Time window constants (seconds)
SECONDS_PER_MINUTE = 60
SECONDS_PER_HOUR = 3600

# Rate limit response headers
HEADER_RATELIMIT_LIMIT = "X-RateLimit-Limit"
HEADER_RATELIMIT_REMAINING = "X-RateLimit-Remaining"
HEADER_RATELIMIT_RESET = "X-RateLimit-Reset"

# HTTP 429 Too Many Requests — returned when rate limit exceeded.
HTTP_TOO_MANY_REQUESTS = 429

# API key prefix length used as the rate-limit bucket key. Keeps full
# secret out of in-memory key strings while still distinguishing callers.
API_KEY_BUCKET_PREFIX_LEN = 8


@dataclass
class RateLimitConfig:
    """Rate limit configuration for an endpoint"""
    requests_per_minute: int
    requests_per_hour: Optional[int] = None
    burst_size: Optional[int] = None  # Allow burst traffic

    def __post_init__(self) -> None:
        if self.requests_per_hour is None:
            self.requests_per_hour = self.requests_per_minute * SECONDS_PER_MINUTE
        if self.burst_size is None:
            self.burst_size = self.requests_per_minute * 2


class RateLimiter:
    """Token bucket rate limiter with Redis backend"""

    # Default burst size for new buckets - start with tokens available
    DEFAULT_BURST_SIZE = 200
    # Maximum number of local buckets before eviction
    MAX_LOCAL_BUCKETS = 10000

    def __init__(self, redis_client: Optional[object] = None) -> None:
        self.redis_client = redis_client
        # Initialize buckets with burst_size tokens so first requests aren't immediately blocked
        self.local_buckets = defaultdict(lambda: {"tokens": self.DEFAULT_BURST_SIZE, "last_refill": time.time()})
        
    async def check_rate_limit(
        self, 
        key: str, 
        config: RateLimitConfig,
        cost: int = 1
    ) -> Tuple[bool, Optional[int]]:
        """
        Check if request is allowed under rate limit
 
        Returns:
        (allowed, retry_after_seconds)
        """
        if self.redis_client:
            return await self._check_redis_rate_limit(key, config, cost)
        else:
            return self._check_local_rate_limit(key, config, cost)
    
    async def _check_redis_rate_limit(
        self, 
        key: str, 
        config: RateLimitConfig,
        cost: int
    ) -> Tuple[bool, Optional[int]]:
        """Check rate limit using Redis for distributed limiting"""
        try:
            # Use Redis token bucket algorithm
            pipe = self.redis_client.pipeline()
            now = time.time()
            
            # Keys for different time windows
            minute_key = f"rate_limit:minute:{key}:{int(now // SECONDS_PER_MINUTE)}"
            hour_key = f"rate_limit:hour:{key}:{int(now // SECONDS_PER_HOUR)}"

            # Check minute limit
            pipe.incr(minute_key)
            pipe.expire(minute_key, SECONDS_PER_MINUTE)

            # Check hour limit
            pipe.incr(hour_key)
            pipe.expire(hour_key, SECONDS_PER_HOUR)
            
            results = await pipe.execute()
            
            minute_count = results[0]
            hour_count = results[2]
            
            # Check limits
            if minute_count > config.requests_per_minute:
                retry_after = SECONDS_PER_MINUTE - (int(now) % SECONDS_PER_MINUTE)
                # Decrement the counter since we're rejecting
                await self.redis_client.decr(minute_key)
                await self.redis_client.decr(hour_key)
                return False, retry_after

            if hour_count > config.requests_per_hour:
                retry_after = SECONDS_PER_HOUR - (int(now) % SECONDS_PER_HOUR)
                # Decrement the counter since we're rejecting
                await self.redis_client.decr(minute_key)
                await self.redis_client.decr(hour_key)
                return False, retry_after
            
            return True, None
            
        except Exception as e:
            logger.error(f"Redis rate limit error: {e}, falling back to local")
            return self._check_local_rate_limit(key, config, cost)
    
    def _check_local_rate_limit(
        self,
        key: str,
        config: RateLimitConfig,
        cost: int
    ) -> Tuple[bool, Optional[int]]:
        """Check rate limit using local token bucket"""
        # Evict stale entries if the dict grows too large
        if len(self.local_buckets) > self.MAX_LOCAL_BUCKETS:
            now = time.time()
            stale_keys = [k for k, v in self.local_buckets.items() if now - v["last_refill"] > SECONDS_PER_HOUR]
            for k in stale_keys:
                del self.local_buckets[k]

        bucket = self.local_buckets[key]
        now = time.time()
        
        # Refill tokens based on time passed
        time_passed = now - bucket["last_refill"]
        tokens_to_add = time_passed * (config.requests_per_minute / float(SECONDS_PER_MINUTE))
        
        bucket["tokens"] = min(
            config.burst_size,
            bucket["tokens"] + tokens_to_add
        )
        bucket["last_refill"] = now
        
        # Check if we have enough tokens
        if bucket["tokens"] >= cost:
            bucket["tokens"] -= cost
            return True, None
        else:
            # Calculate retry after
            tokens_needed = cost - bucket["tokens"]
            seconds_until_refill = (tokens_needed / config.requests_per_minute) * SECONDS_PER_MINUTE
            return False, int(seconds_until_refill) + 1


class RateLimitMiddleware(BaseHTTPMiddleware):
    """Rate limiting middleware for API endpoints"""
    
    def __init__(self, app: ASGIApp):
        super().__init__(app)
        self.redis_client = None
        self.rate_limiter = None
        
        # Configure rate limits per endpoint pattern
        # Higher limits for internal service-to-service calls (backend -> Python service)
        self.endpoint_limits = {
            "/api/v1/scrape": RateLimitConfig(
                requests_per_minute=60,   # Increased from 30 - scraper operations
                requests_per_hour=1000,   # Increased from 500
                burst_size=100            # Increased from 50
            ),
            "/api/v1/batch": RateLimitConfig(
                requests_per_minute=30,   # Increased from 10
                requests_per_hour=300,    # Increased from 100
                burst_size=50             # Increased from 15
            ),
            "/api/v1/semantic": RateLimitConfig(
                requests_per_minute=120,  # Increased from 60
                requests_per_hour=2000,   # Increased from 1000
                burst_size=200            # Increased from 100
            ),
            "/api/v1/llm": RateLimitConfig(
                requests_per_minute=200,  # Increased from 120 - internal service calls need higher limits
                requests_per_hour=5000,   # Increased from 3000
                burst_size=300            # Increased from 200
            ),
            "/api/v1/sessions": RateLimitConfig(
                requests_per_minute=120,  # Session management - called frequently by backend
                requests_per_hour=2000,
                burst_size=200
            ),
            "default": RateLimitConfig(
                requests_per_minute=120,  # Increased from 60 - general API calls
                requests_per_hour=2000,   # Increased from 1000
                burst_size=200            # Increased from 100
            )
        }

        # Endpoints exempt from rate limiting
        self.exempt_endpoints = {
            "/health",
            "/api/v1/health",
            "/docs",
            "/redoc",
            "/openapi.json"
        }
        
        # Per-IP rate limiting - high limits for internal service calls
        self.ip_limit = RateLimitConfig(
            requests_per_minute=300,  # Increased from 100 - service discovery and internal calls need headroom
            requests_per_hour=5000,   # Increased from 2000
            burst_size=400            # Increased from 150
        )
        
        # Redis initialization deferred to first request (no event loop in __init__)
        self._redis_initialized = False
        self._redis_init_lock = asyncio.Lock()

    async def _ensure_redis_initialized(self) -> None:
        """Lazily initialize Redis on first async call (thread-safe)"""
        if self._redis_initialized:
            return
        async with self._redis_init_lock:
            # Double-check after acquiring lock
            if self._redis_initialized:
                return
            await self._initialize_redis()
            self._redis_initialized = True

    async def _initialize_redis(self) -> None:
        """Initialize Redis connection for distributed rate limiting"""
        if REDIS_AVAILABLE:
            try:
                redis_url = config.get('REDIS_URL')
                if redis_url:
                    from config.redis_client import create_async_redis
                    self.redis_client = create_async_redis(redis_url, decode_responses=True)
                    await self.redis_client.ping()
                    self.rate_limiter = RateLimiter(self.redis_client)
                    logger.info("✅ Rate limiting initialized with Redis backend")
                else:
                    self.rate_limiter = RateLimiter()
                    logger.info("Rate limiting initialized with local backend (Redis URL not configured)")
            except Exception as e:
                logger.error(f"Failed to initialize Redis for rate limiting: {e}")
                self.rate_limiter = RateLimiter()
                logger.info("Rate limiting initialized with local backend (Redis connection failed)")
        else:
            self.rate_limiter = RateLimiter()
            logger.info("Rate limiting initialized with local backend (Redis not available)")
    
    async def dispatch(self, request: Request, call_next):
        """Apply rate limiting to requests"""
        # Skip rate limiting for exempt endpoints
        if request.url.path in self.exempt_endpoints:
            return await call_next(request)

        # Lazily initialize Redis on first request
        await self._ensure_redis_initialized()

        # Skip if rate limiter not initialized
        if not self.rate_limiter:
            return await call_next(request)

        # Get client IP
        client_ip = self._get_client_ip(request)
        
        # Get endpoint config
        endpoint_config = self._get_endpoint_config(request.url.path)
        
        # Check per-IP rate limit
        ip_key = f"ip:{client_ip}"
        ip_allowed, ip_retry_after = await self.rate_limiter.check_rate_limit(
            ip_key, 
            self.ip_limit
        )
        
        if not ip_allowed:
            return self._rate_limit_exceeded_response(ip_retry_after, "IP")
        
        # Check per-endpoint rate limit
        endpoint_key = f"endpoint:{request.url.path}:{client_ip}"
        endpoint_allowed, endpoint_retry_after = await self.rate_limiter.check_rate_limit(
            endpoint_key,
            endpoint_config
        )
        
        if not endpoint_allowed:
            return self._rate_limit_exceeded_response(endpoint_retry_after, "endpoint")
        
        # Check API key rate limit if authenticated
        if hasattr(request.state, "api_key") and request.state.api_key:
            api_key = request.state.api_key[:API_KEY_BUCKET_PREFIX_LEN]
            api_key_key = f"api_key:{api_key}"
            
            # Higher limits for authenticated requests
            api_config = RateLimitConfig(
                requests_per_minute=200,
                requests_per_hour=5000,
                burst_size=300
            )
            
            api_allowed, api_retry_after = await self.rate_limiter.check_rate_limit(
                api_key_key,
                api_config
            )
            
            if not api_allowed:
                return self._rate_limit_exceeded_response(api_retry_after, "API key")
        
        # Process request
        response = await call_next(request)

        # Calculate remaining requests for rate limit headers
        remaining = await self._get_remaining_requests(endpoint_key, endpoint_config)

        # Add rate limit headers
        response.headers[HEADER_RATELIMIT_LIMIT] = str(endpoint_config.requests_per_minute)
        response.headers[HEADER_RATELIMIT_REMAINING] = str(remaining)
        response.headers[HEADER_RATELIMIT_RESET] = str(int(time.time()) + SECONDS_PER_MINUTE)
        
        return response
    
    async def _get_remaining_requests(self, key: str, config: RateLimitConfig) -> int:
        """Calculate remaining requests in the current rate limit window"""
        try:
            if self.rate_limiter and self.rate_limiter.redis_client:
                # Redis-based: check current minute counter
                now = time.time()
                minute_key = f"rate_limit:minute:{key}:{int(now // SECONDS_PER_MINUTE)}"
                current_count = await self.rate_limiter.redis_client.get(minute_key)
                current_count = int(current_count) if current_count else 0
                return max(0, config.requests_per_minute - current_count)
            elif self.rate_limiter:
                # Local token bucket: remaining tokens
                bucket = self.rate_limiter.local_buckets.get(key)
                if bucket:
                    return max(0, int(bucket["tokens"]))
                return config.burst_size
        except Exception as exc:
            logger.debug("rate-limiter: could not read remaining quota: %s", exc)
        return 0

    # Trusted proxy IPs that are allowed to set X-Forwarded-For / X-Real-IP.
    # Extend this set with your actual reverse proxy / load balancer addresses.
    TRUSTED_PROXY_IPS = {
        "127.0.0.1",
        "::1",
        # Docker default bridge
        "172.17.0.1",
    }

    def _get_client_ip(self, request: Request) -> str:
        """Get client IP address, only trusting forwarded headers from known proxies."""
        direct_ip = request.client.host if request.client else "unknown"

        # Only trust X-Forwarded-For / X-Real-IP when the direct connection
        # comes from a known reverse proxy.
        if direct_ip in self.TRUSTED_PROXY_IPS:
            forwarded_for = request.headers.get("X-Forwarded-For")
            if forwarded_for:
                return forwarded_for.split(",")[0].strip()

            real_ip = request.headers.get("X-Real-IP")
            if real_ip:
                return real_ip

        return direct_ip
    
    def _get_endpoint_config(self, path: str) -> RateLimitConfig:
        """Get rate limit config for endpoint"""
        # Check for exact match
        if path in self.endpoint_limits:
            return self.endpoint_limits[path]
        
        # Check for pattern match
        for pattern, endpoint_config in self.endpoint_limits.items():
            if pattern != "default" and path.startswith(pattern):
                return endpoint_config
        
        # Return default
        return self.endpoint_limits["default"]
    
    def _rate_limit_exceeded_response(self, retry_after: int, limit_type: str) -> JSONResponse:
        """Create rate limit exceeded response"""
        return JSONResponse(
            status_code=HTTP_TOO_MANY_REQUESTS,
            content={
                "error": "Rate limit exceeded",
                "message": f"Too many requests from {limit_type}",
                "retry_after_seconds": retry_after
            },
            headers={
                "Retry-After": str(retry_after),
                HEADER_RATELIMIT_LIMIT: "Exceeded",
            }
        )


class DomainRateLimiter:
    """Rate limiter for external domain requests (scraping targets)"""
    
    def __init__(self) -> None:
        self.domain_limits = defaultdict(lambda: {
            "last_request": 0,
            "request_count": 0,
            "hourly_reset": time.time()
        })
        
        # Default limits per domain
        self.default_delay = 1.0  # seconds between requests
        self.max_concurrent = 5
        self.requests_per_hour = 500
        
        # Domain-specific limits
        self.domain_configs = {
            "yachtworld.com": {
                "delay": 2.0,
                "max_concurrent": 3,
                "requests_per_hour": 300
            },
            "boats.com": {
                "delay": 1.5,
                "max_concurrent": 4,
                "requests_per_hour": 400
            },
            "sailboatlistings.com": {
                "delay": 1.0,
                "max_concurrent": 5,
                "requests_per_hour": 600
            }
        }
        
        # Semaphores for concurrent requests per domain
        self.domain_semaphores = {}
    
    def get_domain_config(self, domain: str) -> Dict:
        """Get rate limit config for a domain"""
        for pattern, domain_config in self.domain_configs.items():
            if pattern in domain:
                return domain_config
        
        return {
            "delay": self.default_delay,
            "max_concurrent": self.max_concurrent,
            "requests_per_hour": self.requests_per_hour
        }
    
    async def acquire(self, domain: str) -> asyncio.Semaphore:
        """Acquire permission to make a request to a domain"""
        config = self.get_domain_config(domain)
        
        # Get or create semaphore for domain
        if domain not in self.domain_semaphores:
            self.domain_semaphores[domain] = asyncio.Semaphore(config["max_concurrent"])
        
        semaphore = self.domain_semaphores[domain]
        
        # Wait for semaphore (concurrent limit)
        await semaphore.acquire()
        
        # Check and enforce rate limit
        domain_info = self.domain_limits[domain]
        now = time.time()
        
        # Reset hourly counter if needed
        if now - domain_info["hourly_reset"] > SECONDS_PER_HOUR:
            domain_info["request_count"] = 0
            domain_info["hourly_reset"] = now

        # Check hourly limit
        if domain_info["request_count"] >= config["requests_per_hour"]:
            wait_time = SECONDS_PER_HOUR - (now - domain_info["hourly_reset"])
            logger.warning(f"Hourly limit reached for {domain}, waiting {wait_time:.1f}s")
            await asyncio.sleep(wait_time)
            domain_info["request_count"] = 0
            domain_info["hourly_reset"] = time.time()
        
        # Enforce minimum delay between requests
        time_since_last = now - domain_info["last_request"]
        if time_since_last < config["delay"]:
            await asyncio.sleep(config["delay"] - time_since_last)
        
        # Update domain info
        domain_info["last_request"] = time.time()
        domain_info["request_count"] += 1
        
        return semaphore
    
    def release(self, semaphore: asyncio.Semaphore) -> None:
        """Release domain semaphore"""
        semaphore.release()

    def get_stats(self) -> Dict:
        """Get rate limiting statistics"""
        stats = {}
        for domain, info in self.domain_limits.items():
            stats[domain] = {
                "request_count": info["request_count"],
                "time_until_reset": max(0, SECONDS_PER_HOUR - (time.time() - info["hourly_reset"]))
            }
        return stats


# Global domain rate limiter instance
domain_rate_limiter = DomainRateLimiter()


def get_domain_rate_limiter() -> DomainRateLimiter:
    """Get the global domain rate limiter"""
    return domain_rate_limiter