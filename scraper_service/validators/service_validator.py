"""Compatibility shim — :mod:`validators.service_validator` was split into
the :mod:`validators.service` sub-package. Re-exports the public symbols at
this module path.
"""

from models.enums import ServiceStatus

from .service import (
    ServiceCriticality,
    ServiceHealth,
    ServiceValidator,
    SystemHealth,
    get_service_validator,
    get_system_health,
    is_system_ready,
    start_monitoring,
    stop_monitoring,
    validate_startup,
)
from .service.types import _get_ssl_verify_setting  # noqa: F401
# Expose `config` so tests can patch `validators.service_validator.config`.
from config import config  # noqa: F401

__all__ = [
    "_get_ssl_verify_setting",
    "ServiceValidator",
    "ServiceStatus",
    "ServiceCriticality",
    "ServiceHealth",
    "SystemHealth",
    "get_service_validator",
    "validate_startup",
    "start_monitoring",
    "stop_monitoring",
    "get_system_health",
    "is_system_ready",
]
