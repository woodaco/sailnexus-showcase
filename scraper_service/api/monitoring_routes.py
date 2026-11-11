"""Compatibility shim for the split ``api.monitoring_routes`` module.

The original 846-line file has been split into the
``api.monitoring_routes_pkg`` sub-package
(``_shared``, ``errors_performance``, ``health_basic``,
``hardening_tracing``, ``health_extras``). This shim re-exports the
public surface so existing imports continue to work unchanged. All
endpoint URL paths (``/monitoring/...``) are preserved verbatim.
"""

from api.monitoring_routes_pkg import router, logger  # noqa: F401

__all__ = ["router", "logger"]
