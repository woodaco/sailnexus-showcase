"""
MarketContextData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class MarketContextData(BaseScraperModel):
    """Matches MarketContext entity"""
    market_trend: str = ""
    average_price_change: Optional[float] = None
    inventory_level: Optional[int] = None
    average_days_on_market: Optional[int] = None
    seasonality_factor: Optional[str] = None
    regional_market_strength: Optional[int] = None