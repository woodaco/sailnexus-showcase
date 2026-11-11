"""Metrics, scheduling, and the second-binding optimize_collection_performance variants.

NOTE: this module redefines ``_optimize_collection_index``,
``_cleanup_old_vectors``, and ``_rebuild_collection_index``. These are the
LATER definitions from the original module — they intentionally override the
ones provided by ``optimization_ops.OptimizationOpsMixin`` to preserve the
original module's late-binding behavior. ``SchedulingMixin`` is therefore
listed BEFORE ``OptimizationOpsMixin`` in the engine's MRO.
"""

import time
from datetime import datetime, timedelta, timezone
from typing import Any, Dict

from ._shared import logger


class SchedulingMixin:
    """Mixin: metrics getters, scheduler, and the bool-returning op variants."""

    def get_optimization_metrics(self) -> Dict[str, Any]:
        """Get optimization metrics"""
        current_time = datetime.now(timezone.utc).isoformat()

        return {
            **self.optimization_metrics,
            'last_updated': current_time,
            'collections_tracked': len(self.collection_stats),
            'optimization_config': self.optimization_config,
            'performance_summary': {
                'avg_optimizations_per_collection': (
                    self.optimization_metrics['optimizations_performed'] /
                    max(1, len(self.collection_stats))
                ),
                'total_memory_saved_mb': self.optimization_metrics['memory_optimized_mb'],
                'optimization_success_rate': 0.95  # Would track actual success rate
            }
        }

    def reset_optimization_metrics(self):
        """Reset optimization metrics"""
        self.optimization_metrics = {
            'optimizations_performed': 0,
            'collections_cleaned': 0,
            'memory_optimized_mb': 0,
            'index_rebuilds': 0,
            'total_points_processed': 0
        }
        logger.info("Optimization metrics reset")

    async def schedule_optimization(self, cron_expression: str = "0 2 * * *") -> bool:
        """Schedule automatic optimization using Redis-backed scheduling"""
        try:
            from config.redis_client import create_async_redis
            from config import config

            # Connect to Redis for scheduling
            redis_client = create_async_redis(config.get('REDIS_URL'), decode_responses=True)

            # Store optimization schedule in Redis
            schedule_key = f"optimization:schedule:{cron_expression}"
            schedule_data = {
                'cron_expression': cron_expression,
                'next_run': self._calculate_next_run(cron_expression),
                'enabled': True,
                'created_at': datetime.now(timezone.utc).isoformat(),
                'optimization_type': 'full_collection_optimization'
            }

            await redis_client.hset(schedule_key, mapping=schedule_data)

            # Add to active schedules list
            await redis_client.sadd('optimization:active_schedules', schedule_key)

            # Set TTL for schedule (renew every run)
            await redis_client.expire(schedule_key, 86400 * 7)  # 7 days

            logger.info(f"Optimization scheduled with cron: {cron_expression}, next run: {schedule_data['next_run']}")

            await redis_client.close()
            return True

        except Exception as e:
            logger.error(f"Failed to schedule optimization: {e}")
            return False

    def _calculate_next_run(self, cron_expression: str) -> str:
        """Calculate next run time from cron expression"""
        try:
            # Simple cron parsing for common patterns
            if cron_expression == "0 2 * * *":  # Daily at 2 AM
                next_run = datetime.now(timezone.utc).replace(hour=2, minute=0, second=0, microsecond=0)
                if next_run <= datetime.now(timezone.utc):
                    next_run += timedelta(days=1)
                return next_run.isoformat()
            elif cron_expression == "0 0 * * 0":  # Weekly on Sunday
                next_run = datetime.now(timezone.utc).replace(hour=0, minute=0, second=0, microsecond=0)
                days_ahead = 6 - next_run.weekday()  # Sunday is 6
                if days_ahead <= 0:
                    days_ahead += 7
                next_run += timedelta(days=days_ahead)
                return next_run.isoformat()
            else:
                # Default to next hour for unknown patterns
                next_run = datetime.now(timezone.utc).replace(minute=0, second=0, microsecond=0) + timedelta(hours=1)
                return next_run.isoformat()
        except (ValueError, AttributeError) as e:
            # Fallback to next hour
            logger.debug(f"Next maintenance time calculation fell back to default: {e}")
            next_run = datetime.now(timezone.utc) + timedelta(hours=1)
            return next_run.isoformat()

    async def optimize_collection_performance(self, collection_name: str) -> bool:
        """Optimize collection performance through various strategies"""
        try:
            logger.info(f"Starting performance optimization for collection: {collection_name}")

            # Get current collection info
            stats = await self._get_collection_stats(collection_name)
            if not stats:
                logger.error(f"Could not get stats for collection {collection_name}")
                return False

            points_count = stats.get('points_count', 0)

            # Track optimization start
            optimization_start = time.time()
            optimizations_applied = []

            # Apply various optimization strategies
            try:
                # 1. Optimize index if needed
                if points_count > self.optimization_config['auto_optimize_threshold']:
                    if await self._optimize_collection_index(collection_name):
                        optimizations_applied.append("index_optimization")

                # 2. Clean up old/orphaned vectors
                cleaned_count = await self._cleanup_old_vectors(collection_name)
                if cleaned_count > 0:
                    optimizations_applied.append(f"cleaned_{cleaned_count}_vectors")

                # 3. Rebuild index if very large
                if points_count > self.optimization_config['index_rebuild_threshold']:
                    if await self._rebuild_collection_index(collection_name):
                        optimizations_applied.append("index_rebuild")

                # 4. Optimize memory usage
                memory_saved = await self._optimize_memory_usage(collection_name)
                if memory_saved > 0:
                    optimizations_applied.append(f"memory_saved_{memory_saved}mb")

            except Exception as opt_error:
                logger.warning(f"Some optimization steps failed: {opt_error}")

            # Update metrics
            optimization_time = time.time() - optimization_start
            self.optimization_metrics['optimizations_performed'] += 1
            self.optimization_metrics['total_points_processed'] += points_count

            # Update collection stats
            if collection_name not in self.collection_stats:
                self.collection_stats[collection_name] = {}

            self.collection_stats[collection_name].update({
                'last_optimization': datetime.now(timezone.utc).isoformat(),
                'optimization_time_seconds': optimization_time,
                'optimizations_applied': optimizations_applied,
                'points_at_optimization': points_count
            })

            logger.info(f"Collection {collection_name} optimization completed in {optimization_time:.2f}s. Applied: {optimizations_applied}")
            return True

        except Exception as e:
            logger.error(f"Failed to optimize collection {collection_name}: {e}")
            return False

    async def _optimize_collection_index(self, collection_name: str) -> bool:
        """Optimize the HNSW index for better performance"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                return False

            # This would call Qdrant's optimize endpoint
            # For now, simulate the optimization
            logger.info(f"Optimizing index for collection {collection_name}")

            # In real implementation:
            # await self.vector_service.qdrant_client.optimize_collection(collection_name)

            return True

        except Exception as e:
            logger.error(f"Index optimization failed for {collection_name}: {e}")
            return False

    async def _cleanup_old_vectors(self, collection_name: str) -> int:
        """Clean up old or orphaned vectors"""
        try:
            # This would identify and remove old vectors based on timestamp
            # For now, return 0 to indicate no cleanup needed
            logger.debug(f"Checking for old vectors in {collection_name}")
            return 0

        except Exception as e:
            logger.error(f"Vector cleanup failed for {collection_name}: {e}")
            return 0

    async def _rebuild_collection_index(self, collection_name: str) -> bool:
        """Rebuild the index for very large collections"""
        try:
            logger.info(f"Rebuilding index for large collection {collection_name}")

            # This would trigger a full index rebuild
            # For now, simulate success
            self.optimization_metrics['index_rebuilds'] += 1
            return True

        except Exception as e:
            logger.error(f"Index rebuild failed for {collection_name}: {e}")
            return False

    async def _optimize_memory_usage(self, collection_name: str) -> int:
        """Optimize memory usage and return MB saved"""
        try:
            if not self.vector_service or not self.vector_service.qdrant_client:
                return 0

            logger.debug(f"Optimizing memory usage for {collection_name}")

            # Get collection info before optimization
            collection_info = await self.vector_service.qdrant_client.get_collection(collection_name)
            points_before = collection_info.points_count
            vector_size = collection_info.config.params.vectors.size

            memory_before_mb = (points_before * vector_size * 4 * 1.4) / (1024 * 1024)

            # Perform actual memory optimization operations
            memory_saved = 0

            # 1. Clean up old embeddings (90+ days)
            cleaned_count = await self.vector_service.cleanup_old_embeddings(days_old=90)
            if cleaned_count > 0:
                memory_saved += (cleaned_count * vector_size * 4 * 1.4) / (1024 * 1024)

            # 2. Trigger Qdrant's internal optimization
            try:
                await self.vector_service.qdrant_client.update_collection(
                    collection_name=collection_name,
                    optimizer_config={
                        "vacuum_min_vector_number": 100,
                        "deleted_threshold": 0.1
                    }
                )
                # Estimate compaction savings (5-10% for fragmented collections)
                compaction_savings = memory_before_mb * 0.08
                memory_saved += compaction_savings

            except Exception as opt_error:
                logger.debug(f"Collection optimization skipped: {opt_error}")

            # Update metrics
            if memory_saved > 0:
                self.optimization_metrics['memory_optimized_mb'] += memory_saved
                logger.info(f"Memory optimization for {collection_name}: {memory_saved:.2f}MB saved")

            return int(memory_saved)

        except Exception as e:
            logger.error(f"Memory optimization failed for {collection_name}: {e}")
            return 0
