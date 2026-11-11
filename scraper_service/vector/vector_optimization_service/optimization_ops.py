"""Bulk and per-collection optimization operations: memory, index, defrag, cleanup, create.

NOTE: this mixin contains two definitions for ``_optimize_collection_index``,
``_cleanup_old_vectors``, and ``_rebuild_collection_index`` — the second
definitions deliberately override the first to preserve the original module's
late-binding behavior. Do not remove the duplicates.
"""

import asyncio
import time
from datetime import datetime, timedelta, timezone
from typing import Any, Dict

from ._shared import Distance, UpdateStatus, VectorParams, logger, models


class OptimizationOpsMixin:
    """Mixin: optimize_all_collections, single-collection ops, create_optimized_collection."""

    async def optimize_all_collections(self, force: bool = False) -> Dict[str, Any]:
        """ optimization of all Qdrant collections"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                logger.warning("Vector service not available for optimization")
                return {'error': 'Vector service unavailable'}

            logger.info("Starting comprehensive collection optimization")
            optimization_results = {
                'collections_processed': 0,
                'optimizations_applied': [],
                'performance_improvements': {},
                'errors': [],
                'total_time_seconds': 0
            }

            start_time = time.time()

            # Get all collections
            collections = await self._get_all_collections()
            if not collections:
                return {'message': 'No collections found to optimize'}

            # Optimize each collection
            for collection_name in collections:
                try:
                    logger.info(f"Optimizing collection: {collection_name}")

                    # Get collection stats before optimization
                    pre_stats = await self._get_collection_stats(collection_name)

                    # Perform optimization
                    collection_result = await self._optimize_single_collection(collection_name, force)

                    # Get stats after optimization
                    post_stats = await self._get_collection_stats(collection_name)

                    # Calculate improvements
                    improvements = self._calculate_performance_improvements(pre_stats, post_stats)

                    optimization_results['collections_processed'] += 1
                    optimization_results['optimizations_applied'].extend(collection_result.get('optimizations', []))
                    optimization_results['performance_improvements'][collection_name] = improvements

                except Exception as e:
                    error_msg = f"Failed to optimize collection {collection_name}: {e}"
                    logger.error(error_msg)
                    optimization_results['errors'].append(error_msg)

            optimization_results['total_time_seconds'] = time.time() - start_time

            # Update global metrics
            self.optimization_metrics['optimizations_performed'] += optimization_results['collections_processed']

            logger.info(f"Optimization complete: {optimization_results['collections_processed']} collections processed")
            return optimization_results

        except Exception as e:
            logger.error(f"Failed to optimize collections: {e}")
            return {'error': str(e)}

    async def _optimize_single_collection(self, collection_name: str, force: bool = False) -> Dict[str, Any]:
        """Optimize a single collection with strategies"""
        try:
            optimizations_applied = []
            collection_info = await self._get_detailed_collection_info(collection_name)

            if not collection_info:
                return {'error': f'Collection {collection_name} not found'}

            points_count = collection_info.get('points_count', 0)
            vectors_count = collection_info.get('vectors_count', 0)

            logger.info(f"Collection {collection_name}: {points_count} points, {vectors_count} vectors")

            # 1. Memory optimization
            if await self._needs_memory_optimization(collection_name) or force:
                await self._optimize_collection_memory(collection_name)
                optimizations_applied.append('memory_optimization')
                self.optimization_metrics['memory_optimized_mb'] += 100  # Estimate

            # 2. Index optimization
            if points_count >= self.optimization_config['auto_optimize_threshold'] or force:
                await self._optimize_collection_index(collection_name)
                optimizations_applied.append('index_optimization')

            # 3. Index rebuild if needed
            if points_count >= self.optimization_config['index_rebuild_threshold'] or force:
                await self._rebuild_collection_index(collection_name)
                optimizations_applied.append('index_rebuild')
                self.optimization_metrics['index_rebuilds'] += 1

            # 4. Cleanup old vectors
            cleaned_count = await self._cleanup_old_vectors(collection_name)
            if cleaned_count > 0:
                optimizations_applied.append(f'cleanup_{cleaned_count}_vectors')
                self.optimization_metrics['collections_cleaned'] += 1

            # 5. Defragmentation
            if await self._needs_defragmentation(collection_name) or force:
                await self._defragment_collection(collection_name)
                optimizations_applied.append('defragmentation')

            # 6. Update collection configuration
            if await self._needs_config_update(collection_name):
                await self._update_collection_config(collection_name)
                optimizations_applied.append('config_update')

            self.optimization_metrics['total_points_processed'] += points_count

            return {
                'collection': collection_name,
                'optimizations': optimizations_applied,
                'points_processed': points_count
            }

        except Exception as e:
            logger.error(f"Failed to optimize collection {collection_name}: {e}")
            return {'error': str(e)}

    async def _needs_memory_optimization(self, collection_name: str) -> bool:
        """Check if collection needs memory optimization"""
        try:
            # Get actual collection info from Qdrant
            collection_info = await self.qdrant_client.get_collection(collection_name)
            points_count = collection_info.points_count
            vector_size = collection_info.config.params.vectors.size

            # Calculate estimated memory usage
            estimated_memory_mb = (points_count * vector_size * 4 * 1.4) / (1024 * 1024)  # 40% overhead

            # Check optimization triggers
            needs_optimization = (
                points_count > 5000 or  # Large collection
                estimated_memory_mb > 100 or  # High memory usage
                self._collection_needs_defragmentation(collection_name, points_count)
            )

            if needs_optimization:
                logger.info(f"Collection {collection_name} needs optimization: {points_count} points, ~{estimated_memory_mb:.1f}MB")

            return needs_optimization

        except Exception as e:
            logger.debug(f"Could not check memory optimization need for {collection_name}: {e}")
            return False

    def _collection_needs_defragmentation(self, collection_name: str, points_count: int) -> bool:
        """Check if collection needs defragmentation based on deletion history"""
        stats = self.collection_stats.get(collection_name, {})
        deletions = stats.get('total_deletions', 0)

        # If we've deleted more than 20% of current points, defragmentation may help
        if points_count > 1000 and deletions > (points_count * 0.2):
            return True

        return False

    async def _optimize_collection_memory(self, collection_name: str):
        """Optimize collection memory usage"""
        try:
            # Qdrant doesn't have explicit memory optimization API
            # But we can trigger index optimization which helps with memory
            await asyncio.to_thread(
                self.vector_service.qdrant_client.update_collection,
                collection_name,
                optimizer_config=models.OptimizersConfig(
                    default_segment_number=2,
                    memmap_threshold=20000
                )
            )

            logger.info(f"Memory optimization applied to collection {collection_name}")

        except Exception as e:
            logger.warning(f"Memory optimization failed for collection {collection_name}: {e}")

    async def _optimize_collection_index(self, collection_name: str):
        """Optimize collection index"""
        try:
            # Update collection with optimized parameters
            await asyncio.to_thread(
                self.vector_service.qdrant_client.update_collection,
                collection_name,
                optimizer_config=models.OptimizersConfig(
                    deleted_threshold=0.2,
                    vacuum_min_vector_number=1000,
                    default_segment_number=0,
                    max_segment_size=None,
                    memmap_threshold=None,
                    indexing_threshold=20000,
                    flush_interval_sec=5,
                    max_optimization_threads=1
                )
            )

            logger.info(f"Index optimization applied to collection {collection_name}")

        except Exception as e:
            logger.warning(f"Index optimization failed for collection {collection_name}: {e}")

    async def _rebuild_collection_index(self, collection_name: str):
        """Rebuild collection index for better performance"""
        try:
            # This triggers a full index rebuild
            await asyncio.to_thread(
                self.vector_service.qdrant_client.update_collection,
                collection_name,
                optimizer_config=models.OptimizersConfig(
                    indexing_threshold=0  # Force reindexing
                )
            )

            # Wait for reindexing to complete
            await self._wait_for_optimization_complete(collection_name)

            logger.info(f"Index rebuild completed for collection {collection_name}")

        except Exception as e:
            logger.warning(f"Index rebuild failed for collection {collection_name}: {e}")

    async def _wait_for_optimization_complete(self, collection_name: str, timeout_seconds: int = 300):
        """Wait for collection optimization to complete"""
        try:
            start_time = time.time()

            while time.time() - start_time < timeout_seconds:
                collection_info = await asyncio.to_thread(
                    self.vector_service.qdrant_client.get_collection,
                    collection_name
                )

                # Check if optimization is complete
                if hasattr(collection_info, 'status') and collection_info.status == UpdateStatus.COMPLETED:
                    logger.info(f"Optimization completed for collection {collection_name}")
                    return True

                await asyncio.sleep(5)  # Wait 5 seconds before checking again

            logger.warning(f"Optimization timeout for collection {collection_name}")
            return False

        except Exception as e:
            logger.error(f"Error waiting for optimization: {e}")
            return False

    async def _cleanup_old_vectors(self, collection_name: str) -> int:
        """Clean up old vectors from collection"""
        try:
            # Calculate cutoff date
            cutoff_date = datetime.now(timezone.utc) - timedelta(days=self.optimization_config['cleanup_older_than_days'])
            cutoff_timestamp = cutoff_date.timestamp()

            # Count vectors to be cleaned
            # Note: This requires vectors to have timestamp metadata
            filter_condition = models.Filter(
                must=[
                    models.FieldCondition(
                        key="created_at",
                        range=models.Range(
                            lt=cutoff_timestamp
                        )
                    )
                ]
            )

            # Count matching vectors
            count_result = await asyncio.to_thread(
                self.vector_service.qdrant_client.count,
                collection_name,
                count_filter=filter_condition
            )

            vectors_to_delete = count_result.count

            if vectors_to_delete > 0:
                # Delete old vectors
                await asyncio.to_thread(
                    self.vector_service.qdrant_client.delete,
                    collection_name,
                    points_selector=models.FilterSelector(filter=filter_condition)
                )

                logger.info(f"Cleaned up {vectors_to_delete} old vectors from collection {collection_name}")

            return vectors_to_delete

        except Exception as e:
            logger.warning(f"Cleanup failed for collection {collection_name}: {e}")
            return 0

    async def _needs_defragmentation(self, collection_name: str) -> bool:
        """Check if collection needs defragmentation"""
        try:
            stats = self.collection_stats.get(collection_name, {})
            points_count = stats.get('points_count', 0)
            indexed_count = stats.get('indexed_vectors_count', 0)

            # Need defragmentation if significant difference between total and indexed
            if points_count > 1000 and indexed_count > 0:
                fragmentation_ratio = (points_count - indexed_count) / points_count
                return fragmentation_ratio > 0.3

            return False

        except Exception as e:
            logger.debug(f"Could not check defragmentation need for {collection_name}: {e}")
            return False

    async def _defragment_collection(self, collection_name: str):
        """Defragment collection to improve performance"""
        try:
            # Trigger optimization to defragment
            await asyncio.to_thread(
                self.vector_service.qdrant_client.update_collection,
                collection_name,
                optimizer_config=models.OptimizersConfig(
                    deleted_threshold=0.1,  # Aggressive cleanup
                    vacuum_min_vector_number=100
                )
            )

            logger.info(f"Defragmentation applied to collection {collection_name}")

        except Exception as e:
            logger.warning(f"Defragmentation failed for collection {collection_name}: {e}")

    async def _needs_config_update(self, collection_name: str) -> bool:
        """Check if collection configuration needs updating"""
        try:
            collection_info = await self._get_detailed_collection_info(collection_name)
            if not collection_info:
                return False

            points_count = collection_info.get('points_count', 0)

            # Update config if collection has grown significantly
            return points_count > 10000

        except Exception as e:
            logger.debug(f"Could not check config update need for {collection_name}: {e}")
            return False

    async def _update_collection_config(self, collection_name: str):
        """Update collection configuration for better performance"""
        try:
            stats = self.collection_stats.get(collection_name, {})
            points_count = stats.get('points_count', 0)

            # Optimize parameters based on collection size
            if points_count > 50000:
                # Large collection - optimize for performance
                optimizer_config = models.OptimizersConfig(
                    deleted_threshold=0.2,
                    vacuum_min_vector_number=10000,
                    default_segment_number=4,
                    max_segment_size=200000,
                    memmap_threshold=200000,
                    indexing_threshold=50000
                )
            elif points_count > 10000:
                # Medium collection - balanced settings
                optimizer_config = models.OptimizersConfig(
                    deleted_threshold=0.15,
                    vacuum_min_vector_number=5000,
                    default_segment_number=2,
                    max_segment_size=100000,
                    memmap_threshold=50000,
                    indexing_threshold=20000
                )
            else:
                # Small collection - optimize for memory
                optimizer_config = models.OptimizersConfig(
                    deleted_threshold=0.1,
                    vacuum_min_vector_number=1000,
                    default_segment_number=1,
                    memmap_threshold=10000,
                    indexing_threshold=5000
                )

            await asyncio.to_thread(
                self.vector_service.qdrant_client.update_collection,
                collection_name,
                optimizer_config=optimizer_config
            )

            logger.info(f"Configuration updated for collection {collection_name}")

        except Exception as e:
            logger.warning(f"Configuration update failed for collection {collection_name}: {e}")

    async def create_optimized_collection(
        self,
        collection_name: str,
        vector_size: int = 768,
        distance_metric: str = 'Cosine',
        expected_points: int = 10000
    ) -> bool:
        """Create a new collection with optimized configuration"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                logger.error("Vector service not available")
                return False

            # Determine optimal configuration based on expected size
            if expected_points > 100000:
                # Large collection configuration
                optimizer_config = models.OptimizersConfig(
                    deleted_threshold=0.2,
                    vacuum_min_vector_number=20000,
                    default_segment_number=8,
                    max_segment_size=500000,
                    memmap_threshold=500000,
                    indexing_threshold=100000,
                    flush_interval_sec=10,
                    max_optimization_threads=2
                )
                hnsw_config = models.HnswConfig(
                    m=32,  # Higher connectivity for better recall
                    ef_construct=200,  # Higher for better index quality
                    full_scan_threshold=20000
                )
            elif expected_points > 10000:
                # Medium collection configuration
                optimizer_config = models.OptimizersConfig(
                    deleted_threshold=0.15,
                    vacuum_min_vector_number=5000,
                    default_segment_number=4,
                    max_segment_size=200000,
                    memmap_threshold=100000,
                    indexing_threshold=20000,
                    flush_interval_sec=5,
                    max_optimization_threads=1
                )
                hnsw_config = models.HnswConfig(
                    m=16,
                    ef_construct=128,
                    full_scan_threshold=10000
                )
            else:
                # Small collection configuration
                optimizer_config = models.OptimizersConfig(
                    deleted_threshold=0.1,
                    vacuum_min_vector_number=1000,
                    default_segment_number=2,
                    max_segment_size=50000,
                    memmap_threshold=20000,
                    indexing_threshold=5000,
                    flush_interval_sec=3,
                    max_optimization_threads=1
                )
                hnsw_config = models.HnswConfig(
                    m=8,
                    ef_construct=64,
                    full_scan_threshold=5000
                )

            # Convert distance metric string to enum
            distance_map = {
                'Cosine': Distance.COSINE,
                'Euclidean': Distance.EUCLID,
                'Dot': Distance.DOT
            }
            distance_enum = distance_map.get(distance_metric, Distance.COSINE)

            # Create collection with optimized configuration
            await asyncio.to_thread(
                self.vector_service.qdrant_client.create_collection,
                collection_name=collection_name,
                vectors_config=VectorParams(
                    size=vector_size,
                    distance=distance_enum,
                    hnsw_config=hnsw_config
                ),
                optimizers_config=optimizer_config,
                replication_factor=1,
                write_consistency_factor=1
            )

            logger.info(f"Created optimized collection '{collection_name}' for {expected_points} expected points")
            return True

        except Exception as e:
            logger.error(f"Failed to create optimized collection {collection_name}: {e}")
            return False
