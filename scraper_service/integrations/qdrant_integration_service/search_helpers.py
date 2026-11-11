"""Cross-layer semantic search, indexable-text builders, status, and cleanup."""

import time
from datetime import datetime, timezone
from typing import Any, Dict, List

from ._shared import IntegrationType, logger


class SearchAndUtilsMixin:
    """Mixin: ``semantic_search_across_layers`` + helper text builders + status/cleanup."""

    async def semantic_search_across_layers(
        self,
        query: str,
        search_types: List[IntegrationType],
        limit: int = 10
    ) -> Dict[str, Any]:
        """Perform semantic search across multiple collections/layers"""
        try:
            start_time = time.time()

            # Get query embedding
            query_embedding = await self.vector_service.get_embedding(query)
            if not query_embedding:
                raise Exception("Failed to create query embedding")

            results = {}

            # Search across requested integration types
            for search_type in search_types:
                if search_type == IntegrationType.CONTENT_INDEXING:
                    results['content'] = await self._search_content(query_embedding, limit)

                elif search_type == IntegrationType.PATTERN_MATCHING:
                    results['patterns'] = await self._search_patterns(query_embedding, limit)

                elif search_type == IntegrationType.SIMILARITY_SEARCH:
                    results['similar_items'] = await self._search_similar_content(query_embedding, limit)

                elif search_type == IntegrationType.KNOWLEDGE_GRAPH:
                    results['relationships'] = await self._search_relationships(query_embedding, limit)

                elif search_type == IntegrationType.SEMANTIC_CLUSTERING:
                    results['clusters'] = await self._search_clusters(query_embedding, limit)

                elif search_type == IntegrationType.DUPLICATE_DETECTION:
                    results['duplicates'] = await self._search_duplicates(query_embedding, limit)

            processing_time = (time.time() - start_time) * 1000

            # Update metrics
            self.metrics['semantic_searches'] += 1

            return {
                'success': True,
                'query': query,
                'results': results,
                'processing_time_ms': processing_time,
                'total_results': sum(len(v) for v in results.values() if isinstance(v, list))
            }

        except Exception as e:
            logger.error(f"Semantic search failed: {e}")
            return {
                'success': False,
                'query': query,
                'error': str(e),
                'results': {}
            }

    async def _search_content(self, query_embedding: List[float], limit: int) -> List[Dict[str, Any]]:
        """Search main content collection"""
        return await self.vector_service.search_similar_vectors(
            collection_name='sailboat_listings',
            query_vector=query_embedding,
            limit=limit
        )

    async def _search_patterns(self, query_embedding: List[float], limit: int) -> List[Dict[str, Any]]:
        """Search extraction patterns"""
        return await self.vector_service.search_similar_vectors(
            collection_name='extraction_patterns',
            query_vector=query_embedding,
            limit=limit
        )

    async def _search_similar_content(self, query_embedding: List[float], limit: int) -> List[Dict[str, Any]]:
        """Search for similar content using similarity engine"""
        return await self.similarity_engine.find_similar_content(
            query_embedding, limit=limit
        )

    async def _search_relationships(self, query_embedding: List[float], limit: int) -> List[Dict[str, Any]]:
        """Search knowledge graph relationships"""
        return await self.vector_service.search_similar_vectors(
            collection_name='entity_relationships',
            query_vector=query_embedding,
            limit=limit
        )

    async def _search_clusters(self, query_embedding: List[float], limit: int) -> List[Dict[str, Any]]:
        """Search content clusters"""
        return await self.vector_service.search_similar_vectors(
            collection_name='content_clusters',
            query_vector=query_embedding,
            limit=limit
        )

    async def _search_duplicates(self, query_embedding: List[float], limit: int) -> List[Dict[str, Any]]:
        """Search duplicate signatures"""
        return await self.vector_service.search_similar_vectors(
            collection_name='duplicate_signatures',
            query_vector=query_embedding,
            limit=limit
        )

    # Utility methods

    def _create_indexable_text(self, item: Dict[str, Any]) -> str:
        """Create text representation for embedding"""
        text_parts = []

        # Include key fields in order of importance
        important_fields = ['title', 'description', 'make', 'model', 'location', 'features']

        for field in important_fields:
            value = item.get(field)
            if value:
                if isinstance(value, list):
                    text_parts.append(' '.join(str(v) for v in value))
                else:
                    text_parts.append(str(value))

        # Add numeric fields as text
        numeric_fields = ['price', 'year', 'length', 'beam', 'draft']
        numeric_parts = []
        for field in numeric_fields:
            value = item.get(field)
            if value is not None:
                numeric_parts.append(f"{field}: {value}")

        if numeric_parts:
            text_parts.append(' '.join(numeric_parts))

        return ' '.join(text_parts)

    def _create_cluster_signature(self, item: Dict[str, Any], cluster_result: Dict[str, Any]) -> str:
        """Create cluster signature for embedding"""
        signature_parts = [
            f"cluster_type: {cluster_result.get('cluster_type', 'semantic')}",
            f"boat_type: {item.get('boat_type', 'unknown')}",
            f"price_range: {self._get_price_range(item.get('price'))}",
            f"size_category: {self._get_size_category(item.get('length'))}",
            f"location_region: {self._get_location_region(item.get('location'))}"
        ]

        return ' '.join(signature_parts)

    def _get_price_range(self, price: Any) -> str:
        """Get price range category"""
        if not price:
            return 'unknown'

        try:
            price_val = float(price)
            if price_val < 50000:
                return 'budget'
            elif price_val < 200000:
                return 'mid_range'
            elif price_val < 500000:
                return 'luxury'
            else:
                return 'super_luxury'
        except (ValueError, TypeError):
            return 'unknown'

    def _get_size_category(self, length: Any) -> str:
        """Get size category"""
        if not length:
            return 'unknown'

        try:
            length_val = float(length)
            if length_val < 30:
                return 'small'
            elif length_val < 50:
                return 'medium'
            elif length_val < 80:
                return 'large'
            else:
                return 'mega'
        except (ValueError, TypeError):
            return 'unknown'

    def _get_location_region(self, location: str) -> str:
        """Get location region"""
        if not location:
            return 'unknown'

        location_lower = location.lower()

        # Simple region mapping - would be more sophisticated in production
        if any(state in location_lower for state in ['fl', 'florida']):
            return 'southeast'
        elif any(state in location_lower for state in ['ca', 'california']):
            return 'west_coast'
        elif any(state in location_lower for state in ['ny', 'ct', 'ri', 'ma']):
            return 'northeast'
        else:
            return 'other'

    async def get_integration_status(self) -> Dict[str, Any]:
        """Get integration status"""
        try:
            # Get collection stats
            collection_stats = {}
            for collection_name in self.collections.keys():
                try:
                    stats = await self.vector_service.get_collection_info(collection_name)
                    collection_stats[collection_name] = stats
                except Exception as e:
                    collection_stats[collection_name] = {'error': str(e)}

            # Get component status
            component_status = {
                'vector_service': await self.vector_service.health_check(),
                'pattern_learning': self.pattern_learning.get_learning_statistics(),
                'similarity_engine': self.similarity_engine.get_similarity_metrics(),
                'knowledge_graph': self.knowledge_graph.get_graph_statistics(),
                'vector_optimizer': self.vector_optimizer.get_optimization_status()
            }

            return {
                'integration_status': 'active',
                'collections_managed': len(self.collections),
                'collection_stats': collection_stats,
                'component_status': component_status,
                'performance_metrics': self.metrics,
                'last_updated': datetime.now(timezone.utc).isoformat()
            }

        except Exception as e:
            logger.error(f"Failed to get integration status: {e}")
            return {
                'integration_status': 'error',
                'error': str(e)
            }

    async def cleanup_integration(self):
        """Cleanup integration resources"""
        try:
            logger.info("Cleaning up Qdrant integration")

            # Cleanup component services
            if hasattr(self.pattern_learning, 'cleanup'):
                await self.pattern_learning.cleanup()

            if hasattr(self.similarity_engine, 'cleanup'):
                await self.similarity_engine.cleanup()

            if hasattr(self.knowledge_graph, 'cleanup'):
                await self.knowledge_graph.cleanup()

            # Cleanup vector service
            await self.vector_service.cleanup()

            logger.info("Qdrant integration cleanup complete")

        except Exception as e:
            logger.error(f"Integration cleanup failed: {e}")
