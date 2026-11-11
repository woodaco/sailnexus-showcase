"""Prediction combination + heuristic estimators for QualityPredictor."""

import statistics
from typing import Dict, List

from .types import PredictionModel, QualityFeatures, QualityMetric, QualityPrediction

import structlog

logger = structlog.get_logger(__name__)
class CombinationMixin:
    async def _combine_predictions(
        self,
        model_predictions: Dict[PredictionModel, float],
        features: QualityFeatures
    ) -> QualityPrediction:
        """Combine predictions from multiple models using ensemble approach"""
        try:
            if not model_predictions:
                # Default prediction
                return QualityPrediction(
                    predicted_quality=0.5,
                    confidence_score=0.3,
                    quality_breakdown={},
                    recommended_threshold=0.7,
                    processing_priority=5,
                    model_used=PredictionModel.ENSEMBLE,
                    features_used=[]
                )

            # Calculate weighted average based on model performance
            total_weight = 0.0
            weighted_sum = 0.0
            confidence_scores = []

            model_weights = {
                PredictionModel.DOMAIN_SPECIFIC: 0.3,
                PredictionModel.CONTENT_BASED: 0.25,
                PredictionModel.HYBRID: 0.25,
                PredictionModel.ENSEMBLE: 0.2
            }

            for model_type, prediction in model_predictions.items():
                weight = model_weights.get(model_type, 0.2)

                # Adjust weight based on domain-specific performance
                if model_type == PredictionModel.DOMAIN_SPECIFIC:
                    domain_performance = self.prediction_metrics['domain_accuracy'].get(features.domain, 0.7)
                    weight *= domain_performance

                weighted_sum += prediction * weight
                total_weight += weight
                confidence_scores.append(prediction)

            # Final prediction
            predicted_quality = weighted_sum / max(total_weight, 1.0)

            # Calculate confidence based on agreement between models
            confidence_score = 1.0 - (statistics.stdev(confidence_scores) if len(confidence_scores) > 1 else 0.1)
            confidence_score = max(0.1, min(0.95, confidence_score))

            # Quality breakdown
            quality_breakdown = {
                QualityMetric.EXTRACTION_SUCCESS: predicted_quality,
                QualityMetric.DATA_COMPLETENESS: self._estimate_completeness(features),
                QualityMetric.STRUCTURE_VALIDITY: features.html_structure_score,
                QualityMetric.CONTENT_RELEVANCE: self._estimate_relevance(features),
                QualityMetric.DUPLICATE_LIKELIHOOD: self._estimate_duplicate_likelihood(features)
            }

            # Recommended threshold (adaptive based on domain)
            recommended_threshold = self.domain_thresholds[features.domain]

            # Processing priority (1=highest, 10=lowest)
            processing_priority = self._calculate_processing_priority(predicted_quality, features)

            # Processing recommendation
            should_process = predicted_quality >= recommended_threshold
            recommended_strategy = self._recommend_strategy(predicted_quality, features)

            return QualityPrediction(
                predicted_quality=predicted_quality,
                confidence_score=confidence_score,
                quality_breakdown=quality_breakdown,
                recommended_threshold=recommended_threshold,
                processing_priority=processing_priority,
                model_used=PredictionModel.ENSEMBLE,
                features_used=list(self.feature_extractors.keys()),
                should_process=should_process,
                recommended_strategy=recommended_strategy,
                fallback_strategies=self._suggest_fallback_strategies(predicted_quality, features)
            )

        except Exception as e:
            logger.error(f"Failed to combine predictions: {e}")
            return QualityPrediction(
                predicted_quality=0.5,
                confidence_score=0.3,
                quality_breakdown={},
                recommended_threshold=0.7,
                processing_priority=5,
                model_used=PredictionModel.ENSEMBLE,
                features_used=[]
            )

    def _estimate_completeness(self, features: QualityFeatures) -> float:
        """Estimate data completeness based on features"""
        completeness_score = 0.0

        # URL depth indicates detail level
        if features.is_detail_page:
            completeness_score += 0.3

        # Content length
        if features.content_length > 5000:
            completeness_score += 0.2
        elif features.content_length > 1000:
            completeness_score += 0.1

        # Boat-specific content
        if features.has_specification_sections:
            completeness_score += 0.25
        if features.has_price_indicators:
            completeness_score += 0.15
        if features.has_contact_info:
            completeness_score += 0.1

        return min(1.0, completeness_score)

    def _estimate_relevance(self, features: QualityFeatures) -> float:
        """Estimate content relevance for sailboat extraction"""
        relevance_score = 0.0

        # Boat keywords are crucial
        if features.has_boat_keywords:
            relevance_score += 0.4

        # Specification sections indicate sailboat listings
        if features.has_specification_sections:
            relevance_score += 0.3

        # Price information is important for listings
        if features.has_price_indicators:
            relevance_score += 0.2

        # Domain reputation
        domain_score = features.domain_success_rate
        relevance_score += domain_score * 0.1

        return min(1.0, relevance_score)

    def _estimate_duplicate_likelihood(self, features: QualityFeatures) -> float:
        """Estimate likelihood of duplicate content"""
        # Lower is better (less likely to be duplicate)
        duplicate_likelihood = 0.3  # Base likelihood

        # Detail pages are less likely to be duplicates
        if features.is_detail_page:
            duplicate_likelihood -= 0.1

        # Unique content indicators
        if features.content_length > 3000:
            duplicate_likelihood -= 0.1

        if features.image_count > 3:
            duplicate_likelihood -= 0.05

        # Domain reliability
        if features.domain_success_rate > 0.8:
            duplicate_likelihood -= 0.1

        return max(0.0, min(1.0, duplicate_likelihood))

    def _calculate_processing_priority(self, quality: float, features: QualityFeatures) -> int:
        """Calculate processing priority (1=highest, 10=lowest)"""
        priority = 5  # Default medium priority

        # High quality gets higher priority
        if quality > 0.8:
            priority = 2
        elif quality > 0.6:
            priority = 3
        elif quality < 0.4:
            priority = 8

        # Detail pages get priority boost
        if features.is_detail_page:
            priority = max(1, priority - 1)

        # High-performing domains get priority
        if features.domain_success_rate > 0.8:
            priority = max(1, priority - 1)

        return min(10, max(1, priority))

    def _recommend_strategy(self, quality: float, features: QualityFeatures) -> str:
        """Recommend extraction strategy based on prediction"""
        if quality > 0.8:
            return "aggressive"
        elif quality > 0.6:
            return "standard"
        elif quality > 0.4:
            return "conservative"
        else:
            return "minimal"

    def _suggest_fallback_strategies(self, quality: float, features: QualityFeatures) -> List[str]:
        """Suggest fallback strategies for low-quality predictions"""
        fallbacks = []

        if quality < 0.6:
            fallbacks.append("retry_with_different_user_agent")

        if quality < 0.5:
            fallbacks.append("use_simpler_extraction")

        if quality < 0.4:
            fallbacks.append("manual_review_queue")

        if not features.is_detail_page:
            fallbacks.append("follow_detail_links")

        return fallbacks

    async def _apply_domain_adjustments(
        self,
        prediction: QualityPrediction,
        domain: str
    ) -> QualityPrediction:
        """Apply domain-specific adjustments to prediction"""
        try:
            # Get domain-specific threshold
            domain_threshold = self.domain_thresholds[domain]
            prediction.recommended_threshold = domain_threshold

            # Adjust quality based on domain performance
            domain_performance = self.prediction_metrics['domain_accuracy'].get(domain, 0.7)

            if domain_performance < 0.5:
                # Poor performing domain - be more conservative
                prediction.predicted_quality *= 0.9
                prediction.processing_priority += 1
            elif domain_performance > 0.8:
                # High performing domain - be more optimistic
                prediction.predicted_quality *= 1.1
                prediction.processing_priority = max(1, prediction.processing_priority - 1)

            # Ensure quality stays in valid range
            prediction.predicted_quality = max(0.0, min(1.0, prediction.predicted_quality))
            prediction.processing_priority = max(1, min(10, prediction.processing_priority))

            return prediction

        except Exception as e:
            logger.debug(f"Failed to apply domain adjustments: {e}")
            return prediction
