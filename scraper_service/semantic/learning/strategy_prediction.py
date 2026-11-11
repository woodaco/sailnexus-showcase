"""Strategy prediction helpers used by `predict_optimal_strategy`:
turns model predictions + applicable rules into a recommended strategy
with reasoning, expected-performance estimate, and risk assessment.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import logging
import statistics
from typing import Any, Dict, List, Tuple

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..learning_system import (
    AdaptationRule,
    LearningObjective,
)


class StrategyPredictionMixin:
    """Strategy prediction helpers used by `predict_optimal_strategy`:"""

    async def _generate_strategy_recommendations(
        self,
        predictions: Dict[str, float],
        confidence_scores: Dict[str, float],
        rules: List[AdaptationRule],
        context: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Generate strategy recommendations based on predictions and rules."""
        recommendations = {
            'primary_strategy': 'default',
            'settings': {},
            'rules_applied': [],
            'confidence': 0.5
        }

        try:
            # Apply high-confidence rules
            for rule in rules[:3]:  # Top 3 rules
                if rule.confidence_threshold >= 0.7:
                    recommendations['rules_applied'].append(rule.rule_id)

                    # Apply rule adaptations
                    adaptation = rule.adaptation
                    if 'settings' in adaptation:
                        recommendations['settings'].update(adaptation['settings'])

            # Determine primary strategy based on predictions
            if predictions:
                best_objective = max(predictions.items(), key=lambda x: x[1])
                if best_objective[1] > 0.7:
                    recommendations['primary_strategy'] = f"optimize_{best_objective[0]}"

            # Calculate overall confidence
            if confidence_scores:
                recommendations['confidence'] = statistics.mean(confidence_scores.values())

        except Exception as e:
            logger.warning(f"Error generating strategy recommendations: {e}")

        return recommendations

    async def _predict_with_model(
        self,
        model_data: Any,
        features: Dict[str, Any],
        objective: LearningObjective
    ) -> Tuple[float, float]:
        """Make prediction using trained model."""
        try:
            # Build feature vector
            feature_vector = []
            for key in ['domain_count', 'javascript_heavy', 'dynamic_content', 'hour', 'is_weekend']:
                feature_vector.append(float(features.get(key, 0)))

            if not feature_vector:
                return 0.5, 0.3

            # Use model if available
            if hasattr(model_data, 'predict'):
                prediction = model_data.predict([feature_vector])[0]
                confidence = self.model_performance.get(objective.value, 0.5)
                return float(prediction), float(confidence)

            return 0.5, 0.3

        except Exception as e:
            logger.warning(f"Error in model prediction: {e}")
            return 0.5, 0.3

    async def _explain_strategy_reasoning(
        self,
        predictions: Dict[str, float],
        rules: List[AdaptationRule],
        recommendations: Dict[str, Any]
    ) -> str:
        """Generate human-readable explanation of strategy reasoning."""
        try:
            explanations = []

            if predictions:
                best_pred = max(predictions.items(), key=lambda x: x[1])
                explanations.append(f"Predicted best outcome for {best_pred[0]}: {best_pred[1]:.2f}")

            if rules:
                explanations.append(f"Applied {len(rules)} relevant adaptation rules")

            strategy = recommendations.get('primary_strategy', 'default')
            confidence = recommendations.get('confidence', 0.5)
            explanations.append(f"Recommended strategy: {strategy} (confidence: {confidence:.2f})")

            return " | ".join(explanations)

        except (KeyError, TypeError, AttributeError) as e:
            logger.debug(f"Error generating explanation: {e}")
            return "Strategy based on learned patterns"

    async def _estimate_expected_performance(
        self,
        recommendations: Dict[str, Any],
        predictions: Dict[str, float]
    ) -> Dict[str, Any]:
        """Estimate expected performance if recommendations are followed."""
        expected = {
            'estimated_success_rate': 0.5,
            'estimated_quality': 0.5,
            'confidence': recommendations.get('confidence', 0.5)
        }

        try:
            if predictions:
                expected['estimated_success_rate'] = predictions.get('success_rate', 0.5)
                expected['estimated_quality'] = predictions.get('quality_score', 0.5)

            # Boost estimates if rules are applied
            rules_applied = len(recommendations.get('rules_applied', []))
            if rules_applied > 0:
                expected['estimated_success_rate'] = min(1.0, expected['estimated_success_rate'] + rules_applied * 0.05)

        except (KeyError, TypeError) as e:
            logger.debug(f"Error estimating expected performance: {e}")

        return expected

    async def _assess_strategy_risk(
        self,
        recommendations: Dict[str, Any],
        confidence_scores: Dict[str, float]
    ) -> Dict[str, Any]:
        """Assess risk level of the recommended strategy."""
        risk = {
            'risk_level': 'medium',
            'risk_score': 0.5,
            'risk_factors': []
        }

        try:
            avg_confidence = statistics.mean(confidence_scores.values()) if confidence_scores else 0.5

            if avg_confidence < 0.3:
                risk['risk_level'] = 'high'
                risk['risk_score'] = 0.8
                risk['risk_factors'].append('Low prediction confidence')
            elif avg_confidence > 0.7:
                risk['risk_level'] = 'low'
                risk['risk_score'] = 0.2

            # Check if using untested rules
            rules_applied = recommendations.get('rules_applied', [])
            for rule_id in rules_applied:
                rule = self.adaptation_rules.get(rule_id)
                if rule and rule.applications < 5:
                    risk['risk_factors'].append(f'Rule {rule_id} has limited applications')
                    risk['risk_score'] = min(1.0, risk['risk_score'] + 0.1)

        except (KeyError, TypeError, statistics.StatisticsError) as e:
            logger.debug(f"Error assessing strategy risk: {e}")

        return risk

    # ADAPTATION METHODS

