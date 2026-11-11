"""
MarketSegmentData class from models.py
"""
from typing import List, Optional
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class MarketSegmentData(BaseScraperModel):
    """Matches MarketSegment entity"""
    segment_name: str = ""
    segment_size: int = 0
    growth_rate: Optional[float] = None
    key_characteristics: List[str] = Field(default_factory=list)