"""Export / import of vector collections (Qdrant or in-memory)."""

from typing import Any, Dict, List
from datetime import datetime, timezone

from ._common import PointStruct, logger


class ImportExportMixin:
    """Serialize a collection to a portable dict and re-import it."""

    # ── Export / Import ─────────────────────────────────────────────────

    async def export_collection(self, collection_name: str, format: str = "json") -> dict:
        """Export a vector collection to a serializable format.

        Scrolls through all points in the collection (Qdrant or in-memory)
        and returns a dict containing metadata and the full list of points
        with their vectors and payloads.

        Args:
        collection_name: Name of the collection to export.
        format: Output format. Currently only "json" is supported.

        Returns:
        Dict with keys: collection_name, format, point_count, vector_size,
        mode, exported_at, and points (list of {id, vector, payload}).
        """
        try:
            export_data: Dict[str, Any] = {
                "collection_name": collection_name,
                "format": format,
                "point_count": 0,
                "vector_size": 0,
                "mode": self._mode,
                "exported_at": datetime.now(timezone.utc).isoformat(),
                "points": []
            }

            if self._mode == 'qdrant' and self.qdrant_client:
                # Scroll through all points in the Qdrant collection
                all_points: List[Dict[str, Any]] = []
                offset = None
                batch_size = 256

                while True:
                    scroll_result = await self.qdrant_client.scroll(
                        collection_name=collection_name,
                        limit=batch_size,
                        offset=offset,
                        with_payload=True,
                        with_vectors=True
                    )
                    points_batch, next_offset = scroll_result

                    for point in points_batch:
                        vector = point.vector
                        # Handle named vectors (dict) vs flat vector (list)
                        if isinstance(vector, dict):
                            vector = {k: list(v) if hasattr(v, '__iter__') else v for k, v in vector.items()}
                        elif hasattr(vector, 'tolist'):
                            vector = vector.tolist()
                        elif isinstance(vector, (list, tuple)):
                            vector = list(vector)

                        all_points.append({
                            "id": str(point.id),
                            "vector": vector,
                            "payload": dict(point.payload) if point.payload else {}
                        })

                    if next_offset is None:
                        break
                    offset = next_offset

                export_data["points"] = all_points
                export_data["point_count"] = len(all_points)

                # Get vector size from collection info
                try:
                    info = await self.get_collection_info(collection_name)
                    export_data["vector_size"] = info.get("vector_size", 0)
                except Exception:
                    if all_points and isinstance(all_points[0].get("vector"), list):
                        export_data["vector_size"] = len(all_points[0]["vector"])

            elif self._mode == 'memory' and self.memory_service:
                # Export from in-memory storage
                if collection_name in self.memory_service.collections:
                    collection = self.memory_service.collections[collection_name]
                    points = collection.get("points", [])

                    serialized_points = []
                    for point in points:
                        vector = point.get("vector", [])
                        if hasattr(vector, 'tolist'):
                            vector = vector.tolist()
                        serialized_points.append({
                            "id": str(point["id"]),
                            "vector": list(vector),
                            "payload": point.get("payload", {})
                        })

                    export_data["points"] = serialized_points
                    export_data["point_count"] = len(serialized_points)
                    export_data["vector_size"] = collection.get("vector_size", 0)
                else:
                    # Try loading from disk
                    loaded = await self.memory_service.load_collection(collection_name)
                    if loaded and collection_name in self.memory_service.collections:
                        # Recurse after loading
                        return await self.export_collection(collection_name, format)

            logger.info(
                f"Exported collection {collection_name}: {export_data['point_count']} points, "
                f"vector_size={export_data['vector_size']}, mode={self._mode}"
            )
            return export_data

        except Exception as e:
            logger.error(f"Failed to export collection {collection_name}: {e}", exc_info=True)
            return {
                "collection_name": collection_name,
                "format": format,
                "point_count": 0,
                "vector_size": 0,
                "mode": self._mode,
                "exported_at": datetime.now(timezone.utc).isoformat(),
                "points": [],
                "error": str(e)
            }

    async def import_collection(self, collection_name: str, data: dict) -> bool:
        """Import a previously exported collection.

        Validates the data structure, then upserts all points into the
        target collection (Qdrant or in-memory) in batches.

        Args:
        collection_name: Name of the target collection.
        data: Dict with keys matching the export_collection output format.
        Must contain 'points' (list) and 'vector_size' (int).

        Returns:
        True if import succeeded, False otherwise.
        """
        try:
            # Validate required fields
            points = data.get("points")
            vector_size = data.get("vector_size", 0)

            if not isinstance(points, list):
                logger.error(f"Import data for {collection_name} missing or invalid 'points' field")
                return False

            if not points:
                logger.warning(f"Import data for {collection_name} contains no points")
                return True  # Nothing to import is not an error

            if vector_size <= 0 and points:
                # Infer vector size from first point
                first_vector = points[0].get("vector", [])
                if isinstance(first_vector, list):
                    vector_size = len(first_vector)
                if vector_size <= 0:
                    logger.error(f"Cannot determine vector_size for import into {collection_name}")
                    return False

            batch_size = 100
            imported_count = 0

            if self._mode == 'qdrant' and self.qdrant_client:
                # Ensure collection exists with correct dimensions
                try:
                    await self.qdrant_client.get_collection(collection_name)
                except Exception:
                    # Collection doesn't exist - create it
                    await self.create_collection(collection_name, vector_size, "cosine")

                # Upsert points in batches
                for i in range(0, len(points), batch_size):
                    batch = points[i:i + batch_size]
                    qdrant_points = []
                    for point_data in batch:
                        point_id = point_data.get("id", "")
                        vector = point_data.get("vector", [])
                        payload = point_data.get("payload", {})

                        # Try to use numeric ID if possible
                        try:
                            numeric_id = int(point_id)
                            qdrant_points.append(PointStruct(
                                id=numeric_id, vector=vector, payload=payload
                            ))
                        except (ValueError, TypeError):
                            qdrant_points.append(PointStruct(
                                id=point_id, vector=vector, payload=payload
                            ))

                    await self.qdrant_client.upsert(
                        collection_name=collection_name,
                        points=qdrant_points
                    )
                    imported_count += len(batch)

            elif self._mode == 'memory' and self.memory_service:
                # Ensure collection exists
                await self.memory_service.ensure_collection_exists(collection_name, vector_size)

                # Replace collection points wholesale for efficiency
                new_points = []
                for point_data in points:
                    new_points.append({
                        "id": str(point_data.get("id", "")),
                        "vector": point_data.get("vector", []),
                        "payload": point_data.get("payload", {})
                    })

                self.memory_service.collections[collection_name]["points"] = new_points
                await self.memory_service._rebuild_index(collection_name)
                await self.memory_service.save_collection(collection_name)
                imported_count = len(new_points)

            else:
                logger.error(f"Vector service not initialized - cannot import into {collection_name}")
                return False

            logger.info(f"Imported {imported_count} points into collection {collection_name}")
            return True

        except Exception as e:
            logger.error(f"Failed to import collection {collection_name}: {e}", exc_info=True)
            return False
