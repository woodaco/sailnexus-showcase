"""Collection CRUD: list / create / info / stats."""

from typing import Dict, List, Any

import httpx

from ._common import Distance, VectorParams, logger


class CollectionsCRUDMixin:
    """List collections, create collections, fetch info/stats."""

    # ── Collection CRUD ─────────────────────────────────────────────────

    async def list_collections(self) -> List[str]:
        """List all collections in the vector database"""
        try:
            if self._mode == 'qdrant' and self.qdrant_client:
                collections_info = await self.qdrant_client.get_collections()
                return [collection.name for collection in collections_info.collections]

            elif self._mode == 'memory' and self.memory_service:
                return await self.memory_service.list_collections()

            else:
                return []

        except (ConnectionError, httpx.HTTPError) as e:
            logger.error(f"Failed to list collections: {e}")
            return []

    async def create_collection(self, collection_name: str, vector_size: int, distance: str = "cosine") -> bool:
        """Create a new collection in the vector database"""
        try:
            if self._mode == 'qdrant' and self.qdrant_client:
                # Map distance string to Qdrant Distance enum
                distance_map = {
                    "cosine": Distance.COSINE,
                    "euclidean": Distance.EUCLID,
                    "dot": Distance.DOT
                }

                distance_metric = distance_map.get(distance.lower(), Distance.COSINE)

                await self.qdrant_client.create_collection(
                    collection_name=collection_name,
                    vectors_config=VectorParams(
                        size=vector_size,
                        distance=distance_metric
                    )
                )

                logger.info(f"Created Qdrant collection {collection_name} with vector size {vector_size}")
                return True

            elif self._mode == 'memory' and self.memory_service:
                # In-memory collections are created on-demand
                await self.memory_service.ensure_collection_exists(collection_name, vector_size)
                logger.info(f"Created in-memory collection {collection_name} with vector size {vector_size}")
                return True

            else:
                return False

        except (ConnectionError, httpx.HTTPError, ValueError) as e:
            logger.error(f"Failed to create collection {collection_name}: {e}")
            return False

    async def get_collection_info(self, collection_name: str) -> Dict[str, Any]:
        """Get information about a specific collection"""
        try:
            if self._mode == 'qdrant' and self.qdrant_client:
                collection_info = await self.qdrant_client.get_collection(collection_name)
                return {
                    'name': collection_name,
                    'points_count': collection_info.points_count,
                    'vector_size': collection_info.config.params.vectors.size,
                    'distance': collection_info.config.params.vectors.distance,
                    'status': collection_info.status,
                    'mode': 'qdrant'
                }

            elif self._mode == 'memory' and self.memory_service:
                return await self.memory_service.get_collection_info(collection_name)

            else:
                return {}

        except (ConnectionError, httpx.HTTPError, AttributeError, KeyError) as e:
            logger.error(f"Failed to get collection info for {collection_name}: {e}")
            return {}

    async def get_collection_stats(self) -> Dict[str, Any]:
        """Get statistics about all collections"""
        stats = {}
        for data_type, collection_name in self.collections.items():
            try:
                collection_info = await self.get_collection_info(collection_name)
                if collection_info:
                    stats[data_type] = collection_info
                else:
                    stats[data_type] = {'error': 'Collection not found'}
            except (ConnectionError, httpx.HTTPError, ValueError) as e:
                stats[data_type] = {'error': str(e)}

        return stats
