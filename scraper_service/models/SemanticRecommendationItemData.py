"""
SemanticRecommendationItemData class from models.py
"""
from typing import Optional, List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class SemanticRecommendationItemData(BaseScraperModel):
    """Matches SemanticRecommendationItem entity"""
    item_id: str = ""
    boat_data_json: Optional[str] = None
    similarity_score: float = 0.0
    relevance_score: float = 0.0
    investment_score: Optional[float] = None
    recommendation_reasons: List[str] = Field(default_factory=list)