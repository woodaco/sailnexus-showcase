"""Price-prediction ML module.

Entry points:
- :mod:`scraper_service.ml.price_model.predict` — load-once predictor used by
  the FastAPI route.
- :mod:`scraper_service.ml.price_model.train` — offline trainer invoked by the
  nightly Hangfire retrain job via :mod:`scraper_service.ml.price_model.api`.
- :mod:`scraper_service.ml.price_model.api` — FastAPI router exposing
  ``/api/v1/ml/price-predict`` and ``/api/v1/ml/price-model/retrain``.
"""

from .predict import PricePredictor, PricePredictionFeatures, PricePrediction
from .train import PriceModelTrainer, TrainingResult

__all__ = [
    "PricePredictor",
    "PricePredictionFeatures",
    "PricePrediction",
    "PriceModelTrainer",
    "TrainingResult",
]
