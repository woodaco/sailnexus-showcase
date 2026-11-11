"""
LearningRecommendationData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class LearningRecommendationData(BaseScraperModel):
    """Matches LearningRecommendation entity"""
    recommendation_type: str = ""
    recommendation: str = ""
    priority: str = ""
    expected_benefit: Optional[str] = None