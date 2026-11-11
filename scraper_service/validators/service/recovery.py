"""Recovery-strategy mixin for :class:`ServiceValidator`.

Registers the auto-recovery callables (FlareSolverr container restart, LLM
reachability re-probe, ASP.NET re-check) and runs the bounded recovery loop.
"""

import asyncio
import logging

from config import config
from integrations.llm_model_utils import models_match
from models.enums import ServiceStatus

logger = logging.getLogger(__name__)


class RecoveryMixin:
    def _register_recovery_strategies(self):
        """Register service-specific recovery strategies"""

        async def restart_flaresolverr():
            """Attempt to restart FlareSolverr via Docker commands"""
            try:
                # Use create_subprocess_exec so the docker CLI doesn't block the
                # event loop for up to 30s — that stall would cascade into every
                # other request, every health check, every Redis stream read.
                proc = await asyncio.create_subprocess_exec(
                    'docker', 'restart', 'flaresolverr',
                    stdout=asyncio.subprocess.DEVNULL,
                    stderr=asyncio.subprocess.PIPE,
                )
                try:
                    _, stderr = await asyncio.wait_for(proc.communicate(), timeout=30)
                except asyncio.TimeoutError:
                    proc.kill()
                    await proc.wait()
                    logger.warning("docker restart flaresolverr timed out after 30s")
                    return False
                if proc.returncode == 0:
                    logger.info("Successfully restarted FlareSolverr container")
                    await asyncio.sleep(10)  # Wait for service to come up
                    return True
                logger.warning(f"Failed to restart FlareSolverr: {stderr.decode(errors='replace')}")
            except Exception as e:
                logger.error(f"Error restarting FlareSolverr: {e}")
            return False

        async def recover_llm():
            """Attempt to recover LLM service"""
            try:
                # Try to pull model if it's missing
                if 'llm' in self.service_clients:
                    models = await self.service_clients['llm'].list_models()
                    target_model = config.get('LLM_MODEL')
                    if not any(models_match(target_model, model.get('name', '')) for model in models):
                        logger.info(f"Attempting to pull missing model: {target_model}")
                        # Note: This would need LLM CLI or API call to pull model
                        # For now, just log the attempt
                        return False
                return True
            except Exception as e:
                logger.error(f"Error recovering LLM: {e}")
            return False

        async def recover_aspnet():
            """Attempt to recover ASP.NET connection"""
            try:
                # Wait a bit and retry - sometimes it's just a temporary network issue
                await asyncio.sleep(5)
                health = await self._check_aspnet_health()
                return health.status == ServiceStatus.HEALTHY
            except Exception as e:
                logger.error(f"Error recovering ASP.NET: {e}")
            return False

        self.recovery_strategies = {
            'flaresolverr': restart_flaresolverr,
            'llm': recover_llm,
            'aspnet': recover_aspnet
        }

    async def _attempt_service_recovery(self, service_name: str):
        """Attempt to recover a failed service"""
        service = self.services[service_name]

        if service_name not in self.recovery_strategies:
            logger.debug(f"No recovery strategy available for {service_name}")
            return

        logger.info(f"Attempting recovery for {service_name} (attempt {service.recovery_attempts + 1})")
        service.status = ServiceStatus.RECOVERING
        service.recovery_attempts += 1

        try:
            recovery_func = self.recovery_strategies[service_name]
            recovery_successful = await asyncio.wait_for(
                recovery_func(),
                timeout=self.recovery_timeout
            )

            if recovery_successful:
                logger.info(f"Successfully recovered {service_name}")
                # Re-check health
                await asyncio.sleep(5)  # Give service time to stabilize
                updated_health = await self._check_service_health(service_name)
                self.services[service_name] = updated_health

                if updated_health.status == ServiceStatus.HEALTHY:
                    updated_health.consecutive_failures = 0
                    updated_health.recovery_attempts = 0
            else:
                logger.warning(f"Recovery attempt failed for {service_name}")
                service.status = ServiceStatus.UNHEALTHY

        except asyncio.TimeoutError:
            logger.error(f"Recovery timeout for {service_name}")
            service.status = ServiceStatus.UNHEALTHY
        except Exception as e:
            logger.error(f"Recovery error for {service_name}: {e}")
            service.status = ServiceStatus.UNHEALTHY
