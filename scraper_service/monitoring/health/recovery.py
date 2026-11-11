"""Service recovery strategies + forced-recovery API."""

import asyncio
import platform
from typing import Any, Dict

import redis.asyncio as redis

from config import config
from config import health_status

import structlog

logger = structlog.get_logger(__name__)
class RecoveryMixin:
    async def _attempt_service_recovery(self, service_name: str):
        """Attempt to recover a failed service"""
        service = self.services.get(service_name)
        if not service or service.recovery_attempts >= service.max_recovery_attempts:
            return

        service.recovery_attempts += 1
        service.status_code = health_status.Recovering

        logger.info(f"Attempting recovery for service {service_name} (attempt {service.recovery_attempts})")

        try:
            recovery_func = self.recovery_strategies.get(service_name)
            if recovery_func:
                success = await recovery_func()
                if success:
                    await self._generate_alert(
                        level='INFO',
                        message=f"Service {service_name} recovered successfully",
                        component=service_name
                    )
                    # Reset recovery attempts on successful recovery
                    service.recovery_attempts = 0
                else:
                    await self._generate_alert(
                        level='ERROR',
                        message=f"Failed to recover service {service_name} (attempt {service.recovery_attempts})",
                        component=service_name
                    )

        except Exception as e:
            logger.error(f"Recovery attempt failed for {service_name}: {e}")
            await self._generate_alert(
                level='ERROR',
                message=f"Recovery attempt failed for {service_name}: {str(e)}",
                component=service_name
            )

    async def _recover_redis(self) -> bool:
        """Attempt to recover Redis connection"""
        try:
            if self.redis_client:
                await self.redis_client.close()

            # Reinitialize Redis client
            self.redis_client = redis.from_url(
                config.get('REDIS_URL'),
                decode_responses=True
            )
            await self.redis_client.ping()

            logger.info("✅ Redis connection recovered")
            return True

        except Exception as e:
            logger.error(f"Failed to recover Redis: {e}")
            return False

    async def _recover_qdrant(self) -> bool:
        """Attempt to recover Qdrant connection"""
        try:
            url = config.get('QDRANT_URL')
            if not url:
                return False

            # Simple connectivity test (root endpoint)
            response = await self.session.get(f"{url}/")
            return response.status_code == 200
        except Exception as e:
            logger.error(f"Failed to recover Qdrant: {e}")
            return False

    async def _recover_llm(self) -> bool:
        """Attempt to recover LLM service"""
        try:
            url = config.get('LLM_URL')
            if not url:
                return False

            # Check if LLM server is responsive
            response = await self.session.get(f"{url}/v1/models")
            return response.status_code == 200
        except Exception as e:
            logger.error(f"Failed to recover LLM: {e}")
            return False

    async def _recover_flaresolverr(self) -> bool:
        """Attempt to recover FlareSolverr service"""
        try:
            url = config.get('FLARESOLVERR_URL')
            if not url:
                return False

            # Try to restart FlareSolverr container if running in Docker
            if platform.system() != "Windows":
                try:
                    # Use create_subprocess_exec so the docker CLI doesn't
                    # block the event loop for up to 30s during a recovery
                    # window — exactly when other handlers are most stressed.
                    proc = await asyncio.create_subprocess_exec(
                        'docker', 'restart', 'flaresolverr',
                        stdout=asyncio.subprocess.DEVNULL,
                        stderr=asyncio.subprocess.PIPE,
                    )
                    try:
                        await asyncio.wait_for(proc.communicate(), timeout=30)
                    except asyncio.TimeoutError:
                        proc.kill()
                        await proc.wait()
                        return False
                    if proc.returncode == 0:
                        # Wait a bit for the service to start
                        await asyncio.sleep(10)

                        # Test the service
                        response = await self.session.get(f"{url}/health")
                        return response.status_code == 200
                except FileNotFoundError:
                    pass

            # Simple connectivity test
            response = await self.session.get(f"{url}/health")
            return response.status_code == 200

        except Exception as e:
            logger.error(f"Failed to recover FlareSolverr: {e}")
            return False

    async def _recover_aspnet(self) -> bool:
        """Attempt to recover ASP.NET connection"""
        try:
            url = config.get('ASPNET_BASE_URL')
            if not url:
                return False

            # Simple connectivity test
            response = await self.session.get(f"{url}/health")
            return response.status_code == 200

        except Exception as e:
            logger.error(f"Failed to recover ASP.NET: {e}")
            return False

    async def force_service_recovery(self, service_name: str) -> Dict[str, Any]:
        """Force recovery attempt for a specific service"""
        if service_name not in self.services:
            return {
                'success': False,
                'error': f'Service {service_name} not found'
            }

        service = self.services[service_name]
        original_attempts = service.recovery_attempts

        try:
            # Reset recovery attempts to allow forced recovery
            service.recovery_attempts = 0
            await self._attempt_service_recovery(service_name)

            # Check if recovery was successful
            await self._check_service_health(service_name, basic=False)

            return {
                'success': True,
                'service': service_name,
                'status': service.status_code,
                'recovery_attempted': True,
                'previous_attempts': original_attempts
            }

        except Exception as e:
            logger.error(f"Forced recovery failed for {service_name}: {e}")
            return {
                'success': False,
                'service': service_name,
                'error': str(e)
            }
