"""
Tests for semantic.semantic_integration_service module.

Covers: SemanticIntelligenceConfig, SemanticIntegrationService initialization,
process_semantic_analysis_request, generate_semantic_recommendations,
analyze_market_intelligence, perform_adaptive_learning, ASP.NET callbacks,
health status, shutdown, create_semantic_integration_service factory, and edge cases.
"""

import os
import pytest
from unittest.mock import AsyncMock, MagicMock, patch

from semantic.semantic_integration_service import (
    SemanticIntelligenceConfig,
    SemanticIntegrationService,
    create_semantic_integration_service,
)


# Fixtures

@pytest.fixture
def config():
    """Default config with all features enabled."""
    return SemanticIntelligenceConfig(
        enable_clustering=True,
        enable_recommendations=True,
        enable_market_intelligence=True,
        enable_adaptive_learning=True,
        enable_coordination=True,
        aspnet_callback_url='http://localhost:5000',
        aspnet_api_key='test-key',
    )


@pytest.fixture
def service(config):
    """Create a service with all sub-components pre-mocked."""
    svc = SemanticIntegrationService(config)
    svc.is_initialized = True

    # Mock all sub-components
    svc.clustering_engine = MagicMock()
    svc.clustering_engine.analyze_and_cluster_items = AsyncMock(return_value={'clusters': 2})
    svc.clustering_engine.get_clustering_system_status = AsyncMock(return_value={'status': 'ok'})

    svc.search_recommendation_engine = MagicMock()
    svc.search_recommendation_engine.generate_personalized_recommendations = AsyncMock(
        return_value={'recommendations': []}
    )
    svc.search_recommendation_engine.get_recommendation_system_status = AsyncMock(
        return_value={'status': 'ok'}
    )

    svc.market_intelligence_analyzer = MagicMock()
    svc.market_intelligence_analyzer.analyze_market = AsyncMock(
        return_value={'segments': 3}
    )
    svc.market_intelligence_analyzer.get_market_intelligence_summary = AsyncMock(
        return_value={'status': 'ok'}
    )

    svc.adaptive_learning_system = MagicMock()
    svc.adaptive_learning_system.learn_from_scraping_session = AsyncMock(
        return_value={'learned': True}
    )
    svc.adaptive_learning_system.get_learning_system_status = AsyncMock(
        return_value={'status': 'ok'}
    )

    svc.intelligence_coordinator = MagicMock()
    svc.intelligence_coordinator.get_intelligence_insights = AsyncMock(
        return_value={'insights': []}
    )
    svc.intelligence_coordinator.get_coordinator_status = AsyncMock(
        return_value={'status': 'ok'}
    )

    svc.aspnet_client = MagicMock()
    svc.aspnet_client.report_semantic_analysis_results = AsyncMock(
        return_value={'success': True}
    )
    svc.aspnet_client.close = AsyncMock()

    svc.services_status = {
        'aspnet_client': True,
        'clustering_engine': True,
        'search_recommendation_engine': True,
        'market_intelligence_analyzer': True,
        'adaptive_learning_system': True,
        'intelligence_coordinator': True,
    }

    return svc


# Config Tests

class TestConfig:
    """Tests for SemanticIntelligenceConfig."""

    def test_defaults(self):
        """Verify default config values."""
        cfg = SemanticIntelligenceConfig()
        assert cfg.enable_clustering is True
        assert cfg.aspnet_callback_url == ''
        assert cfg.aspnet_api_key == ''
        assert cfg.vector_service_config is None

    def test_custom_values(self):
        """Verify custom config values are stored."""
        cfg = SemanticIntelligenceConfig(
            enable_clustering=False,
            aspnet_callback_url='http://example.com',
            aspnet_api_key='key123',
        )
        assert cfg.enable_clustering is False
        assert cfg.aspnet_callback_url == 'http://example.com'


# Initialization Tests

class TestInitialization:
    """Tests for service initialization."""

    def test_constructor_initial_state(self, config):
        """Verify constructor sets initial state."""
        svc = SemanticIntegrationService(config)
        assert svc.is_initialized is False
        assert svc.clustering_engine is None
        assert svc.integration_metrics['total_requests'] == 0

    @pytest.mark.asyncio
    async def test_initialize_with_all_components(self, config):
        """Verify initialize creates and starts all components."""
        svc = SemanticIntegrationService(config)

        with patch('semantic.semantic_integration_service.get_callback_publisher') as MockClient, \
             patch('semantic.semantic_integration_service.SemanticClusteringEngine') as MockCluster, \
             patch('semantic.semantic_integration_service.SemanticSearchRecommendationEngine') as MockSearch, \
             patch('semantic.semantic_integration_service.MarketIntelligenceAnalyzer') as MockMarket, \
             patch('semantic.semantic_integration_service.LearningSystem') as MockLearn, \
             patch('semantic.semantic_integration_service.SemanticCoordinator') as MockCoord:

            # All return successful init
            for mock_cls in [MockCluster, MockSearch, MockMarket, MockLearn, MockCoord]:
                instance = MagicMock()
                instance.initialize = AsyncMock(return_value=True)
                instance.collaborative_filtering_engine = None
                mock_cls.return_value = instance

            result = await svc.initialize()
            assert result is True
            assert svc.is_initialized is True

    @pytest.mark.asyncio
    async def test_initialize_no_aspnet_config(self):
        """Verify initialize works without ASP.NET callback config.

        When the CallbackPublisher has been wired up at process startup,
        aspnet_client counts as an active service and initialize returns
        True even if all other components are disabled.
        """
        cfg = SemanticIntelligenceConfig(
            enable_clustering=False,
            enable_recommendations=False,
            enable_market_intelligence=False,
            enable_adaptive_learning=False,
            enable_coordination=False,
        )
        svc = SemanticIntegrationService(cfg)
        with patch(
            'semantic.semantic_integration_service.get_callback_publisher',
            return_value=MagicMock(),
        ):
            result = await svc.initialize()
        assert result is True

    @pytest.mark.asyncio
    async def test_initialize_exception_returns_false(self, config):
        """Verify initialize returns False on exception."""
        svc = SemanticIntegrationService(config)
        with patch('semantic.semantic_integration_service.get_callback_publisher', side_effect=RuntimeError("fail")):
            result = await svc.initialize()
            assert result is False


# Process Semantic Analysis Request Tests

class TestProcessAnalysisRequest:
    """Tests for process_semantic_analysis_request."""

    @pytest.mark.asyncio
    async def test_comprehensive_analysis(self, service):
        """Verify analysis invokes all components."""
        request = {
            'analysis_type': 'comprehensive_clustering_market_recommendations',
            'content_items': [{'name': 'Catalina 30', 'price': 25000}],
            'scraper_run_id': 42,
        }
        result = await service.process_semantic_analysis_request(request)
        assert result['success'] is True
        assert 'clustering' in result['components_processed']
        assert 'market_intelligence' in result['components_processed']
        assert 'recommendations' in result['components_processed']

    @pytest.mark.asyncio
    async def test_increments_total_requests(self, service):
        """Verify total_requests metric incremented."""
        request = {'analysis_type': 'clustering', 'content_items': []}
        await service.process_semantic_analysis_request(request)
        assert service.integration_metrics['total_requests'] == 1

    @pytest.mark.asyncio
    async def test_sends_aspnet_callback(self, service):
        """Verify ASP.NET callback sent when scraper_run_id provided."""
        request = {
            'analysis_type': 'clustering',
            'content_items': [{'name': 'boat'}],
            'scraper_run_id': 10,
        }
        await service.process_semantic_analysis_request(request)
        service.aspnet_client.report_semantic_analysis_results.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_no_callback_without_run_id(self, service):
        """Verify no callback when scraper_run_id is missing."""
        request = {'analysis_type': 'clustering', 'content_items': []}
        await service.process_semantic_analysis_request(request)
        service.aspnet_client.report_semantic_analysis_results.assert_not_awaited()

    @pytest.mark.asyncio
    async def test_clustering_error_captured(self, service):
        """Verify clustering error captured in results."""
        service.clustering_engine.analyze_and_cluster_items = AsyncMock(
            side_effect=RuntimeError("cluster fail")
        )
        request = {
            'analysis_type': 'clustering',
            'content_items': [{'name': 'boat'}],
        }
        result = await service.process_semantic_analysis_request(request)
        assert 'error' in result['results']['clustering']

    @pytest.mark.asyncio
    async def test_exception_returns_error(self, service):
        """Verify top-level exception returns error dict."""
        # Force an exception early by making the request_data non-subscriptable
        # through a property that raises
        result = await service.process_semantic_analysis_request(None)
        assert result['success'] is False
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_intelligence_coordination_included(self, service):
        """Verify intelligence coordination runs regardless of analysis_type."""
        request = {
            'analysis_type': 'basic',
            'content_items': [],
        }
        result = await service.process_semantic_analysis_request(request)
        assert 'intelligence_coordination' in result['components_processed']


# Generate Recommendations Tests

class TestGenerateRecommendations:
    """Tests for generate_semantic_recommendations."""

    @pytest.mark.asyncio
    async def test_generates_recommendations(self, service):
        """Verify recommendations generated with user preferences."""
        request = {
            'user_preferences': {'boat_type': 'sailboat'},
            'context': 'buyer',
            'max_recommendations': 5,
        }
        result = await service.generate_semantic_recommendations(request)
        assert 'recommendations' in result

    @pytest.mark.asyncio
    async def test_no_engine_returns_error(self, service):
        """Verify error when recommendation engine is None."""
        service.search_recommendation_engine = None
        result = await service.generate_semantic_recommendations({})
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_callback_sent_with_run_id(self, service):
        """Verify callback sent when scraper_run_id provided."""
        request = {'scraper_run_id': 5, 'user_preferences': {}}
        await service.generate_semantic_recommendations(request)
        service.aspnet_client.report_semantic_analysis_results.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_exception_returns_error(self, service):
        """Verify exception returns error dict."""
        service.search_recommendation_engine.generate_personalized_recommendations = AsyncMock(
            side_effect=RuntimeError("rec fail")
        )
        result = await service.generate_semantic_recommendations({})
        assert 'error' in result


# Market Intelligence Tests

class TestMarketIntelligence:
    """Tests for analyze_market_intelligence."""

    @pytest.mark.asyncio
    async def test_analyzes_market(self, service):
        """Verify market analysis returns results."""
        request = {'market_data': [{'price': 30000}], 'analysis_scope': 'full'}
        result = await service.analyze_market_intelligence(request)
        assert result['segments'] == 3

    @pytest.mark.asyncio
    async def test_no_engine_returns_error(self, service):
        """Verify error when analyzer is None."""
        service.market_intelligence_analyzer = None
        result = await service.analyze_market_intelligence({})
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_callback_sent_with_run_id(self, service):
        """Verify callback sent when scraper_run_id provided."""
        request = {'scraper_run_id': 7, 'market_data': []}
        await service.analyze_market_intelligence(request)
        service.aspnet_client.report_semantic_analysis_results.assert_awaited_once()


# Adaptive Learning Tests

class TestAdaptiveLearning:
    """Tests for perform_adaptive_learning."""

    @pytest.mark.asyncio
    async def test_learns_from_session(self, service):
        """Verify learning returns results."""
        request = {
            'session_data': {'run_id': 1},
            'outcomes': {'success': True},
            'performance_metrics': {'accuracy': 0.9},
        }
        result = await service.perform_adaptive_learning(request)
        assert result['learned'] is True

    @pytest.mark.asyncio
    async def test_no_engine_returns_error(self, service):
        """Verify error when learning system is None."""
        service.adaptive_learning_system = None
        result = await service.perform_adaptive_learning({})
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_exception_returns_error(self, service):
        """Verify exception returns error dict."""
        service.adaptive_learning_system.learn_from_scraping_session = AsyncMock(
            side_effect=ValueError("bad data")
        )
        result = await service.perform_adaptive_learning({})
        assert 'error' in result


# ASP.NET Callback Tests

class TestAspNetCallback:
    """Tests for _send_aspnet_callback."""

    @pytest.mark.asyncio
    async def test_successful_callback(self, service):
        """Verify successful callback increments counter."""
        await service._send_aspnet_callback(1, {'data': 'test'})
        assert service.integration_metrics['aspnet_callbacks_sent'] == 1

    @pytest.mark.asyncio
    async def test_failed_callback(self, service):
        """Verify failed callback increments failure counter."""
        service.aspnet_client.report_semantic_analysis_results = AsyncMock(
            return_value=None
        )
        await service._send_aspnet_callback(1, {'data': 'test'})
        assert service.integration_metrics['aspnet_callbacks_failed'] == 1

    @pytest.mark.asyncio
    async def test_no_client_noop(self, service):
        """Verify no-op when aspnet_client is None."""
        service.aspnet_client = None
        await service._send_aspnet_callback(1, {'data': 'test'})
        # Should not raise

    @pytest.mark.asyncio
    async def test_exception_increments_failure(self, service):
        """Verify exception increments failure counter."""
        service.aspnet_client.report_semantic_analysis_results = AsyncMock(
            side_effect=RuntimeError("network error")
        )
        await service._send_aspnet_callback(1, {'data': 'test'})
        assert service.integration_metrics['aspnet_callbacks_failed'] == 1


# Health Status Tests

class TestHealthStatus:
    """Tests for get_health_status."""

    @pytest.mark.asyncio
    async def test_healthy_status(self, service):
        """Verify healthy status when initialized."""
        status = await service.get_health_status()
        assert status['initialization_status'] is True
        assert 'individual_service_health' in status

    @pytest.mark.asyncio
    async def test_unhealthy_when_not_initialized(self, service):
        """Verify unhealthy status when not initialized."""
        service.is_initialized = False
        status = await service.get_health_status()
        assert status['initialization_status'] is False

    @pytest.mark.asyncio
    async def test_health_check_updates_timestamp(self, service):
        """Verify last_health_check timestamp updated."""
        await service.get_health_status()
        assert service.integration_metrics['last_health_check'] is not None

    @pytest.mark.asyncio
    async def test_health_individual_services_checked(self, service):
        """Verify individual service health methods called."""
        await service.get_health_status()
        service.clustering_engine.get_clustering_system_status.assert_awaited_once()
        service.intelligence_coordinator.get_coordinator_status.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_health_exception_returns_error(self, service):
        """Verify exception returns error status."""
        service.clustering_engine.get_clustering_system_status = AsyncMock(
            side_effect=RuntimeError("health fail")
        )
        status = await service.get_health_status()
        assert status.get('overall_status') == 'error' or 'error' in str(status)


# Shutdown Tests

class TestShutdown:
    """Tests for shutdown."""

    @pytest.mark.asyncio
    async def test_shutdown_closes_client(self, service):
        """Shutdown no longer owns aspnet_client lifecycle.

        CallbackPublisher's underlying Redis client is owned by the FastAPI
        lifespan handler, not by the semantic integration service. Shutdown
        must still complete cleanly when aspnet_client is present.
        """
        await service.shutdown()
        assert service.is_initialized is False

    @pytest.mark.asyncio
    async def test_shutdown_sets_not_initialized(self, service):
        """Verify is_initialized set to False after shutdown."""
        await service.shutdown()
        assert service.is_initialized is False

    @pytest.mark.asyncio
    async def test_shutdown_no_client_noop(self, service):
        """Verify shutdown works without aspnet_client."""
        service.aspnet_client = None
        await service.shutdown()
        assert service.is_initialized is False


# Factory Function Tests

class TestFactory:
    """Tests for create_semantic_integration_service helper."""

    def test_creates_service_with_explicit_url(self):
        """Verify factory creates service with explicit URL."""
        svc = create_semantic_integration_service(
            aspnet_callback_url='http://explicit.com',
            aspnet_api_key='key',
        )
        assert isinstance(svc, SemanticIntegrationService)
        assert svc.config.aspnet_callback_url == 'http://explicit.com'

    def test_creates_service_from_db_config(self):
        """Verify factory falls back to database config when no URL given."""
        mock_cfg = MagicMock(service_urls=MagicMock(backend_url='http://from-db.com'))
        with patch('config.get_config', return_value=mock_cfg):
            svc = create_semantic_integration_service(aspnet_api_key='key')
            assert svc.config.aspnet_callback_url == 'http://from-db.com'

    def test_api_key_from_env(self):
        """Verify factory reads API key from environment."""
        with patch.dict(os.environ, {'PYTHON_SCRAPER_API_KEY': 'env-key'}):
            svc = create_semantic_integration_service(
                aspnet_callback_url='http://test.com',
            )
            assert svc.config.aspnet_api_key == 'env-key'


# Edge Cases

class TestEdgeCases:
    """Edge case and error handling tests."""

    @pytest.mark.asyncio
    async def test_analysis_with_no_components(self, config):
        """Verify analysis still returns structure with no active components."""
        svc = SemanticIntegrationService(config)
        svc.is_initialized = True
        svc.aspnet_client = None
        request = {'analysis_type': 'basic', 'content_items': []}
        result = await svc.process_semantic_analysis_request(request)
        assert 'results' in result
        assert result['components_processed'] == []

    @pytest.mark.asyncio
    async def test_learning_disabled_in_analysis(self, service):
        """Verify learning skipped when enable_learning is False."""
        request = {
            'analysis_type': 'clustering',
            'content_items': [{'name': 'boat'}],
            'enable_learning': False,
        }
        await service.process_semantic_analysis_request(request)
        service.adaptive_learning_system.learn_from_scraping_session.assert_not_awaited()

    @pytest.mark.asyncio
    async def test_metrics_incremented_on_success(self, service):
        """Verify successful_integrations counter incremented."""
        request = {
            'analysis_type': 'clustering',
            'content_items': [{'name': 'boat'}],
        }
        await service.process_semantic_analysis_request(request)
        assert service.integration_metrics['successful_integrations'] == 1

    def test_config_all_disabled(self):
        """Verify config with all features disabled."""
        cfg = SemanticIntelligenceConfig(
            enable_clustering=False,
            enable_recommendations=False,
            enable_market_intelligence=False,
            enable_adaptive_learning=False,
            enable_coordination=False,
        )
        assert cfg.enable_clustering is False
        assert cfg.enable_coordination is False
