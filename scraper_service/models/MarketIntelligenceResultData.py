"""
MarketIntelligenceResultData class from models.py
"""
from typing import List, Optional
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class BusinessInsightData(BaseScraperModel):
    """Matches BusinessInsight entity"""
    insight_type: str = ""
    insight: str = ""
    confidence: float = 0.0
    impact_level: str = ""
    recommended_action: Optional[str] = None


class CompetitiveLandscapeData(BaseScraperModel):
    """Matches CompetitiveLandscape entity"""
    competitive_factor: str = ""
    market_position: str = ""
    competitive_advantage: Optional[str] = None
    threat_level: str = ""
    mitigation_strategy: Optional[str] = None


class InvestmentOpportunityData(BaseScraperModel):
    """Matches InvestmentOpportunity entity"""
    opportunity_type: str = ""
    description: str = ""
    investment_potential: float = 0.0
    risk_level: str = ""
    expected_return: Optional[float] = None
    time_horizon: Optional[str] = None


class MarketPredictionData(BaseScraperModel):
    """Matches MarketPrediction entity"""
    prediction_type: str = ""
    prediction: str = ""
    confidence: float = 0.0
    time_horizon: str = ""
    supporting_factors: List[str] = Field(default_factory=list)


class PriceAnalysisResultData(BaseScraperModel):
    """Matches PriceAnalysisResult entity"""
    average_price: Optional[float] = None
    median_price: Optional[float] = None
    price_trend: Optional[str] = None
    price_volatility: Optional[float] = None
    market_factors: List[str] = Field(default_factory=list)


class TrendAnalysisData(BaseScraperModel):
    """Matches TrendAnalysis entity"""
    trend_type: str = ""
    trend_direction: str = ""
    strength: float = 0.0
    duration: Optional[str] = None
    supporting_data: Optional[str] = None


class MarketSegmentData(BaseScraperModel):
    """Matches MarketSegment entity"""
    segment_name: str = ""
    segment_size: int = 0
    growth_rate: Optional[float] = None
    key_characteristics: List[str] = Field(default_factory=list)


class MarketIntelligenceResultData(BaseScraperModel):
    """Matches MarketIntelligenceResult entity exactly"""
    analysis_id: str
    analysis_scope: str = ""
    market_overview: Optional[str] = None
    confidence_score: float = 0.0
    processing_time_ms: int = 0
    data_points_analyzed: int = 0
    
    # Navigation properties
    business_insights: List[BusinessInsightData] = Field(default_factory=list)
    competitive_landscapes: List[CompetitiveLandscapeData] = Field(default_factory=list)
    investment_opportunities: List[InvestmentOpportunityData] = Field(default_factory=list)
    market_predictions: List[MarketPredictionData] = Field(default_factory=list)
    price_analysis: Optional[PriceAnalysisResultData] = None
    trend_analysis: List[TrendAnalysisData] = Field(default_factory=list)
    market_segments: List[MarketSegmentData] = Field(default_factory=list)