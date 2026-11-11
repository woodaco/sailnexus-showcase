"""
Machine Learning Package for Quality Prediction
"""

from .quality_predictor import QualityPredictor

# Backward compatibility alias
AdaptiveQualityPredictor = QualityPredictor

__all__ = ['QualityPredictor', 'AdaptiveQualityPredictor']
