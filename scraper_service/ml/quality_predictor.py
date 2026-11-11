"""
Quality Prediction Models

Machine learning system for predicting extraction quality before processing
and automatically adjusting thresholds based on domain performance patterns.
"""

from datetime import datetime, timezone
from typing import Dict, Optional, Any
from collections import defaultdict, deque

from ml.quality_prediction.types import (
    PredictionModel,
    QualityMetric,
    QualityFeatures,
    QualityPrediction,
)
from ml.quality_prediction.predictors import (
    DomainSpecificPredictor,
    ContentBasedPredictor,
    HybridPredictor,
    EnsemblePredictor,
)
from ml.quality_prediction.feature_extraction import FeatureExtractionMixin
from ml.quality_prediction.combination import CombinationMixin
from ml.quality_prediction.lifecycle import LifecycleMixin

import structlog

logger = structlog.get_logger(__name__)
class QualityPredictor(
    FeatureExtractionMixin,
    CombinationMixin,
    LifecycleMixin,
):
    """
    ML-based quality prediction system for sailboat extraction
    """

    def __init__(self, vector_service=None, pattern_learning=None):
        self.vector_service = vector_service
        self.pattern_learning = pattern_learning

        # Model storage
        self.models = {}
        self.domain_models = {}
        self.ensemble_weights = defaultdict(float)

        # Training data
        self.training_data = deque(maxlen=10000)
        self.domain_training_data = defaultdict(lambda: deque(maxlen=1000))

        # Feature extractors
        self.feature_extractors = self._initialize_feature_extractors()

        # Performance tracking
        self.prediction_metrics = {
            'total_predictions': 0,
            'accurate_predictions': 0,
            'false_positives': 0,
            'false_negatives': 0,
            'average_confidence': 0.0,
            'model_performance': defaultdict(dict),
            'domain_accuracy': defaultdict(float)
        }

        # Adaptive thresholds
        self.domain_thresholds = defaultdict(lambda: 0.7)
        self.adaptive_thresholds = {
            'base_quality': 0.7,
            'confidence_minimum': 0.6,
            'processing_threshold': 0.5,
            'priority_threshold': 0.8
        }

        # Model configuration
        self.model_config = {
            'retrain_interval_hours': 6,
            'min_training_samples': 50,
            'feature_importance_threshold': 0.05,
            'ensemble_model_count': 3,
            'prediction_cache_size': 1000
        }

        # Prediction cache
        self.prediction_cache = {}
        self.cache_timestamps = {}

        # Initialize models
        self._initialize_models()

    def _initialize_models(self):
        """Initialize prediction models"""
        try:
            # Domain-specific models
            self.models[PredictionModel.DOMAIN_SPECIFIC] = DomainSpecificPredictor()

            # Content-based models
            self.models[PredictionModel.CONTENT_BASED] = ContentBasedPredictor()

            # Hybrid model
            self.models[PredictionModel.HYBRID] = HybridPredictor()

            # Ensemble model
            self.models[PredictionModel.ENSEMBLE] = EnsemblePredictor()

            logger.info("✅ Initialized quality prediction models")

        except Exception as e:
            logger.error(f"Failed to initialize prediction models: {e}")

    async def predict_quality(
        self,
        url: str,
        content: str,
        metadata: Optional[Dict[str, Any]] = None
    ) -> QualityPrediction:
        """
        Predict extraction quality for given URL and content
        """
        try:
            # Check cache first
            cache_key = self._generate_cache_key(url, content)
            if cache_key in self.prediction_cache:
                cached_prediction = self.prediction_cache[cache_key]
                cache_age = (datetime.now(timezone.utc) - self.cache_timestamps[cache_key]).total_seconds()

                if cache_age < 3600:  # Cache for 1 hour
                    return cached_prediction

            # Extract features
            features = await self._extract_features(url, content, metadata or {})

            # Generate predictions from multiple models
            model_predictions = {}

            for model_type, model in self.models.items():
                try:
                    prediction = await model.predict(features)
                    model_predictions[model_type] = prediction
                except Exception as e:
                    logger.debug(f"Model {model_type} prediction failed: {e}")
                    continue

            # Combine predictions using ensemble approach
            final_prediction = await self._combine_predictions(
                model_predictions, features
            )

            # Apply domain-specific adjustments
            final_prediction = await self._apply_domain_adjustments(
                final_prediction, features.domain
            )

            # Cache the prediction
            self.prediction_cache[cache_key] = final_prediction
            self.cache_timestamps[cache_key] = datetime.now(timezone.utc)

            # Update metrics
            self.prediction_metrics['total_predictions'] += 1

            logger.debug(f"Quality prediction for {features.domain}: {final_prediction.predicted_quality:.2f} (confidence: {final_prediction.confidence_score:.2f})")

            return final_prediction

        except Exception as e:
            logger.error(f"Quality prediction failed: {e}")
            # Return default prediction
            return QualityPrediction(
                predicted_quality=0.5,
                confidence_score=0.3,
                quality_breakdown={},
                recommended_threshold=0.7,
                processing_priority=5,
                model_used=PredictionModel.ENSEMBLE,
                features_used=[],
                should_process=True,
                recommended_strategy="standard"
            )


# Global predictor instance
quality_predictor = QualityPredictor()


async def initialize_quality_predictor(vector_service=None, pattern_learning=None) -> bool:
    """Initialize the quality predictor"""
    try:
        global quality_predictor
        quality_predictor = QualityPredictor(vector_service, pattern_learning)
        logger.info("✅ Quality Predictor initialized successfully")
        return True
    except Exception as e:
        logger.error(f"Failed to initialize quality predictor: {e}")
        return False


def get_quality_predictor() -> QualityPredictor:
    """Get the global quality predictor instance"""
    return quality_predictor


__all__ = [
    "PredictionModel",
    "QualityMetric",
    "QualityFeatures",
    "QualityPrediction",
    "QualityPredictor",
    "DomainSpecificPredictor",
    "ContentBasedPredictor",
    "HybridPredictor",
    "EnsemblePredictor",
    "quality_predictor",
    "initialize_quality_predictor",
    "get_quality_predictor",
]
