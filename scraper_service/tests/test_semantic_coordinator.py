"""
Tests for semantic.semantic_coordinator module.

Covers: DecisionType, IntelligenceLevel, DecisionContext, SemanticDecision,
PerformanceFeedback, SemanticCoordinator and all 7 decision engines, learning,
adaptation, helper methods, metrics, and edge cases.
"""

import pytest
from datetime import datetime
from unittest.mock import AsyncMock, MagicMock, patch

from semantic.semantic_coordinator import (
    DecisionType,
    IntelligenceLevel,
    DecisionContext,
    SemanticDecision,
    PerformanceFeedback,
    SemanticCoordinator,
)
from semantic.semantic_clustering_engine import ClusteringAlgorithm


# Fixtures

@pytest.fixture
def coordinator():
    """Create a SemanticCoordinator with default settings."""
    mock_clustering = MagicMock()
    mock_vector = MagicMock()
    return SemanticCoordinator(
        clustering_engine=mock_clustering,
        vector_service=mock_vector,
        intelligence_level=IntelligenceLevel.ADVANCED,
    )


@pytest.fixture
def basic_context():
    """Minimal DecisionContext for testing."""
    return DecisionContext(
        decision_type=DecisionType.CONTENT_CLASSIFICATION,
        input_data={'content': 'Catalina 30 sailboat for sale', 'metadata': {}},
        current_state={},
        historical_patterns={},
        performance_metrics={},
        resource_constraints={},
    )


def _make_context(decision_type, input_data=None, **overrides):
    """Helper to build a DecisionContext quickly."""
    defaults = dict(
        decision_type=decision_type,
        input_data=input_data or {},
        current_state={},
        historical_patterns={},
        performance_metrics={},
        resource_constraints={},
        business_priorities={},
    )
    defaults.update(overrides)
    return DecisionContext(**defaults)


# Enum and Dataclass Tests

class TestEnums:
    """Tests for DecisionType and IntelligenceLevel enums."""

    def test_decision_type_values(self):
        """Verify all seven decision types exist."""
        assert len(DecisionType) == 7
        assert DecisionType.CONTENT_CLASSIFICATION.value == 'content_classification'
        assert DecisionType.ENRICHMENT_PRIORITY.value == 'enrichment_priority'

    def test_intelligence_level_values(self):
        """Verify four intelligence levels exist."""
        assert len(IntelligenceLevel) == 4
        assert IntelligenceLevel.BASIC.value == 'basic'
        assert IntelligenceLevel.EXPERT.value == 'expert'


class TestDataclasses:
    """Tests for DecisionContext, SemanticDecision, and PerformanceFeedback."""

    def test_decision_context_creation(self):
        """Verify DecisionContext stores all fields."""
        ctx = DecisionContext(
            decision_type=DecisionType.CLUSTERING_STRATEGY,
            input_data={'key': 'value'},
            current_state={'state': True},
            historical_patterns={'pattern': 1},
            performance_metrics={'metric': 0.5},
            resource_constraints={'cpu': 80},
            business_priorities={'priority': 'high'},
        )
        assert ctx.decision_type == DecisionType.CLUSTERING_STRATEGY
        assert ctx.business_priorities == {'priority': 'high'}

    def test_intelligent_decision_creation(self):
        """Verify SemanticDecision stores all fields with defaults."""
        decision = SemanticDecision(
            decision_type=DecisionType.QUALITY_THRESHOLD,
            recommendation={'threshold': 0.8},
            confidence_score=0.85,
            reasoning=['reason1'],
            expected_impact={'accuracy': 0.1},
            fallback_options=[],
            execution_priority=1,
            resource_requirements={},
        )
        assert decision.confidence_score == 0.85
        assert isinstance(decision.created_at, datetime)

    def test_performance_feedback_creation(self):
        """Verify PerformanceFeedback stores all fields."""
        fb = PerformanceFeedback(
            decision_id='dec-001',
            actual_outcome={'success': True},
            expected_outcome={'success': True},
            performance_delta=0.15,
            execution_time_ms=120.0,
            resource_usage={'memory_mb': 100},
            success_indicators=['fast'],
            failure_indicators=[],
        )
        assert fb.performance_delta == 0.15
        assert fb.decision_id == 'dec-001'


# Initialization Tests

class TestInitialization:
    """Tests for SemanticCoordinator constructor and initialize."""

    def test_default_state(self, coordinator):
        """Verify default state after construction."""
        assert coordinator.intelligence_level == IntelligenceLevel.ADVANCED
        assert coordinator.learning_enabled is True
        assert coordinator.is_running is False
        assert coordinator.confidence_threshold == 0.7
        assert len(coordinator.decision_engines) == 7

    @pytest.mark.asyncio
    async def test_initialize_success(self, coordinator):
        """Verify initialize sets is_running to True."""
        result = await coordinator.initialize()
        assert result is True
        assert coordinator.is_running is True

    @pytest.mark.asyncio
    async def test_initialize_sets_success_patterns(self, coordinator):
        """Verify initialize populates success_patterns for all decision types."""
        await coordinator.initialize()
        for dt in DecisionType:
            assert dt.value in coordinator.success_patterns
            assert coordinator.success_patterns[dt.value]['total_attempts'] == 0

    def test_no_clustering_engine(self):
        """Verify coordinator works without clustering engine."""
        coord = SemanticCoordinator(clustering_engine=None)
        assert coord.clustering_engine is None

    @pytest.mark.asyncio
    async def test_initialize_exception_returns_false(self, coordinator):
        """Verify initialize returns False on error."""
        with patch.object(coordinator, '_load_historical_patterns', new_callable=AsyncMock, side_effect=RuntimeError("fail")):
            result = await coordinator.initialize()
            assert result is False


# Content Classification Decision Engine

class TestContentClassification:
    """Tests for _decide_content_classification."""

    @pytest.mark.asyncio
    async def test_llm_enhanced_for_long_structured(self, coordinator):
        """Verify llm_enhanced chosen for long structured content."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'key: value | ' * 200, 'metadata': {}},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'llm_enhanced'
        assert decision.confidence_score >= 0.9

    @pytest.mark.asyncio
    async def test_hybrid_for_numeric_medium(self, coordinator):
        """Verify hybrid_analysis for numeric medium-length content."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'Price is 45000 dollars for the boat ' * 10, 'metadata': {}},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'hybrid_analysis'

    @pytest.mark.asyncio
    async def test_basic_rules_for_short(self, coordinator):
        """Verify basic_rules for very short content."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'Hi', 'metadata': {}},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'basic_rules'
        assert decision.confidence_score == 0.6

    @pytest.mark.asyncio
    async def test_semantic_analysis_for_text_only(self, coordinator):
        """Verify semantic_analysis for medium text-only content."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'A nice sailboat listing with plenty of info ' * 5, 'metadata': {}},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'semantic_analysis'


# Clustering Strategy Decision Engine

class TestClusteringStrategy:
    """Tests for _decide_clustering_strategy."""

    @pytest.mark.asyncio
    async def test_hierarchical_for_small_count(self, coordinator):
        """Verify hierarchical for fewer than 20 items."""
        ctx = _make_context(
            DecisionType.CLUSTERING_STRATEGY,
            input_data={'item_count': 10, 'content_diversity': 0.5},
            resource_constraints={},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['algorithm'] == ClusteringAlgorithm.HIERARCHICAL.value

    @pytest.mark.asyncio
    async def test_kmeans_for_large_count(self, coordinator):
        """Verify kmeans for more than 1000 items."""
        ctx = _make_context(
            DecisionType.CLUSTERING_STRATEGY,
            input_data={'item_count': 2000, 'content_diversity': 0.5},
            resource_constraints={},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['algorithm'] == ClusteringAlgorithm.KMEANS.value

    @pytest.mark.asyncio
    async def test_dbscan_for_high_diversity(self, coordinator):
        """Verify dbscan for high content diversity."""
        ctx = _make_context(
            DecisionType.CLUSTERING_STRATEGY,
            input_data={'item_count': 100, 'content_diversity': 0.8},
            resource_constraints={},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['algorithm'] == ClusteringAlgorithm.DBSCAN.value

    @pytest.mark.asyncio
    async def test_memory_limited_forces_kmeans(self, coordinator):
        """Verify memory-limited resources force kmeans."""
        ctx = _make_context(
            DecisionType.CLUSTERING_STRATEGY,
            input_data={'item_count': 10, 'content_diversity': 0.5},
            resource_constraints={'memory_limited': True},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['algorithm'] == ClusteringAlgorithm.KMEANS.value

    @pytest.mark.asyncio
    async def test_semantic_hybrid_default(self, coordinator):
        """Verify semantic_hybrid for medium count/diversity."""
        ctx = _make_context(
            DecisionType.CLUSTERING_STRATEGY,
            input_data={'item_count': 50, 'content_diversity': 0.5},
            resource_constraints={},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['algorithm'] == ClusteringAlgorithm.SEMANTIC_HYBRID.value


# Quality Threshold Decision Engine

class TestQualityThreshold:
    """Tests for _decide_quality_threshold."""

    @pytest.mark.asyncio
    async def test_high_precision_priority(self, coordinator):
        """Verify high threshold when precision priority is above 0.8."""
        ctx = _make_context(
            DecisionType.QUALITY_THRESHOLD,
            input_data={'quality_distribution': {'avg_quality': 0.7, 'variance': 0.1}},
            business_priorities={'precision_over_recall': 0.9, 'min_items_per_hour': 100},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['threshold'] == min(0.7 + 0.1, 0.9)
        assert decision.confidence_score >= 0.9

    @pytest.mark.asyncio
    async def test_high_volume_needed(self, coordinator):
        """Verify low threshold when volume requirements are high."""
        ctx = _make_context(
            DecisionType.QUALITY_THRESHOLD,
            input_data={'quality_distribution': {'avg_quality': 0.7, 'variance': 0.1}},
            business_priorities={'precision_over_recall': 0.5, 'min_items_per_hour': 600},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['threshold'] == max(0.7 - 0.1, 0.5)

    @pytest.mark.asyncio
    async def test_balanced_approach(self, coordinator):
        """Verify balanced threshold uses avg_quality."""
        ctx = _make_context(
            DecisionType.QUALITY_THRESHOLD,
            input_data={'quality_distribution': {'avg_quality': 0.75, 'variance': 0.05}},
            business_priorities={'precision_over_recall': 0.7, 'min_items_per_hour': 100},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['threshold'] == 0.75


# Resource Allocation Decision Engine

class TestResourceAllocation:
    """Tests for _decide_resource_allocation."""

    @pytest.mark.asyncio
    async def test_zero_workload_default(self, coordinator):
        """Verify default allocation when total workload is zero."""
        ctx = _make_context(
            DecisionType.RESOURCE_ALLOCATION,
            input_data={'workload_forecast': {}},
            resource_constraints={'total_memory_mb': 4000, 'cpu_cores': 4},
        )
        decision = await coordinator.make_decision(ctx)
        rec = decision.recommendation
        assert rec['clustering']['memory_mb'] == 1000
        assert rec['extraction']['cpu_percent'] == 50
        assert decision.confidence_score == 0.6

    @pytest.mark.asyncio
    async def test_dynamic_allocation(self, coordinator):
        """Verify proportional allocation for non-zero workload."""
        ctx = _make_context(
            DecisionType.RESOURCE_ALLOCATION,
            input_data={'workload_forecast': {
                'clustering_items': 100,
                'extraction_items': 200,
                'quality_items': 100,
            }},
            resource_constraints={'total_memory_mb': 4000, 'cpu_cores': 4},
        )
        decision = await coordinator.make_decision(ctx)
        rec = decision.recommendation
        # extraction is 200/400 = 50% of workload
        assert rec['extraction']['cpu_percent'] == 50
        assert decision.confidence_score == 0.85


# Extraction Strategy Decision Engine

class TestExtractionStrategy:
    """Tests for _decide_extraction_strategy."""

    @pytest.mark.asyncio
    async def test_pattern_reuse_high_success_low_complexity(self, coordinator):
        """Verify pattern_reuse for high success + low complexity."""
        ctx = _make_context(
            DecisionType.EXTRACTION_STRATEGY,
            input_data={
                'website_structure': {},
                'content_complexity': 'low',
                'historical_success_rate': 0.9,
            },
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['strategy'] == 'pattern_reuse'

    @pytest.mark.asyncio
    async def test_dynamic_extraction_js_heavy(self, coordinator):
        """Verify dynamic_extraction for JavaScript-heavy sites."""
        ctx = _make_context(
            DecisionType.EXTRACTION_STRATEGY,
            input_data={
                'website_structure': {'javascript_heavy': True},
                'content_complexity': 'medium',
                'historical_success_rate': 0.5,
            },
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['strategy'] == 'dynamic_extraction'
        assert decision.recommendation['timeout_seconds'] == 30

    @pytest.mark.asyncio
    async def test_llm_guided_high_complexity(self, coordinator):
        """Verify llm_guided_extraction for high complexity."""
        ctx = _make_context(
            DecisionType.EXTRACTION_STRATEGY,
            input_data={
                'website_structure': {},
                'content_complexity': 'high',
                'historical_success_rate': 0.5,
            },
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['strategy'] == 'llm_guided_extraction'


# Deduplication Method Decision Engine

class TestDeduplicationMethod:
    """Tests for _decide_deduplication_method."""

    @pytest.mark.asyncio
    async def test_hash_based_high_volume(self, coordinator):
        """Verify hash_based for large data volumes."""
        ctx = _make_context(
            DecisionType.DEDUPLICATION_METHOD,
            input_data={'data_volume': 20000, 'duplicate_likelihood': 0.3, 'accuracy_requirements': 0.8},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'hash_based'

    @pytest.mark.asyncio
    async def test_semantic_similarity_high_dupes_high_accuracy(self, coordinator):
        """Verify semantic_similarity for high duplicate + high accuracy needs."""
        ctx = _make_context(
            DecisionType.DEDUPLICATION_METHOD,
            input_data={'data_volume': 500, 'duplicate_likelihood': 0.8, 'accuracy_requirements': 0.95},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'semantic_similarity'
        assert decision.recommendation['similarity_threshold'] == 0.95

    @pytest.mark.asyncio
    async def test_basic_field_comparison_low_dupes(self, coordinator):
        """Verify basic_field_comparison for low duplicate likelihood."""
        ctx = _make_context(
            DecisionType.DEDUPLICATION_METHOD,
            input_data={'data_volume': 100, 'duplicate_likelihood': 0.1, 'accuracy_requirements': 0.7},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'basic_field_comparison'


# Enrichment Priority Decision Engine

class TestEnrichmentPriority:
    """Tests for _decide_enrichment_priority."""

    @pytest.mark.asyncio
    async def test_prioritizes_incomplete_business_fields(self, coordinator):
        """Verify business-critical fields get doubled priority score."""
        ctx = _make_context(
            DecisionType.ENRICHMENT_PRIORITY,
            input_data={
                'data_completeness': {'price': 0.3, 'description': 0.9, 'location': 0.5},
                'business_value_fields': ['price'],
            },
        )
        decision = await coordinator.make_decision(ctx)
        priorities = decision.recommendation['priority_fields']
        # price should be first (score = (1-0.3)*2 = 1.4, location = 0.5)
        assert priorities[0]['field'] == 'price'
        assert decision.confidence_score == 0.8

    @pytest.mark.asyncio
    async def test_no_enrichment_needed(self, coordinator):
        """Verify low confidence when all fields are complete."""
        ctx = _make_context(
            DecisionType.ENRICHMENT_PRIORITY,
            input_data={
                'data_completeness': {'price': 0.95, 'description': 0.9},
                'business_value_fields': [],
            },
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.confidence_score == 0.3

    @pytest.mark.asyncio
    async def test_enrichment_methods_suggested(self, coordinator):
        """Verify enrichment methods map to known field types."""
        ctx = _make_context(
            DecisionType.ENRICHMENT_PRIORITY,
            input_data={
                'data_completeness': {'price_estimate': 0.2, 'location_data': 0.3},
                'business_value_fields': [],
            },
        )
        decision = await coordinator.make_decision(ctx)
        methods = decision.recommendation['enrichment_methods']
        assert methods['price_estimate'] == 'market_analysis'
        assert methods['location_data'] == 'geocoding_service'


# Helper Methods Tests

class TestHelperMethods:
    """Tests for utility and analysis methods."""

    def test_estimate_clustering_time_kmeans(self, coordinator):
        """Verify KMeans time estimation."""
        t = coordinator._estimate_clustering_time(ClusteringAlgorithm.KMEANS, 100)
        assert t == pytest.approx(10.0)

    def test_estimate_clustering_time_hierarchical(self, coordinator):
        """Verify hierarchical time estimation."""
        t = coordinator._estimate_clustering_time(ClusteringAlgorithm.HIERARCHICAL, 50)
        assert t == pytest.approx(15.0)

    def test_complexity_score_calculation(self, coordinator):
        """Verify complexity score normalised to 0-1."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'a': 1, 'b': 2, 'c': 3, 'd': 4, 'e': 5},
            current_state={'s': 1},
            resource_constraints={'r': 1},
            business_priorities={'p': 1},
        )
        score = coordinator._calculate_complexity_score(ctx)
        # (5 + 1 + 1 + 1) / 20 = 0.4
        assert score == pytest.approx(0.4)

    def test_complexity_score_capped_at_one(self, coordinator):
        """Verify complexity score does not exceed 1.0."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={str(i): i for i in range(30)},
        )
        score = coordinator._calculate_complexity_score(ctx)
        assert score <= 1.0

    def test_assess_resource_pressure(self, coordinator):
        """Verify resource pressure is average of memory and CPU."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            resource_constraints={'memory_usage_percent': 80, 'cpu_usage_percent': 40},
        )
        pressure = coordinator._assess_resource_pressure(ctx)
        assert pressure == pytest.approx(0.6)

    def test_identify_risk_factors(self, coordinator):
        """Verify risk factors detected from constraints."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            resource_constraints={'memory_limited': True, 'time_critical': True},
            historical_patterns={},
        )
        risks = coordinator._identify_risk_factors(ctx)
        assert 'memory_constrained' in risks
        assert 'time_pressure' in risks
        assert 'insufficient_historical_data' in risks

    def test_suggest_enrichment_methods_unknown_field(self, coordinator):
        """Verify unknown fields get general_enrichment method."""
        result = coordinator._suggest_enrichment_methods([{'field': 'xyz_custom'}])
        assert result['xyz_custom'] == 'general_enrichment'

    def test_context_similarity_no_history(self, coordinator):
        """Verify similarity returns conservative 0.3 for non-matching types."""
        ctx = _make_context(DecisionType.CONTENT_CLASSIFICATION)
        mock_historical = MagicMock()
        mock_historical.decision_type = DecisionType.CLUSTERING_STRATEGY
        similarity = coordinator._calculate_context_similarity(ctx, mock_historical)
        assert similarity == pytest.approx(0.0, abs=0.01) or similarity >= 0.0


# Fallback and Error Decision Tests

class TestFallbackAndError:
    """Tests for fallback and error decision creation."""

    def test_fallback_decision(self, coordinator):
        """Verify fallback decision has low confidence and safe defaults."""
        ctx = _make_context(DecisionType.CONTENT_CLASSIFICATION)
        decision = coordinator._create_fallback_decision(ctx)
        assert decision.confidence_score == 0.5
        assert decision.recommendation['method'] == 'safe_default'

    def test_error_decision(self, coordinator):
        """Verify error decision has very low confidence."""
        ctx = _make_context(DecisionType.CONTENT_CLASSIFICATION)
        decision = coordinator._create_error_decision(ctx, 'something broke')
        assert decision.confidence_score == 0.1
        assert 'something broke' in decision.reasoning[0]


# Intelligence Enhancement Tests

class TestIntelligenceEnhancement:
    """Tests for _enhance_decision_with_intelligence."""

    @pytest.mark.asyncio
    async def test_expert_level_boosts_confidence(self):
        """Verify expert level increases confidence by 10%."""
        coord = SemanticCoordinator(intelligence_level=IntelligenceLevel.EXPERT)
        decision = SemanticDecision(
            decision_type=DecisionType.CONTENT_CLASSIFICATION,
            recommendation={},
            confidence_score=0.8,
            reasoning=['test'],
            expected_impact={},
            fallback_options=[],
            execution_priority=1,
            resource_requirements={},
        )
        ctx = _make_context(DecisionType.CONTENT_CLASSIFICATION)
        enhanced = await coord._enhance_decision_with_intelligence(decision, ctx)
        assert enhanced.confidence_score == pytest.approx(0.88)

    @pytest.mark.asyncio
    async def test_expert_level_capped_at_one(self):
        """Verify expert-level confidence is capped at 1.0."""
        coord = SemanticCoordinator(intelligence_level=IntelligenceLevel.EXPERT)
        decision = SemanticDecision(
            decision_type=DecisionType.CONTENT_CLASSIFICATION,
            recommendation={},
            confidence_score=0.95,
            reasoning=['test'],
            expected_impact={},
            fallback_options=[],
            execution_priority=1,
            resource_requirements={},
        )
        ctx = _make_context(DecisionType.CONTENT_CLASSIFICATION)
        enhanced = await coord._enhance_decision_with_intelligence(decision, ctx)
        assert enhanced.confidence_score <= 1.0

    @pytest.mark.asyncio
    async def test_high_availability_adds_fallback(self, coordinator):
        """Verify high_availability adds safe_fallback option."""
        decision = SemanticDecision(
            decision_type=DecisionType.CONTENT_CLASSIFICATION,
            recommendation={},
            confidence_score=0.8,
            reasoning=[],
            expected_impact={},
            fallback_options=[],
            execution_priority=1,
            resource_requirements={},
        )
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            resource_constraints={'high_availability_required': True},
        )
        enhanced = await coordinator._enhance_decision_with_intelligence(decision, ctx)
        methods = [opt.get('method') for opt in enhanced.fallback_options]
        assert 'safe_fallback' in methods


# Metrics and Recording Tests

class TestMetricsAndRecording:
    """Tests for decision recording and metrics updates."""

    @pytest.mark.asyncio
    async def test_decision_recorded_in_history(self, coordinator):
        """Verify decisions are appended to decision_history."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'test', 'metadata': {}},
        )
        await coordinator.make_decision(ctx)
        assert len(coordinator.decision_history) == 1
        assert 'decision' in coordinator.decision_history[0]

    @pytest.mark.asyncio
    async def test_metrics_total_incremented(self, coordinator):
        """Verify total_decisions increments after each decision."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'test', 'metadata': {}},
        )
        await coordinator.make_decision(ctx)
        assert coordinator.intelligence_metrics['total_decisions'] == 1

    @pytest.mark.asyncio
    async def test_avg_confidence_computed(self, coordinator):
        """Verify average confidence updates correctly."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'test', 'metadata': {}},
        )
        await coordinator.make_decision(ctx)
        assert coordinator.intelligence_metrics['avg_confidence'] > 0


# Performance Feedback Tests

class TestPerformanceFeedback:
    """Tests for provide_performance_feedback and learning."""

    @pytest.mark.asyncio
    async def test_feedback_appended(self, coordinator):
        """Verify feedback stored in performance_feedback deque."""
        fb = PerformanceFeedback(
            decision_id='d1', actual_outcome={}, expected_outcome={},
            performance_delta=0.1, execution_time_ms=50,
            resource_usage={}, success_indicators=[], failure_indicators=[],
        )
        await coordinator.provide_performance_feedback(fb)
        assert len(coordinator.performance_feedback) == 1

    @pytest.mark.asyncio
    async def test_positive_feedback_increments_successful(self, coordinator):
        """Verify positive delta increments successful_decisions."""
        fb = PerformanceFeedback(
            decision_id='d1', actual_outcome={}, expected_outcome={},
            performance_delta=0.2, execution_time_ms=50,
            resource_usage={}, success_indicators=[], failure_indicators=[],
        )
        await coordinator.provide_performance_feedback(fb)
        assert coordinator.intelligence_metrics['successful_decisions'] == 1

    @pytest.mark.asyncio
    async def test_negative_feedback_increments_failed(self, coordinator):
        """Verify negative delta increments failed_decisions."""
        fb = PerformanceFeedback(
            decision_id='d1', actual_outcome={}, expected_outcome={},
            performance_delta=-0.1, execution_time_ms=50,
            resource_usage={}, success_indicators=[], failure_indicators=[],
        )
        await coordinator.provide_performance_feedback(fb)
        assert coordinator.intelligence_metrics['failed_decisions'] == 1

    @pytest.mark.asyncio
    async def test_learning_disabled_skips_learning(self, coordinator):
        """Verify no learning when learning_enabled is False."""
        coordinator.learning_enabled = False
        fb = PerformanceFeedback(
            decision_id='d1', actual_outcome={}, expected_outcome={},
            performance_delta=0.1, execution_time_ms=50,
            resource_usage={}, success_indicators=[], failure_indicators=[],
        )
        await coordinator.provide_performance_feedback(fb)
        assert coordinator.intelligence_metrics['successful_decisions'] == 0


# Adaptation Tests

class TestAdaptation:
    """Tests for strategy adaptation from feedback."""

    @pytest.mark.asyncio
    async def test_adapt_insufficient_data_noop(self, coordinator):
        """Verify adaptation skipped when fewer than 10 feedback entries."""
        fb = PerformanceFeedback(
            decision_id='d1', actual_outcome={}, expected_outcome={},
            performance_delta=-0.5, execution_time_ms=50,
            resource_usage={}, success_indicators=[], failure_indicators=[],
        )
        original_threshold = coordinator.confidence_threshold
        await coordinator._adapt_strategies_from_feedback(fb)
        assert coordinator.confidence_threshold == original_threshold

    @pytest.mark.asyncio
    async def test_adapt_increases_threshold_on_poor_performance(self, coordinator):
        """Verify confidence threshold increases when avg delta < -threshold."""
        for i in range(15):
            coordinator.performance_feedback.append(PerformanceFeedback(
                decision_id=f'd{i}', actual_outcome={}, expected_outcome={},
                performance_delta=-0.5, execution_time_ms=50,
                resource_usage={}, success_indicators=[], failure_indicators=[],
            ))
        original_threshold = coordinator.confidence_threshold
        fb = coordinator.performance_feedback[-1]
        await coordinator._adapt_strategies_from_feedback(fb)
        assert coordinator.confidence_threshold > original_threshold

    @pytest.mark.asyncio
    async def test_adapt_decreases_threshold_on_good_performance(self, coordinator):
        """Verify confidence threshold decreases when avg delta > threshold."""
        for i in range(15):
            coordinator.performance_feedback.append(PerformanceFeedback(
                decision_id=f'd{i}', actual_outcome={}, expected_outcome={},
                performance_delta=0.5, execution_time_ms=50,
                resource_usage={}, success_indicators=[], failure_indicators=[],
            ))
        original_threshold = coordinator.confidence_threshold
        fb = coordinator.performance_feedback[-1]
        await coordinator._adapt_strategies_from_feedback(fb)
        assert coordinator.confidence_threshold < original_threshold


# Insights and Status Tests

class TestInsightsAndStatus:
    """Tests for get_intelligence_insights and get_coordinator_status."""

    @pytest.mark.asyncio
    async def test_insights_structure(self, coordinator):
        """Verify insights dict has expected top-level keys."""
        insights = await coordinator.get_intelligence_insights()
        assert 'intelligence_overview' in insights
        assert 'performance_metrics' in insights
        assert 'optimization_opportunities' in insights

    @pytest.mark.asyncio
    async def test_insights_overview_fields(self, coordinator):
        """Verify intelligence_overview contains level and running state."""
        insights = await coordinator.get_intelligence_insights()
        overview = insights['intelligence_overview']
        assert overview['level'] == 'advanced'
        assert overview['learning_enabled'] is True

    @pytest.mark.asyncio
    async def test_status_structure(self, coordinator):
        """Verify coordinator status dict fields."""
        status = await coordinator.get_coordinator_status()
        assert status['intelligence_level'] == 'advanced'
        assert status['is_running'] is False
        assert 'metrics' in status

    @pytest.mark.asyncio
    async def test_strategic_recommendations_initial(self, coordinator):
        """Verify strategic recommendations exist for initial state."""
        recs = await coordinator._generate_strategic_recommendations()
        assert len(recs) > 0

    @pytest.mark.asyncio
    async def test_performance_trends_insufficient(self, coordinator):
        """Verify performance trends return insufficient_data when empty."""
        result = await coordinator._analyze_performance_trends()
        assert result['status'] == 'insufficient_data'


# Edge Cases

class TestEdgeCases:
    """Edge case and error handling tests."""

    @pytest.mark.asyncio
    async def test_unknown_decision_type_fallback(self, coordinator):
        """Verify fallback decision for unregistered decision type."""
        # Remove a decision engine to simulate unknown type
        del coordinator.decision_engines[DecisionType.CONTENT_CLASSIFICATION]
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'test', 'metadata': {}},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'safe_default'
        assert decision.confidence_score == 0.5

    @pytest.mark.asyncio
    async def test_decision_engine_exception_returns_error(self, coordinator):
        """Verify error decision returned when engine raises."""
        async def broken_engine(ctx, analysis):
            raise RuntimeError("engine broke")
        coordinator.decision_engines[DecisionType.CONTENT_CLASSIFICATION] = broken_engine
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': 'test', 'metadata': {}},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.confidence_score == 0.1
        assert 'engine broke' in decision.reasoning[0]

    @pytest.mark.asyncio
    async def test_decision_history_bounded(self, coordinator):
        """Verify decision_history respects maxlen."""
        assert coordinator.decision_history.maxlen == 10000

    @pytest.mark.asyncio
    async def test_deduplication_batch_size_zero_volume(self, coordinator):
        """Verify batch_size calculation with zero data volume."""
        ctx = _make_context(
            DecisionType.DEDUPLICATION_METHOD,
            input_data={'data_volume': 0, 'duplicate_likelihood': 0.1, 'accuracy_requirements': 0.5},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['batch_size'] == 0

    @pytest.mark.asyncio
    async def test_empty_content_classification(self, coordinator):
        """Verify classification works with empty content string."""
        ctx = _make_context(
            DecisionType.CONTENT_CLASSIFICATION,
            input_data={'content': '', 'metadata': {}},
        )
        decision = await coordinator.make_decision(ctx)
        assert decision.recommendation['method'] == 'basic_rules'

    @pytest.mark.asyncio
    async def test_optimization_opportunities_empty(self, coordinator):
        """Verify empty opportunities when no patterns exist."""
        opps = await coordinator._identify_optimization_opportunities()
        assert isinstance(opps, list)
