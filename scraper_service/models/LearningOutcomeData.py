"""
LearningOutcomeData class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class LearningOutcomeData(BaseScraperModel):
    """Matches LearningOutcome entity"""
    outcome_type: str = ""
    outcome_description: str = ""
    success_rate: float = 0.0
    impact_score: float = 0.0