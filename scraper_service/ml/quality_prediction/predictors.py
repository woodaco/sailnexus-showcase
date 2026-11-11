"""Individual model classes (simplified implementations)."""

import statistics
from typing import Dict, Optional

from .types import QualityFeatures

import structlog

logger = structlog.get_logger(__name__)
class DomainSpecificPredictor:
    """Domain-specific quality prediction model"""

    def __init__(self):
        # Mutable domain scores that retrain() will update
        self.domain_scores: Dict[str, float] = {
            'yachtworld.com': 0.85,
            'boats.com': 0.80,
            'boattrader.com': 0.75,
            'sailboatlistings.com': 0.70,
            'rightboat.com': 0.75
        }
        # Default score for unknown domains
        self.default_score: float = 0.6
        # Weight given to the base domain score vs historical success rate
        self.base_weight: float = 0.7
        self.history_weight: float = 0.3

    async def predict(self, features: QualityFeatures) -> float:
        """Predict quality based on domain-specific patterns"""
        try:
            base_score = self.domain_scores.get(features.domain, self.default_score)

            # Adjust based on historical performance
            adjusted_score = base_score * self.base_weight + features.domain_success_rate * self.history_weight

            return max(0.0, min(1.0, adjusted_score))

        except (ValueError, TypeError, RuntimeError) as e:
            logger.warning("DomainSpecificPredictor.predict failed, returning default: %s", e)
            return 0.6

    async def retrain(self, features, targets):
        """Retrain domain-specific model using feedback data.

        ``targets`` is a list of actual quality scores collected from extraction
        results stored alongside the training samples in
        ``QualityPredictor.training_data``.

        Updates the default score for unknown domains and rebalances the weight
        between static domain scores and historical success rate based on
        observed quality variance.
        """
        if not targets:
            return

        try:
            mean_quality = statistics.mean(targets)
            stdev_quality = statistics.stdev(targets) if len(targets) > 1 else 0.0

            # Adapt the default score for unknown domains toward observed quality
            learning_rate = 0.1
            self.default_score = self.default_score * (1 - learning_rate) + mean_quality * learning_rate
            self.default_score = max(0.2, min(0.9, self.default_score))

            # If prediction variance is high, lean more on historical success rate
            # (it adapts faster) rather than static base scores.
            if stdev_quality > 0.25:
                # High variance: trust history more
                self.base_weight = max(0.4, self.base_weight - 0.02)
                self.history_weight = 1.0 - self.base_weight
            elif stdev_quality < 0.1 and len(targets) >= 20:
                # Low variance with enough data: trust base scores more
                self.base_weight = min(0.8, self.base_weight + 0.02)
                self.history_weight = 1.0 - self.base_weight

            logger.debug(
                "DomainSpecificPredictor retrained: default_score=%.2f, "
                "base_weight=%.2f, history_weight=%.2f (samples=%d, mean=%.2f, stdev=%.2f)",
                self.default_score, self.base_weight, self.history_weight,
                len(targets), mean_quality, stdev_quality
            )
        except Exception as e:
            logger.warning("DomainSpecificPredictor.retrain failed: %s", e)


class ContentBasedPredictor:
    """Content-based quality prediction model"""

    def __init__(self):
        # Adjustable weights for content quality scoring
        self.structure_weight: float = 0.2
        self.density_weight: float = 0.15
        self.length_high_bonus: float = 0.2     # content_length > 3000
        self.length_mid_bonus: float = 0.1      # content_length > 1000
        self.boat_keyword_weight: float = 0.25
        self.spec_section_weight: float = 0.2
        # Thresholds for content length tiers
        self.length_high_threshold: int = 3000
        self.length_mid_threshold: int = 1000

    async def predict(self, features: QualityFeatures) -> float:
        """Predict quality based on content features"""
        try:
            score = 0.0

            # Content structure
            score += features.html_structure_score * self.structure_weight

            # Text density
            score += min(features.text_density, 0.8) * self.density_weight

            # Content length
            if features.content_length > self.length_high_threshold:
                score += self.length_high_bonus
            elif features.content_length > self.length_mid_threshold:
                score += self.length_mid_bonus

            # Sailboat-specific content
            if features.has_boat_keywords:
                score += self.boat_keyword_weight
            if features.has_specification_sections:
                score += self.spec_section_weight

            return max(0.0, min(1.0, score))

        except Exception as e:
            # Fallback scoring based on partial features
            logger.debug(f"ContentBasedPredictor exception, using fallback: {e}")

            fallback_scores = []
            weights = []

            # Try to evaluate individual features safely
            try:
                if hasattr(features, 'html_structure_score'):
                    fallback_scores.append(features.html_structure_score)
                    weights.append(0.2)
            except (TypeError, AttributeError) as e:
                logger.debug("Fallback feature access failed for html_structure_score: %s", e)

            try:
                if hasattr(features, 'text_density'):
                    fallback_scores.append(min(features.text_density, 0.8))
                    weights.append(0.15)
            except (TypeError, AttributeError) as e:
                logger.debug("Fallback feature access failed for text_density: %s", e)

            try:
                if hasattr(features, 'content_length'):
                    if features.content_length > 3000:
                        fallback_scores.append(1.0)
                        weights.append(0.2)
                    elif features.content_length > 1000:
                        fallback_scores.append(0.5)
                        weights.append(0.1)
            except (TypeError, AttributeError) as e:
                logger.debug("Fallback feature access failed for content_length: %s", e)

            try:
                if hasattr(features, 'has_boat_keywords') and features.has_boat_keywords:
                    fallback_scores.append(1.0)
                    weights.append(0.25)
            except (TypeError, AttributeError) as e:
                logger.debug("Fallback feature access failed for has_boat_keywords: %s", e)

            try:
                if hasattr(features, 'has_specification_sections') and features.has_specification_sections:
                    fallback_scores.append(1.0)
                    weights.append(0.2)
            except (TypeError, AttributeError) as e:
                logger.debug("Fallback feature access failed for has_specification_sections: %s", e)

            # Calculate weighted average if we have any scores
            if fallback_scores and weights:
                total_weight = sum(weights)
                weighted_sum = sum(score * weight for score, weight in zip(fallback_scores, weights))
                return max(0.0, min(1.0, weighted_sum / total_weight))

            # Ultimate fallback: minimal quality based on basic heuristics
            try:
                if hasattr(features, 'content_length') and features.content_length > 1000:
                    return 0.4  # Some content present
                return 0.3  # Minimal content
            except (TypeError, AttributeError) as e:
                logger.debug("ContentBasedPredictor ultimate fallback triggered: %s", e)
                return 0.3  # Absolute fallback

    async def retrain(self, features, targets):
        """Retrain content-based model by adjusting scoring weights.

        When observed quality (``targets``) is consistently high, content-centric
        weights (boat keywords, spec sections) are reinforced. When quality is
        low, structural weights (HTML structure, text density) are given more
        influence so the model becomes more conservative.
        """
        if not targets:
            return

        try:
            mean_quality = statistics.mean(targets)
            learning_rate = 0.05

            if mean_quality > 0.7:
                # Good quality: reinforce content-specific signals
                self.boat_keyword_weight = min(0.4, self.boat_keyword_weight + learning_rate)
                self.spec_section_weight = min(0.35, self.spec_section_weight + learning_rate)
                # Slightly reduce structural weights to stay normalised
                self.structure_weight = max(0.1, self.structure_weight - learning_rate * 0.5)
                self.density_weight = max(0.05, self.density_weight - learning_rate * 0.5)
            elif mean_quality < 0.4:
                # Poor quality: lean more on structural indicators
                self.structure_weight = min(0.35, self.structure_weight + learning_rate)
                self.density_weight = min(0.25, self.density_weight + learning_rate)
                # Reduce content-specific weights
                self.boat_keyword_weight = max(0.1, self.boat_keyword_weight - learning_rate * 0.5)
                self.spec_section_weight = max(0.1, self.spec_section_weight - learning_rate * 0.5)

            logger.debug(
                "ContentBasedPredictor retrained: structure=%.2f, density=%.2f, "
                "boat_kw=%.2f, spec=%.2f (samples=%d, mean_quality=%.2f)",
                self.structure_weight, self.density_weight,
                self.boat_keyword_weight, self.spec_section_weight,
                len(targets), mean_quality
            )
        except Exception as e:
            logger.warning("ContentBasedPredictor.retrain failed: %s", e)


class HybridPredictor:
    """Hybrid prediction model combining multiple approaches"""

    def __init__(self):
        # Component weights (must sum to 1.0)
        self.domain_weight: float = 0.4
        self.content_weight: float = 0.4
        self.technical_weight: float = 0.2
        # Internal sub-predictors for delegation during retrain
        self._domain_predictor: Optional[DomainSpecificPredictor] = None
        self._content_predictor: Optional[ContentBasedPredictor] = None

    async def predict(self, features: QualityFeatures) -> float:
        """Hybrid prediction combining domain and content features"""
        try:
            # Domain component
            domain_score = features.domain_success_rate

            # Content component
            content_score = (features.html_structure_score +
                           min(features.text_density, 0.8) +
                           (0.5 if features.has_boat_keywords else 0.0)) / 3

            # Technical component
            technical_score = 0.8 if features.status_code == 200 else 0.3
            if features.response_time < 2.0:
                technical_score += 0.2

            hybrid_score = (domain_score * self.domain_weight +
                          content_score * self.content_weight +
                          technical_score * self.technical_weight)

            return max(0.0, min(1.0, hybrid_score))

        except Exception as e:
            # Fallback scoring with weighted average of available components
            logger.debug(f"HybridPredictor exception, using fallback: {e}")

            component_scores = []
            component_weights = []

            # Try domain component
            try:
                if hasattr(features, 'domain_success_rate'):
                    domain_score = features.domain_success_rate
                    component_scores.append(domain_score)
                    component_weights.append(self.domain_weight)
            except (TypeError, AttributeError) as e:
                logger.debug("HybridPredictor fallback: domain component failed: %s", e)

            # Try content component
            try:
                content_parts = []
                if hasattr(features, 'html_structure_score'):
                    content_parts.append(features.html_structure_score)
                if hasattr(features, 'text_density'):
                    content_parts.append(min(features.text_density, 0.8))
                if hasattr(features, 'has_boat_keywords'):
                    content_parts.append(0.5 if features.has_boat_keywords else 0.0)

                if content_parts:
                    content_score = sum(content_parts) / len(content_parts)
                    component_scores.append(content_score)
                    component_weights.append(self.content_weight)
            except (TypeError, AttributeError) as e:
                logger.debug("HybridPredictor fallback: content component failed: %s", e)

            # Try technical component
            try:
                technical_score = 0.5  # Default technical score
                if hasattr(features, 'status_code'):
                    technical_score = 0.8 if features.status_code == 200 else 0.3
                if hasattr(features, 'response_time') and features.response_time < 2.0:
                    technical_score += 0.2

                component_scores.append(min(1.0, technical_score))
                component_weights.append(self.technical_weight)
            except (TypeError, AttributeError) as e:
                logger.debug("HybridPredictor fallback: technical component failed: %s", e)

            # Calculate weighted average of available components
            if component_scores and component_weights:
                total_weight = sum(component_weights)
                weighted_sum = sum(score * weight for score, weight in zip(component_scores, component_weights))
                return max(0.0, min(1.0, weighted_sum / total_weight))

            # Ultimate fallback: use basic heuristics
            try:
                # Check for any positive indicators
                fallback_score = 0.35  # Baseline
                if hasattr(features, 'content_length') and features.content_length > 1000:
                    fallback_score += 0.1
                if hasattr(features, 'is_detail_page') and features.is_detail_page:
                    fallback_score += 0.1
                return min(1.0, fallback_score)
            except (TypeError, AttributeError) as e:
                logger.debug("HybridPredictor ultimate fallback triggered: %s", e)
                return 0.35  # Absolute minimum fallback

    async def retrain(self, features, targets):
        """Retrain hybrid model by delegating to sub-predictors and adjusting
        component weights based on overall observed quality variance.

        If targets show high variance, the technical component (response time,
        status code) gets more weight because it is the most objective signal.
        If quality is consistently high or low, the domain and content
        components are rebalanced.
        """
        if not targets:
            return

        try:
            # Delegate retraining to internal sub-predictors if available
            if self._domain_predictor is not None:
                await self._domain_predictor.retrain(features, targets)
            if self._content_predictor is not None:
                await self._content_predictor.retrain(features, targets)

            mean_quality = statistics.mean(targets)
            stdev_quality = statistics.stdev(targets) if len(targets) > 1 else 0.0
            adjustment = 0.02

            if stdev_quality > 0.25:
                # High variance: increase technical weight (most objective)
                self.technical_weight = min(0.4, self.technical_weight + adjustment)
                # Reduce the other two proportionally
                remaining = 1.0 - self.technical_weight
                ratio = self.domain_weight / max(self.domain_weight + self.content_weight, 0.01)
                self.domain_weight = remaining * ratio
                self.content_weight = remaining * (1 - ratio)
            elif mean_quality > 0.7:
                # Consistently good: lean into domain knowledge
                self.domain_weight = min(0.55, self.domain_weight + adjustment)
                remaining = 1.0 - self.domain_weight
                ratio = self.content_weight / max(self.content_weight + self.technical_weight, 0.01)
                self.content_weight = remaining * ratio
                self.technical_weight = remaining * (1 - ratio)
            elif mean_quality < 0.4:
                # Consistently poor: lean into content signals
                self.content_weight = min(0.55, self.content_weight + adjustment)
                remaining = 1.0 - self.content_weight
                ratio = self.domain_weight / max(self.domain_weight + self.technical_weight, 0.01)
                self.domain_weight = remaining * ratio
                self.technical_weight = remaining * (1 - ratio)

            logger.debug(
                "HybridPredictor retrained: domain=%.2f, content=%.2f, technical=%.2f "
                "(samples=%d, mean=%.2f, stdev=%.2f)",
                self.domain_weight, self.content_weight, self.technical_weight,
                len(targets), mean_quality, stdev_quality
            )
        except Exception as e:
            logger.warning("HybridPredictor.retrain failed: %s", e)


class EnsemblePredictor:
    """Ensemble model combining other predictions"""

    def __init__(self):
        # Adjustable base score and feature boost weights
        self.base_score: float = 0.6
        self.detail_page_boost: float = 0.1
        self.domain_success_boost: float = 0.1
        self.spec_section_boost: float = 0.1
        self.content_length_boost: float = 0.1
        # Threshold for domain_success_rate to trigger boost
        self.domain_success_threshold: float = 0.7
        # Threshold for content_length to trigger boost
        self.content_length_threshold: int = 2000

    async def predict(self, features: QualityFeatures) -> float:
        """Meta-prediction based on feature reliability"""
        try:
            reliability_score = self.base_score

            # Boost for reliable features
            if features.is_detail_page:
                reliability_score += self.detail_page_boost
            if features.domain_success_rate > self.domain_success_threshold:
                reliability_score += self.domain_success_boost
            if features.has_specification_sections:
                reliability_score += self.spec_section_boost
            if features.content_length > self.content_length_threshold:
                reliability_score += self.content_length_boost

            return max(0.0, min(1.0, reliability_score))

        except (ValueError, TypeError, RuntimeError) as e:
            logger.warning("EnsemblePredictor.predict failed, returning default: %s", e)
            return 0.6

    async def retrain(self, features, targets):
        """Retrain ensemble model by adjusting feature boost weights.

        Compares the mean observed quality against the current base score to
        determine whether the model is systematically over- or under-predicting,
        then nudges the base score and individual boost weights accordingly.
        """
        if not targets:
            return

        try:
            mean_quality = statistics.mean(targets)
            learning_rate = 0.05

            # Adjust base score toward observed mean quality
            prediction_bias = mean_quality - self.base_score
            self.base_score += prediction_bias * learning_rate
            self.base_score = max(0.3, min(0.8, self.base_score))

            if mean_quality > 0.75:
                # High quality: boosts are paying off, reinforce them slightly
                self.detail_page_boost = min(0.2, self.detail_page_boost + learning_rate * 0.5)
                self.spec_section_boost = min(0.2, self.spec_section_boost + learning_rate * 0.5)
            elif mean_quality < 0.4:
                # Low quality: boosts are too generous, reduce them
                self.detail_page_boost = max(0.02, self.detail_page_boost - learning_rate * 0.5)
                self.domain_success_boost = max(0.02, self.domain_success_boost - learning_rate * 0.5)
                self.spec_section_boost = max(0.02, self.spec_section_boost - learning_rate * 0.5)
                self.content_length_boost = max(0.02, self.content_length_boost - learning_rate * 0.5)

            # Adapt domain success threshold: if quality is low even when
            # domain_success_rate was high, raise the bar
            if mean_quality < 0.5:
                self.domain_success_threshold = min(0.9, self.domain_success_threshold + 0.02)
            elif mean_quality > 0.7:
                self.domain_success_threshold = max(0.5, self.domain_success_threshold - 0.02)

            logger.debug(
                "EnsemblePredictor retrained: base=%.2f, boosts=[detail=%.2f, domain=%.2f, "
                "spec=%.2f, length=%.2f], domain_thresh=%.2f (samples=%d, mean=%.2f)",
                self.base_score, self.detail_page_boost, self.domain_success_boost,
                self.spec_section_boost, self.content_length_boost,
                self.domain_success_threshold, len(targets), mean_quality
            )
        except Exception as e:
            logger.warning("EnsemblePredictor.retrain failed: %s", e)
