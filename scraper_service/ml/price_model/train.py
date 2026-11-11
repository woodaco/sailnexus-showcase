"""Offline trainer for the price-prediction model.

Invoked by the FastAPI retrain route (which is triggered by the .NET
Hangfire ``PriceModelRetrainJob``). Reads a CSV export of active boat
listings, fits a gradient-boosted regressor on top of a one-hot +
standard-scaler + equipment bag-of-words encoder, and persists
``model.joblib``, ``encoder.joblib``, and ``metrics.json`` to the
predictor's artifact directory.

The expected CSV schema (columns, all lowercased):

    make, model, year, length_ft, hull_material, engine_hours,
    location_region, days_on_market, condition, equipment_flags,
    list_price

``equipment_flags`` is a space-separated bag (e.g. "bow_thruster
watermaker autopilot"). ``list_price`` is the training target.
"""

from __future__ import annotations

import json
import logging
from dataclasses import dataclass, asdict
from datetime import datetime, timezone
from pathlib import Path

logger = logging.getLogger(__name__)


CATEGORICAL_COLS = ["make", "model", "hull_material", "location_region", "condition"]
NUMERIC_COLS = ["year", "length_ft", "engine_hours", "days_on_market"]
EQUIPMENT_COL = "equipment_flags"
TARGET_COL = "list_price"
ALL_FEATURE_COLS = CATEGORICAL_COLS + NUMERIC_COLS + [EQUIPMENT_COL]


@dataclass
class TrainingResult:
    """Summary of a single retrain run. Mirrored by the .NET client."""

    model_version: str
    r_squared: float
    mae: float
    median_abs_pct_err: float
    residual_std: float
    n_train: int
    n_val: int
    n_test: int
    trained_at: str
    output_dir: str

    def to_dict(self) -> dict:
        return asdict(self)


class PriceModelTrainer:
    """Fits the price-prediction pipeline on an export CSV."""

    def __init__(self, random_state: int = 42) -> None:
        self._random_state = random_state

    def train(self, csv_path: Path, output_dir: Path) -> TrainingResult:
        csv_path = Path(csv_path)
        output_dir = Path(output_dir)
        if not csv_path.exists():
            raise FileNotFoundError(f"Training CSV not found: {csv_path}")

        # Local imports — heavy deps are only pulled in during retrain.
        import joblib
        import numpy as np
        import pandas as pd
        from sklearn.compose import ColumnTransformer
        from sklearn.feature_extraction.text import CountVectorizer
        from sklearn.metrics import mean_absolute_error, r2_score
        from sklearn.model_selection import train_test_split
        from sklearn.preprocessing import OneHotEncoder, StandardScaler

        logger.info("Loading training CSV from %s", csv_path)
        df = pd.read_csv(csv_path)

        missing = [c for c in ALL_FEATURE_COLS + [TARGET_COL] if c not in df.columns]
        if missing:
            raise ValueError(f"Training CSV missing required columns: {missing}")

        df = df.dropna(subset=[TARGET_COL])
        df = df[df[TARGET_COL] > 0].copy()
        if len(df) < 50:
            raise ValueError(f"Not enough rows to train ({len(df)} < 50)")

        # Normalize text columns to the same casing/whitespace the predictor
        # applies at inference time.
        for col in CATEGORICAL_COLS:
            df[col] = df[col].fillna("unknown").astype(str).str.strip().str.lower()
        df[EQUIPMENT_COL] = df[EQUIPMENT_COL].fillna("").astype(str).str.strip().str.lower()
        for col in NUMERIC_COLS:
            df[col] = pd.to_numeric(df[col], errors="coerce").fillna(0)

        X = df[ALL_FEATURE_COLS]
        y = df[TARGET_COL].astype(float).values

        # 70 / 15 / 15 split.
        X_train, X_rest, y_train, y_rest = train_test_split(
            X, y, test_size=0.30, random_state=self._random_state
        )
        X_val, X_test, y_val, y_test = train_test_split(
            X_rest, y_rest, test_size=0.50, random_state=self._random_state
        )

        encoder = ColumnTransformer(
            transformers=[
                ("cat", OneHotEncoder(handle_unknown="ignore"), CATEGORICAL_COLS),
                ("num", StandardScaler(), NUMERIC_COLS),
                ("equip", CountVectorizer(binary=True, token_pattern=r"[A-Za-z0-9_]+"), EQUIPMENT_COL),
            ],
            remainder="drop",
            sparse_threshold=0.3,
        )

        logger.info("Fitting feature encoder on %d training rows", len(X_train))
        X_train_enc = encoder.fit_transform(X_train)
        X_val_enc = encoder.transform(X_val)
        X_test_enc = encoder.transform(X_test)

        model = self._build_model()
        logger.info("Training %s", type(model).__name__)
        model.fit(X_train_enc, y_train)

        val_pred = model.predict(X_val_enc)
        test_pred = model.predict(X_test_enc)

        residuals = y_val - val_pred
        residual_std = float(np.std(residuals)) if len(residuals) > 1 else float(np.mean(np.abs(residuals)))

        r_squared = float(r2_score(y_test, test_pred))
        mae = float(mean_absolute_error(y_test, test_pred))
        safe_y = np.where(y_test == 0, 1.0, y_test)
        median_abs_pct_err = float(np.median(np.abs((y_test - test_pred) / safe_y)))

        model_version = _build_version()
        trained_at = datetime.now(timezone.utc).isoformat()
        metrics = {
            "model_version": model_version,
            "r_squared": r_squared,
            "mae": mae,
            "median_abs_pct_err": median_abs_pct_err,
            "residual_std": residual_std,
            "n_train": int(len(X_train)),
            "n_val": int(len(X_val)),
            "n_test": int(len(X_test)),
            "trained_at": trained_at,
        }

        output_dir.mkdir(parents=True, exist_ok=True)
        joblib.dump(model, output_dir / "model.joblib")
        joblib.dump(encoder, output_dir / "encoder.joblib")
        with (output_dir / "metrics.json").open("w", encoding="utf-8") as f:
            json.dump(metrics, f, indent=2)

        logger.info(
            "Price model trained: version=%s r²=%.4f mae=%.2f median_pct_err=%.4f",
            model_version, r_squared, mae, median_abs_pct_err,
        )

        return TrainingResult(
            model_version=model_version,
            r_squared=r_squared,
            mae=mae,
            median_abs_pct_err=median_abs_pct_err,
            residual_std=residual_std,
            n_train=int(len(X_train)),
            n_val=int(len(X_val)),
            n_test=int(len(X_test)),
            trained_at=trained_at,
            output_dir=str(output_dir),
        )

    def _build_model(self):
        """Prefer xgboost if available; fall back to sklearn GBR otherwise."""
        try:
            from xgboost import XGBRegressor

            return XGBRegressor(
                n_estimators=400,
                max_depth=6,
                learning_rate=0.05,
                subsample=0.8,
                colsample_bytree=0.8,
                objective="reg:squarederror",
                random_state=self._random_state,
                n_jobs=-1,
            )
        except ImportError:
            logger.warning("xgboost not installed — falling back to GradientBoostingRegressor")
            from sklearn.ensemble import GradientBoostingRegressor

            return GradientBoostingRegressor(
                n_estimators=400,
                max_depth=4,
                learning_rate=0.05,
                subsample=0.8,
                random_state=self._random_state,
            )


def _build_version() -> str:
    return "v1-" + datetime.now(timezone.utc).strftime("%Y%m%dT%H%MZ")
