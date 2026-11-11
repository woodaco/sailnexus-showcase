"""
Qdrant Integration Service
 integration service that connects all layers with Qdrant vector database capabilities.
Provides vector operations, semantic search, and intelligence across the entire scraping pipeline.
"""

from typing import Dict, TYPE_CHECKING

# These don't have circular import issues
from vector.pattern_learning_service import PatternLearningService
from vector.content_similarity_engine import ContentSimilarityEngine
from vector.knowledge_graph_builder import KnowledgeGraphBuilder
from vector.vector_optimization_service import VectorOptimizationService

from ._shared import QdrantCollection
from .collections_def import CollectionsDefMixin
from .setup import SetupMixin
from .indexing import IndexingMixin
from .search_helpers import SearchAndUtilsMixin

if TYPE_CHECKING:
    from services.vector_service import VectorService


class QdrantIntegrationService(
    CollectionsDefMixin,
    SetupMixin,
    IndexingMixin,
    SearchAndUtilsMixin,
):
    """
    Qdrant integration service that provides vector operations
    across all layers of the scraping architecture.
    """

    def __init__(self, vector_service: "VectorService"):
        self.vector_service = vector_service

        # Initialize layer services
        self.pattern_learning = PatternLearningService(vector_service=vector_service)
        self.similarity_engine = ContentSimilarityEngine(vector_service=vector_service)
        self.knowledge_graph = KnowledgeGraphBuilder(vector_service=vector_service)
        self.vector_optimizer = VectorOptimizationService(vector_service=vector_service)

        # Collection definitions are built lazily in initialize()
        # after VectorService is initialized and the real embedding dimension is known.
        self.collections: Dict[str, QdrantCollection] = {}

        # Integration metrics
        self.metrics = {
            'total_integrations': 0,
            'successful_operations': 0,
            'failed_operations': 0,
            'avg_operation_time_ms': 0,
            'collections_managed': 0,
            'vectors_indexed': 0,
            'semantic_searches': 0,
            'similarity_comparisons': 0,
            'pattern_matches': 0,
            'knowledge_graph_operations': 0
        }

        self.integration_history = []
