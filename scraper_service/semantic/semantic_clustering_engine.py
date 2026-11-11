"""
Semantic Clustering Engine

Advanced semantic clustering system that uses multiple ML algorithms and vector embeddings
to intelligently cluster sailboat content by semantic similarity, market characteristics,
and business value. Provides real-time clustering, pattern recognition, and market intelligence.

This is a critical component that enables semantic understanding across the entire scraping pipeline.
"""

import asyncio
import numpy as np
import time
from datetime import datetime, timezone
from typing import Dict, List, Optional, Any
from collections import defaultdict
import logging

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

# W4-23: SKLEARN_AVAILABLE was a dead constant unconditionally set to True
# here (and re-exported in status payloads as if it were a runtime probe).
# The actual sklearn presence check lives in `clustering/algorithms.py`
# which does a real `try/except ImportError`. Removed from this module.

from config import health_status


# Public re-exports — see _clustering_types.py. ClusterQuality and
# SemanticCluster appear unused here but external callers import them
# via ``semantic.semantic_clustering_engine`` for back-compat with the
# pre-split monolith.
from ._clustering_types import (  # noqa: F401
    ClusteringAlgorithm,
    ClusteringConfig,
    ClusteringResult,
    ClusterQuality,
    SemanticCluster,
)

# Mixins are imported here AFTER the type re-exports so they can
# safely reference these names during their own module load.
from .clustering import (  # noqa: E402
    ClusteringAlgorithmsMixin,
    ClusteringAnalysisMixin,
)
from .clustering.algorithms import SKLEARN_AVAILABLE  # noqa: E402  # W4-23: canonical probe source


class SemanticClusteringEngine(
    ClusteringAlgorithmsMixin,
    ClusteringAnalysisMixin,
):
    """
    Advanced semantic clustering engine for sailboat content.
    Uses multiple ML algorithms and market intelligence for optimal clustering.
    """
    
    
    def __init__(self, vector_service=None, config: ClusteringConfig = None):
        self.vector_service = vector_service
        self.config = config or ClusteringConfig()
        
        # Active clusters storage
        self.active_clusters = {}
        self.cluster_history = []
        self.clustering_cache = {}
        
        # Algorithm performance tracking
        self.algorithm_performance = {
            algo: {
                'usage_count': 0,
                'avg_quality_score': 0.0,
                'avg_processing_time': 0.0,
                'success_rate': 0.0
            } for algo in ClusteringAlgorithm
        }
        
        # Clustering metrics
        self.metrics = {
            'total_clustering_operations': 0,
            'successful_clusterings': 0,
            'failed_clusterings': 0,
            'total_clusters_created': 0,
            'avg_cluster_size': 0.0,
            'avg_clustering_time_ms': 0.0,
            'cache_hit_rate': 0.0,
            'outliers_detected': 0,
            'quality_distribution': defaultdict(int)
        }
        
        # Market intelligence patterns
        self.market_patterns = {
            'price_ranges': {},
            'boat_categories': {},
            'location_clusters': {},
            'seasonal_patterns': {},
            'quality_indicators': {}
        }
        
        # Real-time clustering state
        self.real_time_enabled = False
        self.clustering_queue = asyncio.Queue()
        self.cluster_update_threshold = 10  # Items before re-clustering
    
    
    async def initialize(self) -> bool:
        """Initialize the semantic clustering engine"""
        try:
            logger.info("Initializing Semantic Clustering Engine")
            
            if not self.vector_service:
                logger.error("Vector service required for semantic clustering")
                return False
            
            # Initialize market patterns from existing data
            await self._initialize_market_patterns()
            
            # Load any existing cluster configurations
            await self._load_cluster_history()
            
            # Start real-time clustering if enabled
            if self.config.enable_real_time_updates:
                await self._start_real_time_clustering()
            
            # W4-23: sklearn-availability check moved to `clustering/algorithms.py`
            # where the real ImportError-guarded probe lives.

            logger.info("Semantic Clustering Engine initialized successfully")
            return True
            
        except Exception as e:
            logger.error(f"Failed to initialize semantic clustering engine: {e}")
            return False
    
    
    async def cluster_content_semantically(
        self,
        content_items: List[Dict[str, Any]],
        config: Optional[ClusteringConfig] = None
    ) -> ClusteringResult:
        """
        Perform advanced semantic clustering on content items.
        Uses multiple algorithms and selects the best approach.
        """
        start_time = time.time()
        config = config or self.config
        
        try:
            logger.info(f"Starting semantic clustering of {len(content_items)} items")
            
            # Validate input
            if len(content_items) < config.min_cluster_size:
                return self._create_empty_result(config.algorithm, start_time)
            
            # Check cache first
            cache_key = self._generate_cache_key(content_items, config)
            if cache_key in self.clustering_cache:
                cached_result = self.clustering_cache[cache_key]
                self.metrics['total_clustering_operations'] += 1
                logger.info("Returning cached clustering result")
                return cached_result
            
            # Generate embeddings for all items
            items_with_embeddings = await self._generate_embeddings(content_items)
            if not items_with_embeddings:
                return self._create_empty_result(config.algorithm, start_time)
            
            # Extract market features
            market_features = await self._extract_market_features(items_with_embeddings)
            
            # Honor the caller's explicit algorithm choice (audit D1). The
            # heuristic _select_optimal_algorithm only runs when the caller
            # signaled "let the engine pick" via auto_select_algorithm=True.
            if getattr(config, 'auto_select_algorithm', False):
                optimal_algorithm = await self._select_optimal_algorithm(
                    items_with_embeddings, market_features, config
                )
            else:
                optimal_algorithm = config.algorithm

            # Perform clustering with selected algorithm
            clustering_result = await self._execute_clustering(
                items_with_embeddings, market_features, optimal_algorithm, config
            )
            
            # Enhance clusters with market intelligence
            enhanced_clusters = await self._enhance_clusters_with_market_intelligence(
                clustering_result.clusters, items_with_embeddings, market_features
            )
            
            # Calculate quality metrics
            quality_metrics = await self._calculate_clustering_quality(
                enhanced_clusters, items_with_embeddings
            )
            
            # Create final result
            processing_time = (time.time() - start_time) * 1000
            
            # Preserve which sub-algorithm actually ran (semantic_hybrid picks
            # kmeans/dbscan/hierarchical internally; the .NET side persists this
            # in SemanticCluster.AlgorithmUsed so admin queries can group on it).
            actually_used = getattr(clustering_result, 'algorithm_actually_used', None) or clustering_result.algorithm_used

            final_result = ClusteringResult(
                clusters=enhanced_clusters,
                algorithm_used=optimal_algorithm.value if hasattr(optimal_algorithm, 'value') else str(optimal_algorithm),
                success=True,
                confidence_score=quality_metrics['overall_quality'],
                silhouette_score=quality_metrics.get('silhouette_score'),
                quality_score=quality_metrics['overall_quality'],
                quality_grade=self._determine_quality_grade(quality_metrics['overall_quality']),
                outliers=quality_metrics.get('outliers', []),
                processing_time_ms=processing_time,
                total_items_clustered=len(content_items),
                cluster_distribution={
                    cluster.cluster_id: cluster.member_count
                    for cluster in enhanced_clusters
                },
                insights=str(await self._generate_clustering_insights(
                    enhanced_clusters, items_with_embeddings, market_features
                )),
                algorithm_actually_used=actually_used,
            )
            
            # Update metrics and cache
            await self._update_metrics(final_result, optimal_algorithm)
            self.clustering_cache[cache_key] = final_result
            
            # Store clusters for future reference
            self.active_clusters.update({
                cluster.cluster_id: cluster for cluster in enhanced_clusters
            })
            
            logger.info(f"Clustering complete: {len(enhanced_clusters)} clusters, "
                       f"quality: {quality_metrics['overall_quality']:.2f}, "
                       f"time: {processing_time:.1f}ms")
            
            return final_result
            
        except Exception as e:
            logger.error(f"Semantic clustering failed: {e}")
            self.metrics['failed_clusterings'] += 1
            return self._create_error_result(config.algorithm, str(e), start_time)
    
    
    async def find_similar_clusters(
        self,
        query_item: Dict[str, Any],
        limit: int = 5,
        similarity_threshold: float = 0.7
    ) -> List[Dict[str, Any]]:
        """Find clusters similar to a query item"""
        try:
            # Generate embedding for query item
            query_content = self._extract_content_for_clustering(query_item)
            if not query_content:
                return []
            
            query_embedding = await self.vector_service._get_embedding(query_content)
            if not query_embedding:
                return []
            
            # Calculate similarity to all active clusters
            cluster_similarities = []
            
            for cluster_id, cluster in self.active_clusters.items():
                similarity = self._calculate_cosine_similarity(
                    query_embedding, cluster.centroid_embedding
                )
                
                if similarity >= similarity_threshold:
                    cluster_similarities.append({
                        'cluster_id': cluster_id,
                        'cluster': cluster,
                        'similarity_score': similarity,
                        'market_indicators': cluster.market_indicators,
                        'cluster_tags': cluster.cluster_tags
                    })
            
            # Sort by similarity and return top results
            cluster_similarities.sort(key=lambda x: x['similarity_score'], reverse=True)
            return cluster_similarities[:limit]
            
        except Exception as e:
            logger.error(f"Failed to find similar clusters: {e}")
            return []
    
    
    async def update_cluster_real_time(
        self,
        cluster_id: str,
        new_items: List[Dict[str, Any]]
    ) -> bool:
        """Update a cluster in real-time with new items"""
        try:
            if cluster_id not in self.active_clusters:
                logger.warning(f"Cluster {cluster_id} not found for real-time update")
                return False
            
            cluster = self.active_clusters[cluster_id]
            
            # Generate embeddings for new items
            new_items_with_embeddings = await self._generate_embeddings(new_items)
            if not new_items_with_embeddings:
                return False
            
            # Calculate if new items belong to this cluster
            cluster_centroid = np.array(cluster.centroid_embedding)
            items_to_add = []
            
            for item in new_items_with_embeddings:
                item_embedding = np.array(item['embedding'])
                similarity = self._calculate_cosine_similarity(cluster_centroid, item_embedding)
                
                if similarity >= self.config.similarity_threshold:
                    items_to_add.append(item)
            
            if items_to_add:
                # Update cluster centroid
                all_embeddings = [cluster.centroid_embedding]
                all_embeddings.extend([item['embedding'] for item in items_to_add])
                new_centroid = np.mean(all_embeddings, axis=0)
                
                # Update cluster
                cluster.centroid_embedding = new_centroid.tolist()
                cluster.member_count += len(items_to_add)
                cluster.last_updated = datetime.now(timezone.utc)
                
                # Update representative items
                cluster.representative_items.extend([
                    item.get('id', f'item_{i}') for i, item in enumerate(items_to_add)
                ])
                
                # Re-analyze market indicators
                cluster.market_indicators = await self._analyze_cluster_market_indicators(
                    cluster, items_to_add
                )
                
                logger.info(f"Updated cluster {cluster_id} with {len(items_to_add)} new items")
                return True
            
            return False
            
        except Exception as e:
            logger.error(f"Real-time cluster update failed: {e}")
            return False
    
    
    async def get_cluster_insights(self, cluster_id: str) -> Dict[str, Any]:
        """Get insights about a specific cluster"""
        try:
            if cluster_id not in self.active_clusters:
                return {'error': f'Cluster {cluster_id} not found'}
            
            cluster = self.active_clusters[cluster_id]
            
            insights = {
                'cluster_overview': {
                    'id': cluster.cluster_id,
                    'size': cluster.member_count,
                    'algorithm_used': cluster.algorithm_used.value,
                    'created_at': cluster.created_at.isoformat(),
                    'last_updated': cluster.last_updated.isoformat(),
                    'age_days': (datetime.now(timezone.utc) - cluster.created_at).days
                },
                'characteristics': cluster.cluster_characteristics,
                'market_analysis': cluster.market_indicators,
                'quality_metrics': cluster.quality_metrics,
                'tags': cluster.cluster_tags,
                'semantic_profile': await self._generate_semantic_profile(cluster),
                'business_value': await self._assess_cluster_business_value(cluster),
                'recommendations': await self._generate_cluster_recommendations(cluster)
            }
            
            return insights
            
        except Exception as e:
            logger.error(f"Failed to get cluster insights: {e}")
            return {'error': str(e)}
    
    
    async def merge_similar_clusters(self, threshold: float = 0.85) -> Dict[str, Any]:
        """Merge clusters that are very similar to reduce fragmentation"""
        try:
            merge_operations = []
            clusters_to_remove = set()
            
            cluster_list = list(self.active_clusters.items())
            
            for i, (id1, cluster1) in enumerate(cluster_list):
                if id1 in clusters_to_remove:
                    continue
                    
                for j, (id2, cluster2) in enumerate(cluster_list[i+1:], i+1):
                    if id2 in clusters_to_remove:
                        continue
                    
                    # Calculate centroid similarity
                    similarity = self._calculate_cosine_similarity(
                        cluster1.centroid_embedding, cluster2.centroid_embedding
                    )
                    
                    if similarity >= threshold:
                        # Merge cluster2 into cluster1
                        merged_cluster = await self._merge_clusters(cluster1, cluster2)
                        self.active_clusters[id1] = merged_cluster
                        clusters_to_remove.add(id2)
                        
                        merge_operations.append({
                            'primary_cluster': id1,
                            'merged_cluster': id2,
                            'similarity_score': similarity,
                            'new_size': merged_cluster.member_count
                        })
            
            # Remove merged clusters
            for cluster_id in clusters_to_remove:
                del self.active_clusters[cluster_id]
            
            logger.info(f"Merged {len(merge_operations)} cluster pairs")
            
            return {
                'merges_performed': len(merge_operations),
                'clusters_removed': len(clusters_to_remove),
                'merge_operations': merge_operations,
                'active_clusters_remaining': len(self.active_clusters)
            }
            
        except Exception as e:
            logger.error(f"Cluster merging failed: {e}")
            return {'error': str(e)}
    
    # Private methods for core clustering functionality
    
    
    async def get_clustering_statistics(self) -> Dict[str, Any]:
        """Get clustering statistics"""
        # Convert algorithm_performance dict to use string keys for JSON serialization
        # The original dict uses ClusteringAlgorithm enum as keys which can't be serialized
        serializable_algorithm_performance = {}
        for algo, perf in self.algorithm_performance.items():
            # Convert enum key to string value
            algo_key = algo.value if hasattr(algo, 'value') else str(algo)
            serializable_algorithm_performance[algo_key] = perf

        # Convert metrics quality_distribution which uses defaultdict
        serializable_metrics = dict(self.metrics)
        if 'quality_distribution' in serializable_metrics:
            serializable_metrics['quality_distribution'] = dict(serializable_metrics['quality_distribution'])

        return {
            'metrics': serializable_metrics,
            'algorithm_performance': serializable_algorithm_performance,
            'active_clusters': len(self.active_clusters),
            'cluster_history_size': len(self.cluster_history),
            'cache_size': len(self.clustering_cache),
            'real_time_enabled': self.real_time_enabled,
            'market_patterns': {k: len(v) if isinstance(v, (list, dict)) else str(v)
                              for k, v in self.market_patterns.items()}
        }


    async def get_clustering_system_status(self) -> Dict[str, Any]:
        """Get the system status for the clustering engine - called by system-status API endpoint"""
        try:
            stats = await self.get_clustering_statistics()
            return {
                'status': health_status.Healthy,
                'engine_type': 'SemanticClusteringEngine',
                'config': {
                    'algorithm': self.config.algorithm.value if self.config else 'semantic_hybrid',
                    'min_cluster_size': self.config.min_cluster_size if self.config else 3,
                    'max_clusters': self.config.max_clusters if self.config else 50,
                    'similarity_threshold': self.config.similarity_threshold if self.config else 0.75,
                },
                'statistics': stats,
                'capabilities': {
                    'sklearn_available': SKLEARN_AVAILABLE,
                    'vector_service_connected': self.vector_service is not None,
                    'real_time_updates': self.real_time_enabled,
                    'supported_algorithms': [algo.value for algo in ClusteringAlgorithm]
                },
                'timestamp': datetime.now(timezone.utc).isoformat()
            }
        except Exception as e:
            logger.error(f"Failed to get clustering system status: {e}")
            return {
                'status': 'error',
                'error': str(e),
                'timestamp': datetime.now(timezone.utc).isoformat()
            }
