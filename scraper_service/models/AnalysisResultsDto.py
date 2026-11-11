"""
AnalysisResultsDto class from models.py
"""
from typing import Optional, List, Dict
from decimal import Decimal
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .ClusteringResultsDto import ClusteringResultsDto
from .AnalysisErrorDto import AnalysisErrorDto
from .AnalysisExecutionMetadataDto import AnalysisExecutionMetadataDto


class AnalysisResultsDto(BaseScraperModel):
    """Matches AnalysisResults DTO exactly"""
    analysis_id: str = Field(alias="AnalysisId")
    analysis_type: str = Field(alias="AnalysisType")  # clustering, market_intelligence, etc.
    success: bool = Field(alias="Success")
    confidence_score: Decimal = Field(alias="ConfidenceScore")
    processing_time_ms: int = Field(alias="ProcessingTimeMs")
    components_used: List[str] = Field(default_factory=list, alias="ComponentsUsed")
    insights_summary: str = Field(default="", alias="InsightsSummary")
    clustering_results: Optional[ClusteringResultsDto] = Field(None, alias="ClusteringResults")
    market_intelligence_results: Optional[Dict] = Field(None, alias="MarketIntelligenceResults")
    recommendation_results: Optional[Dict] = Field(None, alias="RecommendationResults")
    learning_results: Optional[Dict] = Field(None, alias="LearningResults")
    decision_results: Optional[Dict] = Field(None, alias="DecisionResults")
    error: Optional[AnalysisErrorDto] = Field(None, alias="Error")
    metadata: AnalysisExecutionMetadataDto = Field(alias="Metadata")