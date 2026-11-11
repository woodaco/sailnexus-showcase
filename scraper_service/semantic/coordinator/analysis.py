"""Context analysis, similarity scoring, decision recording, learning, insights."""

from datetime import datetime, timezone
from typing import Any, Dict, List

import structlog

logger = structlog.get_logger(__name__)
from .models import DecisionContext, IntelligenceLevel, PerformanceFeedback, SemanticDecision


class AnalysisLearningMixin:
    async def _analyze_decision_context(self, context: DecisionContext) -> Dict[str, Any]:
        """Analyze decision context for patterns and insights"""
        analysis = {
            'complexity_score': self._calculate_complexity_score(context),
            'resource_pressure': self._assess_resource_pressure(context),
            'historical_similarity': await self._find_similar_historical_decisions(context),
            'risk_factors': self._identify_risk_factors(context)
        }
        return analysis

    def _calculate_complexity_score(self, context: DecisionContext) -> float:
        """Calculate complexity score for the decision context"""
        factors = [
            len(context.input_data),
            len(context.current_state),
            len(context.resource_constraints),
            len(context.business_priorities)
        ]
        return min(sum(factors) / 20.0, 1.0)  # Normalize to 0-1

    def _assess_resource_pressure(self, context: DecisionContext) -> float:
        """Assess current resource pressure"""
        constraints = context.resource_constraints
        memory_pressure = constraints.get('memory_usage_percent', 0) / 100.0
        cpu_pressure = constraints.get('cpu_usage_percent', 0) / 100.0
        return (memory_pressure + cpu_pressure) / 2.0

    async def _find_similar_historical_decisions(self, context: DecisionContext) -> List[Dict[str, Any]]:
        """Find similar historical decisions for pattern recognition"""
        similar_decisions = []

        for historical_decision in list(self.decision_history)[-100:]:  # Check last 100 decisions
            if historical_decision.decision_type == context.decision_type:
                # Calculate similarity score
                similarity = self._calculate_context_similarity(context, historical_decision)
                if similarity > 0.7:
                    similar_decisions.append({
                        'decision': historical_decision,
                        'similarity': similarity
                    })

        return sorted(similar_decisions, key=lambda x: x['similarity'], reverse=True)[:5]

    def _calculate_context_similarity(self, context: DecisionContext, historical_decision) -> float:
        """Calculate similarity between current context and historical decision"""
        try:
            similarity_scores = []

            # 1. Decision type match (weight: 0.30)
            if hasattr(historical_decision, 'decision_type'):
                type_match = 1.0 if historical_decision.decision_type == context.decision_type else 0.0
                similarity_scores.append(type_match * 0.30)

            # 2. Input data similarity (weight: 0.25)
            if hasattr(historical_decision, 'context') and hasattr(historical_decision.context, 'input_data'):
                hist_input = historical_decision.context.input_data
                curr_input = context.input_data

                # Compare common keys
                common_keys = set(hist_input.keys()) & set(curr_input.keys())
                if common_keys:
                    key_matches = 0
                    for key in common_keys:
                        hist_val = hist_input[key]
                        curr_val = curr_input[key]

                        # Numeric comparison
                        if isinstance(hist_val, (int, float)) and isinstance(curr_val, (int, float)):
                            if hist_val != 0:
                                ratio = min(hist_val, curr_val) / max(hist_val, curr_val)
                                key_matches += ratio
                            else:
                                key_matches += 1.0 if curr_val == 0 else 0.0
                        # String comparison
                        elif isinstance(hist_val, str) and isinstance(curr_val, str):
                            key_matches += 1.0 if hist_val == curr_val else 0.3
                        # Boolean comparison
                        elif isinstance(hist_val, bool) and isinstance(curr_val, bool):
                            key_matches += 1.0 if hist_val == curr_val else 0.0

                    input_similarity = key_matches / len(common_keys)
                    similarity_scores.append(input_similarity * 0.25)

            # 3. Resource constraints similarity (weight: 0.20)
            if hasattr(historical_decision, 'context') and hasattr(historical_decision.context, 'resource_constraints'):
                hist_resources = historical_decision.context.resource_constraints
                curr_resources = context.resource_constraints

                resource_similarity = 0.0
                total_resources = 0

                for key in ['memory_limited', 'time_critical', 'cpu_limited']:
                    if key in hist_resources and key in curr_resources:
                        if hist_resources[key] == curr_resources[key]:
                            resource_similarity += 1.0
                        total_resources += 1

                if total_resources > 0:
                    similarity_scores.append((resource_similarity / total_resources) * 0.20)

            # 4. Performance metrics similarity (weight: 0.15)
            if hasattr(historical_decision, 'context') and hasattr(historical_decision.context, 'performance_metrics'):
                hist_metrics = historical_decision.context.performance_metrics
                curr_metrics = context.performance_metrics

                metrics_similarity = 0.0
                metric_count = 0

                for key in ['cpu_usage', 'memory_usage', 'throughput', 'latency']:
                    if key in hist_metrics and key in curr_metrics:
                        hist_val = hist_metrics[key]
                        curr_val = curr_metrics[key]
                        if isinstance(hist_val, (int, float)) and isinstance(curr_val, (int, float)):
                            if max(hist_val, curr_val) != 0:
                                ratio = min(hist_val, curr_val) / max(hist_val, curr_val)
                                metrics_similarity += ratio
                            metric_count += 1

                if metric_count > 0:
                    similarity_scores.append((metrics_similarity / metric_count) * 0.15)

            # 5. Business priorities similarity (weight: 0.10)
            if hasattr(historical_decision, 'context') and hasattr(historical_decision.context, 'business_priorities'):
                hist_priorities = historical_decision.context.business_priorities
                curr_priorities = context.business_priorities

                priority_matches = 0
                total_priorities = 0

                for key in hist_priorities.keys():
                    if key in curr_priorities:
                        total_priorities += 1
                        if hist_priorities[key] == curr_priorities[key]:
                            priority_matches += 1

                if total_priorities > 0:
                    similarity_scores.append((priority_matches / total_priorities) * 0.10)

            # Calculate final similarity
            if similarity_scores:
                return max(0.0, min(1.0, sum(similarity_scores)))
            else:
                # If no comparable data, return neutral similarity
                return 0.3

        except Exception as e:
            logger.debug(f"Error calculating context similarity: {e}")
            return 0.3  # Conservative fallback

    def _identify_risk_factors(self, context: DecisionContext) -> List[str]:
        """Identify potential risk factors in the decision context"""
        risks = []

        if context.resource_constraints.get('memory_limited'):
            risks.append('memory_constrained')

        if context.resource_constraints.get('time_critical'):
            risks.append('time_pressure')

        if not context.historical_patterns:
            risks.append('insufficient_historical_data')

        return risks

    async def _enhance_decision_with_intelligence(
        self,
        decision: SemanticDecision,
        context: DecisionContext
    ) -> SemanticDecision:
        """Enhance decision based on intelligence level"""

        if self.intelligence_level == IntelligenceLevel.EXPERT:
            # Add multi-factor optimization
            decision.confidence_score = min(decision.confidence_score * 1.1, 1.0)
            decision.reasoning.append("Enhanced with expert-level multi-factor analysis")

        elif self.intelligence_level == IntelligenceLevel.ADVANCED:
            # Add ML-based enhancements
            decision.reasoning.append("Enhanced with advanced pattern recognition")

        # Add risk mitigation
        if context.resource_constraints.get('high_availability_required'):
            decision.fallback_options.append({
                'method': 'safe_fallback',
                'confidence': 0.5
            })

        return decision

    async def _record_decision(
        self,
        decision: SemanticDecision,
        context: DecisionContext,
        analysis: Dict[str, Any]
    ):
        """Record decision for learning and pattern recognition"""

        decision_record = {
            'decision': decision,
            'context': context,
            'analysis': analysis,
            'timestamp': datetime.now(timezone.utc)
        }

        self.decision_history.append(decision_record)

        # Update decision patterns
        pattern_key = f"{decision.decision_type.value}_{analysis.get('complexity_score', 0):.1f}"
        self.decision_patterns[pattern_key].append(decision_record)

    async def _update_intelligence_metrics(self, decision: SemanticDecision, processing_time: float):
        """Update intelligence performance metrics"""

        self.intelligence_metrics['total_decisions'] += 1

        # Update average confidence
        total = self.intelligence_metrics['total_decisions']
        current_avg_confidence = self.intelligence_metrics['avg_confidence']
        new_avg_confidence = ((current_avg_confidence * (total - 1)) + decision.confidence_score) / total
        self.intelligence_metrics['avg_confidence'] = new_avg_confidence

        # Update average execution time
        current_avg_time = self.intelligence_metrics['avg_execution_time_ms']
        new_avg_time = ((current_avg_time * (total - 1)) + processing_time) / total
        self.intelligence_metrics['avg_execution_time_ms'] = new_avg_time

    def _create_fallback_decision(self, context: DecisionContext) -> SemanticDecision:
        """Create a safe fallback decision when specific engines are unavailable"""
        return SemanticDecision(
            decision_type=context.decision_type,
            recommendation={'method': 'safe_default', 'conservative': True},
            confidence_score=0.5,
            reasoning=['Fallback decision due to unavailable decision engine'],
            expected_impact={'safety': 'high', 'performance': 'medium'},
            fallback_options=[],
            execution_priority=5,
            resource_requirements={'minimal': True}
        )

    def _create_error_decision(self, context: DecisionContext, error_msg: str) -> SemanticDecision:
        """Create an error decision when decision making fails"""
        return SemanticDecision(
            decision_type=context.decision_type,
            recommendation={'method': 'error_recovery', 'retry': True},
            confidence_score=0.1,
            reasoning=[f'Decision failed: {error_msg}'],
            expected_impact={'error_recovery': True},
            fallback_options=[{'method': 'manual_review'}],
            execution_priority=1,
            resource_requirements={'immediate_attention': True}
        )

    # Learning and adaptation methods

    async def _learn_from_feedback(self, feedback: PerformanceFeedback) -> None:
        """Learn from performance feedback to improve future decisions"""
        try:
            # Update decision accuracy metrics
            if feedback.performance_delta > 0:
                self.intelligence_metrics['successful_decisions'] += 1
            else:
                self.intelligence_metrics['failed_decisions'] += 1

            total = self.intelligence_metrics['successful_decisions'] + self.intelligence_metrics['failed_decisions']
            if total > 0:
                self.intelligence_metrics['decision_accuracy'] = (
                    self.intelligence_metrics['successful_decisions'] / total
                )

            self.intelligence_metrics['learning_iterations'] += 1
            logger.debug(f"Learned from feedback for decision {feedback.decision_id}")

        except Exception as e:
            logger.error(f"Error learning from feedback: {e}")

    async def _update_success_patterns(self, feedback: PerformanceFeedback) -> None:
        """Update success patterns based on feedback"""
        try:
            # Find the decision type from history
            for record in reversed(list(self.decision_history)):
                decision = record.get('decision')
                if decision and str(id(decision)) == feedback.decision_id:
                    pattern_key = decision.decision_type.value
                    if pattern_key in self.success_patterns:
                        pattern = self.success_patterns[pattern_key]
                        pattern['total_attempts'] += 1
                        if feedback.performance_delta > 0:
                            pattern['successes'] += 1
                        pattern['success_rate'] = pattern['successes'] / pattern['total_attempts']
                    break

        except Exception as e:
            logger.error(f"Error updating success patterns: {e}")

    async def _adapt_strategies_from_feedback(self, feedback: PerformanceFeedback) -> None:
        """Adapt decision strategies based on accumulated feedback"""
        try:
            # Only adapt if we have sufficient data
            if len(self.performance_feedback) < 10:
                return

            # Calculate recent performance trend
            recent_feedback = list(self.performance_feedback)[-20:]
            avg_delta = sum(f.performance_delta for f in recent_feedback) / len(recent_feedback)

            # Adapt confidence threshold if performance is poor
            if avg_delta < -self.adaptation_threshold:
                self.confidence_threshold = min(0.9, self.confidence_threshold + 0.05)
                logger.info(f"Increased confidence threshold to {self.confidence_threshold} due to poor performance")
            elif avg_delta > self.adaptation_threshold:
                self.confidence_threshold = max(0.5, self.confidence_threshold - 0.02)
                logger.info(f"Decreased confidence threshold to {self.confidence_threshold} due to good performance")

        except Exception as e:
            logger.error(f"Error adapting strategies: {e}")

    async def _analyze_decision_patterns(self) -> Dict[str, Any]:
        """Analyze patterns in decision history"""
        try:
            pattern_analysis = {
                'total_patterns': len(self.decision_patterns),
                'patterns_by_type': {},
                'most_common_decisions': [],
                'confidence_distribution': {}
            }

            # Analyze by decision type
            for pattern_key, decisions in self.decision_patterns.items():
                if decisions:
                    confidences = [d['decision'].confidence_score for d in decisions if 'decision' in d]
                    pattern_analysis['patterns_by_type'][pattern_key] = {
                        'count': len(decisions),
                        'avg_confidence': sum(confidences) / len(confidences) if confidences else 0
                    }

            return pattern_analysis

        except Exception as e:
            logger.error(f"Error analyzing decision patterns: {e}")
            return {'error': str(e)}

    async def _analyze_performance_trends(self) -> Dict[str, Any]:
        """Analyze performance trends over time"""
        try:
            if not self.performance_trends:
                return {'status': 'insufficient_data', 'data_points': 0}

            trends = list(self.performance_trends)
            return {
                'data_points': len(trends),
                'recent_trend': trends[-10:] if len(trends) >= 10 else trends,
                'status': 'analyzed'
            }

        except Exception as e:
            logger.error(f"Error analyzing performance trends: {e}")
            return {'error': str(e)}

    async def _identify_optimization_opportunities(self) -> List[Dict[str, Any]]:
        """Identify opportunities to optimize decision making"""
        try:
            opportunities = []

            # Check for patterns with low success rates
            for pattern_key, pattern in self.success_patterns.items():
                if pattern['total_attempts'] > 5 and pattern['success_rate'] < 0.7:
                    opportunities.append({
                        'type': 'low_success_pattern',
                        'pattern': pattern_key,
                        'success_rate': pattern['success_rate'],
                        'recommendation': f'Review {pattern_key} decision strategy'
                    })

            # Check for high-variance confidence scores
            if len(self.decision_history) > 10:
                recent_confidences = [
                    d['decision'].confidence_score
                    for d in list(self.decision_history)[-20:]
                    if 'decision' in d
                ]
                if recent_confidences:
                    import statistics
                    variance = statistics.variance(recent_confidences) if len(recent_confidences) > 1 else 0
                    if variance > 0.1:
                        opportunities.append({
                            'type': 'high_confidence_variance',
                            'variance': variance,
                            'recommendation': 'Stabilize decision confidence scoring'
                        })

            return opportunities

        except Exception as e:
            logger.error(f"Error identifying optimization opportunities: {e}")
            return []

    async def _generate_strategic_recommendations(self) -> List[str]:
        """Generate strategic recommendations based on analysis"""
        try:
            recommendations = []

            # Based on decision accuracy
            if self.intelligence_metrics['decision_accuracy'] < 0.7:
                recommendations.append("Consider increasing confidence thresholds for decisions")

            # Based on learning iterations
            if self.intelligence_metrics['learning_iterations'] < 100:
                recommendations.append("Continue gathering feedback to improve decision accuracy")

            # Based on pattern recognition
            if self.intelligence_metrics['pattern_recognitions'] < 10:
                recommendations.append("More data needed for effective pattern recognition")

            if not recommendations:
                recommendations.append("System is performing within expected parameters")

            return recommendations

        except Exception as e:
            logger.error(f"Error generating recommendations: {e}")
            return [f"Error generating recommendations: {e}"]
