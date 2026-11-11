"""
ClusteringResultsDto class from models.py
"""
from typing import List
from decimal import Decimal
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .ClusterResultDto import ClusterResultDto


class ClusteringResultsDto(BaseScraperModel):
    """Matches ClusteringResults DTO exactly"""
    success: bool = Field(alias="Success")
    clusters_found: int = Field(alias="ClustersFound")
    algorithm_used: str = Field(alias="AlgorithmUsed")
    silhouette_score: Decimal = Field(alias="SilhouetteScore")
    clusters: List[ClusterResultDto] = Field(default_factory=list, alias="Clusters")
    insights: List[str] = Field(default_factory=list, alias="Insights")
    confidence_score: Decimal = Field(alias="ConfidenceScore")
    processing_time_ms: int = Field(alias="ProcessingTimeMs")