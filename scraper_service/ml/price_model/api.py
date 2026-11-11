"""FastAPI router for the price-prediction ML subsystem.

Exposes two endpoints:

    POST /ml/price-predict          — inference (public, rate-limited globally)
    POST /ml/price-model/retrain    — offline retrain (admin-only via X-API-Key)

Both are mounted under the ``/api/v1`` prefix in ``scraper_service/main.py``.
"""

from __future__ import annotations

import hmac
import logging
import os
from pathlib import Path
from typing import List, Optional

import tempfile

from fastapi import APIRouter, Depends, File, Form, Header, HTTPException, UploadFile
from pydantic import BaseModel, Field

from constants.config_keys import ConfigKeys
from constants.http_headers import HttpHeaders

from .predict import (
    ModelNotLoadedError,
    PricePredictionFeatures,
    get_predictor,
    reload_predictor,
)
from .train import PriceModelTrainer

logger = logging.getLogger(__name__)


async def _verify_admin_api_key(
    x_api_key: str = Header(..., alias=HttpHeaders.API_KEY),
) -> None:
    """Reject retrain calls without the shared Python admin API key."""
    expected = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")
    if not expected or not hmac.compare_digest(x_api_key, expected):
        raise HTTPException(status_code=403, detail="Invalid API key")


router = APIRouter(prefix="/ml", tags=["ml-price"])


class PricePredictionFeaturesDto(BaseModel):
    make: str
    model: str
    year: int
    length_ft: float
    hull_material: Optional[str] = None
    engine_hours: Optional[int] = None
    location_region: Optional[str] = None
    days_on_market: Optional[int] = None
    condition: Optional[str] = None
    equipment_flags: List[str] = Field(default_factory=list)

    def to_domain(self) -> PricePredictionFeatures:
        return PricePredictionFeatures(
            make=self.make,
            model=self.model,
            year=self.year,
            length_ft=self.length_ft,
            hull_material=self.hull_material,
            engine_hours=self.engine_hours,
            location_region=self.location_region,
            days_on_market=self.days_on_market,
            condition=self.condition,
            equipment_flags=self.equipment_flags or [],
        )


class PricePredictionDto(BaseModel):
    predicted_price: float
    confidence_lower: float
    confidence_upper: float
    confidence_score: float
    model_version: str
    r_squared: Optional[float] = None
    comparable_count: int = 0


# W1-17: RetrainRequestDto removed. The previous JSON-with-path contract
# assumed a shared /tmp volume between the backend and python-scraper
# containers that docker-compose never wired up; retrain silently failed
# in every environment. The endpoint now accepts the training CSV as
# multipart/form-data so no cross-container path coupling exists.


@router.post("/price-predict", response_model=PricePredictionDto)
async def price_predict(payload: PricePredictionFeaturesDto) -> PricePredictionDto:
    predictor = get_predictor()
    if not predictor.is_loaded:
        raise HTTPException(status_code=503, detail={"error": "model_unavailable"})
    try:
        result = predictor.predict(payload.to_domain())
    except ModelNotLoadedError as exc:
        raise HTTPException(status_code=503, detail={"error": "model_unavailable"}) from exc
    except Exception as exc:
        logger.exception("Price prediction failed")
        raise HTTPException(status_code=500, detail=str(exc)) from exc

    return PricePredictionDto(
        predicted_price=result.predicted_price,
        confidence_lower=result.confidence_lower,
        confidence_upper=result.confidence_upper,
        confidence_score=result.confidence_score,
        model_version=result.model_version,
        r_squared=result.r_squared,
        comparable_count=result.comparable_count,
    )


@router.post(
    "/price-model/retrain",
    dependencies=[Depends(_verify_admin_api_key)],
)
async def price_model_retrain(
    training_csv: UploadFile = File(..., description="Training CSV exported by the backend"),
    output_dir: Optional[str] = Form(
        default=None,
        description="Override artifact output directory (defaults to the predictor's artifact dir).",
    ),
) -> dict:
    """W1-17: accept training CSV via multipart upload. Caller streams the
    bytes; we land them in the scraper container's own tmpfs, train, and
    delete. No shared volume required."""
    predictor = get_predictor()
    resolved_output_dir = Path(output_dir) if output_dir else predictor.artifact_dir()
    trainer = PriceModelTrainer()

    tmp_path: Optional[Path] = None
    try:
        with tempfile.NamedTemporaryFile(
            mode="wb",
            suffix=".csv",
            prefix="boat_listings_training_",
            delete=False,
        ) as tmp:
            while True:
                chunk = await training_csv.read(1024 * 1024)
                if not chunk:
                    break
                tmp.write(chunk)
            tmp_path = Path(tmp.name)

        result = trainer.train(tmp_path, resolved_output_dir)
    except FileNotFoundError as exc:
        raise HTTPException(status_code=400, detail=str(exc)) from exc
    except ValueError as exc:
        raise HTTPException(status_code=422, detail=str(exc)) from exc
    except Exception as exc:
        logger.exception("Price model retrain failed")
        raise HTTPException(status_code=500, detail=str(exc)) from exc
    finally:
        if tmp_path is not None and tmp_path.exists():
            try:
                tmp_path.unlink()
            except OSError:
                logger.warning("Failed to clean up training CSV tempfile %s", tmp_path)

    reloaded = reload_predictor()
    logger.info("Price model retrain complete; reload_successful=%s", reloaded)
    payload_out = result.to_dict()
    payload_out["reloaded"] = reloaded
    return payload_out
