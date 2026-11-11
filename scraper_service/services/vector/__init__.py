"""Vector service subpackage.

The public ``VectorService`` class is composed in
``services.vector_service`` from the leaf mixins exposed here:

- ``InMemoryVectorService`` — numpy/sklearn fallback backend
- ``EmbeddingsMixin`` — embedding lookup + search-text builders
- ``IndexManagerMixin`` — Qdrant lifecycle + collection CRUD
- ``DomainWritersMixin`` — per-data-type store/find adapters

Importers should continue to use ``services.vector_service`` as the
canonical entry point; this package only exists so each leaf concern
lives in its own file.
"""

from .memory_backend import InMemoryVectorService
from .embeddings import EmbeddingsMixin
from .index_manager import IndexManagerMixin
from .domain_writers import DomainWritersMixin

__all__ = [
    "InMemoryVectorService",
    "EmbeddingsMixin",
    "IndexManagerMixin",
    "DomainWritersMixin",
]
