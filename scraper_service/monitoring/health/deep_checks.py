"""Service-by-service health probes (basic, detailed, and deep)."""

import asyncio
import time
from datetime import datetime, timezone
from typing import Optional

from config import config
from config import health_status

import structlog

logger = structlog.get_logger(__name__)
class DeepChecksMixin:
    async def _perform_basic_health_checks(self):
        """Perform basic health checks on all services"""
        tasks = []
        for service_name in self.services.keys():
            tasks.append(self._check_service_health(service_name, basic=True))

        if tasks:
            await asyncio.gather(*tasks, return_exceptions=True)

    async def _perform_detailed_health_checks(self):
        """Perform detailed health checks including response times"""
        tasks = []
        for service_name in self.services.keys():
            tasks.append(self._check_service_health(service_name, basic=False))

        if tasks:
            await asyncio.gather(*tasks, return_exceptions=True)

    async def _perform_deep_health_checks(self):
        """Perform deep health checks including service-specific diagnostics"""
        # Perform detailed checks first
        await self._perform_detailed_health_checks()

        # Add service-specific deep checks
        for service_name, service in self.services.items():
            try:
                if service_name == 'redis' and self.redis_client:
                    await self._deep_check_redis(service)
                elif service_name == 'qdrant':
                    await self._deep_check_qdrant(service)
                elif service_name == 'llm':
                    await self._deep_check_llm(service)
                elif service_name == 'aspnet':
                    await self._deep_check_aspnet(service)
                elif service_name == 'flaresolverr':
                    await self._deep_check_flaresolverr(service)
            except Exception as e:
                logger.error(f"Deep health check failed for {service_name}: {e}")

    async def _check_service_health(self, service_name: str, basic: bool = True):
        """Check health of a specific service"""
        service = self.services.get(service_name)
        if not service:
            return None

        start_time = time.time()

        try:
            if service_name == 'redis':
                # Direct Redis connection check
                if self.redis_client:
                    await self.redis_client.ping()
                    service.status_code = health_status.Healthy
                    service.error_message = None
                else:
                    service.status_code = health_status.Unhealthy
                    service.error_message = "Redis client not initialized"

            else:
                # HTTP-based health checks
                url = self._get_service_url(service_name)
                if not url:
                    service.status_code = health_status.Unknown
                    service.error_message = "Service URL not configured"
                    return service

                health_endpoint = self._get_health_endpoint(service_name)
                check_url = f"{url.rstrip('/')}{health_endpoint}" if health_endpoint else url

                response = await self.session.get(check_url)
                if response.status_code == 200:
                    service.status_code = health_status.Healthy
                    service.error_message = None

                    # Store additional details for detailed checks
                    if not basic:
                        try:
                            response_data = response.json()
                            service.details = response_data
                        except Exception as e:
                            logger.debug(f"Could not parse health response as JSON: {e}")
                            service.details = {'status_code': response.status_code}
                else:
                    service.status_code = health_status.Degraded
                    service.error_message = f"HTTP {response.status_code}"

            # Reset failure count on success
            service.consecutive_failures = 0
            service.last_success = datetime.now(timezone.utc)

        except Exception as e:
            service.status_code = health_status.Unhealthy
            service.error_message = str(e)
            service.consecutive_failures += 1

            # Attempt recovery if threshold reached
            if service.consecutive_failures >= self.alert_thresholds['consecutive_failures']:
                await self._attempt_service_recovery(service_name)

        # Calculate response time
        service.response_time_ms = (time.time() - start_time) * 1000
        service.last_check = datetime.now(timezone.utc)

        # Generate alert if needed (but not if we've exhausted recovery attempts)
        if service.status_code in [health_status.Unhealthy, health_status.Degraded]:
            # Only alert if we haven't exhausted recovery attempts (reduces spam)
            if service.recovery_attempts < service.max_recovery_attempts:
                await self._generate_alert(
                    level='ERROR' if service.status_code == health_status.Unhealthy else 'WARNING',
                    message=f"Service {service_name} is {service.status_code}: {service.error_message}",
                    component=service_name
                )

        return service

    async def _deep_check_redis(self, service):
        """Perform deep health check for Redis"""
        if not self.redis_client:
            return

        try:
            # Get Redis info
            info = await self.redis_client.info()

            # Check memory usage
            used_memory = int(info.get('used_memory', 0))
            max_memory = int(info.get('maxmemory', 0))

            # Check connected clients
            connected_clients = int(info.get('connected_clients', 0))

            # Check keyspace statistics
            keyspace_hits = int(info.get('keyspace_hits', 0))
            keyspace_misses = int(info.get('keyspace_misses', 0))

            hit_rate = 0.0
            if keyspace_hits + keyspace_misses > 0:
                hit_rate = keyspace_hits / (keyspace_hits + keyspace_misses)

            service.details.update({
                'version': info.get('redis_version'),
                'uptime_seconds': int(info.get('uptime_in_seconds', 0)),
                'used_memory_mb': used_memory // (1024 * 1024),
                'max_memory_mb': max_memory // (1024 * 1024) if max_memory > 0 else None,
                'connected_clients': connected_clients,
                'keyspace_hit_rate': hit_rate,
                'total_commands_processed': int(info.get('total_commands_processed', 0))
            })

        except Exception as e:
            service.details['deep_check_error'] = str(e)

    async def _deep_check_qdrant(self, service):
        """Perform deep health check for Qdrant"""
        try:
            url = config.get('QDRANT_URL')
            if not url:
                return

            # Check collections
            response = await self.session.get(f"{url}/collections")
            if response.status_code == 200:
                collections = response.json()
                service.details.update({
                    'collections_count': len(collections.get('result', {}).get('collections', [])),
                    'collections': [c['name'] for c in collections.get('result', {}).get('collections', [])]
                })

            # Check cluster info
            response = await self.session.get(f"{url}/cluster")
            if response.status_code == 200:
                cluster_info = response.json()
                service.details.update({
                    'cluster_status': cluster_info.get('result', {}).get('status', 'unknown')
                })

        except Exception as e:
            service.details['deep_check_error'] = str(e)

    async def _deep_check_llm(self, service):
        """Perform deep health check for LLM server"""
        try:
            url = config.get('LLM_URL')
            if not url:
                return

            # Check available models (does NOT load the model)
            response = await self.session.get(f"{url}/v1/models")
            if response.status_code == 200:
                models_data = response.json()
                models = models_data.get('data', [])
                service.details.update({
                    'available_models': [m['id'] for m in models],
                    'models_count': len(models)
                })
            # Check if model is currently loaded via /api/ps (Ollama-only endpoint)
            # Only call this on Ollama servers; LM Studio/vLLM don't support it
            test_model = config.get('LLM_MODEL')
            if not hasattr(self, '_ollama_cache'):
                self._ollama_cache = {}
            if url in self._ollama_cache:
                is_ollama = self._ollama_cache[url]
            else:
                is_ollama = False
                try:
                    ver_resp = await self.session.get(f"{url}/api/version")
                    if ver_resp.status_code == 200:
                        ver_data = ver_resp.json()
                        is_ollama = bool(ver_data.get('version'))
                except Exception as probe_exc:
                    logger.debug("ollama /api/version probe failed for %s: %s", url, probe_exc)
                self._ollama_cache[url] = is_ollama

            if is_ollama:
                try:
                    ps_response = await self.session.get(f"{url}/api/ps")
                    if ps_response.status_code == 200:
                        ps_data = ps_response.json()
                        running_models = ps_data.get('models', [])
                        model_loaded = any(
                            test_model in (m.get('name') or '')
                            for m in running_models if isinstance(m, dict)
                        )
                        service.details.update({
                            'model_loaded': model_loaded,
                            'active_model': test_model if model_loaded else None,
                            'running_models': [m.get('name') for m in running_models if isinstance(m, dict)]
                        })
                    else:
                        service.details['model_loaded'] = 'unknown'
                except Exception as e:
                    logger.debug(f"LLM model status check unavailable: {e}")
                    service.details['model_loaded'] = 'unknown'
            else:
                service.details['model_loaded'] = 'unknown'

        except Exception as e:
            service.details['deep_check_error'] = str(e)

    async def _deep_check_aspnet(self, service):
        """Perform deep health check for ASP.NET Core API"""
        try:
            url = config.get('ASPNET_BASE_URL')
            if not url:
                return

            # Check specific endpoints
            endpoints_to_check = [
                '/health',
                '/api/scrapers/health',
                '/api/boats'
            ]

            endpoint_results = {}
            for endpoint in endpoints_to_check:
                try:
                    response = await self.session.get(f"{url}{endpoint}")
                    endpoint_results[endpoint] = {
                        'status_code': response.status_code,
                        'accessible': response.status_code < 500
                    }
                except Exception as e:
                    endpoint_results[endpoint] = {
                        'status_code': None,
                        'accessible': False,
                        'error': str(e)
                    }

            service.details.update({
                'endpoints': endpoint_results,
                'api_accessible': any(result['accessible'] for result in endpoint_results.values())
            })

        except Exception as e:
            service.details['deep_check_error'] = str(e)

    async def _deep_check_flaresolverr(self, service):
        """Perform deep health check for FlareSolverr"""
        try:
            url = config.get('FLARESOLVERR_URL')
            if not url:
                return

            # Test basic functionality
            test_payload = {
                'cmd': 'request.get',
                'url': 'https://httpbin.org/ip',
                'maxTimeout': 10000
            }

            response = await self.session.post(f"{url}/v1", json=test_payload)
            if response.status_code == 200:
                result = response.json()
                service.details.update({
                    'test_request': 'passed',
                    'solver_working': result.get('status') == 'ok'
                })
            else:
                service.details['test_request'] = 'failed'

        except Exception as e:
            service.details['deep_check_error'] = str(e)

    def _get_service_url(self, service_name: str) -> Optional[str]:
        """Get the base URL for a service"""
        url_mapping = {
            'qdrant': config.get('QDRANT_URL'),
            'llm': config.get('LLM_URL'),
            'aspnet': config.get('ASPNET_BASE_URL'),
            'flaresolverr': config.get('FLARESOLVERR_URL')
        }
        return url_mapping.get(service_name)

    def _get_health_endpoint(self, service_name: str) -> str:
        """Get the health check endpoint for a service"""
        endpoint_mapping = {
            'qdrant': '/',
            'llm': '/v1/models',
            'aspnet': '/health',
            'flaresolverr': '/health'
        }
        return endpoint_mapping.get(service_name, '')

    def _calculate_overall_health(self) -> str:
        """Calculate overall system health status"""
        if not self.services:
            return health_status.Unknown

        statuses = [service.status_code for service in self.services.values()]

        # If any service is unhealthy, system is unhealthy
        if health_status.Unhealthy in statuses:
            return health_status.Unhealthy

        # If any service is degraded, system is degraded
        if health_status.Degraded in statuses:
            return health_status.Degraded

        # If any service is recovering, system is recovering
        if health_status.Recovering in statuses:
            return health_status.Recovering

        # If all services are healthy, system is healthy
        if all(status == health_status.Healthy for status in statuses):
            return health_status.Healthy

        # Otherwise, status is unknown
        return health_status.Unknown
