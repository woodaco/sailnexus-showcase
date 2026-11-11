"""Shared search / recommendation value types.

Extracted from ``semantic_search_recommendation_engine.py`` so the engine
**and** its recsys mixins can both import these at runtime without a circular
import. The engine module imports the mixins (to assemble the engine class)
before it could define these classes, so the mixins previously imported them
only under ``TYPE_CHECKING`` — which left the names undefined at runtime and
raised ``NameError`` the moment a mixin used ``SearchQuery(...)`` /
``RecommendationType.X`` / ``SearchContext(...)`` as a value.

This module depends on nothing in the semantic package, so it is safe for any
module on either side of that cycle to import directly.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from enum import Enum
from typing import Any, Dict, List, Optional, Tuple


class SearchMode(Enum):
    SEMANTIC = "semantic"           # Semantic similarity search
    MARKET = "market"              # Market-based search
    HYBRID = "hybrid"              # Combined approach
    RECOMMENDATION = "recommendation" # Recommendation-focused


class RecommendationType(Enum):
    SIMILAR_BOATS = "similar_boats"
    MARKET_OPPORTUNITIES = "market_opportunities"
    INVESTMENT_ADVICE = "investment_advice"
    PRICE_ALERTS = "price_alerts"
    MARKET_INSIGHTS = "market_insights"
    PERSONALIZED = "personalized"


class SearchContext(Enum):
    BUYER = "buyer"                # Boat buyer
    SELLER = "seller"              # Boat seller
    INVESTOR = "investor"          # Investment analysis
    DEALER = "dealer"              # Boat dealer
    RESEARCHER = "researcher"      # Market research
    SEARCH = "search"              # Generic search (sent by .NET SemanticRecommendationClient)


@dataclass
class SearchQuery:
    """Represents a semantic search query"""
    query_text: str
    search_mode: SearchMode = SearchMode.HYBRID
    context: SearchContext = SearchContext.BUYER
    filters: Dict[str, Any] = field(default_factory=dict)
    preferences: Dict[str, Any] = field(default_factory=dict)
    max_results: int = 20
    min_similarity: float = 0.7
    include_market_analysis: bool = True


@dataclass
class RecommendationRequest:
    """Represents a recommendation request"""
    user_preferences: Dict[str, Any]
    recommendation_type: RecommendationType
    context: SearchContext
    reference_boats: List[Dict[str, Any]] = field(default_factory=list)
    budget_range: Optional[Tuple[float, float]] = None
    location_preference: Optional[str] = None
    max_recommendations: int = 10


@dataclass
class SearchResult:
    """Represents a search result with semantic information"""
    item_id: str
    boat_data: Dict[str, Any]
    similarity_score: float
    relevance_score: float
    market_analysis: Dict[str, Any]
    recommendation_reasons: List[str]
    investment_score: Optional[float] = None
    risk_assessment: Optional[Dict[str, Any]] = None


@dataclass
class RecommendationResult:
    """Represents a recommendation result"""
    recommendations: List[SearchResult]
    recommendation_type: RecommendationType
    confidence_score: float
    market_context: Dict[str, Any]
    personalization_factors: List[str]
    explanation: str
    related_searches: List[str] = field(default_factory=list)
