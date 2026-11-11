"""Initialization, validation, and minimal-mode fallbacks for :class:`Config`."""

import logging
import os

logger = logging.getLogger(__name__)


class InitMixin:
    def is_minimal_mode(self) -> bool:
        return self._minimal_mode

    def _initialize_configuration(self) -> None:
        from config.settings import ConfigurationError
        from config.service_discovery import ServiceAvailability

        try:
            self.service_availability = ServiceAvailability(defer_check=True)
            self._setup_configuration_fallbacks()
            self.service_availability._check_all_services()
            self._validate_critical_config()

            if not os.environ.get("FIXTURE_EXTRACT_FROM_SERVICE") == "true":
                self._detect_missing_services()

            self._log_startup_config()
            self._initialized = True

        except ConfigurationError:
            raise
        except Exception as e:
            error_msg = f"Configuration initialization failed: {e}"
            self._errors.append(error_msg)
            self._setup_minimal_configuration()

    def _handle_initialization_failure(self, error: Exception) -> None:
        try:
            error_msg = f"CRITICAL: Configuration system failed to initialize: {error}"
            self._errors.append(error_msg)
            try:
                logger.critical(error_msg)
            except Exception:
                logging.critical("[CONFIG] %s", error_msg)
            self._setup_minimal_configuration()
        except Exception as fallback_error:
            logging.critical("[CONFIG] Complete configuration failure: %s", fallback_error)
            self._initialized = False

    def _setup_minimal_configuration(self) -> None:
        try:
            self._minimal_mode = True
            if not hasattr(self, 'service_availability'):
                self.service_availability = type('MinimalServiceAvailability', (), {
                    'is_available': lambda self, service: False,
                    'get_available_services': lambda self: {},
                    'refresh': lambda self, force=False, db_config=None: None,
                    'get_service_details': lambda self: {},
                    'get_service_status': lambda self, service: {
                        'available': False, 'status': 'Minimal mode - service check disabled'
                    },
                })()
            minimal_defaults = {
                'ENVIRONMENT': 'development',
                'LOG_LEVEL': 'INFO',
                'DEBUG': 'False',
                'PYTHON_SCRAPER_API_KEY': '',
                'REQUEST_SIGNING_SECRET': '',
                'ASPNET_BASE_URL': '',
            }
            for key, value in minimal_defaults.items():
                if key not in self.default_config or not self.default_config[key]:
                    self.default_config[key] = value
            self._initialized = True
            warning_msg = "Running with minimal configuration due to initialization failure"
            self._warnings.append(warning_msg)
            try:
                logger.warning(warning_msg)
            except Exception:
                logging.warning("[CONFIG] %s", warning_msg)
        except Exception as e:
            logging.critical("[CONFIG] Even minimal configuration failed: %s", e)
            self._initialized = False
            self._minimal_mode = True

    def _setup_configuration_fallbacks(self) -> None:
        try:
            self._validate_bootstrap_config()
        except Exception as e:
            warning_msg = f"Failed to validate bootstrap configuration: {e}"
            self._warnings.append(warning_msg)

    def _validate_bootstrap_config(self) -> None:
        try:
            if self.is_production():
                api_key = self.get('PYTHON_SCRAPER_API_KEY')
                secret = self.get('REQUEST_SIGNING_SECRET')
                if not api_key:
                    self._errors.append("SECURITY: PYTHON_SCRAPER_API_KEY not set in production")
                if not secret:
                    self._errors.append("SECURITY: REQUEST_SIGNING_SECRET not set in production")
        except Exception as e:
            self._warnings.append(f"Bootstrap config validation failed: {e}")

    def _validate_critical_config(self) -> None:
        from config.settings import ConfigurationError

        critical_warnings = []
        critical_errors = []
        try:
            if self._test_mode:
                logger.debug("TEST MODE: Skipping bootstrap validation")
                return

            environment = self.get('ENVIRONMENT', 'development').lower()
            if environment in ('production', 'prod'):
                api_key = self.get('PYTHON_SCRAPER_API_KEY', '')
                secret = self.get('REQUEST_SIGNING_SECRET', '')
                if not api_key or len(api_key) < 32:
                    critical_errors.append('SECURITY: Production API key too short or missing')
                if not secret or len(secret) < 64:
                    critical_errors.append('SECURITY: Production signing secret too short or missing')

            aspnet_url = self.get('ASPNET_BASE_URL', '')
            if not aspnet_url:
                critical_errors.append('CRITICAL: ASP.NET Base URL not configured')
            elif not (aspnet_url.startswith('http://') or aspnet_url.startswith('https://')):
                critical_errors.append('CRITICAL: ASP.NET Base URL must start with http:// or https://')

            log_level = self.get('LOG_LEVEL', 'INFO').upper()
            valid_log_levels = ['DEBUG', 'INFO', 'WARNING', 'ERROR', 'CRITICAL']
            if log_level not in valid_log_levels:
                critical_warnings.append(f'LOG: Invalid log level "{log_level}", using INFO')
                self.default_config['LOG_LEVEL'] = 'INFO'

        except Exception as validation_error:
            critical_errors.append(f'SYSTEM: Configuration validation failed: {validation_error}')

        self._warnings.extend(critical_warnings)
        self._errors.extend(critical_errors)

        for warning in critical_warnings:
            try:
                logger.warning("CRITICAL: %s", warning)
            except Exception:
                logging.warning("[CONFIG] CRITICAL: %s", warning)

        for error in critical_errors:
            try:
                logger.error("CRITICAL: %s", error)
            except Exception:
                logging.error("[CONFIG] CRITICAL: %s", error)

        aspnet_errors = [e for e in critical_errors if 'ASP.NET Base URL' in e]
        if aspnet_errors:
            error_msg = (
                "FATAL: ASPNET_BASE_URL is not configured. This is REQUIRED bootstrap configuration. "
                "Set ASPNET_BASE_URL environment variable to the .NET backend URL."
            )
            try:
                logger.critical(error_msg)
            except Exception:
                logging.critical("[CONFIG] %s", error_msg)
            raise ConfigurationError(error_msg)

    # Startup logging

    def _log_startup_config(self) -> None:
        if os.environ.get("FIXTURE_EXTRACT_FROM_SERVICE") == "true":
            return

        def _safe_log(message, level='info'):
            try:
                if level == 'warning':
                    logger.warning(message)
                else:
                    logger.info(message)
            except Exception:
                logging.info("[CONFIG] %s", message)

        try:
            _safe_log("=== Scraper Service Configuration ===")
            try:
                _safe_log(f"Environment: {self.get('ENVIRONMENT', 'development')}")
                _safe_log(f"Debug Mode: {self.get_bool('DEBUG', False)}")
            except Exception as e:
                _safe_log(f"Environment info unavailable: {e}", 'warning')

            _safe_log("=== Bootstrap Configuration ===")
            try:
                _safe_log(f"ASP.NET Base URL: {self.get('ASPNET_BASE_URL', 'Not configured')}")
                _safe_log(f"Database Config Loaded: {self._db_config_loaded}")
            except Exception as e:
                _safe_log(f"Bootstrap URL info unavailable: {e}", 'warning')

            try:
                services = self.get_service_status()
                for service, available in services.items():
                    status = 'AVAILABLE' if available else 'UNAVAILABLE'
                    url = self.get(f'{service.upper()}_URL', 'Not configured')
                    if url and url != 'Not configured':
                        _safe_log(f"{service.title()}: {status} ({url})")
                    else:
                        _safe_log(f"{service.title()}: {status} (not configured)")
            except Exception as e:
                _safe_log(f"Service availability check failed: {e}", 'warning')

            _safe_log("=== AI/ML Configuration ===")
            try:
                _safe_log(f"LLM Model: {self.get('LLM_MODEL', 'Not configured')}")
                _safe_log(f"AI Features Available: {self.can_use_ai_features()}")
                _safe_log(f"Vector Search Available: {self.can_use_vector_search()}")
            except Exception as e:
                _safe_log(f"AI/ML configuration info unavailable: {e}", 'warning')

            _safe_log("=== Security Configuration ===")
            try:
                _safe_log(f"API Key Configured: {bool(self.get('PYTHON_SCRAPER_API_KEY'))}")
                _safe_log(f"Signing Secret Configured: {bool(self.get('REQUEST_SIGNING_SECRET'))}")
            except Exception as e:
                _safe_log(f"Security configuration info unavailable: {e}", 'warning')

            if self.has_warnings():
                _safe_log("=== Configuration Warnings ===", 'warning')
                for warning in self.get_warnings():
                    _safe_log(f"- {warning}", 'warning')

            _safe_log("=== Feature Capabilities ===")
            try:
                _safe_log("Basic Scraping: AVAILABLE")
                ai = "AVAILABLE" if self.can_use_ai_features() else "DISABLED (LLM not available)"
                _safe_log(f"AI Content Analysis: {ai}")
                vs = "AVAILABLE" if self.can_use_vector_search() else "DISABLED (Qdrant not available)"
                _safe_log(f"Vector Search: {vs}")
                cf = "AVAILABLE" if self.can_bypass_cloudflare() else "DISABLED (FlareSolverr not available)"
                _safe_log(f"Cloudflare Bypass: {cf}")
            except Exception as e:
                _safe_log(f"Feature capability info unavailable: {e}", 'warning')

            _safe_log("=== Configuration Complete ===")

        except Exception as e:
            # Best-effort: even the critical logger may be unavailable
            # (no handlers attached yet at very early boot); swallow so
            # configuration logging can never crash the service.
            try:
                logging.critical("[CONFIG] Configuration logging completely failed: %s", e)
            except Exception:
                pass
