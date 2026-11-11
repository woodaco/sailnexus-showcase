"""
Admin API endpoints for Python scraper service.
Provides system administration functions like reset, cleanup, and diagnostics.

This module is a compatibility shim: the implementation has been split
into the ``api.admin_api_pkg`` sub-package (``_shared``, ``_helpers``,
``reset_routes``, ``sessions_routes``, ``config_routes``,
``transport_capture_routes``). All endpoint URL paths
(``/api/v1/admin/...``) are preserved verbatim.
"""

from api.admin_api_pkg import router, logger, verify_admin_api_key  # noqa: F401
from api.admin_api_pkg._shared import ResetRequest, ResetResponse  # noqa: F401
from api.admin_api_pkg._helpers import (  # noqa: F401
    _clear_qdrant_collection,
    _clear_qdrant_collections,
    _clear_redis_cache,
    _clear_memory_caches,
    _get_qdrant_status,
    _get_redis_status,
    _get_memory_status,
)
# Expose `config` so tests can patch `api.admin_api.config`.
from config import config  # noqa: F401

__all__ = [
    "router",
    "logger",
    "verify_admin_api_key",
    "ResetRequest",
    "ResetResponse",
    "_clear_qdrant_collection",
    "_clear_qdrant_collections",
    "_clear_redis_cache",
    "_clear_memory_caches",
    "_get_qdrant_status",
    "_get_redis_status",
    "_get_memory_status",
    "config",
]
