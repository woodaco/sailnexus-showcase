"""Supervised learning: labeled-outcome training over learning events.
Owns the model-fitting pipeline (`_train_supervised_model`) plus the
training-data preparation helpers.

This module is a behavior-only mixin composed into
`scraper_service.semantic.learning_system.LearningSystem`.
All state lives on the orchestrator — mixins reference `self.*`
attributes initialized in `LearningSystem.__init__`.
"""

from __future__ import annotations

import logging
from typing import Any, Dict, List, Optional, Tuple

import numpy as np

try:
    import structlog
    logger = structlog.get_logger(__name__)
except ImportError:
    logger = logging.getLogger(__name__)

from ..learning_system import (
    LearningEvent,
    LearningObjective,
)


class SupervisedLearningMixin:
    """Supervised learning: labeled-outcome training over learning events."""

    async def _perform_supervised_learning(
        self,
        learning_event: LearningEvent,
        features: Dict[str, Any]
    ) -> Dict[str, Any]:
        """Perform supervised learning using labeled outcomes"""
        
        results = {}
        
        for objective in self.learning_objectives:
            try:
                # Get target value for this objective
                target_value = learning_event.performance_metrics.get(objective.value)
                if target_value is None:
                    continue
                
                # Prepare training data
                X, y = await self._prepare_training_data(objective, features)
                if len(X) < 10:  # Need minimum training samples
                    continue
                
                # Train model
                model_result = await self._train_supervised_model(objective, X, y, features)
                results[objective.value] = model_result
                
            except Exception as e:
                logger.debug(f"Supervised learning failed for {objective.value}: {e}")
                continue
        
        return results
    
    async def _prepare_training_data(
        self,
        objective: LearningObjective,
        features: Dict[str, Any]
    ) -> Tuple[List[List[float]], List[float]]:
        """
        Prepare training data for supervised learning.

        Args:
        objective: The learning objective to prepare data for
        features: Current feature set

        Returns:
        Tuple of (X: feature vectors, y: target values)
        """
        X = []
        y = []

        try:
            # Extract relevant features for training
            for event in self.learning_events:
                if not event.performance_metrics:
                    continue

                target_value = event.performance_metrics.get(objective.value)
                if target_value is None:
                    continue

                # Build feature vector from event
                feature_vector = self._build_feature_vector(event, features)
                if feature_vector:
                    X.append(feature_vector)
                    y.append(float(target_value))

            logger.debug(f"Prepared {len(X)} training samples for {objective.value}")

        except Exception as e:
            logger.warning(f"Error preparing training data: {e}")

        return X, y

    def _build_feature_vector(
        self,
        event: 'LearningEvent',
        current_features: Dict[str, Any]
    ) -> Optional[List[float]]:
        """
        Build a numeric feature vector from a learning event.
        """
        try:
            vector = []

            # Extract numeric features from performance metrics
            if event.performance_metrics:
                vector.extend([
                    float(event.performance_metrics.get('extraction_quality', 0.5)),
                    float(event.performance_metrics.get('processing_time', 1.0)),
                    float(event.performance_metrics.get('success_rate', 0.5)),
                    float(event.performance_metrics.get('content_coverage', 0.5)),
                ])
            else:
                vector.extend([0.5, 1.0, 0.5, 0.5])

            # Add temporal feature
            hour_of_day = event.timestamp.hour if event.timestamp else 12
            vector.append(hour_of_day / 24.0)

            # Add success flag
            vector.append(1.0 if event.success else 0.0)

            return vector

        except Exception as e:
            logger.debug(f"Error building feature vector: {e}")
            return None

    async def _train_supervised_model(
        self,
        objective: LearningObjective,
        X: List[List[float]],
        y: List[float],
        features: Dict[str, Any]
    ) -> Dict[str, Any]:
        """
        Train a supervised learning model for the given objective.

        Args:
        objective: Learning objective
        X: Feature vectors
        y: Target values
        features: Current feature context

        Returns:
        Training result dictionary
        """
        try:
            from sklearn.ensemble import RandomForestRegressor
            from sklearn.model_selection import cross_val_score

            X_array = np.array(X)
            y_array = np.array(y)

            # Train a simple random forest model
            model = RandomForestRegressor(
                n_estimators=50,
                max_depth=5,
                random_state=42,
                n_jobs=-1
            )

            # Perform cross-validation if enough samples
            if len(X) >= 20:
                cv_scores = cross_val_score(model, X_array, y_array, cv=min(5, len(X) // 4))
                model_score = cv_scores.mean()
            else:
                model_score = 0.0

            # Fit the model
            model.fit(X_array, y_array)

            # Store the model
            self.performance_models[objective.value] = model
            self.model_performance[objective.value] = model_score

            logger.info(f"Trained model for {objective.value}: score={model_score:.3f}")

            return {
                'objective': objective.value,
                'model_type': 'RandomForestRegressor',
                'samples': len(X),
                'score': model_score,
                'success': True
            }

        except ImportError:
            logger.warning("sklearn not available for model training")
            return {'objective': objective.value, 'success': False, 'error': 'sklearn not available'}
        except Exception as e:
            logger.warning(f"Error training model for {objective.value}: {e}")
            return {'objective': objective.value, 'success': False, 'error': str(e)}

