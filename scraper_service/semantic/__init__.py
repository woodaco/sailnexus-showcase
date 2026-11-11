"""
Semantic Module

 semantic system for sailboat market analysis.
Provides clustering, market intelligence, and real-time decision making
capabilities for the scraping pipeline.

This module represents the "semantic layer" that transforms raw data into
actionable business insights using semantic understanding and machine learning.
"""

import logging

logger = logging.getLogger(__name__)

# Initialize availability flags
SEMANTIC_COMPONENTS_AVAILABLE = False

# Initialize component references to None
SemanticClusteringEngine = None
ClusteringAlgorithm = None
ClusterQuality = None
ClusteringConfig = None
SemanticCluster = None
ClusteringResult = None

SemanticCoordinator = None
DecisionType = None
IntelligenceLevel = None
DecisionContext = None
SemanticDecision = None
PerformanceFeedback = None

MarketIntelligenceAnalyzer = None
MarketSegment = None
TrendDirection = None
InvestmentRating = None
MarketMetrics = None
TrendAnalysis = None
CompetitiveAnalysis = None
InvestmentOpportunity = None

LearningSystem = None
LearningMode = None

SemanticSearchRecommendationEngine = None
SearchQuery = None
RecommendationRequest = None
SearchMode = None
RecommendationType = None
SearchContext = None

CollaborativeFilteringEngine = None
UserInteractionData = None
SimilarUser = None
SimilarBoat = None
CollaborativeRecommendation = None

# Try to import all semantic components with graceful fallback
try:
    from .semantic_clustering_engine import (
        SemanticClusteringEngine,
        ClusteringAlgorithm,
        ClusterQuality,
        ClusteringConfig,
        SemanticCluster,
        ClusteringResult
    )

    from .semantic_coordinator import (
        SemanticCoordinator,
        DecisionType,
        IntelligenceLevel,
        DecisionContext,
        SemanticDecision,
        PerformanceFeedback
    )

    from .market_intelligence_analyzer import (
        MarketIntelligenceAnalyzer,
        MarketSegment,
        TrendDirection,
        InvestmentRating,
        MarketMetrics,
        TrendAnalysis,
        CompetitiveAnalysis,
        InvestmentOpportunity
    )

    from .learning_system import (
        LearningSystem,
        LearningMode
    )

    from .semantic_search_recommendation_engine import (
        SemanticSearchRecommendationEngine,
        SearchQuery,
        RecommendationRequest,
        SearchMode,
        RecommendationType,
        SearchContext
    )

    from .collaborative_filtering_engine import (
        CollaborativeFilteringEngine,
        UserInteractionData,
        SimilarUser,
        SimilarBoat,
        CollaborativeRecommendation
    )

    SEMANTIC_COMPONENTS_AVAILABLE = True
    logger.info("All semantic components loaded successfully")

except ImportError as e:
    logger.warning(f"Semantic components could not be imported: {e}")
    logger.warning("Semantic features will be unavailable")
    SEMANTIC_COMPONENTS_AVAILABLE = False

__all__ = [
    # Availability flag
    'SEMANTIC_COMPONENTS_AVAILABLE',

    # Semantic Clustering Engine
    'SemanticClusteringEngine',
    'ClusteringAlgorithm',
    'ClusterQuality',
    'ClusteringConfig',
    'SemanticCluster',
    'ClusteringResult',

    # Coordinator
    'SemanticCoordinator',
    'DecisionType',
    'IntelligenceLevel',
    'DecisionContext',
    'SemanticDecision',
    'PerformanceFeedback',

    # Market Intelligence Analyzer
    'MarketIntelligenceAnalyzer',
    'MarketSegment',
    'TrendDirection',
    'InvestmentRating',
    'MarketMetrics',
    'TrendAnalysis',
    'CompetitiveAnalysis',
    'InvestmentOpportunity',

    # Learning System
    'LearningSystem',
    'LearningMode',

    # Semantic Search & Recommendation Engine
    'SemanticSearchRecommendationEngine',
    'SearchQuery',
    'RecommendationRequest',
    'SearchMode',
    'RecommendationType',
    'SearchContext',

    # Collaborative Filtering Engine
    'CollaborativeFilteringEngine',
    'UserInteractionData',
    'SimilarUser',
    'SimilarBoat',
    'CollaborativeRecommendation'
]

# Module version and metadata
__version__ = "1.0.0"
__author__ = "Sailboat Deal Finder System"
__description__ = "Semantic analysis for sailboat market data"
