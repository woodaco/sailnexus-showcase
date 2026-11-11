"""
MarketPredictionData class from models.py
"""
from typing import List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class MarketPredictionData(BaseScraperModel):
    """Matches MarketPrediction entity"""
    prediction_type: str = ""
    prediction: str = ""
    confidence: float = 0.0
    time_horizon: str = ""
    supporting_factors: List[str] = Field(default_factory=list)