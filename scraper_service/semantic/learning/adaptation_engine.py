"""Adaptation engine: drives `adapt_system_parameters` — analyzes
performance trends, identifies and filters adaptation opportunities,
applies adaptations, and tracks impact.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import logging
import statistics
import time
from datetime import datetime, timezone
from typing import Any, Dict, List

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..learning_system import AdaptationStrategy


class AdaptationEngineMixin:
    """Adaptation engine: drives `adapt_system_parameters` — analyzes"""

    async def _analyze_performance_trends(
        self,
        feedback: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Analyze performance trends from feedback."""
        analysis = {
            'trend_direction': 'stable',
            'trend_strength': 0.0,
            'key_metrics': {},
            'recommendations': []
        }

        try:
            # Extract metrics from feedback
            current_metrics = feedback.get('metrics', {})

            # Compare with historical
            for objective in self.learning_objectives:
                history = self.improvement_history.get(objective.value, [])

                if len(history) >= 5:
                    recent_values = [h.get('value', 0) for h in history[-5:]]
                    older_values = [h.get('value', 0) for h in history[-10:-5]] if len(history) >= 10 else recent_values

                    recent_avg = statistics.mean(recent_values)
                    older_avg = statistics.mean(older_values)

                    trend = recent_avg - older_avg

                    analysis['key_metrics'][objective.value] = {
                        'current': recent_avg,
                        'previous': older_avg,
                        'trend': trend,
                        'improving': trend > 0.05
                    }

                    if trend > 0.1:
                        analysis['trend_direction'] = 'improving'
                        analysis['trend_strength'] = max(analysis['trend_strength'], trend)
                    elif trend < -0.1:
                        analysis['trend_direction'] = 'declining'
                        analysis['trend_strength'] = max(analysis['trend_strength'], abs(trend))
                        analysis['recommendations'].append(f'Review {objective.value} - declining trend')

        except Exception as e:
            logger.warning(f"Error analyzing performance trends: {e}")

        return analysis

    async def _identify_adaptation_opportunities(
        self,
        analysis: Dict[str, Any]
    ) -> List[Dict[str, Any]]:
        """Identify opportunities for system adaptation."""
        opportunities = []

        try:
            # Check for declining metrics
            for metric, data in analysis.get('key_metrics', {}).items():
                if not data.get('improving', True) and data.get('trend', 0) < -0.05:
                    opportunities.append({
                        'id': f"improve_{metric}_{int(time.time())}",
                        'type': 'metric_improvement',
                        'target_metric': metric,
                        'current_value': data.get('current', 0),
                        'target_value': data.get('previous', 0) * 1.1,
                        'priority': 'high' if data['trend'] < -0.1 else 'medium',
                        'confidence': 0.7
                    })

            # Check for underutilized rules
            underutilized_rules = [
                r for r in self.adaptation_rules.values()
                if r.applications < 3 and r.confidence_threshold >= 0.7
            ]

            if underutilized_rules:
                opportunities.append({
                    'id': f"apply_rules_{int(time.time())}",
                    'type': 'rule_application',
                    'rules': [r.rule_id for r in underutilized_rules[:5]],
                    'priority': 'low',
                    'confidence': 0.6
                })

            # Check for pattern library updates
            total_patterns = sum(len(p) for p in self.pattern_library.values() if isinstance(p, list))
            if total_patterns > 50:
                opportunities.append({
                    'id': f"consolidate_patterns_{int(time.time())}",
                    'type': 'pattern_consolidation',
                    'pattern_count': total_patterns,
                    'priority': 'low',
                    'confidence': 0.8
                })

        except Exception as e:
            logger.warning(f"Error identifying adaptation opportunities: {e}")

        return opportunities

    async def _filter_viable_adaptations(
        self,
        opportunities: List[Dict[str, Any]],
        force: bool
    ) -> List[Dict[str, Any]]:
        """Filter adaptations based on viability and strategy."""
        viable = []

        try:
            for opp in opportunities:
                confidence = opp.get('confidence', 0)
                priority = opp.get('priority', 'low')

                # Force mode bypasses confidence threshold
                if force:
                    viable.append(opp)
                    continue

                # Apply strategy-based filtering
                if self.adaptation_strategy == AdaptationStrategy.CONSERVATIVE:
                    if confidence >= 0.8 and priority == 'high':
                        viable.append(opp)
                elif self.adaptation_strategy == AdaptationStrategy.AGGRESSIVE:
                    if confidence >= 0.5:
                        viable.append(opp)
                elif self.adaptation_strategy == AdaptationStrategy.EXPERIMENTAL:
                    viable.append(opp)
                else:  # GRADUAL
                    if confidence >= 0.7:
                        viable.append(opp)

        except Exception as e:
            logger.warning(f"Error filtering adaptations: {e}")

        return viable

    async def _apply_adaptation(self, adaptation: Dict[str, Any]) -> Dict[str, Any]:
        """Apply a single adaptation to the system."""
        try:
            adaptation_type = adaptation.get('type', '')

            if adaptation_type == 'metric_improvement':
                # Update learning objectives priority
                target_metric = adaptation.get('target_metric')
                if target_metric:
                    # Increase learning rate for this objective
                    self.learning_rate = min(0.3, self.learning_rate * 1.1)
                    return {'success': True, 'action': 'increased_learning_rate'}

            elif adaptation_type == 'rule_application':
                # Apply specified rules
                rules = adaptation.get('rules', [])
                applied = 0
                for rule_id in rules:
                    if rule_id in self.adaptation_rules:
                        rule = self.adaptation_rules[rule_id]
                        rule.applications += 1
                        rule.last_used = datetime.now(timezone.utc)
                        applied += 1
                return {'success': True, 'action': 'rules_applied', 'count': applied}

            elif adaptation_type == 'pattern_consolidation':
                # Prune old patterns
                for pattern_type in self.pattern_library:
                    if isinstance(self.pattern_library[pattern_type], list):
                        self.pattern_library[pattern_type] = self.pattern_library[pattern_type][-50:]
                return {'success': True, 'action': 'patterns_consolidated'}

            return {'success': False, 'reason': 'unknown_adaptation_type'}

        except Exception as e:
            logger.warning(f"Error applying adaptation: {e}")
            return {'success': False, 'error': str(e)}

    async def _record_successful_adaptation(
        self,
        adaptation: Dict[str, Any],
        result: Dict[str, Any]
    ) -> None:
        """Record a successful adaptation for learning."""
        try:
            self.adaptation_history.append({
                'adaptation_id': adaptation.get('id'),
                'type': adaptation.get('type'),
                'result': result,
                'success': True,
                'timestamp': datetime.now(timezone.utc).isoformat()
            })

            self.learning_metrics['successful_adaptations'] += 1

        except Exception as e:
            logger.warning(f"Error recording successful adaptation: {e}")

    async def _record_failed_adaptation(
        self,
        adaptation: Dict[str, Any],
        error: str
    ) -> None:
        """Record a failed adaptation for learning."""
        try:
            self.adaptation_history.append({
                'adaptation_id': adaptation.get('id'),
                'type': adaptation.get('type'),
                'error': error,
                'success': False,
                'timestamp': datetime.now(timezone.utc).isoformat()
            })

            self.learning_metrics['failed_adaptations'] = self.learning_metrics.get('failed_adaptations', 0) + 1

        except Exception as e:
            logger.warning(f"Error recording failed adaptation: {e}")

    async def _measure_adaptation_impact(
        self,
        adaptations: List[Dict[str, Any]]
    ) -> float:
        """Measure the cumulative impact of adaptations."""
        if not adaptations:
            return 0.0

        # Estimate impact based on adaptation types and confidence
        total_impact = 0.0

        for adaptation in adaptations:
            confidence = adaptation.get('confidence', 0.5)
            priority = adaptation.get('priority', 'low')

            # Weight by priority
            weight = {'high': 0.3, 'medium': 0.2, 'low': 0.1}.get(priority, 0.1)
            total_impact += confidence * weight

        return min(1.0, total_impact)

    async def _estimate_improvement_impact(
        self,
        adaptations: List[Dict[str, Any]]
    ) -> Dict[str, float]:
        """Estimate expected improvement from adaptations."""
        estimates = {}

        for objective in self.learning_objectives:
            # Base estimate from adaptation count and confidence
            base_improvement = 0.0
            for adaptation in adaptations:
                if adaptation.get('target_metric') == objective.value:
                    base_improvement += adaptation.get('confidence', 0.5) * 0.1

            estimates[objective.value] = min(0.3, base_improvement)

        return estimates

    async def _summarize_system_changes(
        self,
        adaptations: List[Dict[str, Any]]
    ) -> List[str]:
        """Summarize changes made to the system."""
        changes = []

        for adaptation in adaptations:
            adaptation_type = adaptation.get('type', 'unknown')

            if adaptation_type == 'metric_improvement':
                changes.append(f"Adjusted learning rate for {adaptation.get('target_metric')}")
            elif adaptation_type == 'rule_application':
                changes.append(f"Applied {len(adaptation.get('rules', []))} adaptation rules")
            elif adaptation_type == 'pattern_consolidation':
                changes.append("Consolidated pattern library")

        return changes

    async def _generate_monitoring_recommendations(
        self,
        adaptations: List[Dict[str, Any]]
    ) -> List[str]:
        """Generate recommendations for monitoring adaptation effects."""
        recommendations = []

        if adaptations:
            recommendations.append("Monitor performance metrics for the next 24 hours")
            recommendations.append("Review learning event logs for anomalies")

            for adaptation in adaptations:
                if adaptation.get('type') == 'metric_improvement':
                    metric = adaptation.get('target_metric', 'unknown')
                    recommendations.append(f"Track {metric} closely for improvement")

        return recommendations