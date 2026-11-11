"""Pattern discovery: clustering / temporal / success / market patterns
plus pattern-library bookkeeping and actionable-insight synthesis.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import hashlib
import logging
import statistics
import time
from collections import defaultdict
from datetime import datetime, timezone
from typing import Any, Dict, List

import numpy as np

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from sklearn.cluster import KMeans
from sklearn.preprocessing import StandardScaler

from ..learning_system import LearningEvent


class PatternDiscoveryMixin:
    """Pattern discovery: clustering / temporal / success / market patterns"""

    async def _discover_clustering_patterns(
        self,
        feature_matrix: List[List[float]],
        event_metadata: List[LearningEvent],
        min_strength: float
    ) -> List[Dict[str, Any]]:
        """Discover patterns using clustering analysis."""
        patterns = []

        try:
            if len(feature_matrix) < 10:
                return patterns

            X = np.array(feature_matrix)

            # Standardize features
            scaler = StandardScaler()
            X_scaled = scaler.fit_transform(X)

            # Determine optimal number of clusters (2-5)
            best_n_clusters = 3
            best_score = -1

            for n_clusters in range(2, min(6, len(X_scaled))):
                try:
                    kmeans = KMeans(n_clusters=n_clusters, random_state=42, n_init=10)
                    labels = kmeans.fit_predict(X_scaled)

                    # Silhouette score for cluster quality
                    if len(set(labels)) > 1:
                        from sklearn.metrics import silhouette_score
                        score = silhouette_score(X_scaled, labels)
                        if score > best_score:
                            best_score = score
                            best_n_clusters = n_clusters
                except (ValueError, RuntimeError) as e:
                    logger.debug(f"Clustering with {n_clusters} clusters failed: {e}")
                    continue

            # Final clustering
            kmeans = KMeans(n_clusters=best_n_clusters, random_state=42, n_init=10)
            labels = kmeans.fit_predict(X_scaled)

            # Analyze each cluster
            for cluster_id in range(best_n_clusters):
                cluster_mask = labels == cluster_id
                cluster_events = [e for e, m in zip(event_metadata, cluster_mask) if m]

                if not cluster_events:
                    continue

                # Calculate cluster characteristics
                success_rate = sum(1 for e in cluster_events if e.success) / len(cluster_events)

                # Only report significant patterns
                if success_rate >= min_strength or success_rate <= (1 - min_strength):
                    pattern = {
                        'type': 'clustering',
                        'cluster_id': int(cluster_id),
                        'size': len(cluster_events),
                        'success_rate': float(success_rate),
                        'strength': float(abs(success_rate - 0.5) * 2),
                        'centroid': kmeans.cluster_centers_[cluster_id].tolist(),
                        'pattern_type': 'success_cluster' if success_rate >= min_strength else 'failure_cluster'
                    }
                    patterns.append(pattern)

            logger.debug(f"Discovered {len(patterns)} clustering patterns")

        except ImportError:
            logger.warning("sklearn silhouette_score not available")
        except Exception as e:
            logger.warning(f"Error in clustering pattern discovery: {e}")

        return patterns

    async def _discover_temporal_patterns(
        self,
        recent_events: List[LearningEvent],
        min_strength: float
    ) -> List[Dict[str, Any]]:
        """Discover time-based patterns."""
        patterns = []

        try:
            if len(recent_events) < 20:
                return patterns

            # Analyze hourly success rates
            hourly_success = defaultdict(lambda: {'success': 0, 'total': 0})
            daily_success = defaultdict(lambda: {'success': 0, 'total': 0})

            for event in recent_events:
                if event.timestamp:
                    hour = event.timestamp.hour
                    day = event.timestamp.weekday()

                    hourly_success[hour]['total'] += 1
                    daily_success[day]['total'] += 1

                    if event.success:
                        hourly_success[hour]['success'] += 1
                        daily_success[day]['success'] += 1

            # Find significant hourly patterns
            for hour, data in hourly_success.items():
                if data['total'] >= 5:  # Minimum sample size
                    rate = data['success'] / data['total']
                    if rate >= min_strength or rate <= (1 - min_strength):
                        patterns.append({
                            'type': 'temporal_hourly',
                            'hour': hour,
                            'success_rate': float(rate),
                            'sample_size': data['total'],
                            'strength': float(abs(rate - 0.5) * 2),
                            'recommendation': f"Hour {hour}:00 shows {'high' if rate >= min_strength else 'low'} success rate"
                        })

            # Find significant daily patterns
            day_names = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday']
            for day, data in daily_success.items():
                if data['total'] >= 5:
                    rate = data['success'] / data['total']
                    if rate >= min_strength or rate <= (1 - min_strength):
                        patterns.append({
                            'type': 'temporal_daily',
                            'day': day,
                            'day_name': day_names[day],
                            'success_rate': float(rate),
                            'sample_size': data['total'],
                            'strength': float(abs(rate - 0.5) * 2)
                        })

        except Exception as e:
            logger.warning(f"Error discovering temporal patterns: {e}")

        return patterns

    async def _discover_success_patterns(
        self,
        recent_events: List[LearningEvent],
        min_strength: float
    ) -> List[Dict[str, Any]]:
        """Discover patterns that correlate with success."""
        patterns = []

        try:
            successful_events = [e for e in recent_events if e.success]
            failed_events = [e for e in recent_events if not e.success]

            if not successful_events or not failed_events:
                return patterns

            # Analyze action types
            success_actions = defaultdict(int)
            failure_actions = defaultdict(int)

            for event in successful_events:
                action = event.action_taken.get('type', 'default')
                success_actions[action] += 1

            for event in failed_events:
                action = event.action_taken.get('type', 'default')
                failure_actions[action] += 1

            # Find actions with significantly different success rates
            all_actions = set(success_actions.keys()) | set(failure_actions.keys())

            for action in all_actions:
                success_count = success_actions.get(action, 0)
                failure_count = failure_actions.get(action, 0)
                total = success_count + failure_count

                if total >= 5:
                    success_rate = success_count / total
                    if success_rate >= min_strength:
                        patterns.append({
                            'type': 'success_factor',
                            'factor': 'action_type',
                            'value': action,
                            'success_rate': float(success_rate),
                            'sample_size': total,
                            'strength': float(success_rate),
                            'recommendation': f"Action '{action}' has high success rate"
                        })

        except Exception as e:
            logger.warning(f"Error discovering success patterns: {e}")

        return patterns

    async def _discover_market_patterns(
        self,
        recent_events: List[LearningEvent],
        min_strength: float
    ) -> List[Dict[str, Any]]:
        """Discover market-related patterns."""
        patterns = []

        try:
            # Analyze price ranges and geographic patterns
            price_success = defaultdict(lambda: {'success': 0, 'total': 0})

            for event in recent_events:
                # Check for market features in context
                market_features = event.context.get('market_features', {})

                # Price range analysis
                avg_price = market_features.get('avg_price', 0)
                if avg_price > 0:
                    price_bucket = 'luxury' if avg_price > 200000 else 'mid' if avg_price > 50000 else 'budget'
                    price_success[price_bucket]['total'] += 1
                    if event.success:
                        price_success[price_bucket]['success'] += 1

            # Find significant price patterns
            for bucket, data in price_success.items():
                if data['total'] >= 5:
                    rate = data['success'] / data['total']
                    if rate >= min_strength or rate <= (1 - min_strength):
                        patterns.append({
                            'type': 'market_price',
                            'price_segment': bucket,
                            'success_rate': float(rate),
                            'sample_size': data['total'],
                            'strength': float(abs(rate - 0.5) * 2)
                        })

        except Exception as e:
            logger.warning(f"Error discovering market patterns: {e}")

        return patterns

    async def _store_discovered_pattern(self, pattern: Dict[str, Any]) -> None:
        """Store a discovered pattern in the pattern library."""
        try:
            pattern_type = pattern.get('type', 'unknown')

            # Add metadata
            pattern['discovered_at'] = datetime.now(timezone.utc).isoformat()
            pattern['pattern_id'] = hashlib.md5(
                f"{pattern_type}_{pattern.get('strength', 0)}_{time.time()}".encode()
            ).hexdigest()[:12]

            # Store in library
            self.pattern_library[pattern_type].append(pattern)

            # Keep library size manageable (max 100 patterns per type)
            if len(self.pattern_library[pattern_type]) > 100:
                self.pattern_library[pattern_type] = self.pattern_library[pattern_type][-100:]

        except Exception as e:
            logger.warning(f"Error storing pattern: {e}")

    async def _update_pattern_library(self, patterns: List[Dict[str, Any]]) -> None:
        """Update pattern library with newly discovered patterns."""
        try:
            for pattern in patterns:
                await self._store_discovered_pattern(pattern)

            self.learning_metrics['patterns_discovered'] += len(patterns)
            logger.debug(f"Updated pattern library with {len(patterns)} patterns")

        except Exception as e:
            logger.warning(f"Error updating pattern library: {e}")

    async def _generate_actionable_insights(
        self,
        patterns: List[Dict[str, Any]]
    ) -> List[Dict[str, Any]]:
        """Generate actionable insights from discovered patterns."""
        insights = []

        try:
            for pattern in patterns:
                pattern_type = pattern.get('type', '')
                strength = pattern.get('strength', 0)
                success_rate = pattern.get('success_rate', 0.5)

                if strength >= 0.6:  # Strong pattern
                    if 'temporal' in pattern_type:
                        insights.append({
                            'insight_type': 'scheduling',
                            'priority': 'medium',
                            'title': 'Optimal Timing Detected',
                            'description': pattern.get('recommendation', 'Consider timing optimization'),
                            'pattern_id': pattern.get('pattern_id'),
                            'confidence': strength
                        })

                    elif pattern_type == 'success_factor':
                        insights.append({
                            'insight_type': 'configuration',
                            'priority': 'high',
                            'title': 'High-Success Configuration Found',
                            'description': pattern.get('recommendation', 'Consider applying this configuration'),
                            'pattern_id': pattern.get('pattern_id'),
                            'confidence': strength
                        })

                    elif pattern_type == 'clustering':
                        cluster_type = pattern.get('pattern_type', '')
                        if 'failure' in cluster_type:
                            insights.append({
                                'insight_type': 'avoidance',
                                'priority': 'high',
                                'title': 'Failure Cluster Identified',
                                'description': f'Cluster {pattern.get("cluster_id")} shows low success. Review configuration.',
                                'pattern_id': pattern.get('pattern_id'),
                                'confidence': strength
                            })

            return insights

        except Exception as e:
            logger.warning(f"Error generating actionable insights: {e}")
            return []

    async def _categorize_patterns(self, patterns: List[Dict[str, Any]]) -> Dict[str, int]:
        """Categorize discovered patterns by type."""
        categories = defaultdict(int)
        for pattern in patterns:
            pattern_type = pattern.get('type', 'unknown')
            categories[pattern_type] += 1
        return dict(categories)

    async def _analyze_pattern_strengths(self, patterns: List[Dict[str, Any]]) -> Dict[str, Any]:
        """Analyze the strength distribution of patterns."""
        if not patterns:
            return {'count': 0, 'avg_strength': 0, 'max_strength': 0, 'min_strength': 0}

        strengths = [p.get('strength', 0) for p in patterns]
        return {
            'count': len(patterns),
            'avg_strength': statistics.mean(strengths),
            'max_strength': max(strengths),
            'min_strength': min(strengths),
            'strong_patterns': len([s for s in strengths if s >= 0.7]),
            'moderate_patterns': len([s for s in strengths if 0.4 <= s < 0.7]),
            'weak_patterns': len([s for s in strengths if s < 0.4])
        }

    async def _assess_pattern_business_impact(
        self,
        patterns: List[Dict[str, Any]]
    ) -> Dict[str, Any]:
        """Assess the business impact of discovered patterns."""
        impact = {
            'total_patterns': len(patterns),
            'high_impact': 0,
            'medium_impact': 0,
            'low_impact': 0,
            'actionable_count': 0,
            'estimated_improvement': 0.0
        }

        for pattern in patterns:
            strength = pattern.get('strength', 0)
            success_rate = pattern.get('success_rate', 0.5)

            # Impact based on strength and deviation from baseline
            if strength >= 0.7:
                impact['high_impact'] += 1
                impact['actionable_count'] += 1
                impact['estimated_improvement'] += strength * 0.1
            elif strength >= 0.4:
                impact['medium_impact'] += 1
                impact['estimated_improvement'] += strength * 0.05
            else:
                impact['low_impact'] += 1

        return impact

    async def _generate_pattern_implementation_recommendations(
        self,
        patterns: List[Dict[str, Any]]
    ) -> List[Dict[str, Any]]:
        """Generate implementation recommendations for patterns."""
        recommendations = []

        # Sort patterns by strength
        sorted_patterns = sorted(patterns, key=lambda p: p.get('strength', 0), reverse=True)

        for pattern in sorted_patterns[:10]:  # Top 10 patterns
            rec = {
                'pattern_id': pattern.get('pattern_id'),
                'pattern_type': pattern.get('type'),
                'strength': pattern.get('strength', 0),
                'success_rate': pattern.get('success_rate', 0.5)
            }

            pattern_type = pattern.get('type', '')

            if 'temporal' in pattern_type:
                rec['action'] = 'schedule_optimization'
                rec['description'] = 'Adjust scraping schedule based on temporal pattern'
            elif pattern_type == 'success_factor':
                rec['action'] = 'configuration_update'
                rec['description'] = 'Apply successful configuration pattern'
            elif pattern_type == 'clustering':
                rec['action'] = 'cluster_analysis'
                rec['description'] = 'Review and optimize based on cluster characteristics'
            else:
                rec['action'] = 'review'
                rec['description'] = 'Review pattern for potential optimization'

            recommendations.append(rec)

        return recommendations

    # REINFORCEMENT LEARNING METHODS

