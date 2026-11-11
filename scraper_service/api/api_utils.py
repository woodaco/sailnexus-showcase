"""Shared utility functions for API endpoint modules."""

from __future__ import annotations


def _is_initialization_complete() -> bool:
    """
    Check if service initialization is complete.

    This wrapper function allows tests to easily patch the initialization check
    without having to mock sys.modules['main'].

    The ``main`` import is intentionally local: ``main`` imports from
    ``api/`` during startup, so a top-level import here would cause a
    circular import. Re-importing inside the call adds negligible cost
    (``sys.modules`` cache hit after the first call) and keeps the
    dependency direction one-way.
    """
    try:
        from main import is_initialization_complete
        return is_initialization_complete()
    except ImportError:
        return False


__all__ = ["_is_initialization_complete"]
