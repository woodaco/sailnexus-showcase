"""Learning metrics: bookkeeping for learning_metrics dict, learning
value computation, performance-improvement deltas, pattern counts, and
recommendation generation.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import hashlib
import logging
import statistics
from datetime import datetime, timezone
from typing import Any, Dict, List

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..learning_system import LearningEvent


class LearningMetricsMixin:
    """Learning metrics: bookkeeping for learning_metrics dict, learning"""

    async def _update_learning_metrics(
        self,
        learning_results: Dict[str, Any],
        adaptations_applied: List[Dict[str, Any]]
    ) -> None:
        """
        Update learning system metrics based on learning outcomes.
        """
        try:
            self.learning_metrics['total_learning_events'] += 1

            # Update from supervised learning
            supervised = learning_results.get('supervised', {})
            if supervised:
                models_updated = len([v for v in supervised.values() if isinstance(v, dict) and v.get('success')])
                self.learning_metrics['models_trained'] += models_updated

            # Update from unsupervised learning
            unsupervised = learning_results.get('unsupervised', {})
            if unsupervised:
                clusters = unsupervised.get('clustering', {})
                self.learning_metrics['patterns_discovered'] += clusters.get('clusters_found', 0)

            # Update adaptation metrics
            self.learning_metrics['successful_adaptations'] += len(adaptations_applied)

            # Calculate adaptation success rate
            total_adaptations = (self.learning_metrics['successful_adaptations'] +
                               self.learning_metrics.get('failed_adaptations', 0))
            if total_adaptations > 0:
                self.learning_metrics['adaptation_success_rate'] = (
                    self.learning_metrics['successful_adaptations'] / total_adaptations
                )

            # Calculate learning efficiency
            if self.learning_metrics['total_learning_events'] > 0:
                self.learning_metrics['learning_efficiency'] = (
                    (self.learning_metrics['patterns_discovered'] +
                     self.learning_metrics['rules_created']) /
                    self.learning_metrics['total_learning_events']
                )

            logger.debug(f"Updated learning metrics: {self.learning_metrics}")

        except Exception as e:
            logger.warning(f"Error updating learning metrics: {e}")

    async def _calculate_learning_value(
        self,
        learning_event: LearningEvent,
        learning_results: Dict[str, Any]
    ) -> float:
        """
        Calculate the value/importance of a learning event.

        Higher values indicate more valuable learning opportunities.
        """
        try:
            learning_value = 0.0

            # Base value from event success/failure (learning from both is valuable)
            if learning_event.success:
                learning_value += 0.2  # Successful events have baseline value
            else:
                learning_value += 0.3  # Failures often teach more

            # Value from supervised learning
            supervised = learning_results.get('supervised', {})
            if supervised:
                for obj_result in supervised.values():
                    if isinstance(obj_result, dict):
                        model_score = obj_result.get('score', 0)
                        learning_value += model_score * 0.1

            # Value from unsupervised learning
            unsupervised = learning_results.get('unsupervised', {})
            if unsupervised:
                # Clusters found
                clusters = unsupervised.get('clustering', {})
                learning_value += clusters.get('clusters_found', 0) * 0.05

                # Anomalies detected (valuable for learning)
                anomalies = unsupervised.get('anomalies', {})
                learning_value += anomalies.get('anomalies_detected', 0) * 0.1

            # Value from reinforcement learning
            reinforcement = learning_results.get('reinforcement', {})
            if reinforcement:
                action_updates = reinforcement.get('action_updates', {})
                if action_updates.get('significant_update'):
                    learning_value += 0.15

            # Cap learning value at 1.0
            learning_value = min(1.0, learning_value)

            # Store in event
            learning_event.learning_value = learning_value

            return learning_value

        except Exception as e:
            logger.warning(f"Error calculating learning value: {e}")
            return 0.0

    async def _calculate_performance_improvement(
        self,
        performance_metrics: Dict[str, float]
    ) -> float:
        """
        Calculate performance improvement compared to baseline.
        """
        try:
            if not self.baseline_metrics or not performance_metrics:
                return 0.0

            improvements = []

            for metric_name, current_value in performance_metrics.items():
                baseline_value = self.baseline_metrics.get(metric_name)
                if baseline_value is not None and baseline_value > 0:
                    improvement = (current_value - baseline_value) / baseline_value
                    improvements.append(improvement)

            if not improvements:
                # Update baseline from current metrics
                for key, value in performance_metrics.items():
                    if key not in self.baseline_metrics:
                        self.baseline_metrics[key] = value
                return 0.0

            # Average improvement across all metrics
            avg_improvement = statistics.mean(improvements)

            # Update improvement history
            for objective in self.learning_objectives:
                if objective.value in performance_metrics:
                    self.improvement_history[objective.value].append({
                        'value': performance_metrics[objective.value],
                        'improvement': avg_improvement,
                        'timestamp': datetime.now(timezone.utc).isoformat()
                    })

            # Update running average
            all_improvements = []
            for history in self.improvement_history.values():
                if history:
                    all_improvements.extend([h['improvement'] for h in history[-10:]])

            if all_improvements:
                self.learning_metrics['avg_improvement_rate'] = statistics.mean(all_improvements)

            return avg_improvement

        except Exception as e:
            logger.warning(f"Error calculating performance improvement: {e}")
            return 0.0

    async def _count_new_patterns(self, features: Dict[str, Any]) -> int:
        """
        Count new patterns discovered in the current learning cycle.
        """
        try:
            new_pattern_count = 0

            # Check each feature category for new patterns
            for category, category_features in features.items():
                if not isinstance(category_features, dict):
                    continue

                # Check if this is a new pattern combination
                pattern_key = f"{category}_{hashlib.md5(str(sorted(category_features.items())).encode()).hexdigest()[:8]}"

                if pattern_key not in self.pattern_library.get('seen_patterns', set()):
                    new_pattern_count += 1

                    # Track seen patterns
                    if 'seen_patterns' not in self.pattern_library:
                        self.pattern_library['seen_patterns'] = set()
                    self.pattern_library['seen_patterns'].add(pattern_key)

            return new_pattern_count

        except Exception as e:
            logger.warning(f"Error counting new patterns: {e}")
            return 0

    async def _generate_learning_recommendations(
        self,
        learning_event: LearningEvent,
        learning_results: Dict[str, Any]
    ) -> List[Dict[str, Any]]:
        """
        Generate actionable recommendations based on learning outcomes.
        """
        recommendations = []

        try:
            # Recommendations based on success/failure
            if not learning_event.success:
                recommendations.append({
                    'type': 'failure_analysis',
                    'priority': 'high',
                    'recommendation': 'Review extraction configuration for the failed URLs',
                    'context': learning_event.context.get('urls', [])[:5]
                })

            # Recommendations from supervised learning
            supervised = learning_results.get('supervised', {})
            for objective, result in supervised.items():
                if isinstance(result, dict) and result.get('success'):
                    score = result.get('score', 0)
                    if score < 0.5:
                        recommendations.append({
                            'type': 'model_improvement',
                            'priority': 'medium',
                            'recommendation': f'Model for {objective} has low score ({score:.2f}). Consider more training data.',
                            'objective': objective
                        })

            # Recommendations from anomalies
            unsupervised = learning_results.get('unsupervised', {})
            anomalies = unsupervised.get('anomalies', {})
            if anomalies.get('anomalies_detected', 0) > 0:
                recommendations.append({
                    'type': 'anomaly_investigation',
                    'priority': 'medium',
                    'recommendation': 'Investigate detected performance anomalies',
                    'anomalies': anomalies.get('anomalies', [])
                })

            # Recommendations for pattern application
            if self.adaptation_rules:
                unapplied_rules = [
                    r for r in self.adaptation_rules.values()
                    if r.applications == 0 and r.confidence_threshold >= 0.7
                ]
                if unapplied_rules:
                    recommendations.append({
                        'type': 'rule_application',
                        'priority': 'low',
                        'recommendation': f'{len(unapplied_rules)} high-confidence rules available for application',
                        'rule_ids': [r.rule_id for r in unapplied_rules[:5]]
                    })

            return recommendations

        except Exception as e:
            logger.warning(f"Error generating learning recommendations: {e}")
            return []

    # PATTERN DISCOVERY METHODS - Used by discover_patterns()

