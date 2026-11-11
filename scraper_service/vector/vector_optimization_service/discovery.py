"""Collection discovery, stats, performance analysis, and health monitoring."""

import asyncio
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional

from ._shared import health_status, logger


class DiscoveryMixin:
    """Mixin: read-side helpers — list, stats, detailed info, analysis, health, backup."""

    async def _get_all_collections(self) -> List[str]:
        """Get list of all collections"""
        try:
            collections_response = await asyncio.to_thread(
                self.vector_service.qdrant_client.get_collections
            )
            return [collection.name for collection in collections_response.collections]
        except Exception as e:
            logger.error(f"Failed to get collections: {e}")
            return []

    async def _get_collection_stats(self, collection_name: str) -> Dict[str, Any]:
        """Get collection statistics"""
        try:
            collection_info = await asyncio.to_thread(
                self.vector_service.qdrant_client.get_collection,
                collection_name
            )

            stats = {
                'points_count': collection_info.points_count,
                'vectors_count': collection_info.vectors_count if hasattr(collection_info, 'vectors_count') else 0,
                'indexed_vectors_count': collection_info.indexed_vectors_count if hasattr(collection_info, 'indexed_vectors_count') else 0,
                'status': collection_info.status.value if hasattr(collection_info, 'status') else 'unknown',
                'optimizer_status': collection_info.optimizer_status if hasattr(collection_info, 'optimizer_status') else {},
                'disk_usage_bytes': 0,  # Would need additional API call
                'memory_usage_bytes': 0  # Would need additional API call
            }

            # Store for comparison
            self.collection_stats[collection_name] = stats

            return stats

        except Exception as e:
            logger.error(f"Failed to get stats for collection {collection_name}: {e}")
            return {}

    async def _get_detailed_collection_info(self, collection_name: str) -> Optional[Dict[str, Any]]:
        """Get detailed collection information"""
        try:
            collection_info = await asyncio.to_thread(
                self.vector_service.qdrant_client.get_collection,
                collection_name
            )

            return {
                'name': collection_name,
                'points_count': collection_info.points_count,
                'vectors_count': collection_info.vectors_count if hasattr(collection_info, 'vectors_count') else 0,
                'indexed_vectors_count': collection_info.indexed_vectors_count if hasattr(collection_info, 'indexed_vectors_count') else 0,
                'config': collection_info.config.__dict__ if hasattr(collection_info, 'config') else {},
                'status': collection_info.status.value if hasattr(collection_info, 'status') else 'unknown'
            }

        except Exception as e:
            logger.debug(f"Could not get detailed info for collection {collection_name}: {e}")
            return None

    def _calculate_performance_improvements(
        self,
        pre_stats: Dict[str, Any],
        post_stats: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Calculate performance improvements from optimization"""
        try:
            improvements = {
                'points_change': 0,
                'memory_improvement_percent': 0,
                'index_improvement_percent': 0,
                'optimization_effective': False
            }

            if pre_stats and post_stats:
                # Points change
                pre_points = pre_stats.get('points_count', 0)
                post_points = post_stats.get('points_count', 0)
                improvements['points_change'] = post_points - pre_points

                # Index improvement
                pre_indexed = pre_stats.get('indexed_vectors_count', 0)
                post_indexed = post_stats.get('indexed_vectors_count', 0)
                if pre_indexed > 0:
                    improvements['index_improvement_percent'] = (
                        (post_indexed - pre_indexed) / pre_indexed * 100
                    )

                # Determine if optimization was effective
                improvements['optimization_effective'] = (
                    improvements['points_change'] <= 0 and  # No unwanted growth
                    improvements['index_improvement_percent'] >= 0  # Index improved or stable
                )

            return improvements

        except Exception as e:
            logger.debug(f"Could not calculate performance improvements: {e}")
            return {'error': 'Could not calculate improvements'}

    async def analyze_collection_performance(self, collection_name: str) -> Dict[str, Any]:
        """Analyze collection performance and provide recommendations"""
        try:
            stats = await self._get_collection_stats(collection_name)
            if not stats:
                return {'error': 'Could not get collection stats'}

            analysis = {
                'collection_name': collection_name,
                'current_stats': stats,
                'performance_score': 0,
                'recommendations': [],
                'optimization_priority': 'low'
            }

            points_count = stats.get('points_count', 0)
            indexed_count = stats.get('indexed_vectors_count', 0)

            # Calculate performance score
            performance_factors = []

            # Index efficiency
            if points_count > 0 and indexed_count > 0:
                index_efficiency = indexed_count / points_count
                performance_factors.append(index_efficiency)

                if index_efficiency < 0.8:
                    analysis['recommendations'].append(
                        f"Low index efficiency ({index_efficiency:.1%}) - consider index optimization"
                    )
            else:
                performance_factors.append(0.5)

            # Size efficiency
            if points_count > self.optimization_config['auto_optimize_threshold']:
                analysis['recommendations'].append(
                    f"Large collection ({points_count} points) - consider optimization"
                )
                performance_factors.append(0.6)
            else:
                performance_factors.append(0.8)

            # Calculate overall performance score
            analysis['performance_score'] = sum(performance_factors) / len(performance_factors)

            # Determine optimization priority
            if analysis['performance_score'] < 0.5:
                analysis['optimization_priority'] = 'high'
            elif analysis['performance_score'] < 0.7:
                analysis['optimization_priority'] = 'medium'

            # Add specific recommendations
            if points_count > 50000:
                analysis['recommendations'].append("Consider increasing segment number for large collection")

            if len(analysis['recommendations']) == 0:
                analysis['recommendations'].append("Collection performance is optimal")

            return analysis

        except Exception as e:
            logger.error(f"Failed to analyze collection performance: {e}")
            return {'error': str(e)}

    async def monitor_collection_health(self) -> Dict[str, Any]:
        """Monitor health of all collections"""
        try:
            health_report = {
                'timestamp': datetime.now(timezone.utc).isoformat(),
                'collections_status': {},
                'overall_health': health_status.Healthy,
                'alerts': [],
                'recommendations': []
            }

            collections = await self._get_all_collections()
            unhealthy_count = 0

            for collection_name in collections:
                try:
                    stats = await self._get_collection_stats(collection_name)
                    analysis = await self.analyze_collection_performance(collection_name)

                    collection_health = {
                        'status': health_status.Healthy,
                        'points_count': stats.get('points_count', 0),
                        'performance_score': analysis.get('performance_score', 0.5),
                        'needs_optimization': False
                    }

                    # Check health criteria
                    if analysis.get('performance_score', 0.5) < 0.5:
                        collection_health['status'] = health_status.Unhealthy
                        collection_health['needs_optimization'] = True
                        unhealthy_count += 1
                        health_report['alerts'].append(
                            f"Collection {collection_name} has poor performance score: {analysis.get('performance_score', 0.5):.2f}"
                        )

                    if stats.get('points_count', 0) > self.optimization_config['auto_optimize_threshold']:
                        health_report['recommendations'].append(
                            f"Collection {collection_name} should be optimized ({stats.get('points_count', 0)} points)"
                        )

                    health_report['collections_status'][collection_name] = collection_health

                except Exception as e:
                    health_report['collections_status'][collection_name] = {
                        'status': 'error',
                        'error': str(e)
                    }
                    unhealthy_count += 1

            # Overall health assessment
            if unhealthy_count > len(collections) * 0.5:
                health_report['overall_health'] = health_status.Unhealthy
            elif unhealthy_count > 0:
                health_report['overall_health'] = health_status.Warning

            return health_report

        except Exception as e:
            logger.error(f"Failed to monitor collection health: {e}")
            return {'error': str(e)}

    async def backup_collection_metadata(self, collection_name: str) -> Dict[str, Any]:
        """Backup collection metadata for disaster recovery"""
        try:
            collection_info = await self._get_detailed_collection_info(collection_name)
            if not collection_info:
                return {'error': f'Collection {collection_name} not found'}

            backup_data = {
                'collection_name': collection_name,
                'backup_timestamp': datetime.now(timezone.utc).isoformat(),
                'configuration': collection_info,
                'stats': await self._get_collection_stats(collection_name),
                'optimization_history': self.collection_stats.get(collection_name, {}),
                'backup_version': '1.0'
            }

            logger.info(f"Backed up metadata for collection {collection_name}")
            return backup_data

        except Exception as e:
            logger.error(f"Failed to backup collection metadata: {e}")
            return {'error': str(e)}
