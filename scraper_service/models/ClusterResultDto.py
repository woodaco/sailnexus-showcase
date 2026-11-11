"""
ClusterResultDto class from models.py
"""
from typing import Dict, List, Optional
from decimal import Decimal
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .RepresentativeItemDto import RepresentativeItemDto
from .ClusterItemDto import ClusterItemDto


class ClusterResultDto(BaseScraperModel):
    """Matches ClusterResult DTO exactly"""
    cluster_id: str = Field(alias="ClusterId")
    label: str = Field(alias="Label")
    size: int = Field(alias="Size")
    centroid_features: Dict[str, Decimal] = Field(default_factory=dict, alias="CentroidFeatures")
    coherence_score: Decimal = Field(alias="CoherenceScore")
    representative_items: List[RepresentativeItemDto] = Field(default_factory=list, alias="RepresentativeItems")
    key_themes: List[str] = Field(default_factory=list, alias="KeyThemes")
    market_category: str = Field(default="", alias="MarketCategory")
    # v2 additions — Market Map fields. All Optional so legacy v1 payloads
    # round-trip without breaking the existing scraper-driven path.
    items: List[ClusterItemDto] = Field(default_factory=list, alias="Items")
    silhouette_score: Optional[Decimal] = Field(default=None, alias="SilhouetteScore")
    algorithm_used: Optional[str] = Field(default=None, alias="AlgorithmUsed")
    centroid_price_p10: Optional[Decimal] = Field(default=None, alias="CentroidPriceP10")
    centroid_price_p50: Optional[Decimal] = Field(default=None, alias="CentroidPriceP50")
    centroid_price_p90: Optional[Decimal] = Field(default=None, alias="CentroidPriceP90")