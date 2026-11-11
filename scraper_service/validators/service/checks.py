"""Per-service health-check mixin for :class:`ServiceValidator`.

Holds the protocol-specific probes for each external dependency (ASP.NET
backend, FlareSolverr, LLM, Qdrant, Redis) plus the shared TCP-port helper.
"""

import asyncio
import logging

import httpx
from transport.http_pool import HttpClientKind, get_client

from config import config
from integrations.llm_model_utils import models_match
from models.enums import ServiceStatus

from .types import ServiceHealth, _get_ssl_verify_setting

logger = logging.getLogger(__name__)


class ChecksMixin:
    async def _check_aspnet_health(self) -> ServiceHealth:
        """Check ASP.NET Core backend health"""
        service = self.services['aspnet']

        if not service.url:
            service.status = ServiceStatus.DISABLED
            service.error_message = "No ASP.NET URL configured"
            return service

        try:
            timeout = httpx.Timeout(connect=5.0, read=10.0, write=5.0, pool=5.0)

            # SECURITY: Use environment-based SSL verification
            client = get_client(HttpClientKind.Internal)
            # Try health endpoint first
            try:
                response = await client.get(f"{service.url}/health", timeout=timeout,
                verify=_get_ssl_verify_setting(),
                headers={"X-API-Key": config.get('PYTHON_SCRAPER_API_KEY', '')})
                if response.status_code == 200:
                    service.status = ServiceStatus.HEALTHY
                    service.metadata['health_endpoint'] = True
                    return service
            except httpx.HTTPStatusError:
                pass  # Continue to basic endpoint check

            # Try basic API endpoint
            response = await client.get(f"{service.url}/api/health")
            if response.status_code == 200:
                service.status = ServiceStatus.HEALTHY
                service.metadata['api_accessible'] = True
            elif response.status_code == 401:
                service.status = ServiceStatus.HEALTHY  # Auth required but service is up
                service.metadata['auth_required'] = True
            elif response.status_code == 404:
                # Try root endpoint
                response = await client.get(f"{service.url}/")
                if response.status_code == 200:
                    service.status = ServiceStatus.HEALTHY
                    service.metadata['root_accessible'] = True
                else:
                    service.status = ServiceStatus.DEGRADED
                    service.error_message = "Service responding but health endpoint not found"
            else:
                service.status = ServiceStatus.UNHEALTHY
                service.error_message = f"HTTP {response.status_code}"

        except httpx.ConnectError as e:
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = f"Connection failed: {e}"
        except httpx.TimeoutException:
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = "Health check timed out"
        except Exception as e:
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = f"Health check failed: {e}"

        return service

    async def _check_flaresolverr_health(self) -> ServiceHealth:
        """Check FlareSolverr health"""
        service = self.services['flaresolverr']

        if not service.url:
            service.status = ServiceStatus.DISABLED
            service.error_message = "FlareSolverr URL not configured"
            return service

        try:
            if 'flaresolverr' in self.service_clients:
                client = self.service_clients['flaresolverr']
                is_healthy = await client.health_check()

                if is_healthy:
                    service.status = ServiceStatus.HEALTHY
                else:
                    service.status = ServiceStatus.UNHEALTHY
                    service.error_message = "FlareSolverr health check failed"
            else:
                # Fallback basic HTTP check
                client = get_client(HttpClientKind.Internal)
                response = await client.get(
                    f"{service.url}/",
                    timeout=httpx.Timeout(
                        connect=5.0, read=10.0, write=5.0, pool=5.0,
                    ),
                )
                if response.status_code == 200:
                    service.status = ServiceStatus.HEALTHY
                else:
                    service.status = ServiceStatus.UNHEALTHY
                    service.error_message = f"HTTP {response.status_code}"

        except Exception as e:
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = f"FlareSolverr check failed: {e}"

        return service

    async def _check_llm_health(self) -> ServiceHealth:
        """Check LLM service health"""
        service = self.services['llm']

        if not service.url:
            service.status = ServiceStatus.DISABLED
            service.error_message = "LLM URL not configured"
            return service

        try:
            if 'llm' in self.service_clients:
                client = self.service_clients['llm']
                is_healthy = await client.health_check(quick=True)

                if is_healthy:
                    service.status = ServiceStatus.HEALTHY

                    # Check if target model is available
                    models = await client.list_models()
                    target_model = config.get('LLM_MODEL')
                    model_available = any(models_match(target_model, model.get('name', '')) for model in models)

                    service.metadata['model_available'] = model_available
                    service.metadata['available_models'] = [m.get('name', '') for m in models[:3]]  # First 3

                    if not model_available:
                        service.status = ServiceStatus.DEGRADED
                        service.error_message = f"Target model '{target_model}' not available"
                else:
                    service.status = ServiceStatus.UNHEALTHY
                    service.error_message = "LLM service not responding"
            else:
                # Basic HTTP check
                client = get_client(HttpClientKind.Internal)
                response = await client.get(
                    f"{service.url}/v1/models",
                    timeout=httpx.Timeout(
                        connect=5.0, read=10.0, write=5.0, pool=5.0,
                    ),
                )
                if response.status_code == 200:
                    service.status = ServiceStatus.HEALTHY
                    version_data = response.json()
                    service.metadata['version'] = version_data.get('version', 'unknown')
                else:
                    service.status = ServiceStatus.UNHEALTHY
                    service.error_message = f"HTTP {response.status_code}"

        except Exception as e:
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = f"LLM check failed: {e}"

        return service

    async def _check_qdrant_health(self) -> ServiceHealth:
        """Check Qdrant vector database health"""
        service = self.services['qdrant']

        if not service.url:
            service.status = ServiceStatus.DISABLED
            service.error_message = "Qdrant URL not configured"
            return service

        try:
            client = get_client(HttpClientKind.Internal)
            # Check cluster info endpoint
            response = await client.get(
                f"{service.url}/cluster",
                timeout=httpx.Timeout(
                    connect=5.0, read=10.0, write=5.0, pool=5.0,
                ),
            )
            if response.status_code == 200:
                service.status = ServiceStatus.HEALTHY
                cluster_info = response.json()
                service.metadata['peer_id'] = cluster_info.get('result', {}).get('peer_id')

                # Check collections
                collections_response = await client.get(f"{service.url}/collections")
                if collections_response.status_code == 200:
                    collections = collections_response.json()
                    service.metadata['collections_count'] = len(collections.get('result', {}).get('collections', []))

            else:
                service.status = ServiceStatus.UNHEALTHY
                service.error_message = f"HTTP {response.status_code}"

        except Exception as e:
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = f"Qdrant check failed: {e}"

        return service

    async def _check_redis_health(self) -> ServiceHealth:
        """Check Redis cache health"""
        service = self.services['redis']

        if not service.url:
            service.status = ServiceStatus.DISABLED
            service.error_message = "Redis URL not configured"
            return service

        try:
            # Parse Redis URL
            import urllib.parse
            parsed = urllib.parse.urlparse(service.url)
            host = parsed.hostname or 'localhost'
            port = parsed.port or 6379

            # Basic TCP connection check
            if await self._check_tcp_port(host, port):
                service.status = ServiceStatus.HEALTHY
                service.metadata['connection'] = f"{host}:{port}"
            else:
                service.status = ServiceStatus.UNHEALTHY
                service.error_message = f"Cannot connect to Redis at {host}:{port}"

        except Exception as e:
            service.status = ServiceStatus.UNHEALTHY
            service.error_message = f"Redis check failed: {e}"

        return service

    async def _check_tcp_port(self, host: str, port: int, timeout: float = 5.0) -> bool:
        """Check if TCP port is accessible"""
        try:
            # Handle different host formats
            if host.startswith('(') and host.endswith(')'):
                # SQL Server format like (localdb)\MSSQLLocalDB
                return True  # Assume LocalDB is available

            future = asyncio.open_connection(host, port)
            reader, writer = await asyncio.wait_for(future, timeout=timeout)
            writer.close()
            await writer.wait_closed()
            return True
        except Exception:
            return False
