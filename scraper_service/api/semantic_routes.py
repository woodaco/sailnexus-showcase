"""Compatibility shim for the split ``api.semantic_routes`` module.

The original 880-line file has been split into the
``api.semantic_routes_pkg`` sub-package (``_shared``, ``cf_routes``,
``embedding_routes``). This shim re-exports the public surface so
existing imports continue to work unchanged.

``semantic_service`` is a mutable module-level global; we proxy attribute
access via ``__getattr__`` so callers that read it after
``initialize_semantic_service`` mutates it always see the live value.
"""

from api.semantic_routes_pkg import (  # noqa: F401
    router,
    get_semantic_service,
    initialize_semantic_service,
    logger,
)
from api.semantic_routes_pkg import _shared as _shared


def __getattr__(name):
    # Live-proxy ``semantic_service`` to the canonical module attribute on
    # ``_shared`` so callers that re-import after init see the new value.
    if name == "semantic_service":
        return _shared.semantic_service
    raise AttributeError(f"module {__name__!r} has no attribute {name!r}")


__all__ = [
    "router",
    "semantic_service",
    "get_semantic_service",
    "initialize_semantic_service",
    "logger",
]
