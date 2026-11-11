"""
RecommendationCallbackData class from models.py
"""
from .BaseScraperModel import BaseScraperModel
from .SemanticRecommendationResultData import SemanticRecommendationResultData


class RecommendationCallbackData(BaseScraperModel):
    """Complete recommendation callback matching entity-based backend"""
    analysis_id: str
    analysis_type: str = "recommendations"
    success: bool = True
    recommendation_result: SemanticRecommendationResultData
    timestamp: str