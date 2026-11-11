"""Load-once price predictor.

The predictor loads a trained gradient-boosted regressor plus a fitted feature
encoder from disk (default: ``/models/price_prediction/<version>/``). It exposes
a synchronous :meth:`PricePredictor.predict` that returns point + interval +
confidence for a single boat.

The model artifact layout is:

    /models/price_prediction/v1/
        model.joblib           # trained xgboost.XGBRegressor (or sklearn fallback)
        encoder.joblib         # fitted ColumnTransformer for categorical + numeric features
        metrics.json           # { r_squared, mae, median_abs_pct_err, n_train, n_val, model_version }

Callers (the FastAPI route + the .NET ``IPriceModelClient``) only need the
top-level predict API; the loader handles everything else.

If the model file is missing at startup, the predictor reports
``is_loaded == False`` and ``predict`` raises :class:`ModelNotLoadedError`.
The .NET cascade treats that as a signal to fall back to the heuristic tier.
"""

from __future__ import annotations

import json
import logging
import math
import os
import threading
from dataclasses import dataclass, field
from pathlib import Path
from typing import Optional

logger = logging.getLogger(__name__)


class ModelNotLoadedError(RuntimeError):
    """Raised when :meth:`PricePredictor.predict` is called without a loaded model."""


@dataclass
class PricePredictionFeatures:
    """Input features for a single price prediction."""

    make: str
    model: str
    year: int
    length_ft: float
    hull_material: Optional[str] = None
    engine_hours: Optional[int] = None
    location_region: Optional[str] = None
    days_on_market: Optional[int] = None
    condition: Optional[str] = None
    # Free-form equipment flags (e.g. ["bow_thruster", "watermaker"]). One-hot
    # encoded against a bounded vocabulary in the trained encoder.
    equipment_flags: list[str] = field(default_factory=list)


@dataclass
class PricePrediction:
    """Output of a single prediction call."""

    predicted_price: float
    confidence_lower: float
    confidence_upper: float
    confidence_score: float  # 0..1
    model_version: str
    r_squared: Optional[float] = None
    comparable_count: int = 0


class PricePredictor:
    """Thread-safe, load-once predictor.

    Usage::

        predictor = PricePredictor()
        predictor.load()  # called once at FastAPI startup
        result = predictor.predict(features)
    """

    _DEFAULT_ROOT = Path(os.environ.get("PRICE_MODEL_ROOT", "/models/price_prediction"))
    _DEFAULT_VERSION = os.environ.get("PRICE_MODEL_VERSION", "v1")

    def __init__(self, model_root: Optional[Path] = None, version: Optional[str] = None) -> None:
        self._model_root = Path(model_root) if model_root else self._DEFAULT_ROOT
        self._version = version or self._DEFAULT_VERSION
        self._lock = threading.RLock()
        self._model = None
        self._encoder = None
        self._metrics: dict = {}
        self._loaded = False

    @property
    def is_loaded(self) -> bool:
        return self._loaded

    @property
    def model_version(self) -> str:
        return self._metrics.get("model_version", self._version)

    @property
    def r_squared(self) -> Optional[float]:
        v = self._metrics.get("r_squared")
        return float(v) if v is not None else None

    def artifact_dir(self) -> Path:
        return self._model_root / self._version

    def load(self) -> bool:
        """Load model + encoder + metrics. Returns True on success."""
        with self._lock:
            directory = self.artifact_dir()
            if not directory.exists():
                logger.warning("Price model directory missing: %s", directory)
                self._loaded = False
                return False
            try:
                import joblib  # local import; heavy dependency

                model_path = directory / "model.joblib"
                encoder_path = directory / "encoder.joblib"
                metrics_path = directory / "metrics.json"
                if not (model_path.exists() and encoder_path.exists()):
                    logger.warning(
                        "Price model artifacts incomplete in %s (need model.joblib + encoder.joblib)",
                        directory,
                    )
                    self._loaded = False
                    return False
                self._model = joblib.load(model_path)
                self._encoder = joblib.load(encoder_path)
                if metrics_path.exists():
                    with metrics_path.open("r", encoding="utf-8") as f:
                        self._metrics = json.load(f)
                else:
                    self._metrics = {}
                self._loaded = True
                logger.info(
                    "Price model loaded: version=%s r²=%s", self.model_version, self.r_squared
                )
                return True
            except Exception:
                logger.exception("Failed to load price model from %s", directory)
                self._loaded = False
                return False

    def predict(self, features: PricePredictionFeatures) -> PricePrediction:
        with self._lock:
            if not self._loaded or self._model is None or self._encoder is None:
                raise ModelNotLoadedError("Price model not loaded")

            # Build the single-row dataframe the encoder expects.
            import pandas as pd  # local import

            row = {
                "make": (features.make or "").strip().lower(),
                "model": (features.model or "").strip().lower(),
                "year": int(features.year),
                "length_ft": float(features.length_ft),
                "hull_material": (features.hull_material or "unknown").strip().lower(),
                "engine_hours": int(features.engine_hours or 0),
                "location_region": (features.location_region or "unknown").strip().lower(),
                "days_on_market": int(features.days_on_market or 0),
                "condition": (features.condition or "unknown").strip().lower(),
                "equipment_flags": " ".join(sorted(features.equipment_flags or [])),
            }
            df = pd.DataFrame([row])
            X = self._encoder.transform(df)

            # Point prediction.
            prediction = float(self._model.predict(X)[0])

            # Interval from training residual std if exposed; otherwise
            # use the model's uncertainty proxy (for xgboost we can lean on
            # quantile-adjacent models later; for the baseline we use
            # residual_std persisted in metrics).
            residual_std = float(self._metrics.get("residual_std", max(prediction * 0.12, 5000.0)))
            lower = max(prediction - 1.96 * residual_std, 0.0)
            upper = prediction + 1.96 * residual_std

            # Confidence: R² of the trained model discounted by interval width
            # relative to the prediction.
            r2 = float(self._metrics.get("r_squared", 0.6))
            interval_width_ratio = (upper - lower) / max(prediction, 1.0)
            width_penalty = max(0.0, 1.0 - min(1.0, interval_width_ratio / 0.5))
            confidence = max(0.05, min(0.99, r2 * (0.6 + 0.4 * width_penalty)))

            return PricePrediction(
                predicted_price=round(prediction, 2),
                confidence_lower=round(lower, 2),
                confidence_upper=round(upper, 2),
                confidence_score=round(confidence, 4),
                model_version=self.model_version,
                r_squared=self.r_squared,
                comparable_count=int(self._metrics.get("n_train", 0)),
            )


# Module-level singleton used by the FastAPI route + DI factory.
_predictor_singleton: Optional[PricePredictor] = None
_singleton_lock = threading.Lock()


def get_predictor() -> PricePredictor:
    global _predictor_singleton
    if _predictor_singleton is None:
        with _singleton_lock:
            if _predictor_singleton is None:
                p = PricePredictor()
                p.load()
                _predictor_singleton = p
    return _predictor_singleton


def reload_predictor() -> bool:
    """Force the singleton to re-load its artifacts (after a retrain)."""
    p = get_predictor()
    return p.load()


def _safe_float(value, default: float = math.nan) -> float:
    try:
        return float(value)
    except (TypeError, ValueError):
        return default
