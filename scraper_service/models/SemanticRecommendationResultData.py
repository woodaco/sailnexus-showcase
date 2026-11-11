"""
SemanticRecommendationResultData class from models.py
"""
from typing import List, Optional
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class PersonalizationFactorsData(BaseScraperModel):
    """Matches PersonalizationFactors entity"""
    profile_id: Optional[str] = None
    personalization_level: Optional[str] = None
    preferred_boat_types: List[str] = Field(default_factory=list)
    budget_min: Optional[float] = None
    budget_max: Optional[float] = None
    preferred_locations: List[str] = Field(default_factory=list)
    min_length: Optional[float] = None
    max_length: Optional[float] = None
    experience_level: Optional[str] = None


class MarketContextData(BaseScraperModel):
    """Matches MarketContext entity"""
    market_trend: str = ""
    average_price_change: Optional[float] = None
    inventory_level: Optional[int] = None
    average_days_on_market: Optional[int] = None
    seasonality_factor: Optional[str] = None
    regional_market_strength: Optional[int] = None


class SemanticRecommendationItemData(BaseScraperModel):
    """Matches SemanticRecommendationItem entity"""
    item_id: str = ""
    boat_data_json: Optional[str] = None
    similarity_score: float = 0.0
    relevance_score: float = 0.0
    investment_score: Optional[float] = None
    recommendation_reasons: List[str] = Field(default_factory=list)


class SemanticRecommendationResultData(BaseScraperModel):
    """Matches SemanticRecommendationResult entity exactly"""
    recommendation_type: str = "personalized"
    confidence_score: float = 0.0
    total_recommendations: int = 0
    explanation: str = ""
    
    # Navigation properties
    recommendation_items: List[SemanticRecommendationItemData] = Field(default_factory=list)
    personalization_factors: Optional[PersonalizationFactorsData] = None
    market_context: Optional[MarketContextData] = None