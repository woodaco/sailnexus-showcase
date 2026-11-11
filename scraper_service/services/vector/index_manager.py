"""Qdrant collection / index lifecycle and CRUD operations.

Owns the Qdrant client connection bring-up, collection creation /
dimension reconciliation, point store/search/scroll/delete, export /
import, periodic reconnect-from-memory-mode, and dimension-mismatch
reindexing. Implemented as a mixin so methods continue to operate
against the ``VectorService`` instance state.

This module is a compatibility shim: the implementation has been split
into the ``services.vector.index_manager_parts`` sub-package
(lifecycle / collections / vector_ops / import_export / maintenance).
``IndexManagerMixin`` is composed from those leaves.
"""

from .index_manager_parts import IndexManagerMixin

__all__ = ["IndexManagerMixin"]
