"""
Service health check utilities for Docker service discovery.

Uses application-level HTTP health checks instead of TCP socket checks.
This solves the race condition where Docker containers have ports open
before their applications are actually ready to accept requests.

Follows patterns from llm_server_health.py and uses httpx for consistency
with the rest of the codebase.
"""
import asyncio
import logging
import time
from typing import Dict, List, Optional
from dataclasses import dataclass

import httpx

from transport.http_pool import HttpClientKind, get_client
from models.enums import ServiceStatus

logger = logging.getLogger(__name__)

# Default timeouts / waits (seconds)
_DEFAULT_HEALTH_TIMEOUT = 5.0
_DEFAULT_MAX_WAIT = 30.0
_DEFAULT_RETRY_INTERVAL = 2.0
_HTTP_OK = 200


@dataclass
class ServiceHealthResult:
    """Result of a service health check."""
    service: str
    status: ServiceStatus
    url: str
    message: str
    response_time_ms: float
    checked_at: float


class ServiceHealthChecker:
    """
    Performs application-level health checks for external services.
    Uses httpx for HTTP checks, consistent with rest of codebase.

    Unlike TCP socket checks, these verify the application is actually
    ready to handle requests, not just that the port is open.
    """

    def __init__(self, timeout: float = _DEFAULT_HEALTH_TIMEOUT):
        self.timeout = timeout
        self._client: Optional[httpx.AsyncClient] = None

    async def _get_client(self) -> httpx.AsyncClient:
        """Return the shared internal client from the process pool."""
        return get_client(HttpClientKind.Internal)

    async def close(self):
        """No-op — the client is owned by transport.http_pool.close_all()."""
        self._client = None

    async def check_qdrant(self, url: str) -> ServiceHealthResult:
        """
        Check Qdrant vector database health via HTTP API.

        Qdrant's root endpoint returns 200 when ready.
        """
        start = time.time()
        try:
            client = await self._get_client()
            response = await client.get(f"{url.rstrip('/')}/")
            elapsed = (time.time() - start) * 1000

            if response.status_code == _HTTP_OK:
                return ServiceHealthResult(
                    service="qdrant",
                    status=ServiceStatus.HEALTHY,
                    url=url,
                    message="Qdrant API responding",
                    response_time_ms=elapsed,
                    checked_at=time.time()
                )
            return ServiceHealthResult(
                service="qdrant",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"Qdrant returned {response.status_code}",
                response_time_ms=elapsed,
                checked_at=time.time()
            )
        except httpx.ConnectError as e:
            return ServiceHealthResult(
                service="qdrant",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"Qdrant connection failed: {e}",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )
        except httpx.TimeoutException:
            return ServiceHealthResult(
                service="qdrant",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"Qdrant timeout after {self.timeout}s",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )
        except Exception as e:
            return ServiceHealthResult(
                service="qdrant",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"Qdrant check failed: {e}",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )

    async def check_redis(self, url: str) -> ServiceHealthResult:
        """
        Check Redis health via PING command.

        Uses redis.asyncio for actual Redis protocol verification.
        """
        start = time.time()
        try:
            import redis.asyncio as aioredis
            client = aioredis.from_url(url, socket_timeout=self.timeout)
            await client.ping()
            await client.aclose()
            elapsed = (time.time() - start) * 1000

            return ServiceHealthResult(
                service="redis",
                status=ServiceStatus.HEALTHY,
                url=url,
                message="Redis PING successful",
                response_time_ms=elapsed,
                checked_at=time.time()
            )
        except Exception as e:
            return ServiceHealthResult(
                service="redis",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"Redis check failed: {e}",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )

    async def check_flaresolverr(self, url: str) -> ServiceHealthResult:
        """
        Check FlareSolverr health via HTTP API.

        FlareSolverr's root endpoint returns 200 when ready.
        """
        start = time.time()
        try:
            client = await self._get_client()
            response = await client.get(f"{url.rstrip('/')}/")
            elapsed = (time.time() - start) * 1000

            if response.status_code == _HTTP_OK:
                return ServiceHealthResult(
                    service="flaresolverr",
                    status=ServiceStatus.HEALTHY,
                    url=url,
                    message="FlareSolverr API responding",
                    response_time_ms=elapsed,
                    checked_at=time.time()
                )
            return ServiceHealthResult(
                service="flaresolverr",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"FlareSolverr returned {response.status_code}",
                response_time_ms=elapsed,
                checked_at=time.time()
            )
        except httpx.ConnectError as e:
            return ServiceHealthResult(
                service="flaresolverr",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"FlareSolverr connection failed: {e}",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )
        except httpx.TimeoutException:
            return ServiceHealthResult(
                service="flaresolverr",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"FlareSolverr timeout after {self.timeout}s",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )
        except Exception as e:
            return ServiceHealthResult(
                service="flaresolverr",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"FlareSolverr check failed: {e}",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )

    async def check_llm(self, url: str) -> ServiceHealthResult:
        """
        Check local LLM server health via HTTP API.

        Uses /v1/models endpoint - lightweight and doesn't load models.
        """
        start = time.time()
        try:
            client = await self._get_client()
            # Use /v1/models - lightweight endpoint that doesn't load model
            response = await client.get(f"{url.rstrip('/')}/v1/models")
            elapsed = (time.time() - start) * 1000

            if response.status_code == _HTTP_OK:
                return ServiceHealthResult(
                    service="llm",
                    status=ServiceStatus.HEALTHY,
                    url=url,
                    message="LLM API responding",
                    response_time_ms=elapsed,
                    checked_at=time.time()
                )
            return ServiceHealthResult(
                service="llm",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"LLM returned {response.status_code}",
                response_time_ms=elapsed,
                checked_at=time.time()
            )
        except httpx.ConnectError as e:
            return ServiceHealthResult(
                service="llm",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"LLM connection failed: {e}",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )
        except httpx.TimeoutException:
            return ServiceHealthResult(
                service="llm",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"LLM timeout after {self.timeout}s",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )
        except Exception as e:
            return ServiceHealthResult(
                service="llm",
                status=ServiceStatus.UNHEALTHY,
                url=url,
                message=f"LLM check failed: {e}",
                response_time_ms=(time.time() - start) * 1000,
                checked_at=time.time()
            )


async def wait_for_services(
    service_urls: Dict[str, str],
    max_wait: float = _DEFAULT_MAX_WAIT,
    retry_interval: float = _DEFAULT_RETRY_INTERVAL,
    required_services: Optional[List[str]] = None
) -> Dict[str, ServiceHealthResult]:
    """
    Wait for multiple services to become healthy, checking in parallel.

    This function solves the Docker race condition where services show
    as unavailable during startup because TCP socket checks succeed
    before applications are ready.

    Args:
    service_urls: Dict mapping service name to URL
    (e.g., {'qdrant': 'http://qdrant:6333'})
    max_wait: Maximum time to wait in seconds
    retry_interval: Time between retry attempts
    required_services: Services that MUST be available (blocks until
    ready or timeout)

    Returns:
    Dict of service name to health check result
    """
    checker = ServiceHealthChecker(timeout=_DEFAULT_HEALTH_TIMEOUT)
    required = set(required_services or [])
    results: Dict[str, ServiceHealthResult] = {}

    check_methods = {
        'qdrant': checker.check_qdrant,
        'redis': checker.check_redis,
        'flaresolverr': checker.check_flaresolverr,
        'llm': checker.check_llm,
    }

    start_time = asyncio.get_event_loop().time()
    attempt = 0

    try:
        while True:
            attempt += 1
            tasks = []
            services_to_check = []

            # Check all services that aren't healthy yet
            for service, url in service_urls.items():
                if not url:
                    # No URL configured for this service
                    results[service] = ServiceHealthResult(
                        service=service,
                        status=ServiceStatus.UNHEALTHY,
                        url="",
                        message="URL not configured",
                        response_time_ms=0,
                        checked_at=time.time()
                    )
                    continue

                if service not in results or results[service].status != ServiceStatus.HEALTHY:
                    check_func = check_methods.get(service.lower())
                    if check_func:
                        tasks.append(check_func(url))
                        services_to_check.append(service)

            if not tasks:
                # All services healthy or no services to check
                break

            # Run checks in parallel using asyncio.gather
            check_results = await asyncio.gather(*tasks, return_exceptions=True)

            for service, result in zip(services_to_check, check_results):
                if isinstance(result, Exception):
                    results[service] = ServiceHealthResult(
                        service=service,
                        status=ServiceStatus.UNHEALTHY,
                        url=service_urls.get(service, ""),
                        message=str(result),
                        response_time_ms=0,
                        checked_at=time.time()
                    )
                else:
                    results[service] = result
                    if result.status == ServiceStatus.HEALTHY:
                        logger.info(
                            f"✅ Service '{service}' is ready "
                            f"({result.response_time_ms:.0f}ms)"
                        )

            # Check if required services are all healthy
            required_healthy = all(
                results.get(s, ServiceHealthResult(
                    s, ServiceStatus.UNHEALTHY, "", "", 0, 0
                )).status == ServiceStatus.HEALTHY
                for s in required
            )

            # Check if all services are healthy
            all_healthy = all(
                r.status == ServiceStatus.HEALTHY
                for r in results.values()
            )

            if all_healthy:
                logger.info(
                    f"🚀 All {len(results)} service(s) ready after "
                    f"{attempt} attempt(s)"
                )
                break

            elapsed = asyncio.get_event_loop().time() - start_time
            if elapsed >= max_wait:
                if required_healthy:
                    logger.warning(
                        f"⚠️ Some optional services not ready after "
                        f"{elapsed:.1f}s, continuing with required services"
                    )
                else:
                    logger.error(
                        f"❌ Required services not ready after "
                        f"{elapsed:.1f}s timeout"
                    )
                break

            # Log progress for non-ready services
            not_ready = [
                s for s, r in results.items()
                if r.status != ServiceStatus.HEALTHY
            ]
            if not_ready:
                logger.debug(
                    f"Waiting for services (attempt {attempt}): {not_ready}"
                )

            await asyncio.sleep(retry_interval)

    finally:
        await checker.close()

    return results


def results_to_availability_dict(
    results: Dict[str, ServiceHealthResult]
) -> Dict[str, bool]:
    """
    Convert ServiceHealthResult dict to simple bool availability dict.

    Args:
    results: Dict of service name to ServiceHealthResult

    Returns:
    Dict of service name to bool (True if healthy)
    """
    return {
        service: result.status == ServiceStatus.HEALTHY
        for service, result in results.items()
    }
