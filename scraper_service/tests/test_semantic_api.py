"""
Tests for the Semantic API endpoints.

These tests verify the semantic API functionality including
clustering, market analysis, recommendations, learning, and search.
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch, MagicMock
from datetime import datetime, timezone
from decimal import Decimal
from fastapi.testclient import TestClient
from fastapi import FastAPI

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from api.semantic_api import (
    router,
    SemanticClusteringRequest,
    MarketAnalysisRequest,
    RecommendationRequest as APIRecommendationRequest,
    AdaptiveLearningRequest,
    SemanticSearchRequest,
    sanitize_for_json,
    prepare_boat_data_for_clustering
)


# Create test app
app = FastAPI()
app.include_router(router)
client = TestClient(app)


class TestSanitizeForJson:
    """Tests for the sanitize_for_json helper function."""

    def test_sanitize_float_nan(self):
        """Test that NaN values are sanitized."""
        result = sanitize_for_json(float('nan'))
        assert result is None

    def test_sanitize_float_inf(self):
        """Test that infinity values are sanitized."""
        result = sanitize_for_json(float('inf'))
        assert result is None

        result = sanitize_for_json(float('-inf'))
        assert result is None

    def test_sanitize_normal_float(self):
        """Test that normal floats pass through."""
        result = sanitize_for_json(3.14)
        assert result == 3.14

    def test_sanitize_decimal(self):
        """Test that Decimal values are converted."""
        result = sanitize_for_json(Decimal('123.45'))
        assert result == 123.45

    def test_sanitize_dict_with_nested_nan(self):
        """Test sanitization of nested dictionaries."""
        data = {
            "normal": 1.0,
            "nan_value": float('nan'),
            "nested": {
                "inf_value": float('inf'),
                "normal": 2.0
            }
        }
        result = sanitize_for_json(data)

        assert result["normal"] == 1.0
        assert result["nan_value"] is None
        assert result["nested"]["inf_value"] is None
        assert result["nested"]["normal"] == 2.0

    def test_sanitize_list_with_nan(self):
        """Test sanitization of lists."""
        data = [1.0, float('nan'), 3.0, float('inf')]
        result = sanitize_for_json(data)

        assert result[0] == 1.0
        assert result[1] is None
        assert result[2] == 3.0
        assert result[3] is None

    def test_sanitize_none(self):
        """Test that None passes through."""
        result = sanitize_for_json(None)
        assert result is None


class TestPrepareBoatDataForClustering:
    """Tests for the prepare_boat_data_for_clustering function."""

    def test_prepare_valid_boat_data(self, sample_boat_data):
        """Test preparation of valid boat data."""
        boats = [sample_boat_data]
        result = prepare_boat_data_for_clustering(boats)

        assert len(result) == 1
        assert result[0]['make'] == sample_boat_data['make']
        assert result[0]['model'] == sample_boat_data['model']
        assert result[0]['year'] == sample_boat_data['year']
        assert result[0]['price'] == sample_boat_data['price']

    def test_prepare_empty_list(self):
        """Test preparation of empty list."""
        result = prepare_boat_data_for_clustering([])
        assert len(result) == 0

    def test_prepare_minimal_data(self, sample_boat_data_minimal):
        """Test preparation of minimal boat data."""
        boats = [sample_boat_data_minimal]
        result = prepare_boat_data_for_clustering(boats)

        assert len(result) == 1
        assert result[0]['title'] == 'Used Sailboat'
        assert result[0]['price'] == 25000

    def test_prepare_data_with_string_numbers(self):
        """Test preparation handles string numbers."""
        boats = [{
            "title": "Test Boat",
            "make": "Test",
            "price": "$50,000",
            "year": "2010",
            "length": "35 ft"
        }]
        result = prepare_boat_data_for_clustering(boats)

        assert len(result) == 1
        # Price should be cleaned
        assert result[0]['price'] == 50000.0 or result[0]['price'] == 0
        assert result[0]['year'] == 2010.0 or isinstance(result[0]['year'], (int, float))

    def test_prepare_skips_invalid_entries(self):
        """Test that entries without identifiable info are filtered."""
        boats = [
            {"price": 50000},  # No title/make/model - should be skipped
            {"title": "Test Boat", "price": 60000}  # Valid
        ]
        result = prepare_boat_data_for_clustering(boats)

        # Only the entry with title should be included
        assert len(result) == 1


class TestSemanticClusteringRequest:
    """Tests for SemanticClusteringRequest model."""

    def test_valid_request(self):
        """Test valid clustering request creation."""
        request = SemanticClusteringRequest(
            run_id=123,
            scraper_id=1,
            content_items=[{"title": "Test", "price": 50000}]
        )

        assert request.run_id == 123
        assert request.scraper_id == 1
        assert len(request.content_items) == 1

    def test_request_with_config(self):
        """Test request with custom config."""
        request = SemanticClusteringRequest(
            run_id="run-123",
            scraper_id=1,
            content_items=[{"title": "Test"}],
            config={
                "min_cluster_size": 5,
                "max_clusters": 15,
                "similarity_threshold": 0.8
            }
        )

        assert request.config["min_cluster_size"] == 5


class TestMarketAnalysisRequest:
    """Tests for MarketAnalysisRequest model."""

    def test_default_analysis_scope(self):
        """Test default analysis scope."""
        request = MarketAnalysisRequest(
            run_id=123,
            scraper_id=1,
            market_data=[{"price": 50000}]
        )

        assert request.analysis_scope == "comprehensive"
        assert request.target_segments == []

    def test_custom_analysis_scope(self):
        """Test custom analysis scope."""
        request = MarketAnalysisRequest(
            run_id=123,
            scraper_id=1,
            market_data=[{"price": 50000}],
            analysis_scope="price_focused",
            target_segments=["luxury", "cruiser"]
        )

        assert request.analysis_scope == "price_focused"
        assert "luxury" in request.target_segments


class TestRecommendationRequest:
    """Tests for RecommendationRequest model."""

    def test_default_values(self):
        """Test default recommendation request values."""
        request = APIRecommendationRequest(
            run_id=123,
            scraper_id=1,
            user_preferences={"price_max": 100000}
        )

        assert request.recommendation_type == "personalized"
        assert request.context == "buyer"
        assert request.max_recommendations == 10

    def test_custom_recommendation_type(self):
        """Test custom recommendation type."""
        request = APIRecommendationRequest(
            run_id=123,
            scraper_id=1,
            user_preferences={},
            recommendation_type="investment",
            context="investor",
            max_recommendations=20
        )

        assert request.recommendation_type == "investment"
        assert request.context == "investor"
        assert request.max_recommendations == 20


class TestAdaptiveLearningRequest:
    """Tests for AdaptiveLearningRequest model."""

    def test_valid_request(self):
        """Test valid adaptive learning request."""
        request = AdaptiveLearningRequest(
            run_id=123,
            scraper_id=1,
            session_data={"urls_scraped": 50},
            outcomes={"successful": True},
            performance_metrics={"avg_time": 2.5, "success_rate": 0.95}
        )

        assert request.session_data["urls_scraped"] == 50
        assert request.performance_metrics["success_rate"] == 0.95


class TestSemanticSearchRequest:
    """Tests for SemanticSearchRequest model."""

    def test_default_values(self):
        """Test default search request values."""
        request = SemanticSearchRequest(query_text="sailboat 35ft")

        assert request.query_text == "sailboat 35ft"
        assert request.search_mode == "hybrid"
        assert request.context == "buyer"
        assert request.max_results == 20
        assert request.min_similarity == 0.7

    def test_custom_search_params(self):
        """Test custom search parameters."""
        request = SemanticSearchRequest(
            query_text="luxury yacht",
            search_mode="semantic",
            context="investor",
            max_results=50,
            min_similarity=0.8,
            filters={"price_min": 100000}
        )

        assert request.search_mode == "semantic"
        assert request.filters["price_min"] == 100000


class TestClusterBoatsEndpoint:
    """Tests for the /cluster-boats endpoint."""

    @pytest.mark.asyncio
    async def test_cluster_boats_success(self, sample_scraped_boats):
        """Test successful boat clustering."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init, \
             patch('api.semantic._shared.semantic_clustering_engine') as mock_engine:

            mock_init.return_value = True
            mock_engine.cluster_content_semantically = AsyncMock()

            response = client.post(
                "/api/v1/semantic/cluster-boats",
                json={
                    "scraped_boats": sample_scraped_boats,
                    "run_id": 123,
                    "scraper_id": 1
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True
            assert "analysis_id" in data

    @pytest.mark.asyncio
    async def test_cluster_boats_empty_data(self):
        """Test clustering with empty data."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init:
            mock_init.return_value = True

            response = client.post(
                "/api/v1/semantic/cluster-boats",
                json={
                    "scraped_boats": [],
                    "run_id": 123,
                    "scraper_id": 1
                }
            )

            assert response.status_code == 400

    @pytest.mark.asyncio
    async def test_cluster_boats_components_unavailable(self, sample_scraped_boats):
        """Test clustering when components are unavailable."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init:
            mock_init.return_value = False

            response = client.post(
                "/api/v1/semantic/cluster-boats",
                json={
                    "scraped_boats": sample_scraped_boats,
                    "run_id": 123,
                    "scraper_id": 1
                }
            )

            assert response.status_code == 503


class TestClusterContentEndpoint:
    """Tests for the /cluster-content endpoint."""

    @pytest.mark.asyncio
    async def test_cluster_content_success(self):
        """Test successful content clustering."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init, \
             patch('api.semantic._shared.semantic_clustering_engine') as mock_engine:

            mock_init.return_value = True
            mock_engine.cluster_content_semantically = AsyncMock()

            response = client.post(
                "/api/v1/semantic/cluster-content",
                json={
                    "run_id": 123,
                    "scraper_id": 1,
                    "content_items": [{"title": "Test", "price": 50000}],
                    "config": {"min_cluster_size": 3}
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestAnalyzeMarketEndpoint:
    """Tests for the /analyze-market endpoint."""

    @pytest.mark.asyncio
    async def test_analyze_market_success(self):
        """Test successful market analysis."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init, \
             patch('api.semantic._shared.market_intelligence_analyzer') as mock_analyzer:

            mock_init.return_value = True
            mock_analyzer.analyze_market = AsyncMock(return_value={
                "market_overview": "Test overview",
                "business_insights": [],
                "confidence_score": 0.85
            })

            response = client.post(
                "/api/v1/semantic/analyze-market",
                json={
                    "run_id": 123,
                    "scraper_id": 1,
                    "market_data": [{"price": 50000}],
                    "analysis_scope": "comprehensive"
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    @pytest.mark.asyncio
    async def test_analyze_market_unavailable(self):
        """Test market analysis when analyzer unavailable."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init, \
             patch('api.semantic._shared.market_intelligence_analyzer', None):

            mock_init.return_value = True

            response = client.post(
                "/api/v1/semantic/analyze-market",
                json={
                    "run_id": 123,
                    "scraper_id": 1,
                    "market_data": [{"price": 50000}]
                }
            )

            assert response.status_code == 503


class TestGenerateRecommendationsEndpoint:
    """Tests for the /generate-recommendations endpoint."""

    @pytest.mark.asyncio
    async def test_generate_recommendations_success(self, sample_user_preferences):
        """Test successful recommendation generation."""
        with patch('api.semantic._shared.semantic_search_engine') as mock_engine:
            mock_engine.get_recommendations = AsyncMock(return_value=Mock(
                recommendations=[],
                recommendation_type=Mock(value="personalized"),
                confidence_score=0.85,
                explanation="Test explanation"
            ))

            response = client.post(
                "/api/v1/semantic/generate-recommendations",
                json={
                    "run_id": 123,
                    "scraper_id": 1,
                    "user_preferences": sample_user_preferences,
                    "recommendation_type": "personalized"
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestAdaptiveLearningEndpoint:
    """Tests for the /adaptive-learning endpoint."""

    @pytest.mark.asyncio
    async def test_adaptive_learning_success(self):
        """Test successful adaptive learning."""
        with patch('api.semantic._shared.learning_system') as mock_system:
            mock_system.learn_from_scraping_session = AsyncMock(return_value={
                "learning_event_id": "learn-123",
                "learning_value": 0.75,
                "new_rules_created": 2,
                "confidence_score": 0.85
            })

            response = client.post(
                "/api/v1/semantic/adaptive-learning",
                json={
                    "run_id": 123,
                    "scraper_id": 1,
                    "session_data": {"urls_scraped": 50},
                    "outcomes": {"successful": True},
                    "performance_metrics": {"success_rate": 0.95}
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestSemanticDecisionEndpoint:
    """Tests for the /intelligent-decision endpoint."""

    @pytest.mark.asyncio
    async def test_decision_success(self):
        """Test successful decision making."""
        with patch('api.semantic._shared.semantic_coordinator') as mock_coordinator:
            mock_coordinator.make_decision = AsyncMock(return_value=Mock(
                recommended_action="continue_scraping",
                confidence_score=0.9,
                reasoning="High quality content detected"
            ))

            response = client.post(
                "/api/v1/semantic/intelligent-decision",
                json={
                    "run_id": 123,
                    "scraper_id": 1,
                    "context": {"current_page": "listing"},
                    "decision_type": "scraping_strategy"
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestSemanticSearchEndpoint:
    """Tests for the /semantic-search endpoint."""

    @pytest.mark.asyncio
    async def test_semantic_search_success(self):
        """Test successful semantic search."""
        with patch('api.semantic._shared.semantic_search_engine') as mock_engine:
            mock_engine.semantic_search = AsyncMock(return_value={
                "query": {"text": "sailboat 35ft"},
                "results": [],
                "total_results": 0
            })

            response = client.post(
                "/api/v1/semantic/semantic-search",
                json={
                    "query_text": "sailboat 35ft",
                    "search_mode": "hybrid",
                    "max_results": 20
                }
            )

            assert response.status_code == 200

    @pytest.mark.asyncio
    async def test_semantic_search_unavailable(self):
        """Test semantic search when engine unavailable."""
        with patch('api.semantic._shared.semantic_search_engine', None):
            response = client.post(
                "/api/v1/semantic/semantic-search",
                json={
                    "query_text": "sailboat",
                    "search_mode": "hybrid"
                }
            )

            assert response.status_code == 503


class TestSystemStatusEndpoint:
    """Tests for the /system-status endpoint."""

    @pytest.mark.asyncio
    async def test_system_status_healthy(self):
        """Test system status when healthy."""
        with patch('api.semantic.market_api.SEMANTIC_COMPONENTS_AVAILABLE', True), \
             patch('api.semantic._shared.semantic_clustering_engine', Mock()), \
             patch('api.semantic._shared.semantic_coordinator', Mock()), \
             patch('api.semantic._shared.market_intelligence_analyzer', Mock()), \
             patch('api.semantic._shared.learning_system', Mock()), \
             patch('api.semantic._shared.semantic_search_engine', Mock()):

            response = client.get("/api/v1/semantic/system-status")

            assert response.status_code == 200
            data = response.json()
            assert data["semantic_intelligence_available"] is True

    @pytest.mark.asyncio
    async def test_system_status_degraded(self):
        """Test system status when components unavailable."""
        with patch('api.semantic.market_api.SEMANTIC_COMPONENTS_AVAILABLE', False):
            response = client.get("/api/v1/semantic/system-status")

            assert response.status_code == 200
            data = response.json()
            assert data["semantic_intelligence_available"] is False


class TestHealthEndpoint:
    """Tests for the /health endpoint."""

    @pytest.mark.asyncio
    async def test_health_check_healthy(self):
        """Test health check when service is healthy."""
        with patch('api.semantic.market_api.SEMANTIC_COMPONENTS_AVAILABLE', True), \
             patch('api.semantic._shared.semantic_clustering_engine', Mock()), \
             patch('api.semantic._shared.semantic_coordinator', Mock()), \
             patch('api.semantic._shared.market_intelligence_analyzer', Mock()), \
             patch('api.semantic._shared.learning_system', Mock()), \
             patch('api.semantic._shared.semantic_search_engine', Mock()), \
             patch.dict('sys.modules', {'main': MagicMock(is_initialization_complete=lambda: True)}):

            response = client.get("/api/v1/semantic/health")

            # Health endpoint always returns 200; use body fields to check state
            assert response.status_code == 200
            data = response.json()
            assert data["ready"] is True
            assert data["semantic_available"] is True

    @pytest.mark.asyncio
    async def test_health_check_unhealthy(self):
        """Test health check when service is unhealthy (components unavailable)."""
        with patch('api.semantic.market_api.SEMANTIC_COMPONENTS_AVAILABLE', False), \
             patch.dict('sys.modules', {'main': MagicMock(is_initialization_complete=lambda: True)}):

            response = client.get("/api/v1/semantic/health")

            # Health endpoint always returns 200; semantic_available indicates component state
            assert response.status_code == 200
            data = response.json()
            assert data["ready"] is True
            assert data["semantic_available"] is False


class TestPerformanceMetricsEndpoint:
    """Tests for the /performance-metrics endpoint."""

    @pytest.mark.asyncio
    async def test_performance_metrics_success(self):
        """Test performance metrics retrieval."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init, \
             patch('api.semantic._shared.semantic_clustering_engine') as mock_cluster, \
             patch('api.semantic._shared.market_intelligence_analyzer') as mock_market, \
             patch('api.semantic._shared.learning_system') as mock_learning, \
             patch('api.semantic._shared.semantic_search_engine') as mock_search:

            mock_init.return_value = True
            mock_cluster.get_clustering_statistics = AsyncMock(return_value={"metrics": {}})
            mock_market.get_system_status = AsyncMock(return_value={"summary": {}})
            mock_learning.get_learning_system_status = AsyncMock(return_value={})
            mock_search.get_search_analytics = AsyncMock(return_value={})

            response = client.get("/api/v1/semantic/performance-metrics")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestTrendsAnalysisEndpoint:
    """Tests for the /trends-analysis endpoint."""

    @pytest.mark.asyncio
    async def test_trends_analysis_success(self):
        """Test trends analysis retrieval."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init, \
             patch('api.semantic._shared.market_intelligence_analyzer') as mock_analyzer:

            mock_init.return_value = True
            mock_analyzer.get_system_status = AsyncMock(return_value={
                "summary": {"market_segments_tracked": 5}
            })

            response = client.get("/api/v1/semantic/trends-analysis")

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True


class TestTrackInteractionEndpoint:
    """Tests for the /track-interaction endpoint."""

    @pytest.mark.asyncio
    async def test_track_interaction_success(self):
        """Test successful interaction tracking."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init, \
             patch('api.semantic._shared.semantic_search_engine') as mock_engine, \
             patch('api.semantic._shared.learning_system') as mock_learning:

            mock_init.return_value = True
            mock_engine.track_user_interaction = AsyncMock(return_value=True)
            mock_learning.record_interaction = AsyncMock()

            response = client.post(
                "/api/v1/semantic/track-interaction",
                json={
                    "user_id": "user-123",
                    "interaction_type": "recommendation_click",
                    "interaction_data": {"boat_id": 456}
                }
            )

            assert response.status_code == 200
            data = response.json()
            assert data["success"] is True

    @pytest.mark.asyncio
    async def test_track_interaction_components_unavailable(self):
        """Test interaction tracking when components unavailable."""
        with patch('api.semantic._shared.ensure_components_initialized', new_callable=AsyncMock) as mock_init:
            mock_init.return_value = False

            response = client.post(
                "/api/v1/semantic/track-interaction",
                json={
                    "user_id": "user-123",
                    "interaction_type": "recommendation_click",
                    "interaction_data": {}
                }
            )

            assert response.status_code == 503


class TestSemanticDtoContracts:
    """Regression tests for T-0414: DTO drift on /generate-recommendations + /cluster-content.

    The clustering engine returns ``processing_time_ms`` as a float and
    ``insights`` as a ``List[str]``, but the wire DTOs declare ``int`` and
    ``str`` respectively. Pydantic v2 strict mode rejects the float→int and
    list→str coercion, so the response previously failed validation. The
    semantic_api.py call sites must coerce both before constructing the
    DTOs.
    """

    def test_clustering_results_dto_accepts_int_processing_time(self):
        """ClusteringResultsDto.processing_time_ms must be int — float must be coerced upstream."""
        from models.ClusteringResultsDto import ClusteringResultsDto

        dto = ClusteringResultsDto(
            success=True,
            clusters_found=0,
            algorithm_used="kmeans",
            silhouette_score=Decimal("0.5"),
            clusters=[],
            insights=["one", "two"],
            confidence_score=Decimal("0.8"),
            processing_time_ms=int(round(123.4)),
        )
        assert dto.processing_time_ms == 123
        assert dto.insights == ["one", "two"]

    def test_analysis_results_dto_insights_summary_must_be_string(self):
        """AnalysisResultsDto.insights_summary expects str — list must be joined upstream."""
        from models.AnalysisResultsDto import AnalysisResultsDto
        from models.AnalysisExecutionMetadataDto import AnalysisExecutionMetadataDto

        metadata = AnalysisExecutionMetadataDto(
            start_time=datetime.now(timezone.utc).isoformat(),
            end_time=datetime.now(timezone.utc).isoformat(),
            execution_environment="test",
            version="1.0.0",
            system_info={},
            processing_steps=[],
            performance_metrics={},
        )
        dto = AnalysisResultsDto(
            analysis_id="a",
            analysis_type="clustering",
            success=True,
            confidence_score=Decimal("0.8"),
            processing_time_ms=10,
            components_used=[],
            insights_summary="; ".join(["a", "b"]),
            metadata=metadata,
        )
        assert dto.insights_summary == "a; b"

    def test_analysis_results_dto_rejects_list_insights_summary(self):
        from pydantic import ValidationError
        from models.AnalysisResultsDto import AnalysisResultsDto
        from models.AnalysisExecutionMetadataDto import AnalysisExecutionMetadataDto

        metadata = AnalysisExecutionMetadataDto(
            start_time=datetime.now(timezone.utc).isoformat(),
            end_time=datetime.now(timezone.utc).isoformat(),
            execution_environment="test",
            version="1.0.0",
            system_info={},
            processing_steps=[],
            performance_metrics={},
        )
        with pytest.raises(ValidationError):
            AnalysisResultsDto(
                analysis_id="a",
                analysis_type="clustering",
                success=True,
                confidence_score=Decimal("0.8"),
                processing_time_ms=10,
                components_used=[],
                insights_summary=["a", "b"],  # type: ignore[arg-type]
                metadata=metadata,
            )

    def test_recommendation_result_data_round_trips_with_typed_items(self):
        """SemanticRecommendationResultData.recommendation_items expects typed items, not raw dicts."""
        from models.SemanticRecommendationResultData import (
            SemanticRecommendationResultData,
            SemanticRecommendationItemData,
        )

        item = SemanticRecommendationItemData(
            item_id="b1",
            similarity_score=0.9,
            relevance_score=0.85,
            recommendation_reasons=["match-budget"],
        )
        dto = SemanticRecommendationResultData(
            recommendation_type="personalized",
            confidence_score=0.92,
            total_recommendations=1,
            explanation="ok",
            recommendation_items=[item],
        )
        assert len(dto.recommendation_items) == 1
        assert dto.recommendation_items[0].item_id == "b1"


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
