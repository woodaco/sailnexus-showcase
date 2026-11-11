"""Adaptation rule generation and application:
builds new `AdaptationRule` instances from observed success/failure
patterns, applies high-confidence rules immediately, and matches rules
to contexts.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import hashlib
import logging
import time
from collections import defaultdict, deque
from datetime import datetime, timezone
from typing import Any, Dict, List

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..learning_system import (
    AdaptationRule,
    LearningEvent,
)


class AdaptationRulesMixin:
    """Adaptation rule generation and application:"""

    async def _generate_adaptation_rules(
        self,
        learning_event: LearningEvent,
        features: Dict[str, Any]
    ) -> List[AdaptationRule]:
        """
        Generate adaptation rules based on learning patterns.

        Analyzes learning events to identify conditions that lead to success/failure
        and creates rules to adapt system behavior accordingly.
        """
        new_rules = []

        try:
            # Only generate rules if we have enough historical data
            if len(self.learning_events) < 10:
                return new_rules

            # Analyze recent events for patterns
            recent_events = list(self.learning_events)[-100:]

            # Group events by success/failure
            successful_events = [e for e in recent_events if e.success]
            failed_events = [e for e in recent_events if not e.success]

            if not successful_events or not failed_events:
                return new_rules

            # Extract common patterns from successful events
            success_patterns = self._extract_success_patterns(successful_events)
            failure_patterns = self._extract_failure_patterns(failed_events)

            # Generate rules for high-confidence patterns
            for pattern in success_patterns:
                if pattern['confidence'] >= self.confidence_threshold:
                    rule_id = hashlib.md5(
                        f"success_{pattern['condition']}_{time.time()}".encode()
                    ).hexdigest()[:12]

                    rule = AdaptationRule(
                        rule_id=rule_id,
                        condition=pattern['condition'],
                        adaptation={'strategy': 'apply_success_pattern', 'details': pattern},
                        confidence_threshold=pattern['confidence'],
                        success_rate=pattern['success_rate'],
                        applications=0,
                        created_at=datetime.now(timezone.utc),
                        last_used=datetime.now(timezone.utc)
                    )
                    new_rules.append(rule)

                    # Store in adaptation rules dict
                    self.adaptation_rules[rule_id] = rule

            # Generate avoidance rules for failure patterns
            for pattern in failure_patterns:
                if pattern['confidence'] >= self.confidence_threshold:
                    rule_id = hashlib.md5(
                        f"avoid_{pattern['condition']}_{time.time()}".encode()
                    ).hexdigest()[:12]

                    rule = AdaptationRule(
                        rule_id=rule_id,
                        condition=pattern['condition'],
                        adaptation={'strategy': 'avoid_failure_pattern', 'details': pattern},
                        confidence_threshold=pattern['confidence'],
                        success_rate=1.0 - pattern['failure_rate'],
                        applications=0,
                        created_at=datetime.now(timezone.utc),
                        last_used=datetime.now(timezone.utc)
                    )
                    new_rules.append(rule)
                    self.adaptation_rules[rule_id] = rule

            # Update metrics
            self.learning_metrics['rules_created'] += len(new_rules)

            logger.info(f"Generated {len(new_rules)} new adaptation rules")

        except Exception as e:
            logger.error(f"Error generating adaptation rules: {e}")

        return new_rules

    def _extract_success_patterns(self, events: List[LearningEvent]) -> List[Dict[str, Any]]:
        """Extract patterns from successful events."""
        patterns = []

        try:
            if not events:
                return patterns

            # Analyze common characteristics
            hour_distribution = defaultdict(int)
            action_distribution = defaultdict(int)

            for event in events:
                hour = event.timestamp.hour if event.timestamp else 12
                hour_distribution[hour] += 1

                action_type = event.action_taken.get('type', 'default')
                action_distribution[action_type] += 1

            total_events = len(events)

            # Find dominant hours (>30% of events)
            for hour, count in hour_distribution.items():
                if count / total_events >= 0.3:
                    patterns.append({
                        'type': 'temporal',
                        'condition': {'preferred_hour': hour},
                        'confidence': count / total_events,
                        'success_rate': 1.0,
                        'occurrences': count
                    })

            # Find dominant actions (>40% of events)
            for action, count in action_distribution.items():
                if count / total_events >= 0.4:
                    patterns.append({
                        'type': 'action',
                        'condition': {'preferred_action': action},
                        'confidence': count / total_events,
                        'success_rate': 1.0,
                        'occurrences': count
                    })

        except Exception as e:
            logger.warning(f"Error extracting success patterns: {e}")

        return patterns

    def _extract_failure_patterns(self, events: List[LearningEvent]) -> List[Dict[str, Any]]:
        """Extract patterns from failed events."""
        patterns = []

        try:
            if not events:
                return patterns

            # Analyze common failure characteristics
            error_types = defaultdict(int)
            context_patterns = defaultdict(int)

            for event in events:
                # Extract error type from outcome
                error_type = event.outcome.get('error_type', 'unknown')
                error_types[error_type] += 1

                # Check context patterns
                if event.context.get('javascript_heavy'):
                    context_patterns['javascript_heavy'] += 1
                if event.context.get('dynamic_content'):
                    context_patterns['dynamic_content'] += 1

            total_events = len(events)

            # Find common error types (>25% of failures)
            for error_type, count in error_types.items():
                if count / total_events >= 0.25:
                    patterns.append({
                        'type': 'error',
                        'condition': {'error_type': error_type},
                        'confidence': count / total_events,
                        'failure_rate': count / total_events,
                        'occurrences': count
                    })

            # Find problematic contexts
            for context, count in context_patterns.items():
                if count / total_events >= 0.3:
                    patterns.append({
                        'type': 'context',
                        'condition': {'problematic_context': context},
                        'confidence': count / total_events,
                        'failure_rate': count / total_events,
                        'occurrences': count
                    })

        except Exception as e:
            logger.warning(f"Error extracting failure patterns: {e}")

        return patterns

    async def _update_performance_models(
        self,
        learning_event: LearningEvent,
        features: Dict[str, Any]
    ) -> None:
        """Update per-objective performance rolling averages from a learning event.

        Called once per `learn_from_scraping_session` invocation. Kept intentionally
        lightweight: it pushes a score sample onto each objective's deque so
        future calls to `_calculate_performance_improvement` have a baseline.
        The heavier supervised/unsupervised/reinforcement passes have already
        run by the time this is called — this is just the metric bookkeeping.
        """
        try:
            outcomes = getattr(learning_event, "outcomes", None) or {}
            metrics = getattr(learning_event, "performance_metrics", None) or {}
            for objective in self.learning_objectives:
                key = objective.value if hasattr(objective, "value") else str(objective)
                score = outcomes.get(key)
                if score is None:
                    score = metrics.get(key)
                if score is None:
                    continue
                try:
                    numeric = float(score)
                except (TypeError, ValueError):
                    continue
                bucket = self.performance_history.setdefault(key, deque(maxlen=500))
                bucket.append(numeric)
        except Exception as e:
            logger.debug(f"_update_performance_models skipped: {e}")

    async def _apply_immediate_adaptations(
        self,
        learning_event: LearningEvent,
        new_rules: List[AdaptationRule]
    ) -> List[Dict[str, Any]]:
        """
        Apply immediate adaptations based on newly generated rules.

        For high-confidence rules, applies adaptations immediately
        to improve system behavior.
        """
        adaptations_applied = []

        try:
            for rule in new_rules:
                # Only apply rules with very high confidence immediately
                if rule.confidence_threshold >= 0.85:
                    adaptation_result = await self._apply_single_adaptation(rule)

                    if adaptation_result.get('success'):
                        adaptations_applied.append({
                            'rule_id': rule.rule_id,
                            'adaptation_type': rule.adaptation.get('strategy'),
                            'applied_at': datetime.now(timezone.utc).isoformat(),
                            'confidence': rule.confidence_threshold
                        })

                        # Update rule usage
                        rule.applications += 1
                        rule.last_used = datetime.now(timezone.utc)

                        self.learning_metrics['successful_adaptations'] += 1

            logger.debug(f"Applied {len(adaptations_applied)} immediate adaptations")

        except Exception as e:
            logger.error(f"Error applying immediate adaptations: {e}")

        return adaptations_applied

    async def _apply_single_adaptation(self, rule: AdaptationRule) -> Dict[str, Any]:
        """Apply a single adaptation rule."""
        try:
            strategy = rule.adaptation.get('strategy', '')

            if strategy == 'apply_success_pattern':
                # Store pattern for future use
                pattern_details = rule.adaptation.get('details', {})
                pattern_type = pattern_details.get('type', 'unknown')
                self.pattern_library[pattern_type].append({
                    'rule_id': rule.rule_id,
                    'condition': rule.condition,
                    'confidence': rule.confidence_threshold,
                    'added_at': datetime.now(timezone.utc).isoformat()
                })
                return {'success': True, 'action': 'pattern_stored'}

            elif strategy == 'avoid_failure_pattern':
                # Store avoidance pattern
                pattern_details = rule.adaptation.get('details', {})
                self.pattern_library['avoidance'].append({
                    'rule_id': rule.rule_id,
                    'condition': rule.condition,
                    'confidence': rule.confidence_threshold,
                    'added_at': datetime.now(timezone.utc).isoformat()
                })
                return {'success': True, 'action': 'avoidance_stored'}

            return {'success': False, 'reason': 'unknown_strategy'}

        except Exception as e:
            logger.warning(f"Error applying adaptation: {e}")
            return {'success': False, 'error': str(e)}

    async def _find_applicable_rules(
        self,
        context: Dict[str, Any],
        features: Dict[str, Any]
    ) -> List[AdaptationRule]:
        """Find adaptation rules applicable to the current context."""
        applicable = []

        try:
            for rule in self.adaptation_rules.values():
                if self._rule_matches_context(rule, context, features):
                    applicable.append(rule)

            # Sort by confidence
            applicable.sort(key=lambda r: r.confidence_threshold, reverse=True)

        except Exception as e:
            logger.warning(f"Error finding applicable rules: {e}")

        return applicable

    def _rule_matches_context(
        self,
        rule: AdaptationRule,
        context: Dict[str, Any],
        features: Dict[str, Any]
    ) -> bool:
        """Check if a rule's conditions match the current context."""
        try:
            condition = rule.condition

            # Check temporal conditions
            if 'preferred_hour' in condition:
                current_hour = datetime.now(timezone.utc).hour
                if abs(current_hour - condition['preferred_hour']) > 2:
                    return False

            # Check action conditions
            if 'preferred_action' in condition:
                current_action = context.get('action_type', 'default')
                if current_action != condition['preferred_action']:
                    return False

            # Check context conditions
            if 'problematic_context' in condition:
                problematic = condition['problematic_context']
                if context.get(problematic):
                    return True  # Rule applies to avoid this context

            return True  # Default: rule applies

        except (KeyError, TypeError, AttributeError) as e:
            logger.debug(f"Error checking rule conditions: {e}")
            return False

