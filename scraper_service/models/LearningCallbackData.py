"""
LearningCallbackData class from models.py
"""
from .BaseScraperModel import BaseScraperModel
from .AdaptiveLearningResultData import AdaptiveLearningResultData


class LearningCallbackData(BaseScraperModel):
    """Complete learning callback matching entity-based backend"""
    analysis_id: str
    analysis_type: str = "adaptive_learning"
    success: bool = True
    learning_result: AdaptiveLearningResultData
    timestamp: str