"""
ClusterCentroidData class from models.py
"""
from typing import Optional, List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .CentroidNamedFeatureData import CentroidNamedFeatureData
from .CentroidNormalizedFeatureData import CentroidNormalizedFeatureData
from .CentroidFeatureImportanceData import CentroidFeatureImportanceData
from .CentroidQualityMetricData import CentroidQualityMetricData


class ClusterCentroidData(BaseScraperModel):
    """Matches ClusterCentroid entity"""
    average_price: Optional[float] = None
    average_length: Optional[float] = None
    average_year: Optional[int] = None
    dominant_boat_type: Optional[str] = None
    dominant_location: Optional[str] = None
    named_features: List[CentroidNamedFeatureData] = Field(default_factory=list)
    normalized_features: List[CentroidNormalizedFeatureData] = Field(default_factory=list)
    feature_importances: List[CentroidFeatureImportanceData] = Field(default_factory=list)
    quality_metrics: List[CentroidQualityMetricData] = Field(default_factory=list)