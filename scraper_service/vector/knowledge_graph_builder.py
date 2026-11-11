"""
Knowledge Graph Builder

Builds semantic relationship graphs between scraped content.
Creates intelligent content relationships using vector similarity and domain knowledge.
"""

from typing import Any, Dict, List

from vector.knowledge_graph.nodes import NodesMixin
from vector.knowledge_graph.relationships import RelationshipsMixin
from vector.knowledge_graph.clusters_insights import ClustersInsightsMixin
from vector.knowledge_graph.spatial_temporal import SpatialTemporalMixin
from vector.knowledge_graph.query_utils import QueryUtilsMixin

import structlog

logger = structlog.get_logger(__name__)
class KnowledgeGraphBuilder(
    NodesMixin,
    RelationshipsMixin,
    ClustersInsightsMixin,
    SpatialTemporalMixin,
    QueryUtilsMixin,
):
    """Advanced knowledge graph construction with semantic relationships"""

    def __init__(self, vector_service=None):
        self.vector_service = vector_service
        self.relationship_types = {
            'similar_content': 0.8,
            'related_content': 0.6,
            'same_boat_model': 0.9,
            'same_manufacturer': 0.7,
            'similar_specifications': 0.75,
            'price_comparison': 0.65,
            'location_based': 0.5,
            'temporal_relationship': 0.4
        }
        self.knowledge_graph = {
            'nodes': {},
            'edges': {},
            'clusters': {},
            'insights': {}
        }
        self.graph_metrics = {
            'nodes_created': 0,
            'edges_created': 0,
            'clusters_identified': 0,
            'relationships_discovered': 0
        }
        self._initialized = False

    async def initialize(self) -> bool:
        """Initialize the knowledge graph builder"""
        try:
            if self._initialized:
                return True

            if self.vector_service:
                # Test vector service availability
                if hasattr(self.vector_service, 'qdrant_client') and self.vector_service.qdrant_client:
                    self._initialized = True
                    logger.info("Knowledge graph builder initialized successfully")
                    return True
                else:
                    logger.warning("Vector service not properly initialized - knowledge graph disabled")
                    return False
            else:
                logger.warning("No vector service provided - knowledge graph disabled")
                return False

        except Exception as e:
            logger.error(f"Failed to initialize knowledge graph builder: {e}")
            return False

    async def build_knowledge_graph(
        self,
        content_items: List[Dict[str, Any]],
        include_temporal: bool = True,
        include_spatial: bool = True
    ) -> Dict[str, Any]:
        """Build knowledge graph from content items"""
        try:
            logger.info(f"Building knowledge graph from {len(content_items)} content items")

            # Reset graph for new build
            self._reset_graph()

            # Step 1: Create nodes from content items
            await self._create_content_nodes(content_items)

            # Step 2: Discover semantic relationships
            await self._discover_semantic_relationships(content_items)

            # Step 3: Add domain-specific relationships
            await self._add_domain_specific_relationships(content_items)

            # Step 4: Build content clusters
            await self._build_content_clusters()

            # Step 5: Generate insights
            await self._generate_graph_insights()

            # Step 6: Add temporal relationships if requested
            if include_temporal:
                await self._add_temporal_relationships(content_items)

            # Step 7: Add spatial relationships if requested
            if include_spatial:
                await self._add_spatial_relationships(content_items)

            # Step 8: Optimize graph structure
            self._optimize_graph_structure()

            logger.info(f"Knowledge graph built: {self.graph_metrics['nodes_created']} nodes, {self.graph_metrics['edges_created']} edges")

            return {
                'graph': self.knowledge_graph,
                'metrics': self.graph_metrics,
                'summary': self._generate_graph_summary()
            }

        except Exception as e:
            logger.error(f"Failed to build knowledge graph: {e}")
            return {'error': str(e)}


__all__ = ["KnowledgeGraphBuilder"]
