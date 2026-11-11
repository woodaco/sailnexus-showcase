"""Sub-package for the ``api.semantic_routes`` module.

Split into three leaves:
- ``_shared`` — router, logger, ``semantic_service`` global, dependency,
  and ``initialize_semantic_service``.
- ``cf_routes`` — collaborative-filtering endpoints.
- ``embedding_routes`` — vector embedding / similarity / reindex endpoints.

Importers should continue to use ``api.semantic_routes`` as the public
entry point; this package only exists so each leaf concern lives in its
own file.
"""

# Importing the route modules registers their endpoints on the shared router.
from . import _shared  # noqa: F401
from . import cf_routes  # noqa: F401
from . import embedding_routes  # noqa: F401

from ._shared import (
    router,
    semantic_service,
    get_semantic_service,
    initialize_semantic_service,
    logger,
)

__all__ = [
    "router",
    "semantic_service",
    "get_semantic_service",
    "initialize_semantic_service",
    "logger",
]
