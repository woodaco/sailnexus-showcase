"""Sub-package splitting ``IndexManagerMixin`` into focused leaves.

Each leaf is a mixin operating on the same ``VectorService`` instance
state (``self.qdrant_client``, ``self.collections``, ``self._mode``,
``self.memory_service``, ``self.embedding_dimension``,
``self.embedding_model``, ``self._qdrant_resilient_executor``,
``self._qdrant_reconnect_task``, ``self._reconnect_interval``,
``self._last_qdrant_check``).

Leaves:
- ``LifecycleMixin`` — Qdrant client init / reconnect / memory→Qdrant
  migration / dimension reconciliation on collection bring-up.
- ``CollectionsCRUDMixin`` — list/create/info/stats.
- ``VectorOpsMixin`` — store/search points (with resilient executor).
- ``ImportExportMixin`` — export_collection / import_collection.
- ``MaintenanceMixin`` — cleanup_old_embeddings + validate/reindex.

Composed into the public ``IndexManagerMixin`` via multiple inheritance
so existing call sites (``services.vector_service.VectorService``) need
no changes.
"""

from .lifecycle import LifecycleMixin
from .collections import CollectionsCRUDMixin
from .vector_ops import VectorOpsMixin
from .import_export import ImportExportMixin
from .maintenance import MaintenanceMixin


class IndexManagerMixin(
    LifecycleMixin,
    CollectionsCRUDMixin,
    VectorOpsMixin,
    ImportExportMixin,
    MaintenanceMixin,
):
    """Qdrant lifecycle + collection CRUD + vector store/search.

    Composed mixin — see ``index_manager_parts`` package for leaf modules.
    """


__all__ = [
    "IndexManagerMixin",
    "LifecycleMixin",
    "CollectionsCRUDMixin",
    "VectorOpsMixin",
    "ImportExportMixin",
    "MaintenanceMixin",
]
