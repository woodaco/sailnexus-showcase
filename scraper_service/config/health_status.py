"""String-constant wrapper over the .NET HealthStatus enum.

The .NET ``HealthStatus`` enum surfaces values like ``Healthy``, ``Degraded``,
``Unhealthy`` as integers on the wire, but the Python side uses them as
PascalCase string constants in structured logs, SignalR payloads, and HTTP
responses. This module exposes those string values via a single
``health_status`` singleton so callers can write ``health_status.Healthy``
instead of repeating literal strings.

The values are loaded from the :class:`BootstrapPayload` at startup — the
``ConfigLoader`` calls :meth:`HealthStatusValues.load_from_bootstrap` after
validating the payload, which rebinds the class attributes from whatever
names the .NET backend reports. If the backend adds a new HealthStatus value,
it becomes available here on next restart without code changes.

Pre-Phase-1 this lived in ``integrations/enum_config_provider.py``. It was
moved here alongside the single :class:`ConfigLoader` and the 11 provider
files were deleted.
"""

from __future__ import annotations

from typing import Mapping


class HealthStatusValues:
    """Strongly-typed .NET HealthStatus values as Python string constants.

    The default values below are the canonical names as of the .NET
    HealthStatus enum at the time this module was written. They are
    overwritten at startup by :meth:`load_from_bootstrap` with whatever the
    backend actually reports, so callers that pin against a specific enum
    value (e.g. ``server.health_status == health_status.Healthy``) stay in
    sync across .NET and Python without a manual update.
    """

    Unknown: str = "Unknown"
    Healthy: str = "Healthy"
    Degraded: str = "Degraded"
    Warning: str = "Warning"
    Unhealthy: str = "Unhealthy"
    Disabled: str = "Disabled"
    Maintenance: str = "Maintenance"

    @classmethod
    def load_from_bootstrap(cls, enums: Mapping[str, Mapping[str, int]]) -> None:
        """Rebind class attributes from a bootstrap payload enums section.

        Accepts the ``enums`` sub-dict from :class:`EnumConfigSchema` — shape
        ``{enum_name: {value_name: int_value}}``. Looks up the ``HealthStatus``
        key and sets each value name as a string attribute whose value is the
        name itself (PascalCase). Missing keys are ignored.
        """
        health_status_enum = enums.get("HealthStatus", {})
        for name in health_status_enum.keys():
            setattr(cls, name, name)


# Module-level singleton. The attribute values default to the pre-Phase-1
# hardcoded constants and are rebound at startup once the ConfigLoader has
# loaded the bootstrap payload.
health_status = HealthStatusValues()
