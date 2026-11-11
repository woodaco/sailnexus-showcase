"""Cluster characterization, quality, insights, and lifecycle helpers

Auto-extracted from semantic_clustering_engine.py during the P5
large-file split. Behavior is unchanged; this module is a mixin
consumed by SemanticClusteringEngine so the orchestrator stays under
1500 LOC.
"""

from __future__ import annotations

import asyncio
import hashlib
import json
import logging
import time
from collections import Counter
from datetime import datetime, timezone
from typing import Any, Dict, List, Optional, Union

try:
    import numpy as np
except ImportError:  # pragma: no cover
    np = None  # type: ignore

try:
    from sklearn.metrics import silhouette_score
except ImportError:  # pragma: no cover
    silhouette_score = None  # type: ignore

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
    ClusterQuality,
    SemanticCluster,
)


class ClusteringAnalysisMixin:
    """Coherence/quality scoring, cluster construction, market enhancement, real-time worker, and merge helpers."""

    
    # Utility and helper methods
    
    def _calculate_coherence_score(self, cluster_embeddings: List[np.ndarray]) -> float:
        """Calculate coherence score based on embedding distances"""
        if len(cluster_embeddings) < 2:
            return 1.0

        try:
            # Check for valid embeddings
            if len(cluster_embeddings[0]) == 0:
                return 0.5  # Default for empty embeddings

            # Calculate centroid
            centroid = np.mean(cluster_embeddings, axis=0)

            # Calculate average distance from centroid
            distances = [np.linalg.norm(embedding - centroid) for embedding in cluster_embeddings]
            avg_distance = np.mean(distances)

            # Handle nan/inf in avg_distance
            if np.isnan(avg_distance) or np.isinf(avg_distance):
                return 0.5  # Default for invalid distance

            # Convert to coherence score (lower distance = higher coherence)
            # Normalize to 0-1 range where 1 is perfect coherence
            max_possible_distance = np.sqrt(len(cluster_embeddings[0]))

            # Avoid division by zero
            if max_possible_distance == 0 or np.isnan(max_possible_distance) or np.isinf(max_possible_distance):
                return 0.5  # Default when normalization is not possible

            coherence = max(0.0, 1.0 - (avg_distance / max_possible_distance))

            # Final check for nan/inf
            if np.isnan(coherence) or np.isinf(coherence):
                return 0.5

            return float(coherence)
        except Exception:
            return 0.5  # Safe default on any error
    

    
    def _extract_content_for_clustering(self, item: Dict[str, Any]) -> Optional[str]:
        """Extract content from item for clustering analysis - USE ALL BOAT DATA"""
        # Build content from ALL boat attributes for better embeddings
        content_parts = []
        
        # Primary boat identification
        if item.get('title'):
            content_parts.append(f"Title: {item['title']}")
        if item.get('make'):
            content_parts.append(f"Make: {item['make']}")
        if item.get('model'):
            content_parts.append(f"Model: {item['model']}")
        if item.get('year'):
            content_parts.append(f"Year: {item['year']}")
        
        # Price information (critical for clustering)
        price = item.get('price') or item.get('asking_price')
        if price:
            content_parts.append(f"Price: ${price}")
        
        # Location (important for market clustering)
        if item.get('location'):
            content_parts.append(f"Location: {item['location']}")
        
        # Physical specifications
        if item.get('length') or item.get('loa'):
            length = item.get('length') or item.get('loa')
            content_parts.append(f"Length: {length}ft")
        if item.get('beam'):
            content_parts.append(f"Beam: {item['beam']}ft")
        if item.get('draft'):
            content_parts.append(f"Draft: {item['draft']}ft")
        if item.get('displacement'):
            content_parts.append(f"Displacement: {item['displacement']}lbs")
        
        # Boat characteristics
        if item.get('boat_type'):
            content_parts.append(f"Type: {item['boat_type']}")
        if item.get('hull_material'):
            content_parts.append(f"Hull: {item['hull_material']}")
        if item.get('engine_type'):
            content_parts.append(f"Engine: {item['engine_type']}")
        if item.get('condition'):
            content_parts.append(f"Condition: {item['condition']}")
        if item.get('seller_type'):
            content_parts.append(f"Seller: {item['seller_type']}")
        
        # Description (if available)
        if item.get('description'):
            # Truncate long descriptions to avoid token limits
            desc = str(item['description'])[:500]
            content_parts.append(f"Description: {desc}")
        
        # Combine all parts
        full_content = " | ".join(content_parts)
        
        # If we have no content, at least try to use whatever fields exist
        if not full_content:
            for key, value in item.items():
                if key not in ['embedding', 'raw_data', 'images', 'id', 'url'] and value:
                    content_parts.append(f"{key}: {value}")
            full_content = " | ".join(content_parts[:20])  # Limit to 20 fields
        
        return full_content if full_content else None
    

    
    def _calculate_cosine_similarity(self, vec1: Union[List, np.ndarray], vec2: Union[List, np.ndarray]) -> float:
        """Calculate cosine similarity between two vectors"""
        try:
            if isinstance(vec1, list):
                vec1 = np.array(vec1)
            if isinstance(vec2, list):
                vec2 = np.array(vec2)
            
            dot_product = np.dot(vec1, vec2)
            norm1 = np.linalg.norm(vec1)
            norm2 = np.linalg.norm(vec2)
            
            if norm1 == 0 or norm2 == 0:
                return 0.0
            
            return float(dot_product / (norm1 * norm2))
        except Exception:
            return 0.0
    

    
    def _determine_quality_grade(self, quality_score: float) -> ClusterQuality:
        """Determine quality grade from numeric score"""
        if quality_score >= 0.8:
            return ClusterQuality.EXCELLENT
        elif quality_score >= 0.6:
            return ClusterQuality.GOOD
        elif quality_score >= 0.4:
            return ClusterQuality.FAIR
        else:
            return ClusterQuality.POOR
    

    
    async def _create_clusters_from_labels(
        self, 
        cluster_labels: np.ndarray, 
        items_with_embeddings: List[Dict[str, Any]], 
        algorithm: ClusteringAlgorithm
    ) -> List[SemanticCluster]:
        """Create SemanticCluster objects from sklearn cluster labels"""
        clusters_dict = {}
        
        # Group items by cluster label
        for i, label in enumerate(cluster_labels):
            if label == -1:  # Skip outliers/noise points
                continue
            if label not in clusters_dict:
                clusters_dict[label] = []
            clusters_dict[label].append(items_with_embeddings[i])
        
        semantic_clusters = []
        for cluster_id, cluster_items in clusters_dict.items():
            if len(cluster_items) == 0:
                continue
                
            cluster_embeddings = [np.array(item['embedding']) for item in cluster_items]
            coherence_score = self._calculate_coherence_score(cluster_embeddings)
            
            # Extract market data
            prices = [float(item.get('price', 0)) for item in cluster_items if item.get('price')]
            lengths = [float(item.get('length', 0)) for item in cluster_items if item.get('length')]
            years = [float(item.get('year', 0)) for item in cluster_items if item.get('year')]
            
            characteristics = await self._analyze_cluster_characteristics(cluster_items)
            
            semantic_cluster = SemanticCluster(
                cluster_id=f"cluster_{cluster_id}",
                label=f"Cluster {cluster_id}",
                algorithm_used=algorithm,
                member_count=len(cluster_items),
                coherence_score=coherence_score,
                centroid_embedding=np.mean(cluster_embeddings, axis=0).tolist(),
                cluster_characteristics=characteristics,
                market_indicators={},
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
        
        return semantic_clusters
    

    
    def _identify_outliers_from_labels(
        self, 
        cluster_labels: np.ndarray, 
        items_with_embeddings: List[Dict[str, Any]]
    ) -> List[str]:
        """Identify outlier items from cluster labels"""
        outliers = []
        for i, label in enumerate(cluster_labels):
            if label == -1:  # DBSCAN marks outliers as -1
                item_id = items_with_embeddings[i].get('id', f'item_{i}')
                outliers.append(str(item_id))
        return outliers
    

    
    def _get_price_range(self, price: float) -> str:
        """Categorize price into ranges"""
        if price < 10000:
            return "under_10k"
        elif price < 25000:
            return "10k_25k"
        elif price < 50000:
            return "25k_50k"
        elif price < 100000:
            return "50k_100k"
        elif price < 250000:
            return "100k_250k"
        else:
            return "over_250k"
    

    
    def _get_location_area(self, location: str) -> str:
        """Categorize location into areas"""
        location_lower = location.lower()
        
        # East Coast
        if any(state in location_lower for state in ['florida', 'fl', 'georgia', 'ga', 'carolina', 'virginia', 'maryland', 'maine', 'massachusetts']):
            return "east_coast"
        # West Coast 
        elif any(state in location_lower for state in ['california', 'ca', 'oregon', 'washington', 'seattle']):
            return "west_coast"
        # Great Lakes
        elif any(lake in location_lower for lake in ['michigan', 'superior', 'huron', 'erie', 'ontario']):
            return "great_lakes"
        # Gulf
        elif any(area in location_lower for area in ['texas', 'louisiana', 'alabama', 'mississippi', 'gulf']):
            return "gulf_coast"
        else:
            return "other"



    def _generate_cache_key(self, content_items: List[Dict[str, Any]], config: ClusteringConfig) -> str:
        """Generate cache key for clustering operation"""
        # Create hash from content and config
        content_hash = hashlib.md5(
            json.dumps([item.get('id', str(i)) for i, item in enumerate(content_items)], sort_keys=True).encode()
        ).hexdigest()[:16]
        
        config_hash = hashlib.md5(
            json.dumps({
                'algorithm': config.algorithm.value,
                'similarity_threshold': config.similarity_threshold,
                'min_cluster_size': config.min_cluster_size
            }, sort_keys=True).encode()
        ).hexdigest()[:8]
        
        return f"{content_hash}_{config_hash}"
    

    
    def _create_empty_result(self, algorithm: ClusteringAlgorithm, start_time: float) -> ClusteringResult:
        """Create empty clustering result"""
        processing_time = (time.time() - start_time) * 1000
        return ClusteringResult(
            clusters=[],
            algorithm_used=algorithm.value if hasattr(algorithm, 'value') else str(algorithm),
            success=False,
            confidence_score=0.0,
            silhouette_score=None,
            quality_score=0.0,
            quality_grade=ClusterQuality.POOR,
            outliers=[],
            processing_time_ms=processing_time,
            total_items_clustered=0,
            cluster_distribution={},
            insights='insufficient_data'
        )
    

    
    def _create_error_result(self, algorithm: ClusteringAlgorithm, error_msg: str, start_time: float) -> ClusteringResult:
        """Create error clustering result"""
        processing_time = (time.time() - start_time) * 1000
        return ClusteringResult(
            clusters=[],
            algorithm_used=algorithm.value if hasattr(algorithm, 'value') else str(algorithm),
            success=False,
            confidence_score=0.0,
            silhouette_score=None,
            quality_score=0.0,
            quality_grade=ClusterQuality.POOR,
            outliers=[],
            processing_time_ms=processing_time,
            total_items_clustered=0,
            cluster_distribution={},
            insights=f'Error: {error_msg}'
        )
    

    
    async def _analyze_cluster_characteristics(self, cluster_items: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Analyze cluster characteristics to extract themes and categories"""
        characteristics = {
            'themes': [],
            'category': 'sailboat',
            'coherence': 0.8,
            'dominant_features': {}
        }
        
        if not cluster_items:
            return characteristics
        
        # Extract common boat types
        boat_types = [item.get('boat_type', '') for item in cluster_items if item.get('boat_type')]
        if boat_types:
            type_counts = Counter(boat_types)
            most_common_type = type_counts.most_common(1)[0][0]
            characteristics['category'] = most_common_type
            characteristics['themes'].append(f"boat_type:{most_common_type}")
        
        # Extract price themes
        prices = [extract_numeric_from_dict(item, ['price', 'asking_price']) for item in cluster_items]
        prices = [p for p in prices if p is not None]
        if prices:
            avg_price = sum(prices) / len(prices)
            price_range = self._get_price_range(avg_price)
            characteristics['themes'].append(f"price_range:{price_range}")
        
        # Extract location themes
        locations = [item.get('location', '') for item in cluster_items if item.get('location')]
        if locations:
            location_areas = [self._get_location_area(loc) for loc in locations]
            area_counts = Counter(location_areas)
            most_common_area = area_counts.most_common(1)[0][0]
            characteristics['themes'].append(f"location:{most_common_area}")
        
        # Extract year themes
        years = [extract_numeric_from_dict(item, ['year']) for item in cluster_items]
        years = [y for y in years if y is not None and y > 1900]
        if years:
            avg_year = sum(years) / len(years)
            if avg_year > 2015:
                characteristics['themes'].append("age:modern")
            elif avg_year > 2000:
                characteristics['themes'].append("age:recent")
            else:
                characteristics['themes'].append("age:vintage")
        
        return characteristics
    

    
    async def _enhance_clusters_with_market_intelligence(
        self, 
        clusters: List[SemanticCluster], 
        items_with_embeddings: List[Dict[str, Any]], 
        market_features: Dict[str, Any]
    ) -> List[SemanticCluster]:
        """Enhance clusters with market intelligence analysis"""
        enhanced_clusters = []
        
        for cluster in clusters:
            # Add market indicators
            cluster.market_indicators.update({
                'market_position': self._determine_market_position(cluster),
                'investment_potential': self._calculate_investment_potential(cluster),
                'demand_level': self._estimate_demand_level(cluster),
                'competition_level': self._assess_competition_level(cluster, clusters)
            })
            
            # Update cluster label with market context
            if cluster.market_indicators.get('market_position'):
                cluster.label = f"{cluster.label} ({cluster.market_indicators['market_position']})"
            
            enhanced_clusters.append(cluster)
        
        return enhanced_clusters
    

    
    async def _calculate_clustering_quality(
        self, 
        clusters: List[SemanticCluster], 
        items_with_embeddings: List[Dict[str, Any]]
    ) -> Dict[str, Any]:
        """Calculate clustering quality metrics"""
        if not clusters:
            return {
                'overall_quality': 0.0,
                'silhouette_score': 0.0,
                'intra_cluster_variance': None,  # None instead of inf for JSON serialization
                'inter_cluster_distance': 0.0,
                'outliers': []
            }
        
        # Calculate silhouette score
        all_embeddings = np.array([item['embedding'] for item in items_with_embeddings])
        cluster_labels = []
        
        for i, item in enumerate(items_with_embeddings):
            for cluster_idx, cluster in enumerate(clusters):
                if item in cluster.items:
                    cluster_labels.append(cluster_idx)
                    break
            else:
                cluster_labels.append(-1)  # outlier
        
        if len(set(cluster_labels)) > 1:
            silhouette_result = silhouette_score(all_embeddings, cluster_labels)
        else:
            silhouette_result = 0.0
        
        # Calculate intra-cluster variance
        intra_variances = []
        for cluster in clusters:
            if len(cluster.items) > 1:
                cluster_embeddings = np.array([item['embedding'] for item in cluster.items])
                centroid = np.mean(cluster_embeddings, axis=0)
                variance = np.mean([np.linalg.norm(emb - centroid) ** 2 for emb in cluster_embeddings])
                intra_variances.append(variance)
        
        avg_intra_variance = np.mean(intra_variances) if intra_variances else 0.0
        
        # Calculate inter-cluster distances
        if len(clusters) > 1:
            centroids = [np.array(cluster.centroid_embedding) for cluster in clusters]
            inter_distances = []
            for i in range(len(centroids)):
                for j in range(i + 1, len(centroids)):
                    distance = np.linalg.norm(centroids[i] - centroids[j])
                    inter_distances.append(distance)
            avg_inter_distance = np.mean(inter_distances)
        else:
            avg_inter_distance = 0.0
        
        # Overall quality combines multiple metrics
        overall_quality = (silhouette_result + min(1.0, avg_inter_distance / 10.0)) / 2.0
        
        return {
            'overall_quality': float(overall_quality),
            'silhouette_score': float(silhouette_result),
            'intra_cluster_variance': float(avg_intra_variance),
            'inter_cluster_distance': float(avg_inter_distance),
            'outliers': [item for i, item in enumerate(items_with_embeddings) if cluster_labels[i] == -1]
        }
    

    
    async def _generate_clustering_insights(
        self, 
        clusters: List[SemanticCluster], 
        items_with_embeddings: List[Dict[str, Any]], 
        market_features: Dict[str, Any]
    ) -> str:
        """Generate human-readable insights from clustering results"""
        if not clusters:
            return "No meaningful clusters found in the data."
        
        insights = []
        
        # Overall clustering summary
        total_items = len(items_with_embeddings)
        clustered_items = sum(len(cluster.items) for cluster in clusters)
        coverage = (clustered_items / total_items) * 100 if total_items > 0 else 0
        
        insights.append(f"Identified {len(clusters)} distinct market segments covering {coverage:.1f}% of listings.")
        
        # Analyze cluster characteristics
        for cluster in clusters:
            cluster_insights = []
            
            # Price analysis
            if cluster.average_price > 0:
                price_range = self._get_price_range(cluster.average_price)
                cluster_insights.append(f"average price ${cluster.average_price:,.0f} ({price_range})")
            
            # Size analysis
            if cluster.average_length > 0:
                cluster_insights.append(f"average length {cluster.average_length:.1f}ft")
            
            # Key themes
            if cluster.key_themes:
                themes_str = ", ".join(cluster.key_themes[:3])
                cluster_insights.append(f"themes: {themes_str}")
            
            if cluster_insights:
                insights.append(f"- {cluster.label}: {'; '.join(cluster_insights)}")
        
        return " ".join(insights)
    

    
    async def _update_metrics(self, result: ClusteringResult, algorithm: ClusteringAlgorithm):
        """Update algorithm performance metrics"""
        if algorithm not in self.algorithm_performance:
            self.algorithm_performance[algorithm] = {
                'usage_count': 0,
                'avg_quality_score': 0.0,
                'avg_processing_time': 0.0
            }
        
        metrics = self.algorithm_performance[algorithm]
        metrics['usage_count'] += 1
        
        # Update running averages
        prev_avg_quality = metrics['avg_quality_score']
        prev_avg_time = metrics['avg_processing_time']
        count = metrics['usage_count']
        
        metrics['avg_quality_score'] = ((prev_avg_quality * (count - 1)) + result.quality_score) / count
        metrics['avg_processing_time'] = ((prev_avg_time * (count - 1)) + result.processing_time_ms) / count
    

    
    def _determine_market_position(self, cluster: SemanticCluster) -> str:
        """Determine market position of cluster"""
        if cluster.average_price > 200000:
            return "luxury"
        elif cluster.average_price > 100000:
            return "premium"
        elif cluster.average_price > 50000:
            return "mid_market"
        else:
            return "budget"
    

    
    def _calculate_investment_potential(self, cluster: SemanticCluster) -> float:
        """Calculate investment potential score for cluster"""
        score = 0.5  # baseline
        
        # Age factor
        if cluster.average_year > 2015:
            score += 0.2
        elif cluster.average_year < 2000:
            score -= 0.2
        
        # Size factor
        if 30 <= cluster.average_length <= 50:
            score += 0.1  # Sweet spot for resale
        
        # Market category factor
        if cluster.market_category in ['catamaran', 'monohull', 'cruiser']:
            score += 0.1
        
        return max(0.0, min(1.0, score))
    

    
    def _estimate_demand_level(self, cluster: SemanticCluster) -> str:
        """Estimate demand level for cluster"""
        if cluster.member_count > 20:
            return "high"
        elif cluster.member_count > 10:
            return "medium"
        else:
            return "low"
    

    
    def _assess_competition_level(self, cluster: SemanticCluster, all_clusters: List[SemanticCluster]) -> str:
        """Assess competition level within cluster"""
        similar_clusters = 0
        for other_cluster in all_clusters:
            if other_cluster != cluster:
                price_diff = abs(cluster.average_price - other_cluster.average_price)
                if price_diff / max(cluster.average_price, 1) < 0.3:  # Within 30% price range
                    similar_clusters += 1
        
        if similar_clusters > 2:
            return "high"
        elif similar_clusters > 0:
            return "medium"
        else:
            return "low"



    async def _initialize_market_patterns(self):
        """Initialize market intelligence patterns from existing data"""
        try:
            # This would load existing market patterns from storage
            # For now, initialize with defaults
            self.market_patterns = {
                'price_ranges': {
                    'budget': (0, 50000),
                    'mid_range': (50000, 200000),
                    'luxury': (200000, 500000),
                    'super_luxury': (500000, float('inf'))
                },
                'boat_categories': {
                    'small': (0, 30),
                    'medium': (30, 50),
                    'large': (50, 80),
                    'mega': (80, float('inf'))
                }
            }
            logger.debug("Market patterns initialized")
        except Exception as e:
            logger.error(f"Failed to initialize market patterns: {e}")
    

    
    async def _load_cluster_history(self):
        """Load cluster history from storage"""
        try:
            # This would load from persistent storage
            # For now, initialize empty
            self.cluster_history = []
            logger.debug("Cluster history loaded")
        except Exception as e:
            logger.debug(f"Could not load cluster history: {e}")
    

    
    async def _start_real_time_clustering(self):
        """Start real-time clustering background task"""
        try:
            self.real_time_enabled = True
            self._real_time_task = asyncio.create_task(
                self._real_time_clustering_worker(),
                name="real-time-clustering",
            )
            logger.debug("Real-time clustering started")
        except Exception as e:
            logger.error(f"Failed to start real-time clustering: {e}")
    

    
    async def _real_time_clustering_worker(self):
        """Background worker for real-time clustering updates"""
        while self.real_time_enabled:
            try:
                # Process clustering queue
                if not self.clustering_queue.empty():
                    update_request = await self.clustering_queue.get()
                    await self._process_real_time_update(update_request)
                
                # Check for cluster merging opportunities
                if len(self.active_clusters) > 20:  # Arbitrary threshold
                    await self.merge_similar_clusters(threshold=0.9)
                
                # Sleep before next iteration
                await asyncio.sleep(30)  # Process every 30 seconds
                
            except Exception as e:
                logger.error(f"Real-time clustering worker error: {e}")
                await asyncio.sleep(60)  # Wait longer on error
    

    
    async def _process_real_time_update(self, update_request):
        """Process a real-time clustering update request"""
        try:
            # Extract update type and data
            update_type = update_request.get('type', 'add_item')
            item_data = update_request.get('item_data')
            
            if update_type == 'add_item' and item_data:
                # Generate embedding for new item
                content = self._extract_content_for_clustering(item_data)
                if content and self.vector_service:
                    embedding = await self.vector_service._get_embedding(content)
                    if embedding:
                        item_with_embedding = {**item_data, 'embedding': embedding}
                        
                        # Find best matching cluster
                        best_cluster = None
                        best_similarity = 0.0
                        
                        for cluster_id, cluster in self.active_clusters.items():
                            similarity = self._calculate_cosine_similarity(embedding, cluster.centroid_embedding)
                            if similarity > best_similarity and similarity > self.config.similarity_threshold:
                                best_similarity = similarity
                                best_cluster = cluster
                        
                        if best_cluster:
                            # Add to existing cluster
                            best_cluster.items.append(item_with_embedding)
                            best_cluster.member_count += 1
                            best_cluster.last_updated = datetime.now(timezone.utc)
                            
                            # Update cluster characteristics
                            characteristics = await self._analyze_cluster_characteristics(best_cluster.items)
                            best_cluster.cluster_characteristics = characteristics
                            
                            logger.info(f"Added item to cluster {best_cluster.cluster_id}")
                        else:
                            # Create new cluster if no good match
                            new_cluster_id = f"cluster_rt_{len(self.active_clusters)}"
                            new_cluster = SemanticCluster(
                                cluster_id=new_cluster_id,
                                label=f"Real-time Cluster {len(self.active_clusters)}",
                                algorithm_used=ClusteringAlgorithm.SEMANTIC_HYBRID,
                                member_count=1,
                                coherence_score=1.0,
                                centroid_embedding=embedding,
                                cluster_characteristics={},
                                market_indicators={},
                                quality_metrics={'coherence': 1.0},
                                created_at=datetime.now(timezone.utc),
                                last_updated=datetime.now(timezone.utc),
                                items=[item_with_embedding]
                            )
                            self.active_clusters[new_cluster_id] = new_cluster
                            logger.info(f"Created new real-time cluster {new_cluster_id}")
            
            elif update_type == 'remove_item':
                item_id = update_request.get('item_id')
                if item_id:
                    for cluster in self.active_clusters.values():
                        cluster.items = [item for item in cluster.items if item.get('id') != item_id]
                        cluster.member_count = len(cluster.items)
            
            elif update_type == 'update_item':
                item_id = update_request.get('item_id')
                new_data = update_request.get('new_data')
                if item_id and new_data:
                    for cluster in self.active_clusters.values():
                        for item in cluster.items:
                            if item.get('id') == item_id:
                                item.update(new_data)
                                break
                                
        except Exception as e:
            logger.error(f"Failed to process real-time update: {e}")
    

    
    async def _generate_semantic_profile(self, cluster: SemanticCluster) -> Dict[str, Any]:
        """Generate semantic profile for a cluster"""
        try:
            profile = {
                'dominant_concepts': [],
                'semantic_coherence': cluster.coherence_score,
                'topic_distribution': {},
                'key_attributes': {},
                'semantic_signature': ''
            }
            
            # Extract dominant concepts from items
            if cluster.items:
                # Analyze boat types
                boat_types = [item.get('boat_type', '') for item in cluster.items if item.get('boat_type')]
                if boat_types:
                    type_counts = Counter(boat_types)
                    profile['dominant_concepts'].extend([f"type:{t}" for t, _ in type_counts.most_common(3)])
                
                # Analyze brands
                makes = [item.get('make', '') for item in cluster.items if item.get('make')]
                if makes:
                    make_counts = Counter(makes)
                    profile['dominant_concepts'].extend([f"brand:{m}" for m, _ in make_counts.most_common(3)])
                
                # Topic distribution based on categories
                categories = [item.get('category', 'sailboat') for item in cluster.items]
                total = len(categories)
                for cat in set(categories):
                    profile['topic_distribution'][cat] = categories.count(cat) / total
                
                # Key attributes
                profile['key_attributes'] = {
                    'avg_price': f"${cluster.average_price:,.0f}" if hasattr(cluster, 'average_price') else 'N/A',
                    'avg_length': f"{cluster.average_length:.1f}ft" if hasattr(cluster, 'average_length') else 'N/A',
                    'avg_year': str(int(cluster.average_year)) if hasattr(cluster, 'average_year') else 'N/A',
                    'size': cluster.member_count
                }
                
                # Create semantic signature
                signature_parts = []
                if cluster.market_indicators.get('market_position'):
                    signature_parts.append(cluster.market_indicators['market_position'])
                if cluster.key_themes:
                    signature_parts.extend(cluster.key_themes[:2])
                profile['semantic_signature'] = "-".join(signature_parts) if signature_parts else "generic-cluster"
            
            return profile
            
        except Exception as e:
            logger.error(f"Failed to generate semantic profile: {e}")
            return {'error': str(e)}
    

    
    async def _assess_cluster_business_value(self, cluster: SemanticCluster) -> Dict[str, Any]:
        """Assess business value of a cluster"""
        try:
            value_assessment = {
                'market_value': 0.0,
                'investment_score': 0.0,
                'liquidity_score': 0.0,
                'growth_potential': 0.0,
                'risk_level': 'medium',
                'recommendations': []
            }
            
            if cluster.items:
                # Calculate market value
                prices = [extract_numeric_from_dict(item, ['price', 'asking_price']) for item in cluster.items]
                prices = [p for p in prices if p is not None]
                if prices:
                    value_assessment['market_value'] = sum(prices)
                    avg_price = sum(prices) / len(prices)
                    
                    # Investment score based on price stability
                    price_std = np.std(prices) if len(prices) > 1 else 0
                    price_cv = (price_std / avg_price) if avg_price > 0 else 1
                    value_assessment['investment_score'] = max(0, 1 - price_cv)  # Lower variation = higher score
                
                # Liquidity score based on cluster size and activity
                value_assessment['liquidity_score'] = min(1.0, cluster.member_count / 20.0)
                
                # Growth potential based on age and condition
                years = [extract_numeric_from_dict(item, ['year']) for item in cluster.items]
                years = [y for y in years if y is not None and y > 1900]
                if years:
                    avg_year = sum(years) / len(years)
                    if avg_year > 2015:
                        value_assessment['growth_potential'] = 0.8
                    elif avg_year > 2005:
                        value_assessment['growth_potential'] = 0.6
                    else:
                        value_assessment['growth_potential'] = 0.4
                
                # Risk assessment
                if value_assessment['investment_score'] < 0.3:
                    value_assessment['risk_level'] = 'high'
                elif value_assessment['investment_score'] > 0.7:
                    value_assessment['risk_level'] = 'low'
                
                # Generate recommendations
                if value_assessment['liquidity_score'] > 0.7:
                    value_assessment['recommendations'].append("High liquidity - good for quick transactions")
                if value_assessment['growth_potential'] > 0.6:
                    value_assessment['recommendations'].append("Strong growth potential - consider for investment")
                if value_assessment['investment_score'] > 0.7:
                    value_assessment['recommendations'].append("Stable pricing - low volatility investment")
            
            return value_assessment
            
        except Exception as e:
            logger.error(f"Failed to assess cluster business value: {e}")
            return {'error': str(e)}
    

    
    async def _generate_cluster_recommendations(self, cluster: SemanticCluster) -> List[str]:
        """Generate actionable recommendations for a cluster"""
        try:
            recommendations = []
            
            if not cluster.items:
                return ["Insufficient data for recommendations"]
            
            # Price-based recommendations
            if hasattr(cluster, 'average_price'):
                if cluster.average_price < 50000:
                    recommendations.append("Budget-friendly segment - emphasize value and affordability")
                elif cluster.average_price > 200000:
                    recommendations.append("Luxury segment - highlight premium features and exclusivity")
            
            # Size-based recommendations
            if cluster.member_count > 20:
                recommendations.append("High-volume cluster - consider bulk listing strategies")
            elif cluster.member_count < 5:
                recommendations.append("Niche cluster - focus on specialized marketing")
            
            # Market position recommendations
            market_pos = cluster.market_indicators.get('market_position')
            if market_pos == 'luxury':
                recommendations.append("Target high-net-worth individuals and yacht clubs")
            elif market_pos == 'budget':
                recommendations.append("Emphasize financing options and entry-level benefits")
            
            # Competition recommendations
            competition = cluster.market_indicators.get('competition_level')
            if competition == 'high':
                recommendations.append("Highly competitive segment - differentiate with unique features")
            elif competition == 'low':
                recommendations.append("Low competition - opportunity for market leadership")
            
            # Quality recommendations
            if cluster.coherence_score > 0.8:
                recommendations.append("Highly coherent cluster - standardize pricing strategy")
            elif cluster.coherence_score < 0.5:
                recommendations.append("Diverse cluster - consider sub-segmentation")
            
            # Investment recommendations
            investment_pot = cluster.market_indicators.get('investment_potential', 0)
            if investment_pot > 0.7:
                recommendations.append("High investment potential - promote as investment opportunity")
            
            return recommendations if recommendations else ["Standard market approach recommended"]
            
        except Exception as e:
            logger.error(f"Failed to generate cluster recommendations: {e}")
            return [f"Error generating recommendations: {str(e)}"]
    

    
    async def _merge_clusters(self, cluster1: SemanticCluster, cluster2: SemanticCluster) -> SemanticCluster:
        """Merge two clusters into one"""
        try:
            # Combine items
            merged_items = cluster1.items + cluster2.items
            
            # Calculate new centroid
            all_embeddings = [item['embedding'] for item in merged_items if 'embedding' in item]
            if all_embeddings:
                merged_centroid = np.mean(all_embeddings, axis=0).tolist()
            else:
                merged_centroid = cluster1.centroid_embedding
            
            # Merge characteristics
            merged_characteristics = await self._analyze_cluster_characteristics(merged_items)
            
            # Calculate merged metrics
            prices = [extract_numeric_from_dict(item, ['price', 'asking_price']) for item in merged_items]
            prices = [p for p in prices if p is not None]
            lengths = [extract_numeric_from_dict(item, ['length', 'loa']) for item in merged_items]
            lengths = [l for l in lengths if l is not None]
            years = [extract_numeric_from_dict(item, ['year']) for item in merged_items]
            years = [y for y in years if y is not None and y > 1900]
            
            # Create merged cluster
            merged_cluster = SemanticCluster(
                cluster_id=cluster1.cluster_id,  # Keep primary cluster ID
                label=f"{cluster1.label} (merged)",
                algorithm_used=cluster1.algorithm_used,
                member_count=len(merged_items),
                coherence_score=(cluster1.coherence_score + cluster2.coherence_score) / 2,
                centroid_embedding=merged_centroid,
                cluster_characteristics=merged_characteristics,
                market_indicators={
                    **cluster1.market_indicators,
                    'merged_from': [cluster1.cluster_id, cluster2.cluster_id]
                },
                quality_metrics={
                    'coherence': (cluster1.coherence_score + cluster2.coherence_score) / 2,
                    'merged': True
                },
                created_at=cluster1.created_at,
                last_updated=datetime.now(timezone.utc),
                items=merged_items,
                representative_items=merged_items[:5],
                key_themes=merged_characteristics.get('themes', []),
                market_category=merged_characteristics.get('category', 'sailboat'),
                average_price=sum(prices) / len(prices) if prices else 0.0,
                average_length=sum(lengths) / len(lengths) if lengths else 0.0,
                average_year=sum(years) / len(years) if years else 0.0
            )
            
            return merged_cluster
            
        except Exception as e:
            logger.error(f"Failed to merge clusters: {e}")
            return cluster1  # Return original on error
    
