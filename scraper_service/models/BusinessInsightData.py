"""
BusinessInsightData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class BusinessInsightData(BaseScraperModel):
    """Matches BusinessInsight entity"""
    insight_type: str = ""
    insight: str = ""
    confidence: float = 0.0
    impact_level: str = ""
    recommended_action: Optional[str] = None