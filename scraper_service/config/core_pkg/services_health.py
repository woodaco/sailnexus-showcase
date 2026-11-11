"""Service-availability tracking and configuration health/diagnostics."""

import logging
import time
from typing import Any, Dict, Optional

logger = logging.getLogger(__name__)


class ServicesHealthMixin:
    # Service availability

    def is_service_available(self, service: str) -> bool:
        return self.service_availability.is_available(service)

    def get_service_status(self) -> Dict[str, bool]:
        return self.service_availability.get_available_services()

    def refresh_service_status(self, force_recheck: bool = False):
        try:
            if hasattr(self, 'service_availability') and self.service_availability:
                self.service_availability.refresh(
                    force_recheck, db_config=self._db_config if self._db_config_loaded else None
                )
                if force_recheck:
                    self._config_cache.clear()
                self._detect_missing_services()
        except Exception as e:
            warning_msg = f"Failed to refresh service status: {e}"
            self._warnings.append(warning_msg)
            try:
                logger.warning(warning_msg)
            except Exception:
                logging.warning("[CONFIG] %s", warning_msg)

    def get_service_urls(self) -> Dict[str, str]:
        return {
            'qdrant': self._db_config.get('QDRANT_URL', ''),
            'redis': self._db_config.get('REDIS_URL', ''),
            'flaresolverr': self._db_config.get('FLARESOLVERR_URL', ''),
            'llm': self._db_config.get('LLM_URL', ''),
        }

    async def wait_for_services(
        self,
        max_wait: float = 30.0,
        required_services: Optional[list] = None,
        optional_services: Optional[list] = None,
    ) -> Dict[str, bool]:
        service_urls = self.get_service_urls()
        if not any(service_urls.values()):
            logger.warning("Cannot wait for services - no service URLs configured")
            return self.get_service_status()

        from utils.service_health import wait_for_services, results_to_availability_dict

        service_urls = self.get_service_urls()
        required = required_services or []

        logger.info("Waiting for external services (max %ss)...", max_wait)
        logger.debug("Service URLs: %s", service_urls)
        logger.debug("Required services: %s", required)

        results = await wait_for_services(
            service_urls=service_urls, max_wait=max_wait,
            retry_interval=2.0, required_services=required,
        )

        self._service_health_results = results
        availability = results_to_availability_dict(results)

        if hasattr(self, 'service_availability'):
            for service, is_available in availability.items():
                self.service_availability.services[service] = is_available
                if service in results:
                    result = results[service]
                    self.service_availability.service_metadata[service] = {
                        'url': result.url, 'status': result.message,
                        'last_checked': result.checked_at, 'configured': bool(result.url),
                        'response_time_ms': result.response_time_ms,
                    }
        self._detect_missing_services()
        return availability

    def check_service_connectivity(self, service: str, url: str = None) -> Dict[str, Any]:
        try:
            if hasattr(self, 'service_availability') and self.service_availability:
                is_available, status_message = self.service_availability.check_specific_service(service, url)
                return {
                    'service': service, 'available': is_available,
                    'status': status_message,
                    'url': url or self.get(f'{service.upper()}_URL'),
                    'timestamp': time.time(),
                }
            else:
                return {
                    'service': service, 'available': False,
                    'status': 'Service availability checker not initialized',
                    'url': url, 'timestamp': time.time(),
                }
        except Exception as e:
            return {
                'service': service, 'available': False,
                'status': f'Connectivity check failed: {e}',
                'url': url, 'timestamp': time.time(),
            }

    def _detect_missing_services(self) -> None:
        services = self.service_availability.get_available_services()
        for service, available in services.items():
            previous_status = self._previous_service_status.get(service)
            warning = f"{service.title()} service not available - some features may be disabled"
            if previous_status is None or previous_status != available:
                if not available:
                    logger.warning(warning)
                    if warning not in self._warnings:
                        self._warnings.append(warning)
                else:
                    if previous_status is False:
                        logger.info("%s service is now available", service.title())
                    elif previous_status is None:
                        logger.debug("%s service is available", service.title())
                self._previous_service_status[service] = available
            if available and warning in self._warnings:
                self._warnings.remove(warning)

    # Validation and health

    def validate_configuration(self) -> Dict[str, Any]:
        validation_results = {
            'valid': True, 'warnings': [], 'errors': [],
            'checks_performed': [], 'timestamp': time.time(),
        }
        try:
            original_warnings = len(self._warnings)
            original_errors = len(self._errors)
            self._validate_critical_config()
            new_warnings = self._warnings[original_warnings:]
            new_errors = self._errors[original_errors:]
            validation_results['warnings'] = new_warnings
            validation_results['errors'] = new_errors
            validation_results['valid'] = len(new_errors) == 0

            checks = []
            checks.append('service_connectivity')
            if hasattr(self, 'service_availability'):
                services = self.service_availability.get_available_services()
                available_services = [n for n, a in services.items() if a]
                unavailable_services = [n for n, a in services.items() if not a]
                validation_results['services'] = {
                    'available': available_services, 'unavailable': unavailable_services,
                    'total_available': len(available_services), 'total_unavailable': len(unavailable_services),
                }

            checks.append('environment_consistency')
            validation_results['environment'] = self.get_environment_info()

            checks.append('configuration_completeness')
            required_configs = ['ASPNET_BASE_URL', 'PYTHON_SCRAPER_API_KEY']
            optional_configs = ['LLM_URL', 'REDIS_URL', 'QDRANT_URL', 'FLARESOLVERR_URL']
            missing_required = [c for c in required_configs if not self.get(c)]
            missing_optional = [c for c in optional_configs if not self.get(c)]
            validation_results['configuration_completeness'] = {
                'required_missing': missing_required, 'optional_missing': missing_optional,
                'all_required_present': len(missing_required) == 0,
            }
            if missing_required:
                validation_results['valid'] = False
                validation_results['errors'].extend(
                    [f'Missing required configuration: {c}' for c in missing_required]
                )
            validation_results['checks_performed'] = checks
        except Exception as e:
            validation_results['valid'] = False
            validation_results['errors'].append(f'Validation process failed: {e}')
        return validation_results

    def get_configuration_health(self) -> Dict[str, Any]:
        try:
            health_status = {
                'initialized': self._initialized,
                'warnings_count': len(self._warnings),
                'errors_count': len(self._errors),
                'cache_size': len(self._config_cache),
                'environment': self.get('ENVIRONMENT', 'unknown'),
                'debug_mode': self.get_bool('DEBUG', False),
                'production_mode': self.is_production(),
                'timestamp': time.time(),
            }
            if hasattr(self, 'service_availability'):
                try:
                    services = self.service_availability.get_available_services()
                    health_status['services'] = {
                        'total': len(services),
                        'available': sum(1 for a in services.values() if a),
                        'unavailable': sum(1 for a in services.values() if not a),
                        'details': services,
                    }
                except Exception as e:
                    health_status['services'] = {'error': str(e)}
            if self._warnings:
                health_status['warnings'] = self._warnings[-10:]
            if self._errors:
                health_status['errors'] = self._errors[-10:]
            critical_configs = ['PYTHON_SCRAPER_API_KEY', 'REQUEST_SIGNING_SECRET', 'ASPNET_BASE_URL']
            missing_critical = [c for c in critical_configs if not self.get(c)]
            if missing_critical:
                health_status['missing_critical_config'] = missing_critical
            return health_status
        except Exception as e:
            return {'initialized': False, 'error': f'Failed to get configuration health: {e}', 'timestamp': time.time()}

    def get_errors(self) -> list:
        return self._errors.copy()

    def has_errors(self) -> bool:
        return len(self._errors) > 0

    def clear_cache(self) -> None:
        try:
            self._config_cache.clear()
        except Exception as e:
            self._warnings.append(f"Failed to clear configuration cache: {e}")

    def has_warnings(self) -> bool:
        return len(self._warnings) > 0

    def get_warnings(self) -> list:
        return self._warnings.copy()

    def can_use_ai_features(self) -> bool:
        return self.is_service_available('llm')

    def can_use_vector_search(self) -> bool:
        return self.is_service_available('qdrant')

    def can_bypass_cloudflare(self) -> bool:
        return self.is_service_available('flaresolverr')
