"""
SemanticAnalysisResultData class from models.py
"""
from typing import List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class AnalysisMetadataData(BaseScraperModel):
    """Matches AnalysisMetadata entity"""
    key: str
    value: str = ""
    value_type: str = "string"
    category: str = ""
    description: str = ""


class SemanticAnalysisResultData(BaseScraperModel):
    """Matches SemanticAnalysisResult entity exactly"""
    analysis_id: str
    analysis_type: str  # clustering, market_intelligence, recommendations, adaptive_learning
    success: bool = True
    confidence_score: float = 0.0
    processing_time_ms: int = 0
    total_items_processed: int = 0
    timestamp: str
    
    # Navigation properties - only one will be populated based on analysis_type
    semantic_clusters: List = Field(default_factory=list)
    market_intelligence_results: List = Field(default_factory=list)
    recommendation_results: List = Field(default_factory=list)
    learning_results: List = Field(default_factory=list)
    analysis_metadata: List[AnalysisMetadataData] = Field(default_factory=list)