"""Core :class:`Config` class — composes the configuration mixins and owns
the constructor that wires up the legacy flat-dict adapter.
"""

from typing import Any, Dict

from config.settings import (
    DEFAULT_CONFIG,
    ConfigurationError,
)

from .accessors import AccessorsMixin
from .init import InitMixin
from .loading import LoadingMixin
from .services_health import ServicesHealthMixin


class Config(LoadingMixin, InitMixin, AccessorsMixin, ServicesHealthMixin):
    """Centralized configuration management.

    In normal mode, all configuration is loaded from the .NET backend database.
    If the backend is unreachable, the service fails fast (no silent fallback).
    Test mode (PYTHON_TEST_MODE=true) uses defaults.py for offline development.
    """

    def __init__(self) -> None:
        self.default_config = dict(DEFAULT_CONFIG)
        self._warnings: list = []
        self._errors: list = []
        self._config_cache: Dict[str, Any] = {}
        self._db_config: Dict[str, Any] = {}
        self._db_config_loaded = False
        self._initialized = False
        self._minimal_mode = False
        self._test_mode = False
        self._using_fallback_config = False
        self._service_health_results: Dict[str, Any] = {}
        self._previous_service_status: Dict[str, bool] = {}

        self._test_mode = self._check_test_mode()

        try:
            self._initialize_configuration()
        except ConfigurationError:
            raise
        except Exception as e:
            self._handle_initialization_failure(e)
