"""
AdaptiveInsights class from models.py
"""
from typing import List, Dict
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class AdaptiveInsights(BaseScraperModel):
    """Insights from adaptive crawling"""
    patterns_found: List[str] = Field(default_factory=list)
    success_rate: float
    confidence_score: float
    recommended_selectors: Dict[str, str] = Field(default_factory=dict)