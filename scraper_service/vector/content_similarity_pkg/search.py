"""Vector-search backends per content type + safe collection scroll helper."""
from __future__ import annotations

from typing import Any, Dict, List

import structlog

logger = structlog.get_logger(__name__)
class _SearchMixin:
    async def _find_similar_listings(
        self, content: str, embedding: List[float], limit: int, min_similarity: float
    ) -> List[Dict[str, Any]]:
        try:
            if self.vector_service.qdrant_client is None:
                return []
            search_response = await self.vector_service.qdrant_client.query_points(
                collection_name=self.vector_service.collections['sailboat_listings'],
                query=embedding,
                limit=limit,
                score_threshold=min_similarity,
                with_payload=True
            )

            results = []
            search_results = search_response.points if hasattr(search_response, 'points') else search_response
            for result in search_results:
                listing = {
                    'content': result.payload.get('listing_data', {}),
                    'url': result.payload.get('url', ''),
                    'similarity_score': result.score,
                    'content_type': 'listing',
                    'source_collection': 'sailboat_listings'
                }
                results.append(listing)

            return results

        except Exception as e:
            logger.error(f"Error finding similar listings: {e}")
            return []

    async def _find_similar_specifications(
        self, content: str, embedding: List[float], limit: int, min_similarity: float
    ) -> List[Dict[str, Any]]:
        try:
            if self.vector_service.qdrant_client is None:
                return []
            search_response = await self.vector_service.qdrant_client.query_points(
                collection_name=self.vector_service.collections['boat_specifications'],
                query=embedding,
                limit=limit,
                score_threshold=min_similarity,
                with_payload=True
            )
            search_results = search_response.points if hasattr(search_response, 'points') else search_response

            results = []
            for result in search_results:
                spec = {
                    'content': result.payload.get('spec_data', {}),
                    'boat_id': result.payload.get('boat_id', ''),
                    'similarity_score': result.score,
                    'content_type': 'specification',
                    'source_collection': 'boat_specifications'
                }
                results.append(spec)

            return results

        except Exception as e:
            logger.error(f"Error finding similar specifications: {e}")
            return []

    async def _find_similar_general_content(
        self, content: str, embedding: List[float], limit: int, min_similarity: float
    ) -> List[Dict[str, Any]]:
        try:
            all_results = []

            collections_to_search = ['sailboat_listings', 'boat_specifications', 'website_content']

            if self.vector_service.qdrant_client is None:
                return []

            for collection_name in collections_to_search:
                try:
                    collection_full_name = self.vector_service.collections.get(collection_name)
                    if not collection_full_name:
                        continue

                    search_response = await self.vector_service.qdrant_client.query_points(
                        collection_name=collection_full_name,
                        query=embedding,
                        limit=limit // len(collections_to_search) + 1,
                        score_threshold=min_similarity,
                        with_payload=True
                    )
                    search_results = search_response.points if hasattr(search_response, 'points') else search_response

                    for result in search_results:
                        item = {
                            'content': result.payload.get('data', result.payload),
                            'similarity_score': result.score,
                            'content_type': collection_name,
                            'source_collection': collection_full_name
                        }
                        all_results.append(item)

                except Exception as e:
                    logger.debug(f"Error searching collection {collection_name}: {e}")
                    continue

            all_results.sort(key=lambda x: x['similarity_score'], reverse=True)
            return all_results[:limit]

        except Exception as e:
            logger.error(f"Error finding similar general content: {e}")
            return []

    async def _get_collection_items_safe(self, collection_name: str, limit: int = 100) -> List[Dict[str, Any]]:
        """Safely get items from a collection, supporting both Qdrant and InMemory backends."""
        try:
            if hasattr(self.vector_service, 'get_collection_items'):
                return await self.vector_service.get_collection_items(collection_name, limit=limit)

            if hasattr(self.vector_service, 'qdrant_client') and self.vector_service.qdrant_client:
                scroll_result = await self.vector_service.qdrant_client.scroll(
                    collection_name=collection_name,
                    limit=limit,
                    with_payload=True,
                    with_vectors=True
                )

                items = []
                points = scroll_result[0] if isinstance(scroll_result, tuple) else scroll_result
                for point in points:
                    vector = point.vector if hasattr(point, 'vector') else []
                    if isinstance(vector, dict):
                        vector = list(vector.values())[0] if vector else []

                    items.append({
                        'id': str(point.id) if hasattr(point, 'id') else '',
                        'vector': list(vector) if vector else [],
                        'payload': dict(point.payload) if hasattr(point, 'payload') and point.payload else {}
                    })
                return items

            return []

        except Exception as e:
            logger.debug(f"Failed to get items from collection {collection_name}: {e}")
            return []
