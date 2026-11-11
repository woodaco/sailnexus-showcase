"""
LearningAdaptationData class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class LearningAdaptationData(BaseScraperModel):
    """Matches LearningAdaptation entity"""
    adaptation_type: str = ""
    adaptation_description: str = ""
    applied_at: str = ""
    effectiveness_score: float = 0.0