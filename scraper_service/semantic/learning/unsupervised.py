"""Unsupervised learning: clustering, anomaly detection, and feature
correlation analysis run on accumulated learning events.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import logging
import statistics
from collections import defaultdict
from typing import Any, Dict

import numpy as np

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from sklearn.cluster import KMeans
from sklearn.preprocessing import StandardScaler

from ..learning_system import LearningEvent


class UnsupervisedLearningMixin:
    """Unsupervised learning: clustering, anomaly detection, and feature"""

    async def _perform_unsupervised_learning(
        self,
        learning_event: LearningEvent,
        features: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Perform unsupervised learning for pattern discovery"""
        
        results = {}
        
        try:
            # Clustering analysis
            if self.clustering_engine and len(self.learning_events) > 20:
                clustering_results = await self._analyze_learning_clusters(features)
                results['clustering'] = clustering_results
            
            # Anomaly detection
            anomaly_results = await self._detect_performance_anomalies(learning_event, features)
            results['anomalies'] = anomaly_results
            
            # Feature correlation analysis
            correlation_results = await self._analyze_feature_correlations(features)
            results['correlations'] = correlation_results
            
        except Exception as e:
            logger.debug(f"Unsupervised learning failed: {e}")
        
        return results
    
    async def _analyze_learning_clusters(self, features: Dict[str, Any]) -> Dict[str, Any]:
        """Analyze learning events to discover clusters of similar patterns using KMeans."""
        try:
            # Need minimum events for meaningful clustering
            if len(self.learning_events) < 20:
                return {
                    'clusters_found': 0,
                    'cluster_quality': 0.0,
                    'status': 'insufficient_data',
                    'min_required': 20,
                    'current_count': len(self.learning_events)
                }

            # Build feature matrix from learning events
            feature_matrix = []
            event_list = list(self.learning_events)[-500:]  # Last 500 events

            for event in event_list:
                feature_vector = self._build_feature_vector(event, features)
                if feature_vector:
                    feature_matrix.append(feature_vector)

            if len(feature_matrix) < 20:
                return {
                    'clusters_found': 0,
                    'cluster_quality': 0.0,
                    'status': 'insufficient_valid_features'
                }

            X = np.array(feature_matrix)

            # Standardize features
            scaler = StandardScaler()
            X_scaled = scaler.fit_transform(X)

            # Determine optimal number of clusters using elbow method
            max_clusters = min(8, len(X_scaled) // 5)
            best_n_clusters = 3
            best_silhouette = -1

            for n_clusters in range(2, max_clusters + 1):
                try:
                    kmeans = KMeans(n_clusters=n_clusters, random_state=42, n_init=10)
                    labels = kmeans.fit_predict(X_scaled)

                    if len(set(labels)) > 1:
                        from sklearn.metrics import silhouette_score
                        score = silhouette_score(X_scaled, labels)
                        if score > best_silhouette:
                            best_silhouette = score
                            best_n_clusters = n_clusters
                except (ValueError, RuntimeError) as e:
                    logger.debug(f"Clustering with {n_clusters} clusters failed: {e}")
                    continue

            # Final clustering with optimal number
            kmeans = KMeans(n_clusters=best_n_clusters, random_state=42, n_init=10)
            labels = kmeans.fit_predict(X_scaled)

            # Analyze clusters
            cluster_analysis = []
            for cluster_id in range(best_n_clusters):
                cluster_mask = labels == cluster_id
                cluster_events = [e for e, m in zip(event_list[-len(labels):], cluster_mask) if m]

                if cluster_events:
                    success_count = sum(1 for e in cluster_events if e.success)
                    success_rate = success_count / len(cluster_events)

                    cluster_analysis.append({
                        'cluster_id': int(cluster_id),
                        'size': len(cluster_events),
                        'success_rate': float(success_rate),
                        'is_success_cluster': success_rate >= 0.7,
                        'is_failure_cluster': success_rate <= 0.3
                    })

            return {
                'clusters_found': best_n_clusters,
                'cluster_quality': float(best_silhouette) if best_silhouette > 0 else 0.0,
                'total_events_clustered': len(feature_matrix),
                'cluster_details': cluster_analysis,
                'status': 'ok'
            }

        except ImportError:
            return {'error': 'sklearn not available', 'status': 'error'}
        except Exception as e:
            logger.warning(f"Error in cluster analysis: {e}")
            return {'error': str(e), 'status': 'error'}

    async def _detect_performance_anomalies(
        self,
        learning_event: LearningEvent,
        features: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Detect anomalies in performance metrics using statistical methods."""
        try:
            anomalies = []

            # Build historical statistics from recent events
            if len(self.learning_events) < 10:
                # Not enough history for statistical anomaly detection
                # Fall back to simple threshold-based detection
                if learning_event.performance_metrics:
                    for metric, value in learning_event.performance_metrics.items():
                        if isinstance(value, (int, float)):
                            if value < 0.1 or value > 0.99:
                                anomalies.append({
                                    'metric': metric,
                                    'value': float(value),
                                    'type': 'threshold_violation',
                                    'severity': 'high'
                                })

                return {
                    'anomalies_detected': len(anomalies),
                    'anomalies': anomalies,
                    'detection_method': 'threshold'
                }

            # Compute historical statistics for each metric
            metric_history = defaultdict(list)
            recent_events = list(self.learning_events)[-100:]

            for event in recent_events:
                if event.performance_metrics:
                    for metric, value in event.performance_metrics.items():
                        if isinstance(value, (int, float)):
                            metric_history[metric].append(float(value))

            # Check current event against historical distribution
            if learning_event.performance_metrics:
                for metric, value in learning_event.performance_metrics.items():
                    if not isinstance(value, (int, float)):
                        continue

                    value = float(value)
                    history = metric_history.get(metric, [])

                    if len(history) >= 10:
                        mean = statistics.mean(history)
                        stdev = statistics.stdev(history) if len(history) > 1 else 0.1

                        # Z-score based anomaly detection
                        if stdev > 0:
                            z_score = (value - mean) / stdev

                            if abs(z_score) > 3:
                                anomalies.append({
                                    'metric': metric,
                                    'value': value,
                                    'type': 'statistical_outlier',
                                    'z_score': float(z_score),
                                    'mean': float(mean),
                                    'std': float(stdev),
                                    'severity': 'critical' if abs(z_score) > 4 else 'high'
                                })
                            elif abs(z_score) > 2:
                                anomalies.append({
                                    'metric': metric,
                                    'value': value,
                                    'type': 'moderate_deviation',
                                    'z_score': float(z_score),
                                    'mean': float(mean),
                                    'std': float(stdev),
                                    'severity': 'medium'
                                })

                    # Also check for sudden changes (comparing to last few values)
                    if len(history) >= 5:
                        recent_mean = statistics.mean(history[-5:])
                        if recent_mean > 0:
                            change_ratio = value / recent_mean
                            if change_ratio < 0.5 or change_ratio > 2.0:
                                anomalies.append({
                                    'metric': metric,
                                    'value': value,
                                    'type': 'sudden_change',
                                    'change_ratio': float(change_ratio),
                                    'recent_mean': float(recent_mean),
                                    'severity': 'medium'
                                })

            return {
                'anomalies_detected': len(anomalies),
                'anomalies': anomalies,
                'detection_method': 'statistical',
                'metrics_analyzed': len(metric_history)
            }

        except Exception as e:
            logger.warning(f"Error detecting anomalies: {e}")
            return {'error': str(e), 'anomalies_detected': 0, 'anomalies': []}

    async def _analyze_feature_correlations(self, features: Dict[str, Any]) -> Dict[str, Any]:
        """Analyze correlations between features and performance."""
        try:
            if len(self.learning_events) < 20:
                return {
                    'correlations_computed': False,
                    'top_features': [],
                    'status': 'not_enough_data'
                }

            # Build feature matrix from learning events
            feature_names = []
            feature_matrix = []
            target_values = []

            for event in list(self.learning_events)[-500:]:  # Last 500 events
                feature_vector = self._build_feature_vector(event, features)
                if feature_vector:
                    feature_matrix.append(feature_vector)
                    # Use success rate as target
                    target_values.append(1.0 if event.success else 0.0)

            if len(feature_matrix) < 20:
                return {
                    'correlations_computed': False,
                    'top_features': [],
                    'status': 'not_enough_data'
                }

            X = np.array(feature_matrix)
            y = np.array(target_values)

            # Compute correlation between each feature and target
            correlations = []
            feature_labels = ['quality', 'time', 'success_rate', 'coverage', 'hour', 'success_flag']

            for i in range(X.shape[1]):
                if i < len(feature_labels):
                    corr = np.corrcoef(X[:, i], y)[0, 1]
                    if not np.isnan(corr):
                        correlations.append({
                            'feature': feature_labels[i],
                            'correlation': float(corr),
                            'importance': abs(float(corr))
                        })

            # Sort by absolute correlation
            correlations.sort(key=lambda x: x['importance'], reverse=True)

            return {
                'correlations_computed': True,
                'top_features': correlations[:10],
                'status': 'ok',
                'samples_analyzed': len(feature_matrix)
            }
        except Exception as e:
            logger.warning(f"Error analyzing feature correlations: {e}")
            return {'error': str(e), 'status': 'error'}

    # CORE LEARNING METHODS - These are called by learn_from_scraping_session

