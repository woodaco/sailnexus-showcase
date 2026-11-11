"""Qdrant client init / reconnect / memory→Qdrant migration / dimension reconcile."""

import asyncio
import time

import httpx

from ._common import (
    QDRANT_AVAILABLE,
    Distance,
    VectorParams,
    PointStruct,
    logger,
)


class LifecycleMixin:
    """Qdrant connection bring-up, reconnect loop, and collection
    dimension reconciliation."""

    async def _try_initialize_qdrant(self) -> bool:
        """Try to initialize Qdrant connection"""
        if not QDRANT_AVAILABLE:
            logger.warning("Qdrant client library not installed")
            return False

        if not self.qdrant_url:
            logger.warning("QDRANT_URL not configured")
            return False

        try:
            from qdrant_client import AsyncQdrantClient
            # Initialize Qdrant client
            self.qdrant_client = AsyncQdrantClient(url=self.qdrant_url)

            # Test connection
            await self.qdrant_client.get_collections()
            logger.info(f"Connected to Qdrant at {self.qdrant_url}")

            # NOTE: Collections are created later in initialize(), after the
            # LLM embedding test confirms the actual model dimension. This
            # prevents creating collections with the DB-configured dimension
            # (e.g. 768) only to have them recreated when the model returns
            # a different dimension (e.g. 4096).

            return True

        except (ConnectionError, OSError, httpx.HTTPError) as e:
            logger.warning(f"Failed to connect to Qdrant: {e}")
            self.qdrant_client = None
            return False
        except Exception as e:
            logger.warning(f"Unexpected error connecting to Qdrant: {e}", exc_info=True)
            self.qdrant_client = None
            return False

    def _start_reconnect_task(self):
        """Start background task to periodically check for Qdrant availability"""
        if self._qdrant_reconnect_task is None or self._qdrant_reconnect_task.done():
            self._qdrant_reconnect_task = asyncio.create_task(self._reconnect_loop())
            logger.info("Started Qdrant reconnection background task")

    async def _reconnect_loop(self):
        """Background task to periodically attempt Qdrant reconnection"""
        while self._mode == 'memory':
            try:
                await asyncio.sleep(self._reconnect_interval)

                # Check if it's time to retry
                current_time = time.time()
                if current_time - self._last_qdrant_check < self._reconnect_interval:
                    continue

                self._last_qdrant_check = current_time

                logger.info("Attempting to reconnect to Qdrant...")

                # Try to connect
                qdrant_success = await self._try_initialize_qdrant()

                if qdrant_success:
                    logger.info("Successfully reconnected to Qdrant - starting migration")
                    await self._migrate_memory_to_qdrant()
                    break

            except asyncio.CancelledError:
                logger.info("Qdrant reconnection task cancelled")
                break
            except (ConnectionError, OSError, httpx.HTTPError) as e:
                logger.error(f"Error in Qdrant reconnection loop: {e}")
                await asyncio.sleep(self._reconnect_interval)
            except Exception as e:
                logger.error(f"Unexpected error in Qdrant reconnection loop: {e}", exc_info=True)
                await asyncio.sleep(self._reconnect_interval)

    async def _migrate_memory_to_qdrant(self):
        """Migrate in-memory data to Qdrant when connection is restored"""
        try:
            if not self.memory_service or not self.qdrant_client:
                return

            logger.info("Migrating in-memory data to Qdrant...")

            # Get all collections from memory
            memory_collections = await self.memory_service.list_collections()

            migrated_count = 0
            for collection_name in memory_collections:
                try:
                    collection_info = await self.memory_service.get_collection_info(collection_name)

                    if collection_info.get('points_count', 0) == 0:
                        continue

                    # Get all points from memory
                    collection = self.memory_service.collections.get(collection_name)
                    if not collection:
                        continue

                    points = collection['points']

                    # Convert to Qdrant points
                    qdrant_points = []
                    for point in points:
                        qdrant_point = PointStruct(
                            id=point['id'],
                            vector=point['vector'],
                            payload=point['payload']
                        )
                        qdrant_points.append(qdrant_point)

                    # Upsert to Qdrant
                    if qdrant_points:
                        await self.qdrant_client.upsert(
                            collection_name=collection_name,
                            points=qdrant_points
                        )
                        migrated_count += len(qdrant_points)
                        logger.info(f"Migrated {len(qdrant_points)} points from {collection_name}")

                except (ConnectionError, httpx.HTTPError, ValueError, KeyError) as e:
                    logger.error(f"Failed to migrate collection {collection_name}: {e}")

            # Switch mode to Qdrant
            self._mode = 'qdrant'
            logger.info(f"Migration complete - switched to Qdrant mode ({migrated_count} total points migrated)")

            # Clean up memory service
            await self.memory_service.cleanup()
            self.memory_service = None

        except (ConnectionError, httpx.HTTPError, ValueError) as e:
            logger.error(f"Error during migration to Qdrant: {e}")
    # Keep running in memory mode if migration fails

    async def _ensure_collections_exist(self):
        """Ensure all required collections exist in Qdrant with correct dimensions.

        For each collection:
        - If missing → create with correct embedding dimension
        - If exists but dimension mismatches → delete and recreate (auto-recovery)
        - If exists and dimensions match → skip
        """
        for data_type, collection_name in self.collections.items():
            # Special handling for visited_urls - uses minimal vector size (key-value storage)
            if data_type == 'visited_urls':
                expected_size = 1
            else:
                expected_size = self.embedding_dimension

            try:
                collection_info = await self.qdrant_client.get_collection(collection_name)
                existing_size = collection_info.config.params.vectors.size

                if existing_size != expected_size:
                    points_count = collection_info.points_count

                    if points_count == 0:
                        # Empty collection — safe to recreate with new dimension
                        logger.info(
                            f"Empty collection '{collection_name}' has dimension "
                            f"{existing_size} but model expects {expected_size}. "
                            f"Recreating (no data loss)."
                        )
                        try:
                            await self.qdrant_client.delete_collection(collection_name)
                        except Exception as del_exc:
                            logger.debug(
                                "Empty-collection dim-mismatch delete of '%s' failed; create_collection will surface the real error: %s",
                                collection_name, del_exc,
                            )
                        await self.qdrant_client.create_collection(
                            collection_name=collection_name,
                            vectors_config=VectorParams(
                                size=expected_size,
                                distance=Distance.COSINE
                            )
                        )
                        logger.info(
                            f"Recreated empty collection '{collection_name}' "
                            f"with vector size {expected_size}"
                        )
                    else:
                        # Collection has data — DO NOT auto-delete.
                        # Admin must explicitly reindex via POST /api/v1/semantic/reindex
                        logger.warning(
                            f"DIMENSION MISMATCH for '{collection_name}': "
                            f"existing={existing_size}, expected={expected_size} "
                            f"(model={self.embedding_model}), "
                            f"{points_count} points at risk. "
                            f"Will NOT auto-delete. Use POST /api/v1/semantic/reindex "
                            f"to recreate after confirming the model change."
                        )
                        # Adjust embedding_dimension to match existing data so new
                        # embeddings are compatible until admin reindexes.
                        if data_type != 'visited_urls':
                            logger.info(
                                f"Adjusting embedding_dimension from "
                                f"{self.embedding_dimension} to {existing_size} "
                                f"to match existing collection data."
                            )
                            self.embedding_dimension = existing_size
                else:
                    logger.debug(f"Collection '{collection_name}' exists with correct dimension {existing_size}")

            except Exception:
                # Collection doesn't exist - create it
                try:
                    await self.qdrant_client.create_collection(
                        collection_name=collection_name,
                        vectors_config=VectorParams(
                            size=expected_size,
                            distance=Distance.COSINE
                        )
                    )
                    logger.info(f"Created collection '{collection_name}' with vector size {expected_size}")
                except (ConnectionError, httpx.HTTPError, ValueError) as e:
                    logger.error(f"Failed to create collection '{collection_name}': {e}")
