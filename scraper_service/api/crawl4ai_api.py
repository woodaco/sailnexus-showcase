"""Crawl4AI API orchestrator.

This file used to be a 2169-line monolith. Split into:
    api/crawl4ai/_shared.py           - module globals + helpers
    api/crawl4ai/session_scrapers.py  - scrape + URL discovery endpoints
    api/crawl4ai/session_lifecycle.py - session CRUD, health, meta endpoints

The public `router` (prefix=/api/v1, tag=scrape) and the public globals
(`active_sessions`, `scraping_tasks`, `update_orchestrator_reference`) keep
their original import paths so external code (admin_api, main.py, etc.)
needs no changes.
"""
import sys as _sys
import types as _types
from fastapi import APIRouter

from .crawl4ai import _shared
from .crawl4ai._shared import (
    logger,
    active_sessions,
    scraping_tasks,
    MAX_ACTIVE_SESSIONS,
    _evict_old_sessions,
    adaptive_orchestrator,
    update_orchestrator_reference,
    aspnet_client,
)
from .crawl4ai.session_scrapers import router as _scrapers_router
from .crawl4ai.session_scrapers import perform_extraction_with_mode  # noqa: F401  re-export for tests
from .crawl4ai.session_lifecycle import router as _lifecycle_router

router = APIRouter(prefix="/api/v1", tags=["scrape"])
router.include_router(_scrapers_router)
router.include_router(_lifecycle_router)


# ``engine`` is exposed here as a property-style alias for
# ``_shared.adaptive_orchestrator``. Tests patch ``api.crawl4ai_api.engine``
# (mock or None) and expect every endpoint to observe the change. We
# implement that by swapping in a custom module class so reads + writes on
# this attribute go through the shared module's global.
class _Crawl4AIApiModule(_types.ModuleType):
    """Custom module class so reads/writes of ``engine`` (used by tests
    that ``patch('api.crawl4ai_api.engine', ...)``) are forwarded to the
    shared module's ``adaptive_orchestrator`` global, which the actual
    endpoint handlers consult."""

    def __getattribute__(self, name):
        if name == "engine":
            return _shared.adaptive_orchestrator
        return super().__getattribute__(name)

    def __setattr__(self, name, value):
        if name == "engine":
            _shared.adaptive_orchestrator = value
            return
        super().__setattr__(name, value)

    def __delattr__(self, name):
        if name == "engine":
            # patch.__exit__ deletes the attribute it set; treat as a reset.
            _shared.adaptive_orchestrator = None
            return
        super().__delattr__(name)


_sys.modules[__name__].__class__ = _Crawl4AIApiModule

__all__ = [
    "router",
    "active_sessions",
    "scraping_tasks",
    "update_orchestrator_reference",
    "logger",
    "MAX_ACTIVE_SESSIONS",
    "_evict_old_sessions",
    "adaptive_orchestrator",
    "aspnet_client",
]
