"""
Tests for semantic.semantic_orchestrator module.

Covers: OrchestrationMode, OperationType, OrchestrationRequest, OrchestrationResult,
SemanticIntelligenceOrchestrator initialization, request validation, routing,
handler methods, performance metrics, analysis, and edge cases.
"""

import sys
import pytest
from unittest.mock import AsyncMock, MagicMock, patch

# The orchestrator imports EnrichmentService from services.enrichment_service,
# but the actual class is named BoatEnrichmentService. The failed import leaves
# EnrichmentService undefined, causing a NameError in the class type annotation.
# We must inject a stub before the orchestrator module is first imported.
import services.enrichment_service as _enrich_mod
if not hasattr(_enrich_mod, 'EnrichmentService'):
    _enrich_mod.EnrichmentService = type('EnrichmentService', (), {})

# Also need to make it importable via the name the orchestrator uses
# Remove cached orchestrator module so it re-imports with the fix
if 'semantic.semantic_orchestrator' in sys.modules:
    del sys.modules['semantic.semantic_orchestrator']

from semantic.semantic_orchestrator import (
    OrchestrationMode,
    OperationType,
    OrchestrationRequest,
    OrchestrationResult,
    SemanticIntelligenceOrchestrator,
)


# Fixtures

@pytest.fixture
def orchestrator():
    """Create an orchestrator with mocked sub-components."""
    orch = SemanticIntelligenceOrchestrator.__new__(SemanticIntelligenceOrchestrator)
    orch.vector_service = MagicMock()
    orch.enrichment_service = MagicMock()

    # Mock all sub-components
    orch.clustering_engine = MagicMock()
    orch.intelligence_coordinator = MagicMock()
    orch.market_intelligence = MagicMock()
    orch.learning_system = MagicMock()
    orch.search_engine = MagicMock()

    orch.active_operations = {}
    orch.operation_history = []
    orch.performance_metrics = {
        'total_operations': 0,
        'successful_operations': 0,
        'failed_operations': 0,
        'avg_processing_time_ms': 0.0,
        'operations_by_type': {},
        'components_usage': {},
    }
    orch.max_concurrent_operations = 5
    orch.operation_timeout_seconds = 300
    orch.enable_performance_monitoring = True
    return orch


def _make_request(op_type, data=None, config=None, mode=OrchestrationMode.SEQUENTIAL):
    """Helper to create an OrchestrationRequest."""
    return OrchestrationRequest(
        operation_type=op_type,
        data=data or {'content_items': [{'name': 'Catalina 30'}]},
        config=config or {},
        run_id=1,
        scraper_id=10,
        orchestration_mode=mode,
    )


# Enum and Dataclass Tests

class TestEnumsAndDataclasses:
    """Tests for OrchestrationMode, OperationType, Request, and Result."""

    def test_orchestration_mode_values(self):
        """Verify all four orchestration modes exist."""
        assert len(OrchestrationMode) == 4
        assert OrchestrationMode.SEQUENTIAL.value == 'sequential'
        assert OrchestrationMode.ADAPTIVE.value == 'adaptive'

    def test_operation_type_values(self):
        """Verify all six operation types exist."""
        assert len(OperationType) == 6
        assert OperationType.CLUSTERING.value == 'clustering'
        assert OperationType.COMPREHENSIVE_ANALYSIS.value == 'comprehensive_analysis'

    def test_request_defaults(self):
        """Verify OrchestrationRequest default values."""
        req = OrchestrationRequest(
            operation_type=OperationType.CLUSTERING,
            data={'items': []},
        )
        assert req.run_id == 0
        assert req.orchestration_mode == OrchestrationMode.SEQUENTIAL
        assert req.callback_url is None

    def test_result_creation(self):
        """Verify OrchestrationResult stores all fields."""
        result = OrchestrationResult(
            success=True,
            operation_type=OperationType.MARKET_ANALYSIS,
            results={'score': 0.8},
            processing_time_ms=150.0,
            components_used=['market_intelligence_analyzer'],
        )
        assert result.success is True
        assert result.error_message is None
        assert result.metadata == {}


# Initialization Tests

class TestInitialization:
    """Tests for orchestrator initialization."""

    def test_constructor_defaults(self):
        """Verify constructor sets default state."""
        orch = SemanticIntelligenceOrchestrator()
        assert orch.clustering_engine is None
        assert orch.max_concurrent_operations == 5
        assert orch.performance_metrics['total_operations'] == 0

    @pytest.mark.asyncio
    async def test_initialize_creates_components(self):
        """Verify initialize creates all sub-components."""
        orch = SemanticIntelligenceOrchestrator()
        with patch('semantic.semantic_orchestrator.core.SemanticClusteringEngine') as MockCluster, \
             patch('semantic.semantic_orchestrator.core.SemanticCoordinator') as MockCoord, \
             patch('semantic.semantic_orchestrator.core.MarketIntelligenceAnalyzer') as MockMarket, \
             patch('semantic.semantic_orchestrator.core.LearningSystem') as MockLearn, \
             patch('semantic.semantic_orchestrator.core.SemanticSearchRecommendationEngine') as MockSearch:
            # All return successful initialization
            for mock_cls in [MockCluster, MockCoord, MockMarket, MockLearn, MockSearch]:
                instance = MagicMock()
                instance.initialize = AsyncMock(return_value=True)
                mock_cls.return_value = instance

            result = await orch.initialize()
            assert result is True
            assert orch.clustering_engine is not None

    @pytest.mark.asyncio
    async def test_initialize_exception_returns_false(self):
        """Verify initialize returns False on error."""
        orch = SemanticIntelligenceOrchestrator()
        with patch('semantic.semantic_orchestrator.core.SemanticClusteringEngine', side_effect=RuntimeError("fail")):
            result = await orch.initialize()
            assert result is False


# Request Validation Tests

class TestRequestValidation:
    """Tests for _validate_request."""

    def test_valid_request(self, orchestrator):
        """Verify valid request passes validation."""
        req = _make_request(OperationType.CLUSTERING)
        assert orchestrator._validate_request(req) is True

    def test_empty_data_fails(self, orchestrator):
        """Verify empty data fails validation."""
        req = OrchestrationRequest(operation_type=OperationType.CLUSTERING, data={})
        assert orchestrator._validate_request(req) is False

    def test_none_data_fails(self, orchestrator):
        """Verify None data fails validation."""
        req = OrchestrationRequest(
            operation_type=OperationType.CLUSTERING,
            data=None,
        )
        assert orchestrator._validate_request(req) is False


# Routing Tests

class TestRouting:
    """Tests for _route_to_handler."""

    @pytest.mark.asyncio
    async def test_routes_to_clustering(self, orchestrator):
        """Verify clustering operation routes to clustering handler."""
        orchestrator._handle_clustering_operation = AsyncMock(return_value={'success': True, 'results': {}, 'components_used': []})
        req = _make_request(OperationType.CLUSTERING)
        await orchestrator._route_to_handler(req)
        orchestrator._handle_clustering_operation.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_routes_to_market_analysis(self, orchestrator):
        """Verify market analysis routes correctly."""
        orchestrator._handle_market_analysis_operation = AsyncMock(return_value={'success': True, 'results': {}, 'components_used': []})
        req = _make_request(OperationType.MARKET_ANALYSIS)
        await orchestrator._route_to_handler(req)
        orchestrator._handle_market_analysis_operation.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_unknown_type_raises(self, orchestrator):
        """Verify unknown operation type raises ValueError."""
        req = _make_request(OperationType.CLUSTERING)
        # Simulate an unknown type by providing a type not in handler_map
        req.operation_type = MagicMock()
        req.operation_type.value = 'unknown_op'
        with pytest.raises(ValueError, match="Unknown operation type"):
            await orchestrator._route_to_handler(req)


# Handler Tests - Clustering

class TestClusteringHandler:
    """Tests for _handle_clustering_operation."""

    @pytest.mark.asyncio
    async def test_clustering_success(self, orchestrator):
        """Verify successful clustering returns results."""
        mock_cluster = MagicMock()
        mock_cluster.__dict__ = {'id': 1, 'name': 'cluster_1'}
        mock_result = MagicMock()
        mock_result.success = True
        mock_result.clusters = [mock_cluster]
        mock_result.algorithm_used = 'kmeans'
        mock_result.silhouette_score = 0.8
        mock_result.insights = ['good clusters']
        mock_result.confidence_score = 0.9
        orchestrator.clustering_engine.cluster_content_semantically = AsyncMock(return_value=mock_result)

        req = _make_request(OperationType.CLUSTERING, data={'content_items': [{'name': 'boat'}]})
        result = await orchestrator._handle_clustering_operation(req)
        assert result['success'] is True
        assert result['results']['clusters_found'] == 1

    @pytest.mark.asyncio
    async def test_clustering_no_engine(self, orchestrator):
        """Verify failure when clustering engine is None."""
        orchestrator.clustering_engine = None
        req = _make_request(OperationType.CLUSTERING)
        result = await orchestrator._handle_clustering_operation(req)
        assert result['success'] is False

    @pytest.mark.asyncio
    async def test_clustering_exception(self, orchestrator):
        """Verify error handling when clustering raises."""
        orchestrator.clustering_engine.cluster_content_semantically = AsyncMock(side_effect=RuntimeError("boom"))
        req = _make_request(OperationType.CLUSTERING)
        result = await orchestrator._handle_clustering_operation(req)
        assert result['success'] is False
        assert 'boom' in result['error_message']


# Handler Tests - Market Analysis

class TestMarketAnalysisHandler:
    """Tests for _handle_market_analysis_operation."""

    @pytest.mark.asyncio
    async def test_market_analysis_success(self, orchestrator):
        """Verify successful market analysis returns results."""
        orchestrator.market_intelligence.analyze_market = AsyncMock(
            return_value={'segments': 3}
        )
        req = _make_request(OperationType.MARKET_ANALYSIS, data={'market_data': []}, config={'analysis_scope': 'quick'})
        result = await orchestrator._handle_market_analysis_operation(req)
        assert result['success'] is True
        assert result['results']['segments'] == 3

    @pytest.mark.asyncio
    async def test_market_analysis_no_engine(self, orchestrator):
        """Verify failure when market intelligence is None."""
        orchestrator.market_intelligence = None
        req = _make_request(OperationType.MARKET_ANALYSIS)
        result = await orchestrator._handle_market_analysis_operation(req)
        assert result['success'] is False


# Handler Tests - Adaptive Learning

class TestAdaptiveLearningHandler:
    """Tests for _handle_adaptive_learning_operation."""

    @pytest.mark.asyncio
    async def test_learning_success(self, orchestrator):
        """Verify successful learning returns results."""
        orchestrator.learning_system.learn_from_scraping_session = AsyncMock(
            return_value={'learned': True}
        )
        req = _make_request(
            OperationType.ADAPTIVE_LEARNING,
            data={'session_data': {}, 'outcomes': {}, 'performance_metrics': {}},
        )
        result = await orchestrator._handle_adaptive_learning_operation(req)
        assert result['success'] is True

    @pytest.mark.asyncio
    async def test_learning_no_engine(self, orchestrator):
        """Verify failure when learning system is None."""
        orchestrator.learning_system = None
        req = _make_request(OperationType.ADAPTIVE_LEARNING)
        result = await orchestrator._handle_adaptive_learning_operation(req)
        assert result['success'] is False


# Handler Tests - Recommendations

class TestRecommendationsHandler:
    """Tests for _handle_recommendations_operation."""

    @pytest.mark.asyncio
    async def test_recommendations_no_engine(self, orchestrator):
        """Verify failure when search engine is None."""
        orchestrator.search_engine = None
        req = _make_request(OperationType.RECOMMENDATIONS)
        result = await orchestrator._handle_recommendations_operation(req)
        assert result['success'] is False

    @pytest.mark.asyncio
    async def test_recommendations_exception(self, orchestrator):
        """Verify error handling when recommendation engine raises."""
        orchestrator.search_engine.get_recommendations = AsyncMock(side_effect=ValueError("bad type"))
        req = _make_request(
            OperationType.RECOMMENDATIONS,
            data={'user_preferences': {}},
            config={'recommendation_type': 'personalized', 'context': 'buyer'},
        )
        result = await orchestrator._handle_recommendations_operation(req)
        assert result['success'] is False


# Handler Tests - Analysis

class TestFullAnalysisHandler:
    """Tests for _handle_full_analysis_operation."""

    @pytest.mark.asyncio
    async def test_empty_content_items(self, orchestrator):
        """Verify failure for empty content items."""
        req = _make_request(
            OperationType.COMPREHENSIVE_ANALYSIS,
            data={'content_items': []},
        )
        result = await orchestrator._handle_full_analysis_operation(req)
        assert result['success'] is False

    @pytest.mark.asyncio
    async def test_parallel_mode_dispatches(self, orchestrator):
        """Verify parallel mode calls parallel handler."""
        orchestrator._handle_parallel_full_analysis = AsyncMock(
            return_value={'success': True, 'results': {}, 'components_used': []}
        )
        req = _make_request(
            OperationType.COMPREHENSIVE_ANALYSIS,
            data={'content_items': [{'name': 'boat'}]},
            mode=OrchestrationMode.PARALLEL,
        )
        await orchestrator._handle_full_analysis_operation(req)
        orchestrator._handle_parallel_full_analysis.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_sequential_mode_dispatches(self, orchestrator):
        """Verify sequential mode calls sequential handler."""
        orchestrator._handle_sequential_full_analysis = AsyncMock(
            return_value={'success': True, 'results': {}, 'components_used': []}
        )
        req = _make_request(
            OperationType.COMPREHENSIVE_ANALYSIS,
            data={'content_items': [{'name': 'boat'}]},
            mode=OrchestrationMode.SEQUENTIAL,
        )
        await orchestrator._handle_full_analysis_operation(req)
        orchestrator._handle_sequential_full_analysis.assert_awaited_once()


# Process Request Integration Tests

class TestProcessRequest:
    """Tests for the main process_request method."""

    @pytest.mark.asyncio
    async def test_valid_request_succeeds(self, orchestrator):
        """Verify valid request returns successful result."""
        orchestrator._handle_clustering_operation = AsyncMock(
            return_value={'success': True, 'results': {'clusters': 3}, 'components_used': ['clustering'], 'error_message': None}
        )
        req = _make_request(OperationType.CLUSTERING)
        result = await orchestrator.process_request(req)
        assert result.success is True
        assert result.processing_time_ms >= 0
        assert 'operation_id' in result.metadata

    @pytest.mark.asyncio
    async def test_invalid_request_fails(self, orchestrator):
        """Verify invalid request returns failure."""
        req = OrchestrationRequest(operation_type=OperationType.CLUSTERING, data={})
        result = await orchestrator.process_request(req)
        assert result.success is False
        assert result.error_message == "Invalid orchestration request"

    @pytest.mark.asyncio
    async def test_handler_exception_caught(self, orchestrator):
        """Verify exceptions in handlers are caught gracefully."""
        orchestrator._handle_clustering_operation = AsyncMock(side_effect=RuntimeError("handler broke"))
        req = _make_request(OperationType.CLUSTERING)
        result = await orchestrator.process_request(req)
        assert result.success is False
        assert 'handler broke' in result.error_message

    @pytest.mark.asyncio
    async def test_operation_history_recorded(self, orchestrator):
        """Verify operation recorded in history."""
        orchestrator._handle_clustering_operation = AsyncMock(
            return_value={'success': True, 'results': {}, 'components_used': []}
        )
        req = _make_request(OperationType.CLUSTERING)
        await orchestrator.process_request(req)
        assert len(orchestrator.operation_history) == 1

    @pytest.mark.asyncio
    async def test_active_operation_cleaned_up(self, orchestrator):
        """Verify active operations cleared after processing."""
        orchestrator._handle_clustering_operation = AsyncMock(
            return_value={'success': True, 'results': {}, 'components_used': []}
        )
        req = _make_request(OperationType.CLUSTERING)
        await orchestrator.process_request(req)
        assert len(orchestrator.active_operations) == 0


# Performance Metrics Tests

class TestPerformanceMetrics:
    """Tests for _update_performance_metrics."""

    @pytest.mark.asyncio
    async def test_success_increments_count(self, orchestrator):
        """Verify successful result increments successful_operations."""
        result = OrchestrationResult(
            success=True, operation_type=OperationType.CLUSTERING,
            results={}, processing_time_ms=100.0, components_used=['clustering'],
        )
        await orchestrator._update_performance_metrics(result)
        assert orchestrator.performance_metrics['successful_operations'] == 1
        assert orchestrator.performance_metrics['total_operations'] == 1

    @pytest.mark.asyncio
    async def test_failure_increments_count(self, orchestrator):
        """Verify failed result increments failed_operations."""
        result = OrchestrationResult(
            success=False, operation_type=OperationType.CLUSTERING,
            results={}, processing_time_ms=50.0, components_used=[],
        )
        await orchestrator._update_performance_metrics(result)
        assert orchestrator.performance_metrics['failed_operations'] == 1

    @pytest.mark.asyncio
    async def test_monitoring_disabled_skips(self, orchestrator):
        """Verify metrics not updated when monitoring disabled."""
        orchestrator.enable_performance_monitoring = False
        result = OrchestrationResult(
            success=True, operation_type=OperationType.CLUSTERING,
            results={}, processing_time_ms=100.0, components_used=[],
        )
        await orchestrator._update_performance_metrics(result)
        assert orchestrator.performance_metrics['total_operations'] == 0

    @pytest.mark.asyncio
    async def test_component_usage_tracked(self, orchestrator):
        """Verify component usage counts are updated."""
        result = OrchestrationResult(
            success=True, operation_type=OperationType.CLUSTERING,
            results={}, processing_time_ms=100.0,
            components_used=['semantic_clustering_engine', 'market_intelligence_analyzer'],
        )
        await orchestrator._update_performance_metrics(result)
        assert orchestrator.performance_metrics['components_usage']['semantic_clustering_engine'] == 1
        assert orchestrator.performance_metrics['components_usage']['market_intelligence_analyzer'] == 1


# Analysis Convenience Method

class TestFullAnalysis:
    """Tests for process_full_analysis."""

    @pytest.mark.asyncio
    async def test_creates_pipeline_request(self, orchestrator):
        """Verify convenience method creates PIPELINE mode request."""
        orchestrator.process_request = AsyncMock(return_value=OrchestrationResult(
            success=True, operation_type=OperationType.COMPREHENSIVE_ANALYSIS,
            results={}, processing_time_ms=200.0, components_used=[],
        ))
        data = [{'name': 'Catalina 30'}, {'name': 'Hunter 33'}]
        result = await orchestrator.process_full_analysis(data, run_id=5, scraper_id=10)
        assert result.success is True
        call_args = orchestrator.process_request.call_args[0][0]
        assert call_args.orchestration_mode == OrchestrationMode.PIPELINE
        assert call_args.operation_type == OperationType.COMPREHENSIVE_ANALYSIS


# Status Tests

class TestOrchestratorStatus:
    """Tests for get_orchestrator_status."""

    @pytest.mark.asyncio
    async def test_status_structure(self, orchestrator):
        """Verify status dict has expected top-level keys."""
        status = await orchestrator.get_orchestrator_status()
        assert 'orchestrator_status' in status
        assert 'component_status' in status
        assert 'performance_metrics' in status

    @pytest.mark.asyncio
    async def test_component_status_reflects_presence(self, orchestrator):
        """Verify component status correctly reports availability."""
        status = await orchestrator.get_orchestrator_status()
        cs = status['component_status']
        assert cs['clustering_engine'] is True
        assert cs['intelligence_coordinator'] is True

    @pytest.mark.asyncio
    async def test_component_status_reflects_absence(self):
        """Verify absent components reported as False."""
        orch = SemanticIntelligenceOrchestrator()
        status = await orch.get_orchestrator_status()
        cs = status['component_status']
        assert cs['clustering_engine'] is False
        assert cs['learning_system'] is False


# Edge Cases

class TestEdgeCases:
    """Edge case and error handling tests."""

    @pytest.mark.asyncio
    async def test_process_request_cleans_up_on_exception(self, orchestrator):
        """Verify active operations cleaned up on exception path."""
        async def raise_after_tracking(req):
            raise RuntimeError("test error")
        orchestrator._route_to_handler = raise_after_tracking
        req = _make_request(OperationType.CLUSTERING)
        result = await orchestrator.process_request(req)
        assert result.success is False
        assert len(orchestrator.active_operations) == 0

    @pytest.mark.asyncio
    async def test_avg_processing_time_calculated(self, orchestrator):
        """Verify average processing time updates correctly over multiple ops."""
        for i in range(3):
            result = OrchestrationResult(
                success=True, operation_type=OperationType.CLUSTERING,
                results={}, processing_time_ms=100.0 * (i + 1),
                components_used=[],
            )
            await orchestrator._update_performance_metrics(result)
        # avg of 100, 200, 300 = 200
        assert orchestrator.performance_metrics['avg_processing_time_ms'] == pytest.approx(200.0)

    @pytest.mark.asyncio
    async def test_decision_no_coordinator(self, orchestrator):
        """Verify failure when coordinator is None."""
        orchestrator.intelligence_coordinator = None
        req = _make_request(OperationType.INTELLIGENT_DECISION)
        result = await orchestrator._handle_decision_operation(req)
        assert result['success'] is False
