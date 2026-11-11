"""In-memory fallback backend for VectorService.

Provides numpy + sklearn-based similarity search with JSON persistence so
the service can keep serving when Qdrant is unreachable. Used by
``VectorService`` in 'memory' mode and as the migration source when
Qdrant comes back online.
"""

import json
import logging
import time
from typing import Dict, List, Any
from datetime import datetime, timezone
from pathlib import Path

try:
    import numpy as np
    from sklearn.neighbors import NearestNeighbors
    NUMPY_AVAILABLE = True
except ImportError:
    NUMPY_AVAILABLE = False
    np = None
    NearestNeighbors = None

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)


class InMemoryVectorService:
    """In-memory fallback vector service using numpy and sklearn

    Provides similarity search when Qdrant is unavailable.
    Persists data to JSON for recovery after restarts.
    """

    def __init__(self, storage_dir: str = "./data/vector_storage"):
        self.storage_dir = Path(storage_dir)
        self.storage_dir.mkdir(parents=True, exist_ok=True)

        # Collection name -> {points: [], vectors: np.array, index: NearestNeighbors}
        self.collections: Dict[str, Dict[str, Any]] = {}

        # Track last save time for periodic persistence
        self.last_save_time = time.time()
        self.save_interval = 300  # Save every 5 minutes

        logger.info(f"InMemoryVectorService initialized with storage at {self.storage_dir}")

    def _get_collection_file(self, collection_name: str) -> Path:
        """Get the JSON file path for a collection"""
        return self.storage_dir / f"{collection_name}.json"

    async def load_collection(self, collection_name: str) -> bool:
        """Load a collection from disk"""
        try:
            file_path = self._get_collection_file(collection_name)
            if not file_path.exists():
                return False

            with open(file_path, 'r') as f:
                data = json.load(f)

            points = data.get('points', [])
            if not points:
                return False

            # Extract vectors
            vectors = []
            for point in points:
                if 'vector' in point and point['vector']:
                    vectors.append(point['vector'])

            if not vectors:
                return False

            # Create numpy array and index
            vectors_array = np.array(vectors, dtype=np.float32)

            # Use cosine similarity via NearestNeighbors
            index = NearestNeighbors(
                n_neighbors=min(10, len(vectors)),
                metric='cosine',
                algorithm='brute'
            )
            index.fit(vectors_array)

            self.collections[collection_name] = {
                'points': points,
                'vectors': vectors_array,
                'index': index,
                'vector_size': len(vectors[0]) if vectors else 0
            }

            logger.info(f"Loaded {len(points)} points for collection {collection_name} from disk")
            return True

        except (json.JSONDecodeError, KeyError, TypeError) as e:
            logger.error(f"Failed to load collection {collection_name}: {e}")
            return False
        except OSError as e:
            logger.error(f"Failed to read collection file {collection_name}: {e}")
            return False

    async def save_collection(self, collection_name: str) -> bool:
        """Save a collection to disk"""
        try:
            if collection_name not in self.collections:
                return False

            collection = self.collections[collection_name]
            points = collection['points']

            file_path = self._get_collection_file(collection_name)
            with open(file_path, 'w') as f:
                json.dump({
                    'points': points,
                    'vector_size': collection.get('vector_size', 0),
                    'updated_at': datetime.now(timezone.utc).isoformat()
                }, f)

            logger.debug(f"Saved {len(points)} points for collection {collection_name}")
            return True

        except OSError as e:
            logger.error(f"Failed to save collection {collection_name}: {e}")
            return False

    async def ensure_collection_exists(self, collection_name: str, vector_size: int) -> bool:
        """Ensure a collection exists in memory"""
        if collection_name not in self.collections:
            # Try to load from disk first
            loaded = await self.load_collection(collection_name)

            if not loaded:
                # Create new empty collection
                self.collections[collection_name] = {
                    'points': [],
                    'vectors': np.array([], dtype=np.float32).reshape(0, vector_size),
                    'index': None,
                    'vector_size': vector_size
                }
                logger.info(f"Created in-memory collection {collection_name} with vector size {vector_size}")

        return True

    async def upsert_point(self, collection_name: str, point_id: str, vector: List[float], payload: Dict[str, Any]) -> bool:
        """Insert or update a point in the collection"""
        try:
            if collection_name not in self.collections:
                await self.ensure_collection_exists(collection_name, len(vector))

            collection = self.collections[collection_name]
            points = collection['points']

            # Check if point already exists
            existing_idx = None
            for idx, point in enumerate(points):
                if point['id'] == point_id:
                    existing_idx = idx
                    break

            new_point = {
                'id': point_id,
                'vector': vector,
                'payload': payload
            }

            if existing_idx is not None:
                # Update existing point
                points[existing_idx] = new_point
            else:
                # Add new point
                points.append(new_point)

            # Rebuild index
            await self._rebuild_index(collection_name)

            # Periodic save
            if time.time() - self.last_save_time > self.save_interval:
                await self.save_collection(collection_name)
                self.last_save_time = time.time()

            return True

        except (ValueError, KeyError, TypeError) as e:
            logger.error(f"Failed to upsert point in {collection_name}: {e}")
            return False

    async def _rebuild_index(self, collection_name: str):
        """Rebuild the nearest neighbors index for a collection.
        Builds the new index before swapping it in, so the old index remains
        available for queries until the new one is ready.
        """
        try:
            collection = self.collections[collection_name]
            points = collection['points']

            if not points:
                collection['vectors'] = np.array([], dtype=np.float32).reshape(
                    0, collection.get('vector_size', 0)
                )
                collection['index'] = None
                return

            vectors = np.array([p['vector'] for p in points], dtype=np.float32)

            n_neighbors = min(10, len(vectors))
            new_index = NearestNeighbors(
                n_neighbors=n_neighbors,
                metric='cosine',
                algorithm='brute'
            )
            new_index.fit(vectors)

            collection['vectors'] = vectors
            collection['index'] = new_index

        except (ValueError, RuntimeError) as e:
            logger.error(f"Failed to rebuild index for {collection_name}: {e}")

    async def search(self, collection_name: str, query_vector: List[float], limit: int = 10,
                    score_threshold: float = 0.0, filters: Dict[str, Any] = None) -> List[Dict[str, Any]]:
        """Search for similar vectors in the collection"""
        try:
            if collection_name not in self.collections:
                await self.load_collection(collection_name)

            if collection_name not in self.collections:
                return []

            collection = self.collections[collection_name]
            points = collection['points']
            index = collection['index']

            if not points or index is None:
                return []

            # Convert query to numpy array
            query_array = np.array([query_vector], dtype=np.float32)

            # Search
            k = min(limit, len(points))
            distances, indices = index.kneighbors(query_array, n_neighbors=k)

            # Convert distances to similarity scores (1 - cosine_distance)
            similarities = 1 - distances[0]

            # Build results
            results = []
            for idx, similarity in zip(indices[0], similarities):
                if similarity < score_threshold:
                    continue

                point = points[idx]

                # Apply filters if provided
                if filters and not self._match_filters(point['payload'], filters):
                    continue

                results.append({
                    'id': point['id'],
                    'score': float(similarity),
                    'payload': point['payload']
                })

            return results[:limit]

        except (ValueError, RuntimeError, KeyError) as e:
            logger.error(f"Failed to search in {collection_name}: {e}")
            return []

    def _match_filters(self, payload: Dict[str, Any], filters: Dict[str, Any]) -> bool:
        """Simple filter matching for in-memory search"""
        try:
            for key, value in filters.items():
                if isinstance(value, dict):
                    # Range filter
                    if 'gte' in value and payload.get(key, 0) < value['gte']:
                        return False
                    if 'lte' in value and payload.get(key, 0) > value['lte']:
                        return False
                elif isinstance(value, str):
                    # Exact match
                    if payload.get(key) != value:
                        return False
            return True
        except (KeyError, TypeError) as e:
            logger.warning(f"Filter matching failed: {e}", exc_info=True)
            return False

    async def get_collection_info(self, collection_name: str) -> Dict[str, Any]:
        """Get information about a collection"""
        if collection_name not in self.collections:
            await self.load_collection(collection_name)

        if collection_name not in self.collections:
            return {}

        collection = self.collections[collection_name]
        return {
            'name': collection_name,
            'points_count': len(collection['points']),
            'vector_size': collection.get('vector_size', 0),
            'distance': 'cosine',
            'mode': 'in_memory'
        }

    async def get_collection_items(self, collection_name: str, limit: int = 100) -> List[Dict[str, Any]]:
        """
        Get items from a collection with their vectors and payloads.

        Used for cross-collection operations like link creation.

        Args:
        collection_name: Name of the collection to retrieve items from
        limit: Maximum number of items to return

        Returns:
        List of dicts with 'id', 'vector', and 'payload' keys
        """
        try:
            if collection_name not in self.collections:
                await self.load_collection(collection_name)

            if collection_name not in self.collections:
                return []

            collection = self.collections[collection_name]
            points = collection['points']

            items = []
            for point in points[:limit]:
                items.append({
                    'id': point['id'],
                    'vector': point.get('vector', []),
                    'payload': point.get('payload', {})
                })

            return items

        except (KeyError, TypeError) as e:
            logger.error(f"Failed to get items from {collection_name}: {e}")
            return []

    async def list_collections(self) -> List[str]:
        """List all collections"""
        # Combine in-memory and on-disk collections
        collections = set(self.collections.keys())

        # Scan storage directory
        if self.storage_dir.exists():
            for file_path in self.storage_dir.glob("*.json"):
                collection_name = file_path.stem
                collections.add(collection_name)

        return list(collections)

    async def delete_point(self, collection_name: str, point_id: str) -> bool:
        """Delete a point from the collection"""
        try:
            if collection_name not in self.collections:
                return False

            collection = self.collections[collection_name]
            points = collection['points']

            # Find and remove point
            new_points = [p for p in points if p['id'] != point_id]

            if len(new_points) == len(points):
                return False  # Point not found

            collection['points'] = new_points

            # Rebuild index
            await self._rebuild_index(collection_name)

            return True

        except (ValueError, KeyError, RuntimeError) as e:
            logger.error(f"Failed to delete point from {collection_name}: {e}")
            return False

    async def save_all_collections(self):
        """Save all collections to disk"""
        for collection_name in self.collections.keys():
            await self.save_collection(collection_name)

    async def cleanup(self):
        """Cleanup and save all data"""
        await self.save_all_collections()
        logger.info("InMemoryVectorService cleaned up and saved all collections")
