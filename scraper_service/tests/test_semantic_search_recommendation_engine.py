"""
Tests for the Semantic Search & Recommendation Engine.

These tests verify the semantic search and recommendation functionality
including search modes, recommendation types, and user interaction tracking.
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from semantic.semantic_search_recommendation_engine import (
    SemanticSearchRecommendationEngine,
    SearchMode,
    RecommendationType,
    SearchContext,
    SearchQuery,
    RecommendationRequest,
    SearchResult,
    RecommendationResult
)
from semantic.market_intelligence_analyzer import TrendDirection


class TestSearchMode:
    """Tests for SearchMode enum."""

    def test_all_modes_exist(self):
        """Test that all expected search modes exist."""
        expected = ["SEMANTIC", "MARKET", "HYBRID", "RECOMMENDATION"]
        for mode in expected:
            assert hasattr(SearchMode, mode)

    def test_mode_values(self):
        """Test search mode string values."""
        assert SearchMode.SEMANTIC.value == "semantic"
        assert SearchMode.MARKET.value == "market"
        assert SearchMode.HYBRID.value == "hybrid"
        assert SearchMode.RECOMMENDATION.value == "recommendation"


class TestRecommendationType:
    """Tests for RecommendationType enum."""

    def test_all_types_exist(self):
        """Test that all expected recommendation types exist."""
        expected = [
            "SIMILAR_BOATS", "MARKET_OPPORTUNITIES", "INVESTMENT_ADVICE",
            "PRICE_ALERTS", "MARKET_INSIGHTS", "PERSONALIZED"
        ]
        for rtype in expected:
            assert hasattr(RecommendationType, rtype)

    def test_type_values(self):
        """Test recommendation type string values."""
        assert RecommendationType.SIMILAR_BOATS.value == "similar_boats"
        assert RecommendationType.MARKET_OPPORTUNITIES.value == "market_opportunities"
        assert RecommendationType.INVESTMENT_ADVICE.value == "investment_advice"
        assert RecommendationType.PERSONALIZED.value == "personalized"


class TestSearchContext:
    """Tests for SearchContext enum."""

    def test_all_contexts_exist(self):
        """Test that all expected search contexts exist."""
        expected = ["BUYER", "SELLER", "INVESTOR", "DEALER", "RESEARCHER"]
        for ctx in expected:
            assert hasattr(SearchContext, ctx)

    def test_context_values(self):
        """Test search context string values."""
        assert SearchContext.BUYER.value == "buyer"
        assert SearchContext.SELLER.value == "seller"
        assert SearchContext.INVESTOR.value == "investor"
        assert SearchContext.DEALER.value == "dealer"
        assert SearchContext.RESEARCHER.value == "researcher"


class TestSearchQuery:
    """Tests for SearchQuery dataclass."""

    def test_default_values(self):
        """Test SearchQuery default values."""
        query = SearchQuery(query_text="sailboat 35ft")

        assert query.query_text == "sailboat 35ft"
        assert query.search_mode == SearchMode.HYBRID
        assert query.context == SearchContext.BUYER
        assert query.filters == {}
        assert query.preferences == {}
        assert query.max_results == 20
        assert query.min_similarity == 0.7
        assert query.include_market_analysis is True

    def test_custom_values(self):
        """Test SearchQuery with custom values."""
        query = SearchQuery(
            query_text="luxury yacht",
            search_mode=SearchMode.SEMANTIC,
            context=SearchContext.INVESTOR,
            filters={"price_min": 100000},
            preferences={"brand": "Beneteau"},
            max_results=50,
            min_similarity=0.8,
            include_market_analysis=False
        )

        assert query.search_mode == SearchMode.SEMANTIC
        assert query.context == SearchContext.INVESTOR
        assert query.filters["price_min"] == 100000
        assert query.max_results == 50
        assert query.min_similarity == 0.8


class TestRecommendationRequest:
    """Tests for RecommendationRequest dataclass."""

    def test_default_values(self, sample_user_preferences):
        """Test RecommendationRequest default values."""
        request = RecommendationRequest(
            user_preferences=sample_user_preferences,
            recommendation_type=RecommendationType.PERSONALIZED,
            context=SearchContext.BUYER
        )

        assert request.user_preferences == sample_user_preferences
        assert request.recommendation_type == RecommendationType.PERSONALIZED
        assert request.context == SearchContext.BUYER
        assert request.reference_boats == []
        assert request.budget_range is None
        assert request.location_preference is None
        assert request.max_recommendations == 10

    def test_with_budget_range(self, sample_user_preferences):
        """Test RecommendationRequest with budget range."""
        request = RecommendationRequest(
            user_preferences=sample_user_preferences,
            recommendation_type=RecommendationType.SIMILAR_BOATS,
            context=SearchContext.BUYER,
            budget_range=(50000, 100000),
            location_preference="California",
            max_recommendations=20
        )

        assert request.budget_range == (50000, 100000)
        assert request.location_preference == "California"
        assert request.max_recommendations == 20

    def test_with_reference_boats(self, sample_user_preferences, sample_boat_data):
        """Test RecommendationRequest with reference boats."""
        request = RecommendationRequest(
            user_preferences=sample_user_preferences,
            recommendation_type=RecommendationType.SIMILAR_BOATS,
            context=SearchContext.BUYER,
            reference_boats=[sample_boat_data]
        )

        assert len(request.reference_boats) == 1


class TestSearchResult:
    """Tests for SearchResult dataclass."""

    def test_result_creation(self, sample_boat_data):
        """Test creating SearchResult."""
        result = SearchResult(
            item_id="boat-123",
            boat_data=sample_boat_data,
            similarity_score=0.92,
            relevance_score=0.88,
            market_analysis={"trend": "stable"},
            recommendation_reasons=["High quality match", "Good price"]
        )

        assert result.item_id == "boat-123"
        assert result.similarity_score == 0.92
        assert result.relevance_score == 0.88
        assert len(result.recommendation_reasons) == 2

    def test_result_with_investment_info(self, sample_boat_data):
        """Test SearchResult with investment information."""
        result = SearchResult(
            item_id="boat-456",
            boat_data=sample_boat_data,
            similarity_score=0.85,
            relevance_score=0.80,
            market_analysis={},
            recommendation_reasons=["Investment opportunity"],
            investment_score=0.75,
            risk_assessment={"risk_level": "medium", "factors": ["age"]}
        )

        assert result.investment_score == 0.75
        assert result.risk_assessment["risk_level"] == "medium"


class TestRecommendationResult:
    """Tests for RecommendationResult dataclass."""

    def test_result_creation(self, sample_boat_data):
        """Test creating RecommendationResult."""
        search_result = SearchResult(
            item_id="boat-123",
            boat_data=sample_boat_data,
            similarity_score=0.9,
            relevance_score=0.85,
            market_analysis={},
            recommendation_reasons=[]
        )

        result = RecommendationResult(
            recommendations=[search_result],
            recommendation_type=RecommendationType.PERSONALIZED,
            confidence_score=0.85,
            market_context={"market_state": "active"},
            personalization_factors=["price_range", "boat_type"],
            explanation="Based on your preferences for cruising sailboats.",
            related_searches=["similar catalina", "beneteau 35"]
        )

        assert len(result.recommendations) == 1
        assert result.recommendation_type == RecommendationType.PERSONALIZED
        assert result.confidence_score == 0.85
        assert len(result.personalization_factors) == 2
        assert len(result.related_searches) == 2


class TestSemanticSearchRecommendationEngine:
    """Tests for SemanticSearchRecommendationEngine class."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance with mock dependencies."""
        return SemanticSearchRecommendationEngine(
            vector_service=mock_vector_service
        )

    @pytest.fixture
    def full_engine(self, mock_vector_service):
        """Create engine with all dependencies."""
        return SemanticSearchRecommendationEngine(
            vector_service=mock_vector_service,
            clustering_engine=Mock(),
            market_intelligence=Mock(),
            learning_system=Mock()
        )

    def test_initialization(self, engine):
        """Test engine initializes correctly."""
        assert engine.vector_service is not None
        assert engine.search_cache is not None
        assert engine.recommendation_cache is not None
        assert engine.user_preferences_cache is not None
        assert engine.search_analytics is not None

    def test_search_analytics_structure(self, engine):
        """Test search analytics have correct structure."""
        analytics = engine.search_analytics

        assert 'total_searches' in analytics
        assert 'successful_searches' in analytics
        assert 'avg_response_time_ms' in analytics
        assert 'popular_search_terms' in analytics
        assert 'search_success_rate' in analytics
        assert 'recommendation_clicks' in analytics
        assert 'recommendation_success_rate' in analytics

    def test_recommendation_models_registered(self, engine):
        """Test recommendation models are registered."""
        models = engine.recommendation_models

        assert 'content_based' in models
        assert 'collaborative' in models
        assert 'market_based' in models
        assert 'hybrid' in models
        assert callable(models['content_based'])

    def test_search_strategies_registered(self, engine):
        """Test search strategies are registered."""
        strategies = engine.search_strategies

        assert SearchMode.SEMANTIC in strategies
        assert SearchMode.MARKET in strategies
        assert SearchMode.HYBRID in strategies
        assert SearchMode.RECOMMENDATION in strategies

    def test_trend_weights(self, engine):
        """Test trend weights are configured."""
        weights = engine.trend_weights

        assert TrendDirection.STRONG_UP in weights
        assert TrendDirection.MODERATE_UP in weights
        assert TrendDirection.STABLE in weights
        assert TrendDirection.MODERATE_DOWN in weights
        assert TrendDirection.STRONG_DOWN in weights

        # Strong up should have highest weight
        assert weights[TrendDirection.STRONG_UP] > weights[TrendDirection.STABLE]
        # Strong down should have lowest weight
        assert weights[TrendDirection.STRONG_DOWN] < weights[TrendDirection.STABLE]

    def test_personalization_factors(self, engine):
        """Test personalization factors are defined."""
        factors = engine.personalization_factors

        assert 'price_range' in factors
        assert 'boat_type' in factors
        assert 'size_preference' in factors
        assert 'location' in factors
        assert 'brand_preference' in factors
        assert 'risk_tolerance' in factors

    @pytest.mark.asyncio
    async def test_initialize_success(self, full_engine):
        """Test successful initialization."""
        with patch.object(full_engine, '_load_search_history', new_callable=AsyncMock), \
             patch.object(full_engine, '_load_user_preferences', new_callable=AsyncMock), \
             patch.object(full_engine, '_initialize_recommendation_models', new_callable=AsyncMock), \
             patch.object(full_engine, '_build_search_indexes', new_callable=AsyncMock), \
             patch.object(full_engine, '_load_market_trends', new_callable=AsyncMock):

            result = await full_engine.initialize()

            assert result is True


class TestSemanticSearch:
    """Tests for semantic search functionality."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return SemanticSearchRecommendationEngine(vector_service=mock_vector_service)

    @pytest.mark.asyncio
    async def test_semantic_search_basic(self, engine):
        """Test basic semantic search."""
        query = SearchQuery(query_text="35ft sailboat")

        with patch.object(engine, '_hybrid_search', new_callable=AsyncMock) as mock_search, \
             patch.object(engine, '_enhance_results_with_market_intelligence', new_callable=AsyncMock) as mock_enhance, \
             patch.object(engine, '_rank_search_results', new_callable=AsyncMock) as mock_rank, \
             patch.object(engine, '_generate_search_insights', new_callable=AsyncMock) as mock_insights, \
             patch.object(engine, '_generate_search_suggestions', new_callable=AsyncMock) as mock_suggestions, \
             patch.object(engine, '_generate_market_summary', new_callable=AsyncMock) as mock_summary, \
             patch.object(engine, '_generate_related_searches', new_callable=AsyncMock) as mock_related, \
             patch.object(engine, '_update_search_analytics', new_callable=AsyncMock):

            mock_search.return_value = []
            mock_enhance.return_value = []
            mock_rank.return_value = []
            mock_insights.return_value = {}
            mock_suggestions.return_value = []
            mock_summary.return_value = {}
            mock_related.return_value = []

            result = await engine.semantic_search(query)

            assert 'query' in result
            assert 'results' in result
            assert 'total_results' in result
            assert 'processing_time_ms' in result

    @pytest.mark.asyncio
    async def test_semantic_search_with_cache(self, engine):
        """Test search returns cached results."""
        query = SearchQuery(query_text="cached search")
        cache_key = engine._generate_search_cache_key(query)

        cached_response = {
            'query': {'text': 'cached search'},
            'results': [],
            'total_results': 0,
            'from_cache': False
        }
        engine.search_cache[cache_key] = cached_response

        result = await engine.semantic_search(query)

        assert result['from_cache'] is True

    @pytest.mark.asyncio
    async def test_semantic_search_error_handling(self, engine):
        """Test search handles errors gracefully."""
        query = SearchQuery(query_text="error test")

        # Must patch the strategy dict directly since it holds bound method references from __init__
        async def _raise_error(q):
            raise Exception("Search error")

        engine.search_strategies[SearchMode.HYBRID] = _raise_error

        result = await engine.semantic_search(query)

        assert 'error' in result
        assert result['results'] == []
        assert result['total_results'] == 0


class TestRecommendations:
    """Tests for recommendation functionality."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return SemanticSearchRecommendationEngine(vector_service=mock_vector_service)

    @pytest.mark.asyncio
    async def test_get_recommendations_basic(self, engine, sample_user_preferences):
        """Test basic recommendation generation."""
        request = RecommendationRequest(
            user_preferences=sample_user_preferences,
            recommendation_type=RecommendationType.PERSONALIZED,
            context=SearchContext.BUYER
        )

        with patch.object(engine, '_hybrid_recommendations', new_callable=AsyncMock) as mock_recs, \
             patch.object(engine, '_apply_market_intelligence_to_recommendations', new_callable=AsyncMock) as mock_market, \
             patch.object(engine, '_calculate_recommendation_confidence', new_callable=AsyncMock) as mock_conf, \
             patch.object(engine, '_generate_recommendation_explanation', new_callable=AsyncMock) as mock_explain, \
             patch.object(engine, '_get_recommendation_market_context', new_callable=AsyncMock) as mock_ctx, \
             patch.object(engine, '_identify_personalization_factors', new_callable=AsyncMock) as mock_factors, \
             patch.object(engine, '_generate_related_recommendation_searches', new_callable=AsyncMock) as mock_related:

            mock_recs.return_value = []
            mock_market.return_value = []
            mock_conf.return_value = 0.85
            mock_explain.return_value = "Test explanation"
            mock_ctx.return_value = {}
            mock_factors.return_value = ["price_range"]
            mock_related.return_value = []

            result = await engine.get_recommendations(request)

            assert isinstance(result, RecommendationResult)
            assert result.recommendation_type == RecommendationType.PERSONALIZED

    @pytest.mark.asyncio
    async def test_get_recommendations_similar_boats(self, engine, sample_user_preferences):
        """Test similar boats recommendation uses content-based model."""
        request = RecommendationRequest(
            user_preferences=sample_user_preferences,
            recommendation_type=RecommendationType.SIMILAR_BOATS,
            context=SearchContext.BUYER
        )

        # Must patch the recommendation_models dict directly since it holds bound method references from __init__
        mock_content = AsyncMock(return_value=[])
        engine.recommendation_models['content_based'] = mock_content

        with patch.object(engine, '_apply_market_intelligence_to_recommendations', new_callable=AsyncMock) as mock_market, \
             patch.object(engine, '_calculate_recommendation_confidence', new_callable=AsyncMock) as mock_conf, \
             patch.object(engine, '_generate_recommendation_explanation', new_callable=AsyncMock) as mock_explain, \
             patch.object(engine, '_get_recommendation_market_context', new_callable=AsyncMock) as mock_ctx, \
             patch.object(engine, '_identify_personalization_factors', new_callable=AsyncMock) as mock_factors, \
             patch.object(engine, '_generate_related_recommendation_searches', new_callable=AsyncMock) as mock_related:

            mock_market.return_value = []
            mock_conf.return_value = 0.9
            mock_explain.return_value = "Similar boats"
            mock_ctx.return_value = {}
            mock_factors.return_value = []
            mock_related.return_value = []

            result = await engine.get_recommendations(request)

            mock_content.assert_called_once()

    @pytest.mark.asyncio
    async def test_get_recommendations_market_opportunities(self, engine, sample_user_preferences):
        """Test market opportunities uses market-based model."""
        request = RecommendationRequest(
            user_preferences=sample_user_preferences,
            recommendation_type=RecommendationType.MARKET_OPPORTUNITIES,
            context=SearchContext.INVESTOR
        )

        # Must patch the recommendation_models dict directly since it holds bound method references from __init__
        mock_market_recs = AsyncMock(return_value=[])
        engine.recommendation_models['market_based'] = mock_market_recs

        with patch.object(engine, '_apply_market_intelligence_to_recommendations', new_callable=AsyncMock) as mock_market, \
             patch.object(engine, '_calculate_recommendation_confidence', new_callable=AsyncMock) as mock_conf, \
             patch.object(engine, '_generate_recommendation_explanation', new_callable=AsyncMock) as mock_explain, \
             patch.object(engine, '_get_recommendation_market_context', new_callable=AsyncMock) as mock_ctx, \
             patch.object(engine, '_identify_personalization_factors', new_callable=AsyncMock) as mock_factors, \
             patch.object(engine, '_generate_related_recommendation_searches', new_callable=AsyncMock) as mock_related:

            mock_market.return_value = []
            mock_conf.return_value = 0.8
            mock_explain.return_value = "Market opportunity"
            mock_ctx.return_value = {}
            mock_factors.return_value = []
            mock_related.return_value = []

            result = await engine.get_recommendations(request)

            mock_market_recs.assert_called_once()

    @pytest.mark.asyncio
    async def test_get_recommendations_error_handling(self, engine, sample_user_preferences):
        """Test recommendations handle errors gracefully."""
        request = RecommendationRequest(
            user_preferences=sample_user_preferences,
            recommendation_type=RecommendationType.PERSONALIZED,
            context=SearchContext.BUYER
        )

        # Must patch the recommendation_models dict directly since it holds bound method references from __init__
        async def _raise_error(req):
            raise Exception("Recommendation error")

        engine.recommendation_models['hybrid'] = _raise_error

        result = await engine.get_recommendations(request)

        assert isinstance(result, RecommendationResult)
        assert result.recommendations == []
        assert result.confidence_score == 0.0
        assert 'error' in result.market_context


class TestUserInteractionTracking:
    """Tests for user interaction tracking."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return SemanticSearchRecommendationEngine(vector_service=mock_vector_service)

    @pytest.mark.asyncio
    async def test_track_user_interaction_success(self, engine):
        """Test successful interaction tracking."""
        with patch.object(engine, '_learn_from_user_interaction', new_callable=AsyncMock), \
             patch.object(engine, '_update_user_preferences', new_callable=AsyncMock):

            result = await engine.track_user_interaction(
                user_id="user-123",
                interaction_type="click",
                interaction_data={"boat_id": 456}
            )

            assert result is True
            assert "user-123" in engine.user_interactions
            assert len(engine.user_interactions["user-123"]) == 1

    @pytest.mark.asyncio
    async def test_track_user_interaction_error(self, engine):
        """Test interaction tracking handles errors."""
        with patch.object(engine, '_learn_from_user_interaction', side_effect=Exception("Learning error")):
            result = await engine.track_user_interaction(
                user_id="user-123",
                interaction_type="click",
                interaction_data={}
            )

            assert result is False


class TestCollaborativeFilteringIntegration:
    """Tests for collaborative filtering integration."""

    @pytest.fixture
    def engine_with_cf(self, mock_vector_service):
        """Create engine with collaborative filtering."""
        cf_engine = Mock()
        cf_engine.initialize = AsyncMock(return_value=True)

        return SemanticSearchRecommendationEngine(
            vector_service=mock_vector_service,
            collaborative_filtering_engine=cf_engine
        )

    def test_cf_engine_stored(self, engine_with_cf):
        """Test collaborative filtering engine is stored."""
        assert engine_with_cf.collaborative_filtering_engine is not None

    @pytest.mark.asyncio
    async def test_cf_initialized_on_engine_init(self, engine_with_cf):
        """Test CF engine is initialized when main engine initializes."""
        with patch.object(engine_with_cf, '_load_search_history', new_callable=AsyncMock), \
             patch.object(engine_with_cf, '_load_user_preferences', new_callable=AsyncMock), \
             patch.object(engine_with_cf, '_initialize_recommendation_models', new_callable=AsyncMock), \
             patch.object(engine_with_cf, '_build_search_indexes', new_callable=AsyncMock), \
             patch.object(engine_with_cf, '_load_market_trends', new_callable=AsyncMock):

            await engine_with_cf.initialize()

            engine_with_cf.collaborative_filtering_engine.initialize.assert_called_once()


class TestCacheKeyGeneration:
    """Tests for cache key generation."""

    @pytest.fixture
    def engine(self, mock_vector_service):
        """Create engine instance."""
        return SemanticSearchRecommendationEngine(vector_service=mock_vector_service)

    def test_search_cache_key_uniqueness(self, engine):
        """Test search cache keys are unique for different queries."""
        query1 = SearchQuery(query_text="sailboat 35ft")
        query2 = SearchQuery(query_text="yacht 40ft")

        key1 = engine._generate_search_cache_key(query1)
        key2 = engine._generate_search_cache_key(query2)

        assert key1 != key2

    def test_search_cache_key_consistency(self, engine):
        """Test same query generates same cache key."""
        query1 = SearchQuery(query_text="sailboat 35ft")
        query2 = SearchQuery(query_text="sailboat 35ft")

        key1 = engine._generate_search_cache_key(query1)
        key2 = engine._generate_search_cache_key(query2)

        assert key1 == key2


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
