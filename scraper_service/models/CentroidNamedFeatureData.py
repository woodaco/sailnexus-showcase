"""
CentroidNamedFeatureData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class CentroidNamedFeatureData(BaseScraperModel):
    """Matches CentroidNamedFeature entity"""
    feature_name: str = ""
    feature_value: Optional[str] = None
    feature_importance: float = 0.0
    feature_type: str = ""