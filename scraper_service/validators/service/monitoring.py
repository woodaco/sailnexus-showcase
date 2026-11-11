"""Runtime-monitoring mixin and reporting helpers for :class:`ServiceValidator`."""

import asyncio
import logging
import time
from datetime import datetime
from typing import Any, Dict, Optional

from models.enums import ServiceStatus

from .types import ServiceCriticality, ServiceHealth, SystemHealth

logger = logging.getLogger(__name__)


class MonitoringMixin:
    async def start_runtime_monitoring(self):
        """Start runtime monitoring task"""
        if self.monitoring_task:
            logger.warning("Runtime monitoring already started")
            return

        self.runtime_checks_enabled = True
        self.monitoring_task = asyncio.create_task(self._runtime_monitoring_loop())
        logger.info(f"Started runtime monitoring with {self.check_interval}s interval")

    async def stop_runtime_monitoring(self):
        """Stop runtime monitoring task"""
        self.runtime_checks_enabled = False
        if self.monitoring_task:
            self.monitoring_task.cancel()
            try:
                await self.monitoring_task
            except asyncio.CancelledError:
                pass
            self.monitoring_task = None
            logger.info("Stopped runtime monitoring")

    async def _runtime_monitoring_loop(self):
        """Runtime monitoring loop"""
        while self.runtime_checks_enabled:
            try:
                # Check all services
                for service_name in self.services.keys():
                    if not self.runtime_checks_enabled:
                        break

                    try:
                        updated_health = await self._check_service_health(service_name)
                        self.services[service_name] = updated_health

                        # Trigger recovery if needed
                        if (updated_health.consecutive_failures >= self.failure_threshold and
                            updated_health.recovery_attempts < self.max_recovery_attempts and
                            self.enable_auto_recovery):
                            await self._attempt_service_recovery(service_name)

                    except Exception as e:
                        logger.error(f"Runtime health check failed for {service_name}: {e}")

                # Wait for next check
                await asyncio.sleep(self.check_interval)

            except asyncio.CancelledError:
                break
            except Exception as e:
                logger.error(f"Runtime monitoring loop error: {e}")
                await asyncio.sleep(self.check_interval)

    def _get_cached_health(self, service_name: str) -> Optional[ServiceHealth]:
        """Get cached health result if still valid"""
        if service_name in self._health_cache:
            health, timestamp = self._health_cache[service_name]
            if time.time() - timestamp < self._cache_ttl:
                return health
        return None

    def _cache_health(self, service_name: str, health: ServiceHealth):
        """Cache health result"""
        self._health_cache[service_name] = (health, time.time())

    def _calculate_overall_status(self) -> ServiceStatus:
        """Calculate overall system status based on service health"""
        critical_services = [s for s in self.services.values() if s.criticality == ServiceCriticality.CRITICAL]
        important_services = [s for s in self.services.values() if s.criticality == ServiceCriticality.IMPORTANT]

        # Check critical services
        critical_healthy = all(s.status == ServiceStatus.HEALTHY for s in critical_services)
        critical_degraded = any(s.status == ServiceStatus.DEGRADED for s in critical_services)
        critical_failed = any(s.status in [ServiceStatus.UNHEALTHY, ServiceStatus.UNKNOWN] for s in critical_services)

        if critical_failed:
            return ServiceStatus.UNHEALTHY
        elif critical_degraded:
            return ServiceStatus.DEGRADED
        elif not critical_healthy:
            return ServiceStatus.DEGRADED

        # Check important services
        important_issues = any(s.status != ServiceStatus.HEALTHY for s in important_services)
        if important_issues:
            return ServiceStatus.DEGRADED

        return ServiceStatus.HEALTHY

    def get_system_health(self) -> SystemHealth:
        """Get current system health"""
        return SystemHealth(
            overall_status=self._calculate_overall_status(),
            services=self.services.copy(),
            last_update=datetime.now(),
            startup_complete=self.startup_complete,
            runtime_checks_enabled=self.runtime_checks_enabled
        )

    def get_critical_services_status(self) -> Dict[str, ServiceStatus]:
        """Get status of critical services only"""
        return {
            name: service.status
            for name, service in self.services.items()
            if service.criticality == ServiceCriticality.CRITICAL
        }

    def is_system_ready(self) -> bool:
        """Check if system is ready to accept requests"""
        critical_services = self.get_critical_services_status()
        return all(status in [ServiceStatus.HEALTHY, ServiceStatus.DEGRADED] for status in critical_services.values())

    async def force_health_check(self, service_name: Optional[str] = None) -> Dict[str, ServiceHealth]:
        """Force immediate health check for specific service or all services"""
        if service_name:
            if service_name in self.services:
                # Clear cache and force check
                self._health_cache.pop(service_name, None)
                updated_health = await self._check_service_health(service_name)
                self.services[service_name] = updated_health
                return {service_name: updated_health}
            else:
                raise ValueError(f"Unknown service: {service_name}")
        else:
            # Check all services
            # Clear cache
            self._health_cache.clear()

            tasks = []
            for svc_name in self.services.keys():
                task = asyncio.create_task(self._check_service_health(svc_name))
                tasks.append((svc_name, task))

            # Wait for all checks
            results = await asyncio.gather(*[task for _, task in tasks], return_exceptions=True)

            # Update services
            for i, (svc_name, _) in enumerate(tasks):
                if i < len(results) and not isinstance(results[i], Exception):
                    self.services[svc_name] = results[i]

            return self.services.copy()

    def export_health_report(self, include_metadata: bool = True) -> Dict[str, Any]:
        """Export health report"""
        system_health = self.get_system_health()

        report = {
            'timestamp': datetime.now().isoformat(),
            'overall_status': system_health.overall_status.value,
            'startup_complete': system_health.startup_complete,
            'runtime_monitoring': system_health.runtime_checks_enabled,
            'services': {}
        }

        for name, service in system_health.services.items():
            service_data = {
                'status': service.status.value,
                'criticality': service.criticality.value,
                'response_time_ms': service.response_time_ms,
                'last_check': service.last_check.isoformat(),
                'consecutive_failures': service.consecutive_failures,
                'recovery_attempts': service.recovery_attempts
            }

            if service.error_message:
                service_data['error'] = service.error_message

            if include_metadata and service.metadata:
                service_data['metadata'] = service.metadata

            report['services'][name] = service_data

        return report
