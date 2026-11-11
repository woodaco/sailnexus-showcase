"""
TrendAnalysisData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class TrendAnalysisData(BaseScraperModel):
    """Matches TrendAnalysis entity"""
    trend_type: str = ""
    trend_direction: str = ""
    strength: float = 0.0
    duration: Optional[str] = None
    supporting_data: Optional[str] = None