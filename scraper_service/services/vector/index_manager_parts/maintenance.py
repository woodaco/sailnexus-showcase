"""Maintenance: cleanup old embeddings + dimension validate / reindex."""

import time
from typing import Any, Dict
from datetime import datetime, timedelta, timezone

from qdrant_client.http.exceptions import ResponseHandlingException, UnexpectedResponse

from ._common import (
    Distance,
    VectorParams,
    Filter,
    FieldCondition,
    logger,
)

_QDRANT_ERRORS = (ResponseHandlingException, UnexpectedResponse, ConnectionError, OSError)


class MaintenanceMixin:
    """Periodic cleanup and dimension reconciliation helpers."""

    # ── Maintenance ─────────────────────────────────────────────────────

    async def cleanup_old_embeddings(self, days_old: int = 30) -> int:
        """Clean up old embeddings to save space"""
        cutoff_date = datetime.now(timezone.utc) - timedelta(days=days_old)
        cutoff_iso = cutoff_date.isoformat()
        deleted_count = 0

        try:
            if self._mode == 'qdrant' and self.qdrant_client:
                # Use Qdrant scroll feature
                for collection_name in self.collections.values():
                    try:
                        # Use scroll to find points with old created_at timestamps
                        scroll_result = await self.qdrant_client.scroll(
                            collection_name=collection_name,
                            scroll_filter=Filter(
                                must=[
                                    FieldCondition(
                                        key="created_at",
                                        range={"lt": cutoff_iso}
                                    )
                                ]
                            ),
                            limit=1000,
                            with_payload=False
                        )

                        if scroll_result[0]:  # points found
                            point_ids = [point.id for point in scroll_result[0]]

                            # Delete old points in batches
                            batch_size = 100
                            for i in range(0, len(point_ids), batch_size):
                                batch_ids = point_ids[i:i + batch_size]
                                await self.qdrant_client.delete(
                                    collection_name=collection_name,
                                    points_selector=batch_ids
                                )
                                deleted_count += len(batch_ids)

                            logger.info(f"Cleaned up {len(point_ids)} old embeddings from {collection_name}")
                        else:
                            logger.debug(f"No old embeddings found in {collection_name}")

                    except _QDRANT_ERRORS as e:
                        logger.error(f"Failed to cleanup {collection_name}: {e}")

            elif self._mode == 'memory' and self.memory_service:
                # Simple in-memory cleanup
                for collection_name in self.collections.values():
                    try:
                        if collection_name not in self.memory_service.collections:
                            continue

                        collection = self.memory_service.collections[collection_name]
                        points = collection['points']

                        # Filter out old points
                        new_points = []
                        for point in points:
                            created_at_str = point['payload'].get('created_at', '')
                            if created_at_str:
                                try:
                                    created_at = datetime.fromisoformat(created_at_str)
                                    if created_at >= cutoff_date:
                                        new_points.append(point)
                                    else:
                                        deleted_count += 1
                                except (ValueError, TypeError):
                                    new_points.append(point)  # Keep if can't parse date
                            else:
                                new_points.append(point)  # Keep if no date

                        if len(new_points) < len(points):
                            collection['points'] = new_points
                            await self.memory_service._rebuild_index(collection_name)
                            await self.memory_service.save_collection(collection_name)
                            logger.info(f"Cleaned up {len(points) - len(new_points)} old embeddings from {collection_name}")

                    except (KeyError, AttributeError, OSError) as e:
                        logger.error(f"Failed to cleanup {collection_name}: {e}")

            logger.info(f"Total cleanup: removed {deleted_count} old embeddings ({days_old}+ days old)")
            return deleted_count

        except (*_QDRANT_ERRORS, AttributeError) as e:
            logger.error(f"Error during cleanup: {e}")
            return deleted_count

    async def validate_collection_dimensions(self, collection_name: str) -> Dict[str, Any]:
        """Check if collection dimensions match the current embedding model dimensions"""
        try:
            info = await self.get_collection_info(collection_name)
            if not info:
                return {'valid': False, 'error': 'Collection not found', 'collection': collection_name}

            collection_dim = info.get('vector_size', 0)
            expected_dim = self.embedding_dimension

            return {
                'valid': collection_dim == expected_dim,
                'collection': collection_name,
                'collection_dimension': collection_dim,
                'expected_dimension': expected_dim,
                'model': self.embedding_model,
                'points_count': info.get('points_count', 0),
                'mode': info.get('mode', self._mode)
            }
        except (*_QDRANT_ERRORS, AttributeError, KeyError) as e:
            return {'valid': False, 'error': str(e), 'collection': collection_name}

    async def validate_and_reindex_collection(self, collection_name: str) -> Dict[str, Any]:
        """Validate collection dimensions and reindex if mismatched"""
        try:
            validation = await self.validate_collection_dimensions(collection_name)

            if validation.get('valid', False):
                return {
                    'action': 'none',
                    'message': 'Collection dimensions match current model',
                    **validation
                }

            points_count = validation.get('points_count', 0)
            logger.warning(
                f"Dimension mismatch for {collection_name}: "
                f"collection={validation.get('collection_dimension')} vs model={validation.get('expected_dimension')}. "
                f"Recreating collection ({points_count} points will be lost)."
            )

            if self._mode == 'qdrant' and self.qdrant_client:
                temp_name = f"{collection_name}_rebuild_{int(time.time())}"
                try:
                    await self.qdrant_client.create_collection(
                        collection_name=temp_name,
                        vectors_config=VectorParams(
                            size=self.embedding_dimension,
                            distance=Distance.COSINE,
                        )
                    )
                    try:
                        await self.qdrant_client.delete_collection(collection_name)
                    except _QDRANT_ERRORS as del_exc:
                        logger.debug(
                            "Old collection '%s' delete skipped during rebuild: %s",
                            collection_name, del_exc,
                        )
                    try:
                        await self.qdrant_client.delete_collection(temp_name)
                    except _QDRANT_ERRORS as del_exc:
                        logger.debug(
                            "Temp collection '%s' delete skipped during rebuild: %s",
                            temp_name, del_exc,
                        )
                    await self.create_collection(collection_name, self.embedding_dimension)
                except (*_QDRANT_ERRORS, AttributeError) as rebuild_err:
                    logger.error(
                        f"Failed to rebuild collection '{collection_name}': {rebuild_err}. "
                        f"Keeping existing collection."
                    )
                    try:
                        await self.qdrant_client.delete_collection(temp_name)
                    except _QDRANT_ERRORS as del_exc:
                        logger.debug(
                            "Temp collection '%s' cleanup after failed rebuild skipped: %s",
                            temp_name, del_exc,
                        )
                    return {
                        'action': 'error',
                        'error': f'Rebuild failed: {rebuild_err}',
                    }
            elif self._mode == 'memory' and self.memory_service:
                old_collection = self.memory_service.collections.get(collection_name)
                try:
                    if collection_name in self.memory_service.collections:
                        del self.memory_service.collections[collection_name]
                    await self.memory_service.ensure_collection_exists(collection_name, self.embedding_dimension)
                except (KeyError, AttributeError, OSError) as rebuild_err:
                    logger.error(f"Failed to rebuild in-memory collection '{collection_name}': {rebuild_err}")
                    if old_collection is not None:
                        self.memory_service.collections[collection_name] = old_collection
                    return {
                        'action': 'error',
                        'error': f'Rebuild failed: {rebuild_err}',
                    }

            return {
                'action': 'reindexed',
                'message': f'Collection recreated with dimension {self.embedding_dimension}',
                'points_lost': points_count,
                'new_dimension': self.embedding_dimension,
                'model': self.embedding_model
            }

        except (*_QDRANT_ERRORS, AttributeError, KeyError) as e:
            logger.error(f"Failed to validate/reindex {collection_name}: {e}")
            return {'action': 'error', 'error': str(e)}
