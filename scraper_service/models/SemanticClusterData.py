"""
SemanticClusterData class from models.py
"""
from typing import List, Optional
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class CentroidNamedFeatureData(BaseScraperModel):
    """Matches CentroidNamedFeature entity"""
    feature_name: str = ""
    feature_value: Optional[str] = None
    feature_importance: float = 0.0
    feature_type: str = ""


class CentroidNormalizedFeatureData(BaseScraperModel):
    """Matches CentroidNormalizedFeature entity"""
    original_value: float = 0.0
    normalized_value: float = 0.0
    min_value: float = 0.0
    max_value: float = 0.0
    scaling_method: str = ""


class CentroidFeatureImportanceData(BaseScraperModel):
    """Matches CentroidFeatureImportance entity"""
    feature_name: str = ""
    importance_score: float = 0.0
    importance_rank: int = 0
    explanation: Optional[str] = None


class CentroidQualityMetricData(BaseScraperModel):
    """Matches CentroidQualityMetric entity"""
    metric_name: str = ""
    metric_value: float = 0.0
    metric_type: str = ""
    benchmark_value: Optional[float] = None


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


class ClusterMetadataData(BaseScraperModel):
    """Matches ClusterMetadata entity"""
    metadata_type: str = ""
    metadata_value: Optional[str] = None
    metadata_description: Optional[str] = None
    confidence_score: Optional[float] = None


class ClusterRepresentativeItemData(BaseScraperModel):
    """Matches ClusterRepresentativeItem entity"""
    item_id: str = ""
    title: str = ""
    price: Optional[float] = None
    length: Optional[float] = None
    year: Optional[int] = None
    make: Optional[str] = None
    model: Optional[str] = None
    representativeness_score: float = 0.0


class SemanticClusterData(BaseScraperModel):
    """Matches SemanticCluster entity exactly"""
    cluster_id: str
    label: str
    description: Optional[str] = None
    size: int = 0
    coherence_score: float = 0.0
    key_themes: List[str] = Field(default_factory=list)
    market_category: Optional[str] = None
    average_price_from: Optional[float] = None
    average_price_to: Optional[float] = None
    dominant_features: List[str] = Field(default_factory=list)
    
    # Navigation properties
    cluster_centroid: Optional[ClusterCentroidData] = None
    cluster_metadata: List[ClusterMetadataData] = Field(default_factory=list)
    representative_items: List[ClusterRepresentativeItemData] = Field(default_factory=list)