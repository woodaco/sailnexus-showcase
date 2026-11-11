"""Dataclasses and enums for the service-validator split."""

import os
from dataclasses import asdict, dataclass
from datetime import datetime
from enum import Enum
from typing import Any, Dict, Optional

from models.enums import ServiceStatus


def _get_ssl_verify_setting() -> bool:
    """
    Get SSL verification setting based on environment.

    SECURITY: SSL verification is ENABLED by default in production.
    Only disable in development environments for self-signed certificates.
    """
    environment = os.environ.get('ENVIRONMENT', 'development').lower()
    is_development = environment in ('development', 'dev', 'local')

    if not is_development:
        return True

    ssl_verify_override = os.environ.get('SSL_VERIFY', '').lower()
    if ssl_verify_override in ('true', '1', 'yes'):
        return True

    return False


class ServiceCriticality(Enum):
    """Service criticality levels"""
    CRITICAL = "critical"        # Service cannot function without this
    IMPORTANT = "important"      # Service functionality is severely limited
    OPTIONAL = "optional"        # Service can function with reduced capabilities
    ENHANCEMENT = "enhancement"  # Service works fine without this


@dataclass
class ServiceHealth:
    """Service health information"""
    name: str
    status: ServiceStatus
    criticality: ServiceCriticality
    url: Optional[str]
    response_time_ms: Optional[float]
    last_check: datetime
    error_message: Optional[str]
    consecutive_failures: int
    recovery_attempts: int
    metadata: Dict[str, Any]

    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for JSON serialization"""
        data = asdict(self)
        data['status'] = self.status.value
        data['criticality'] = self.criticality.value
        data['last_check'] = self.last_check.isoformat()
        return data


@dataclass
class SystemHealth:
    """Overall system health"""
    overall_status: ServiceStatus
    services: Dict[str, ServiceHealth]
    last_update: datetime
    startup_complete: bool
    runtime_checks_enabled: bool

    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for JSON serialization"""
        return {
            'overall_status': self.overall_status.value,
            'services': {name: service.to_dict() for name, service in self.services.items()},
            'last_update': self.last_update.isoformat(),
            'startup_complete': self.startup_complete,
            'runtime_checks_enabled': self.runtime_checks_enabled
        }
