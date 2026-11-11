"""``transport.router`` package — re-exports the legacy module surface.

The previous single-module ``transport/router.py`` was split into
``core``, ``error_classification``, and ``cold_start`` submodules.
External callers continue to ``from transport.router import ...``.
"""

from .core import LlmRouter, get_router, set_router

__all__ = [
    "LlmRouter",
    "get_router",
    "set_router",
]
