"""
CentroidNormalizedFeatureData class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class CentroidNormalizedFeatureData(BaseScraperModel):
    """Matches CentroidNormalizedFeature entity"""
    original_value: float = 0.0
    normalized_value: float = 0.0
    min_value: float = 0.0
    max_value: float = 0.0
    scaling_method: str = ""