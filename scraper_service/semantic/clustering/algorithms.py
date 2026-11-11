"""Clustering algorithm implementations

Auto-extracted from semantic_clustering_engine.py during the P5
large-file split. Behavior is unchanged; this module is a mixin
consumed by SemanticClusteringEngine so the orchestrator stays under
1500 LOC.
"""

from __future__ import annotations

import logging
import time
from datetime import datetime, timezone
from typing import Any, Dict, List

try:
    import numpy as np
except ImportError:  # pragma: no cover
    np = None  # type: ignore

try:
    from sklearn.cluster import KMeans, DBSCAN, AgglomerativeClustering
    from sklearn.metrics import silhouette_score
    from sklearn.preprocessing import StandardScaler
    SKLEARN_AVAILABLE = True
except ImportError:  # pragma: no cover
    KMeans = DBSCAN = AgglomerativeClustering = None  # type: ignore
    silhouette_score = None  # type: ignore
    StandardScaler = None  # type: ignore
    SKLEARN_AVAILABLE = False

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from utils.data_utils import extract_numeric_from_dict

from .._clustering_types import (
    ClusteringAlgorithm,
    ClusteringConfig,
    ClusteringResult,
    SemanticCluster,
)


class ClusteringAlgorithmsMixin:
    """Hybrid/basic-semantic/kmeans/dbscan/hierarchical/market-based clustering and feature/embedding preparation."""

    
    # Private methods for core clustering functionality
    
    async def _generate_embeddings(self, content_items: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
        """Generate embeddings for content items using Qdrant/LLM"""
        if not self.vector_service:
            logger.error("Vector service not available for embeddings")
            return []
            
        # Initialize vector service if not already done
        if not hasattr(self.vector_service, '_initialized') or not self.vector_service._initialized:
            await self.vector_service.initialize()
            self.vector_service._initialized = True
        
        items_with_embeddings = []
        
        for i, item in enumerate(content_items):
            content = self._extract_content_for_clustering(item)
            if not content:
                continue
            
            embedding = await self.vector_service._get_embedding(content)
            if embedding:
                items_with_embeddings.append({
                    **item,
                    'embedding': embedding,
                    'item_index': i,
                    'content_for_clustering': content
                })
        
        return items_with_embeddings
    

    
    async def _extract_market_features(self, items_with_embeddings: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Extract market-based features for clustering"""
        features = {
            'price_distribution': [],
            'boat_types': [],
            'locations': [],
            'years': [],
            'sizes': [],
            'conditions': []
        }
        
        for item in items_with_embeddings:
            # Extract price information
            price = extract_numeric_from_dict(item, ['price', 'asking_price', 'value'])
            if price:
                features['price_distribution'].append(price)
            
            # Extract boat type
            boat_type = item.get('boat_type') or item.get('type') or 'unknown'
            features['boat_types'].append(boat_type)
            
            # Extract location
            location = item.get('location') or item.get('city') or 'unknown'
            features['locations'].append(location)
            
            # Extract year
            year = extract_numeric_from_dict(item, ['year', 'model_year'])
            if year:
                features['years'].append(year)
            
            # Extract size (length)
            length = extract_numeric_from_dict(item, ['length', 'loa', 'length_overall'])
            if length:
                features['sizes'].append(length)
            
            # Extract condition
            condition = item.get('condition') or 'unknown'
            features['conditions'].append(condition)
        
        return features
    

    
    async def _select_optimal_algorithm(
        self,
        items_with_embeddings: List[Dict[str, Any]],
        market_features: Dict[str, Any],
        config: ClusteringConfig
    ) -> ClusteringAlgorithm:
        """Select the optimal clustering algorithm based on data characteristics"""
        
        data_size = len(items_with_embeddings)
        
        # For small datasets, use hierarchical clustering
        if data_size < 20:
            return ClusteringAlgorithm.HIERARCHICAL
        
        # For very large datasets, use KMeans for efficiency
        if data_size > 1000:
            return ClusteringAlgorithm.KMEANS
        
        # Check data distribution characteristics
        type_diversity = len(set(market_features.get('boat_types', [])))
        location_diversity = len(set(market_features.get('locations', [])))
        
        # High diversity suggests DBSCAN for density-based clustering
        if type_diversity > data_size * 0.3 or location_diversity > data_size * 0.3:
            return ClusteringAlgorithm.DBSCAN
        
        # Use performance history to guide selection
        best_performing_algo = max(
            self.algorithm_performance.items(),
            key=lambda x: x[1]['avg_quality_score'] if x[1]['usage_count'] > 0 else 0
        )[0]
        
        # Default to semantic hybrid for balanced approach
        if best_performing_algo == ClusteringAlgorithm.SEMANTIC_HYBRID:
            return ClusteringAlgorithm.SEMANTIC_HYBRID
        
        return ClusteringAlgorithm.SEMANTIC_HYBRID
    

    
    async def _execute_clustering(
        self,
        items_with_embeddings: List[Dict[str, Any]],
        market_features: Dict[str, Any],
        algorithm: ClusteringAlgorithm,
        config: ClusteringConfig
    ) -> ClusteringResult:
        """Execute clustering with specified algorithm"""
        
        # Prepare feature matrix
        feature_matrix = await self._prepare_feature_matrix(
            items_with_embeddings, market_features, config
        )
        
        if algorithm == ClusteringAlgorithm.KMEANS:
            return await self._cluster_with_kmeans(feature_matrix, items_with_embeddings, config)
        elif algorithm == ClusteringAlgorithm.DBSCAN:
            return await self._cluster_with_dbscan(feature_matrix, items_with_embeddings, config)
        elif algorithm == ClusteringAlgorithm.HIERARCHICAL:
            return await self._cluster_with_hierarchical(feature_matrix, items_with_embeddings, config)
        elif algorithm == ClusteringAlgorithm.SEMANTIC_HYBRID:
            return await self._cluster_with_semantic_hybrid(feature_matrix, items_with_embeddings, config)
        elif algorithm == ClusteringAlgorithm.MARKET_BASED:
            return await self._cluster_with_market_based(feature_matrix, items_with_embeddings, config)
        else:
            raise ValueError(f"Unsupported clustering algorithm: {algorithm}. Supported algorithms: {[a.value for a in ClusteringAlgorithm]}")
    

    
    async def _prepare_feature_matrix(
        self,
        items_with_embeddings: List[Dict[str, Any]],
        market_features: Dict[str, Any],
        config: ClusteringConfig
    ) -> np.ndarray:
        """Prepare feature matrix combining semantic and market features"""
        
        embedding_dim = len(items_with_embeddings[0]['embedding'])
        
        # Start with semantic embeddings
        semantic_features = np.array([item['embedding'] for item in items_with_embeddings])
        
        # Add market features if available. Compute cohort price ceiling once
        # so per-item normalization is data-driven (audit D7 — no more
        # hardcoded $1M ceiling that collapses everything above it).
        cohort_prices = [
            float(extract_numeric_from_dict(item, ['price', 'asking_price']) or 0)
            for item in items_with_embeddings
        ]
        price_normalization_max = max(cohort_prices) if cohort_prices else 1.0
        if price_normalization_max <= 0:
            price_normalization_max = 1.0

        market_feature_matrix = []

        for item in items_with_embeddings:
            market_vector = []
            
            # Price feature (normalized). Preflight already capped at the
            # 99.5th percentile of the input set; here we min-max against the
            # cohort max so distribution survives intact (audit D7).
            price = extract_numeric_from_dict(item, ['price', 'asking_price']) or 0
            price_norm = min(max(price / max(price_normalization_max, 1.0), 0.0), 1.0)
            market_vector.append(price_norm)
            
            # Year feature (normalized)
            year = extract_numeric_from_dict(item, ['year', 'model_year']) or 2000
            year_norm = (year - 1950) / 75  # Normalize to roughly 0-1 range
            market_vector.append(max(0, min(year_norm, 1.0)))
            
            # Size feature (normalized)
            length = extract_numeric_from_dict(item, ['length', 'loa']) or 0
            length_norm = min(length / 100, 1.0)  # Normalize to 0-1 range
            market_vector.append(length_norm)
            
            market_feature_matrix.append(market_vector)
        
        market_features_array = np.array(market_feature_matrix)
        
        # Combine features with weighting
        if market_features_array.size > 0:
            # Scale semantic features
            semantic_weighted = semantic_features * config.semantic_weight
            
            # Scale market features to match semantic dimension
            market_scaled = np.repeat(market_features_array, embedding_dim // 3, axis=1)
            if market_scaled.shape[1] < embedding_dim:
                # Pad with zeros if needed
                padding = embedding_dim - market_scaled.shape[1]
                market_scaled = np.pad(market_scaled, ((0, 0), (0, padding)), 'constant')
            elif market_scaled.shape[1] > embedding_dim:
                # Truncate if too large
                market_scaled = market_scaled[:, :embedding_dim]
            
            market_weighted = market_scaled * config.market_weight
            
            # Combine features
            combined_features = semantic_weighted + market_weighted
        else:
            combined_features = semantic_features
        
        # Standardize features
        if SKLEARN_AVAILABLE:
            scaler = StandardScaler()
            combined_features = scaler.fit_transform(combined_features)
        
        return combined_features
    

    
    async def _cluster_with_semantic_hybrid(
        self,
        feature_matrix: np.ndarray,
        items_with_embeddings: List[Dict[str, Any]],
        config: ClusteringConfig
    ) -> ClusteringResult:
        """Semantic hybrid clustering combining multiple approaches"""

        if not SKLEARN_AVAILABLE:
            raise RuntimeError("Semantic hybrid clustering requires scikit-learn but SKLEARN_AVAILABLE is False")
        
        try:
            # Deterministic tie-break order: when silhouettes are within 1e-6
            # of each other, the first algorithm in this list wins. Audit D4.
            algorithms_to_try = [
                ('kmeans', lambda: KMeans(
                    n_clusters=min(len(items_with_embeddings) // 3, config.max_clusters),
                    random_state=config.random_seed, n_init=10)),
                ('dbscan', lambda: DBSCAN(eps=0.5, min_samples=config.min_cluster_size)),
                ('hierarchical', lambda: AgglomerativeClustering(
                    n_clusters=min(len(items_with_embeddings) // 3, config.max_clusters)
                ))
            ]

            best_result = None
            best_score = -1.0
            TIE_EPSILON = 1e-6  # silhouette deltas below this are ties

            for algo_name, algo_factory in algorithms_to_try:
                try:
                    clusterer = algo_factory()
                    cluster_labels = clusterer.fit_predict(feature_matrix)

                    if len(set(cluster_labels)) > 1:
                        score = silhouette_score(feature_matrix, cluster_labels)
                        # Strict-greater + epsilon means ties leave the earlier
                        # algorithm winning — KMeans > DBSCAN > Hierarchical.
                        if score > best_score + TIE_EPSILON:
                            best_score = score
                            best_result = (algo_name, cluster_labels, score)

                except Exception as e:
                    logger.debug(f"Algorithm {algo_name} failed: {e}")
                    continue

            if best_result:
                algo_name, cluster_labels, quality_score = best_result
                clusters = await self._create_clusters_from_labels(
                    cluster_labels, items_with_embeddings, ClusteringAlgorithm.SEMANTIC_HYBRID
                )

                return ClusteringResult(
                    clusters=clusters,
                    algorithm_used=ClusteringAlgorithm.SEMANTIC_HYBRID.value,
                    success=True,
                    confidence_score=quality_score,
                    silhouette_score=quality_score,
                    quality_score=quality_score,
                    quality_grade=self._determine_quality_grade(quality_score),
                    outliers=self._identify_outliers_from_labels(cluster_labels, items_with_embeddings),
                    processing_time_ms=0,  # Set by caller
                    total_items_clustered=len(items_with_embeddings),
                    cluster_distribution={},  # Set by caller
                    insights=f"semantic_hybrid: best sub-algorithm = {algo_name}, silhouette = {quality_score:.3f}",
                    algorithm_actually_used=algo_name,
                )

            raise RuntimeError(
                f"Semantic hybrid clustering failed: no algorithm produced valid clusters. "
                f"Tried algorithms: {[name for name, _ in algorithms_to_try]}"
            )

        except RuntimeError:
            raise
        except Exception as e:
            raise RuntimeError(f"Semantic hybrid clustering failed: {e}") from e
    

    
    async def _cluster_basic_semantic(
        self,
        items_with_embeddings: List[Dict[str, Any]],
        config: ClusteringConfig
    ) -> ClusteringResult:
        """Basic semantic clustering using cosine similarity"""
        
        start_time = time.time()
        clusters = {}
        cluster_id = 0
        
        for item in items_with_embeddings:
            assigned = False
            item_embedding = np.array(item['embedding'])
            
            # Check existing clusters
            for existing_cluster_id, cluster_items in clusters.items():
                # Calculate centroid of existing cluster
                cluster_embeddings = [np.array(ci['embedding']) for ci in cluster_items]
                centroid = np.mean(cluster_embeddings, axis=0)
                
                # Calculate similarity to centroid
                similarity = self._calculate_cosine_similarity(item_embedding, centroid)
                
                if similarity >= config.similarity_threshold:
                    clusters[existing_cluster_id].append(item)
                    assigned = True
                    break
            
            # Create new cluster if not assigned
            if not assigned and cluster_id < config.max_clusters:
                clusters[f"semantic_cluster_{cluster_id}"] = [item]
                cluster_id += 1
        
        # Convert to SemanticCluster objects
        semantic_clusters = []
        for cluster_id, cluster_items in clusters.items():
            if len(cluster_items) >= config.min_cluster_size:
                cluster_embeddings = [np.array(item['embedding']) for item in cluster_items]
                centroid = np.mean(cluster_embeddings, axis=0).tolist()
                
                # Calculate REAL cluster metrics from actual data
                characteristics = await self._analyze_cluster_characteristics(cluster_items)
                coherence_score = self._calculate_coherence_score(cluster_embeddings)
                
                # Extract market data
                prices = [float(item.get('price', 0)) for item in cluster_items if item.get('price')]
                lengths = [float(item.get('length', 0)) for item in cluster_items if item.get('length')]
                years = [float(item.get('year', 0)) for item in cluster_items if item.get('year')]
                
                semantic_cluster = SemanticCluster(
                    cluster_id=cluster_id,
                    label=f"Cluster {cluster_id}",
                    algorithm_used=ClusteringAlgorithm.SEMANTIC_HYBRID,
                    member_count=len(cluster_items),
                    coherence_score=coherence_score,
                    centroid_embedding=centroid,
                    cluster_characteristics=characteristics,
                    market_indicators={},
                    quality_metrics={'cohesion': coherence_score},
                    created_at=datetime.now(timezone.utc),
                    last_updated=datetime.now(timezone.utc),
                    representative_items=cluster_items[:3],  # Full item objects
                    items=cluster_items,  # All items in cluster
                    key_themes=characteristics.get('themes', []),
                    market_category=characteristics.get('category', 'sailboat'),
                    average_price=sum(prices) / len(prices) if prices else 0.0,
                    average_length=sum(lengths) / len(lengths) if lengths else 0.0,
                    average_year=sum(years) / len(years) if years else 0.0
                )
                semantic_clusters.append(semantic_cluster)
        
        # Calculate REAL quality metrics from actual clustering results
        if semantic_clusters:
            all_embeddings = np.array([item['embedding'] for item in items_with_embeddings])
            cluster_labels = []
            for i, item in enumerate(items_with_embeddings):
                for cluster_idx, cluster in enumerate(semantic_clusters):
                    if item in cluster.items:
                        cluster_labels.append(cluster_idx)
                        break
                else:
                    cluster_labels.append(-1)  # outlier
            
            if len(set(cluster_labels)) > 1:
                real_silhouette_score = silhouette_score(all_embeddings, cluster_labels)
                real_confidence_score = sum(cluster.coherence_score for cluster in semantic_clusters) / len(semantic_clusters)
            else:
                real_silhouette_score = 0.0
                real_confidence_score = 0.0
        else:
            real_silhouette_score = 0.0
            real_confidence_score = 0.0

        return ClusteringResult(
            clusters=semantic_clusters,
            algorithm_used="semantic_hybrid",
            success=len(semantic_clusters) > 0,
            confidence_score=real_confidence_score,
            silhouette_score=real_silhouette_score,
            quality_score=real_confidence_score,
            quality_grade=self._determine_quality_grade(real_confidence_score),
            outliers=[],
            processing_time_ms=(time.time() - start_time) * 1000,
            total_items_clustered=len(items_with_embeddings),
            cluster_distribution={cluster.cluster_id: cluster.member_count for cluster in semantic_clusters},
            insights=f"Clustered {len(items_with_embeddings)} items into {len(semantic_clusters)} clusters with silhouette score {real_silhouette_score:.3f}"
        )
    

    
    async def _cluster_with_kmeans(
        self,
        feature_matrix: np.ndarray,
        items_with_embeddings: List[Dict[str, Any]],
        config: ClusteringConfig
    ) -> ClusteringResult:
        """K-means clustering implementation"""
        if not SKLEARN_AVAILABLE:
            return await self._cluster_basic_semantic(items_with_embeddings, config)
        
        start_time = time.time()
        
        try:
            # Determine optimal number of clusters
            n_items = len(items_with_embeddings)
            n_clusters = min(n_items // config.min_cluster_size, config.max_clusters)
            n_clusters = max(2, n_clusters)  # Minimum 2 clusters
            
            # Apply K-means clustering (audit D4: random_state from config.random_seed,
            # not the silent literal 42, so admin-supplied seeds change results).
            kmeans = KMeans(n_clusters=n_clusters, random_state=config.random_seed, n_init=10)
            cluster_labels = kmeans.fit_predict(feature_matrix)
            
            # Calculate silhouette score for quality assessment
            silhouette_result = silhouette_score(feature_matrix, cluster_labels) if len(set(cluster_labels)) > 1 else 0.0
            
            # Create clusters from labels
            clusters = await self._create_clusters_from_labels(cluster_labels, items_with_embeddings, ClusteringAlgorithm.KMEANS)
            
            return ClusteringResult(
                clusters=clusters,
                algorithm_used="kmeans",
                success=True,
                confidence_score=silhouette_result,
                silhouette_score=silhouette_result,
                quality_score=silhouette_result,
                quality_grade=self._determine_quality_grade(silhouette_result),
                outliers=self._identify_outliers_from_labels(cluster_labels, items_with_embeddings),
                processing_time_ms=(time.time() - start_time) * 1000,
                total_items_clustered=n_items,
                cluster_distribution={f"cluster_{i}": len([l for l in cluster_labels if l == i]) for i in set(cluster_labels)},
                insights=f"K-means clustering with {n_clusters} clusters, silhouette score: {silhouette_result:.3f}"
            )
            
        except Exception as e:
            logger.error(f"K-means clustering failed: {e}")
            return await self._cluster_basic_semantic(items_with_embeddings, config)



    async def _cluster_with_dbscan(
        self,
        feature_matrix: np.ndarray,
        items_with_embeddings: List[Dict[str, Any]],
        config: ClusteringConfig
    ) -> ClusteringResult:
        """DBSCAN clustering implementation"""
        if not SKLEARN_AVAILABLE:
            return await self._cluster_basic_semantic(items_with_embeddings, config)
        
        start_time = time.time()
        
        try:
            # Apply DBSCAN clustering
            dbscan = DBSCAN(eps=0.5, min_samples=config.min_cluster_size)
            cluster_labels = dbscan.fit_predict(feature_matrix)
            
            # Remove noise points (-1 labels) for quality calculation
            valid_labels = cluster_labels[cluster_labels != -1]
            n_clusters = len(set(valid_labels)) if len(valid_labels) > 0 else 0
            
            if n_clusters > 1:
                silhouette_result = silhouette_score(feature_matrix[cluster_labels != -1], valid_labels)
            else:
                silhouette_result = 0.0
            
            # Create clusters from labels
            clusters = await self._create_clusters_from_labels(cluster_labels, items_with_embeddings, ClusteringAlgorithm.DBSCAN)
            
            return ClusteringResult(
                clusters=clusters,
                algorithm_used="dbscan",
                success=n_clusters > 0,
                confidence_score=silhouette_result,
                silhouette_score=silhouette_result,
                quality_score=silhouette_result,
                quality_grade=self._determine_quality_grade(silhouette_result),
                outliers=self._identify_outliers_from_labels(cluster_labels, items_with_embeddings),
                processing_time_ms=(time.time() - start_time) * 1000,
                total_items_clustered=len(items_with_embeddings),
                cluster_distribution={f"cluster_{i}": len([l for l in cluster_labels if l == i]) for i in set(cluster_labels) if i != -1},
                insights=f"DBSCAN clustering found {n_clusters} clusters, silhouette score: {silhouette_result:.3f}"
            )
            
        except Exception as e:
            logger.error(f"DBSCAN clustering failed: {e}")
            return await self._cluster_basic_semantic(items_with_embeddings, config)



    async def _cluster_with_hierarchical(
        self,
        feature_matrix: np.ndarray,
        items_with_embeddings: List[Dict[str, Any]],
        config: ClusteringConfig
    ) -> ClusteringResult:
        """Hierarchical clustering implementation"""
        if not SKLEARN_AVAILABLE:
            return await self._cluster_basic_semantic(items_with_embeddings, config)
        
        start_time = time.time()
        
        try:
            # Determine optimal number of clusters
            n_items = len(items_with_embeddings)
            n_clusters = min(n_items // config.min_cluster_size, config.max_clusters)
            n_clusters = max(2, n_clusters)
            
            # Apply hierarchical clustering
            hierarchical = AgglomerativeClustering(n_clusters=n_clusters, linkage='ward')
            cluster_labels = hierarchical.fit_predict(feature_matrix)
            
            # Calculate silhouette score
            silhouette_result = silhouette_score(feature_matrix, cluster_labels) if len(set(cluster_labels)) > 1 else 0.0
            
            # Create clusters from labels
            clusters = await self._create_clusters_from_labels(cluster_labels, items_with_embeddings, ClusteringAlgorithm.HIERARCHICAL)
            
            return ClusteringResult(
                clusters=clusters,
                algorithm_used="hierarchical",
                success=True,
                confidence_score=silhouette_result,
                silhouette_score=silhouette_result,
                quality_score=silhouette_result,
                quality_grade=self._determine_quality_grade(silhouette_result),
                outliers=[],  # Hierarchical clustering doesn't identify outliers
                processing_time_ms=(time.time() - start_time) * 1000,
                total_items_clustered=n_items,
                cluster_distribution={f"cluster_{i}": len([l for l in cluster_labels if l == i]) for i in set(cluster_labels)},
                insights=f"Hierarchical clustering with {n_clusters} clusters, silhouette score: {silhouette_result:.3f}"
            )
            
        except Exception as e:
            logger.error(f"Hierarchical clustering failed: {e}")
            return await self._cluster_basic_semantic(items_with_embeddings, config)



    async def _cluster_with_market_based(
        self,
        feature_matrix: np.ndarray,
        items_with_embeddings: List[Dict[str, Any]],
        config: ClusteringConfig
    ) -> ClusteringResult:
        """Market-based clustering using price, type, and location features"""
        start_time = time.time()
        
        try:
            # Group by market characteristics
            clusters_dict = {}
            
            for item in items_with_embeddings:
                # Create market-based cluster key
                price_range = self._get_price_range(extract_numeric_from_dict(item, ['price', 'asking_price']) or 0)
                boat_type = item.get('boat_type', 'unknown')
                location_area = self._get_location_area(item.get('location', 'unknown'))
                
                cluster_key = f"{price_range}_{boat_type}_{location_area}"
                
                if cluster_key not in clusters_dict:
                    clusters_dict[cluster_key] = []
                clusters_dict[cluster_key].append(item)
            
            # Filter out small clusters and convert to SemanticCluster objects
            semantic_clusters = []
            for cluster_id, cluster_items in clusters_dict.items():
                if len(cluster_items) >= config.min_cluster_size:
                    cluster_embeddings = [np.array(item['embedding']) for item in cluster_items]
                    coherence_score = self._calculate_coherence_score(cluster_embeddings)
                    
                    # Extract market data
                    prices = [float(item.get('price', 0)) for item in cluster_items if item.get('price')]
                    lengths = [float(item.get('length', 0)) for item in cluster_items if item.get('length')]
                    years = [float(item.get('year', 0)) for item in cluster_items if item.get('year')]
                    
                    characteristics = await self._analyze_cluster_characteristics(cluster_items)
                    
                    semantic_cluster = SemanticCluster(
                        cluster_id=cluster_id,
                        label=f"Market Cluster: {cluster_id.replace('_', ' ')}",
                        algorithm_used=ClusteringAlgorithm.MARKET_BASED,
                        member_count=len(cluster_items),
                        coherence_score=coherence_score,
                        centroid_embedding=np.mean(cluster_embeddings, axis=0).tolist(),
                        cluster_characteristics=characteristics,
                        market_indicators={
                            'price_range': self._get_price_range(sum(prices) / len(prices) if prices else 0),
                            'dominant_type': max(set([item.get('boat_type', 'unknown') for item in cluster_items]), 
                                               key=[item.get('boat_type', 'unknown') for item in cluster_items].count)
                        },
                        quality_metrics={'coherence': coherence_score},
                        created_at=datetime.now(timezone.utc),
                        last_updated=datetime.now(timezone.utc),
                        representative_items=cluster_items[:3],
                        items=cluster_items,
                        key_themes=characteristics.get('themes', []),
                        market_category=characteristics.get('category', 'sailboat'),
                        average_price=sum(prices) / len(prices) if prices else 0.0,
                        average_length=sum(lengths) / len(lengths) if lengths else 0.0,
                        average_year=sum(years) / len(years) if years else 0.0
                    )
                    semantic_clusters.append(semantic_cluster)
            
            # Calculate overall quality
            if semantic_clusters:
                confidence_result = sum(cluster.coherence_score for cluster in semantic_clusters) / len(semantic_clusters)
            else:
                confidence_result = 0.0
            
            return ClusteringResult(
                clusters=semantic_clusters,
                algorithm_used="market_based",
                success=len(semantic_clusters) > 0,
                confidence_score=confidence_result,
                silhouette_score=None,  # Not applicable for market-based clustering
                quality_score=confidence_result,
                quality_grade=self._determine_quality_grade(confidence_result),
                outliers=[],
                processing_time_ms=(time.time() - start_time) * 1000,
                total_items_clustered=len(items_with_embeddings),
                cluster_distribution={cluster.cluster_id: cluster.member_count for cluster in semantic_clusters},
                insights=f"Market-based clustering found {len(semantic_clusters)} market segments"
            )
            
        except Exception as e:
            logger.error(f"Market-based clustering failed: {e}")
            return await self._cluster_basic_semantic(items_with_embeddings, config)
    
    # Utility and helper methods
    
