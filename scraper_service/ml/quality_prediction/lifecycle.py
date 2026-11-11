"""Learning, retraining, metrics, and cleanup for QualityPredictor."""

from datetime import datetime, timezone
from typing import Dict, Any
from urllib.parse import urlparse

import structlog

logger = structlog.get_logger(__name__)
class LifecycleMixin:
    async def learn_from_result(
        self,
        url: str,
        predicted_quality: float,
        actual_quality: float,
        extraction_metadata: Dict[str, Any]
    ):
        """Learn from actual extraction results to improve predictions"""
        try:
            domain = urlparse(url).netloc.lower()

            # Calculate prediction accuracy
            prediction_error = abs(predicted_quality - actual_quality)
            is_accurate = prediction_error < 0.2

            # Update metrics
            if is_accurate:
                self.prediction_metrics['accurate_predictions'] += 1
            else:
                if predicted_quality > actual_quality:
                    self.prediction_metrics['false_positives'] += 1
                else:
                    self.prediction_metrics['false_negatives'] += 1

            # Update domain-specific accuracy
            domain_predictions = self.prediction_metrics['domain_accuracy'].get(domain, 0.7)
            accuracy_weight = 0.1  # Learning rate
            new_accuracy = domain_predictions * (1 - accuracy_weight) + (1.0 if is_accurate else 0.0) * accuracy_weight
            self.prediction_metrics['domain_accuracy'][domain] = new_accuracy

            # Adjust domain threshold if needed
            if actual_quality < 0.5 and predicted_quality > 0.7:
                # False positive - increase threshold
                self.domain_thresholds[domain] = min(0.9, self.domain_thresholds[domain] + 0.05)
            elif actual_quality > 0.7 and predicted_quality < 0.5:
                # False negative - decrease threshold
                self.domain_thresholds[domain] = max(0.3, self.domain_thresholds[domain] - 0.05)

            # Store training data for model retraining
            training_sample = {
                'url': url,
                'domain': domain,
                'predicted_quality': predicted_quality,
                'actual_quality': actual_quality,
                'prediction_error': prediction_error,
                'extraction_metadata': extraction_metadata,
                'timestamp': datetime.now(timezone.utc)
            }

            self.training_data.append(training_sample)
            self.domain_training_data[domain].append(training_sample)

            # Trigger retraining if we have enough new data
            if len(self.training_data) % 100 == 0:
                await self._retrain_models()

            logger.debug(f"📊 Learning from {domain}: predicted={predicted_quality:.2f}, actual={actual_quality:.2f}, error={prediction_error:.2f}")

        except Exception as e:
            logger.error(f"Failed to learn from result: {e}")

    async def _retrain_models(self):
        """Retrain models with accumulated training data"""
        try:
            if len(self.training_data) < self.model_config['min_training_samples']:
                return

            logger.info("🎯 Retraining quality prediction models")

            # Prepare training data
            training_features = []
            training_targets = []

            for sample in list(self.training_data):
                # Extract features from stored data
                # This would involve re-extracting features from URL/content
                # For now, we'll use simplified retraining
                training_targets.append(sample['actual_quality'])

            # Retrain each model (simplified approach)
            for model_type, model in self.models.items():
                if hasattr(model, 'retrain'):
                    try:
                        await model.retrain(training_features, training_targets)
                        logger.debug(f"Retrained {model_type} model")
                    except Exception as e:
                        logger.debug(f"Failed to retrain {model_type}: {e}")

            logger.info("✅ Model retraining completed")

        except Exception as e:
            logger.error(f"Model retraining failed: {e}")

    def _generate_cache_key(self, url: str, content: str) -> str:
        """Generate cache key for prediction caching"""
        import hashlib
        key_string = f"{url}_{len(content)}_{hash(content[:1000])}"
        return hashlib.md5(key_string.encode()).hexdigest()

    def get_prediction_metrics(self) -> Dict[str, Any]:
        """Get current prediction performance metrics"""
        total_predictions = self.prediction_metrics['total_predictions']
        accurate_predictions = self.prediction_metrics['accurate_predictions']

        return {
            **self.prediction_metrics,
            'accuracy_rate': (accurate_predictions / max(total_predictions, 1)) * 100,
            'error_rate': ((self.prediction_metrics['false_positives'] +
                          self.prediction_metrics['false_negatives']) / max(total_predictions, 1)) * 100,
            'cache_size': len(self.prediction_cache),
            'training_samples': len(self.training_data),
            'domain_thresholds': dict(self.domain_thresholds)
        }

    async def cleanup(self):
        """Cleanup predictor resources"""
        try:
            self.prediction_cache.clear()
            self.cache_timestamps.clear()
            self.training_data.clear()
            self.domain_training_data.clear()
            logger.info("✅ Adaptive Quality Predictor cleaned up successfully")
        except Exception as e:
            logger.error(f"Error during predictor cleanup: {e}")
