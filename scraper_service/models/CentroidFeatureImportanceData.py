"""
CentroidFeatureImportanceData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class CentroidFeatureImportanceData(BaseScraperModel):
    """Matches CentroidFeatureImportance entity"""
    feature_name: str = ""
    importance_score: float = 0.0
    importance_rank: int = 0
    explanation: Optional[str] = None