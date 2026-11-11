"""
PriceAnalysisResultData class from models.py
"""
from typing import Optional, List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class PriceAnalysisResultData(BaseScraperModel):
    """Matches PriceAnalysisResult entity"""
    average_price: Optional[float] = None
    median_price: Optional[float] = None
    price_trend: Optional[str] = None
    price_volatility: Optional[float] = None
    market_factors: List[str] = Field(default_factory=list)