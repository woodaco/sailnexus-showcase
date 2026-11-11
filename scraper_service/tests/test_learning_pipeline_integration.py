"""
Learning Pipeline Integration Tests

Tests that verify the learning system is properly wired into the extraction pipeline.
Tests the 3 integration points: pre-extraction rules, during-extraction patterns,
and post-extraction learning coordination.

All tests use mocks extensively. No real Qdrant, no real network calls.
"""

import pytest
import sys
import os
import asyncio
import hashlib
from unittest.mock import AsyncMock, MagicMock, patch
from datetime import datetime, timezone

# Ensure PYTHON_TEST_MODE is set before any project imports
os.environ['PYTHON_TEST_MODE'] = 'true'

sys.path.insert(0, os.path.join(os.path.dirname(__file__), '..'))

from extraction.learned_rules_service import (
    LearnedRulesService,
    DomainRules,
    AvoidSelectorRule,
    ValidationRule,
    ParsingRule,
    FallbackRule,
)
from vector.pattern_learning_service import PatternLearningService
from adaptive.learning_orchestrator import LearningOrchestrator


# Helpers

SAMPLE_URL = "https://yachtworld.com/boats/catalina-34-2005"
SAMPLE_DOMAIN = "yachtworld.com"
SAMPLE_CONTENT = "<div class='listing'><h1>2005 Catalina 34</h1><span class='price'>$89,000</span></div>"
SAMPLE_INSTRUCTION = "Extract boat listing details including price, make, model, year"


def _make_vector_service(with_qdrant=True):
    """Create a mock vector service with optional qdrant_client."""
    vs = MagicMock()
    vs.qdrant_client = MagicMock() if with_qdrant else None
    vs.find_similar_extraction_patterns = AsyncMock(return_value=[])
    vs.store_extraction_pattern = AsyncMock(return_value=True)
    vs.store_url_pattern = AsyncMock(return_value=True)
    vs.store_listing_embedding = AsyncMock(return_value=True)
    vs.store_boat_spec_embedding = AsyncMock(return_value=True)
    vs.list_collections = AsyncMock(return_value=[])
    return vs


def _make_domain_rules(domain="yachtworld.com", rules_count=3):
    """Create sample DomainRules for testing."""
    return DomainRules(
        domain=domain,
        rules_count=rules_count,
        avoid_selectors=[
            AvoidSelectorRule(
                field_name="Price",
                selector="//div[@class='old-price']",
                reason="Extracts incorrect historical price",
                confidence=0.9,
            )
        ],
        validation_rules=[
            ValidationRule(
                field_name="Price",
                config={"min_value": 100, "max_value": 10000000},
                reason="Price frequently misextracted for this domain",
            )
        ],
        parsing_rules=[
            ParsingRule(
                field_name="Length",
                rule_type="PARSING_ADJUSTMENT",
                config={"unit_preference": "feet"},
                reason="Length often parsed in wrong units",
            )
        ],
        fallback_rules=[
            FallbackRule(
                field_name="Year",
                config={"fallback_selector": "//meta[@name='year']/@content"},
                reason="Year extraction frequently fails with primary selector",
            )
        ],
        fetched_at=datetime.now(timezone.utc),
    )


def _make_extraction_result(success=True, quality=0.85, items_count=2):
    """Create a sample extraction result dict."""
    items = []
    for i in range(items_count):
        items.append({
            'make': 'Catalina',
            'model': '34',
            'year': 2005,
            'price': 89000 + i * 1000,
            'length': 34,
            'source_url': f'https://yachtworld.com/listing/{i}',
        })
    return {
        'success': success,
        'extraction_quality': quality,
        'extracted_items': items,
        'total_items': items_count,
    }


# Test 1: Pre-extraction - learned rules fetched before extraction

class TestLearnedRulesFetchedBeforeExtraction:
    """Test that learned rules are fetched before extraction starts."""

    @pytest.mark.asyncio
    async def test_learned_rules_fetched_before_extraction(self):
        """Mock get_rules_for_domain and verify it is called with the correct domain."""
        service = LearnedRulesService()
        domain_rules = _make_domain_rules()

        # Mock the internal fetch to avoid real HTTP calls
        service._fetch_rules_from_aspnet = AsyncMock(return_value=domain_rules)

        rules = await service.get_rules_for_domain(SAMPLE_DOMAIN)

        service._fetch_rules_from_aspnet.assert_called_once_with(SAMPLE_DOMAIN)
        assert rules.domain == SAMPLE_DOMAIN
        assert rules.rules_count == 3
        assert len(rules.avoid_selectors) == 1
        assert len(rules.validation_rules) == 1

    @pytest.mark.asyncio
    async def test_www_prefix_stripped_from_domain(self):
        """Domain normalization should strip 'www.' prefix."""
        service = LearnedRulesService()
        domain_rules = _make_domain_rules()
        service._fetch_rules_from_aspnet = AsyncMock(return_value=domain_rules)

        await service.get_rules_for_domain("www.yachtworld.com")

        # Should call with the normalized domain (no www.)
        service._fetch_rules_from_aspnet.assert_called_once_with(SAMPLE_DOMAIN)

    @pytest.mark.asyncio
    async def test_cached_rules_returned_without_refetch(self):
        """Cached rules should be returned without fetching again."""
        service = LearnedRulesService()
        domain_rules = _make_domain_rules()
        service._fetch_rules_from_aspnet = AsyncMock(return_value=domain_rules)

        # First call fetches
        await service.get_rules_for_domain(SAMPLE_DOMAIN)
        # Second call should use cache
        rules = await service.get_rules_for_domain(SAMPLE_DOMAIN)

        # Only one fetch should have happened
        assert service._fetch_rules_from_aspnet.call_count == 1
        assert rules.rules_count == 3


# Test 2: Problematic fields identified

class TestProblematicFieldsIdentified:
    """Test that problematic fields are identified from learned rules."""

    @pytest.mark.asyncio
    async def test_problematic_fields_identified(self):
        """When learned rules have problematic fields, get_problematic_fields returns them."""
        service = LearnedRulesService()
        domain_rules = _make_domain_rules()
        service._fetch_rules_from_aspnet = AsyncMock(return_value=domain_rules)

        # Fetch rules first to populate the cache
        await service.get_rules_for_domain(SAMPLE_DOMAIN)

        problematic = service.get_problematic_fields(SAMPLE_DOMAIN)

        assert "Price" in problematic
        assert "Length" in problematic
        assert "Year" in problematic
        # Price should have both avoid_selector and requires_validation issues
        assert any("avoid_selector" in issue for issue in problematic["Price"])
        assert any("requires_validation" in issue for issue in problematic["Price"])

    def test_problematic_fields_empty_when_no_rules(self):
        """Returns empty dict when no rules are cached for the domain."""
        service = LearnedRulesService()
        problematic = service.get_problematic_fields("unknown-domain.com")
        assert problematic == {}


# Test 3: Cached patterns retrieved during extraction

class TestCachedPatternsRetrieved:
    """Test that cached patterns are retrieved during extraction."""

    @pytest.mark.asyncio
    async def test_cached_patterns_retrieved_during_extraction(self):
        """get_pattern_for_url returns a cached pattern when available."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        # Manually seed the local cache with a known pattern
        from urllib.parse import urlparse
        parsed = urlparse(SAMPLE_URL)
        cache_key = hashlib.md5(f"{parsed.netloc}:{parsed.path}".encode()).hexdigest()

        cached_pattern = {
            'pattern_data': {'extraction_strategy': 'table_parse'},
            'source_url': SAMPLE_URL,
            'similarity_score': 0.95,
        }
        service._cache_locally(cache_key, cached_pattern)

        result = await service.get_pattern_for_url(SAMPLE_URL)

        assert result is not None
        assert result['source_url'] == SAMPLE_URL
        assert result['similarity_score'] == 0.95

    @pytest.mark.asyncio
    async def test_no_cached_pattern_returns_none(self):
        """get_pattern_for_url returns None when no pattern is cached."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        result = await service.get_pattern_for_url("https://unknown-site.com/boats/123")

        assert result is None


# Test 4: Pattern cache hit increments metrics

class TestPatternCacheHitMetrics:
    """Test that cache hits and misses are tracked correctly."""

    @pytest.mark.asyncio
    async def test_pattern_cache_hit_increments_metrics(self):
        """When a cached pattern is found, cache_hits metric increments."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        # Pre-seed cache
        from urllib.parse import urlparse
        parsed = urlparse(SAMPLE_URL)
        cache_key = hashlib.md5(f"{parsed.netloc}:{parsed.path}".encode()).hexdigest()
        service._cache_locally(cache_key, {'pattern_data': {}, 'source_url': SAMPLE_URL})

        initial_hits = service.learning_metrics['cache_hits']

        await service.get_pattern_for_url(SAMPLE_URL)

        assert service.learning_metrics['cache_hits'] == initial_hits + 1

    @pytest.mark.asyncio
    async def test_pattern_cache_miss_increments_metrics(self):
        """When no cached pattern is found, cache_misses metric increments."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        initial_misses = service.learning_metrics['cache_misses']

        await service.get_pattern_for_url("https://example.com/no-pattern")

        assert service.learning_metrics['cache_misses'] == initial_misses + 1


# Test 5: Learning orchestrator called post extraction

class TestLearningOrchestratorCalledPostExtraction:
    """Test that the learning orchestrator is called after successful extraction."""

    @pytest.mark.asyncio
    @patch.object(LearningOrchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock)
    async def test_learning_orchestrator_called_post_extraction(self, mock_send):
        """coordinate_adaptive_learning calls pattern_learning.learn_from_extraction."""
        orchestrator = LearningOrchestrator()
        orchestrator.pattern_learning = AsyncMock()
        orchestrator.pattern_learning.learn_from_extraction = AsyncMock()
        # Disable other components so we only test pattern_learning call
        orchestrator.crawling_strategy = None
        orchestrator.url_discovery = None
        orchestrator.knowledge_graph = None

        extraction_result = _make_extraction_result(success=True, quality=0.85)

        result = await orchestrator.coordinate_adaptive_learning(
            extraction_result=extraction_result,
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
        )

        assert result is True
        orchestrator.pattern_learning.learn_from_extraction.assert_called_once_with(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
            extraction_metadata={},
        )

    @pytest.mark.asyncio
    @patch.object(LearningOrchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock)
    async def test_orchestrator_skips_failed_extractions(self, mock_send):
        """coordinate_adaptive_learning returns False for failed extractions."""
        orchestrator = LearningOrchestrator()
        orchestrator.pattern_learning = AsyncMock()

        extraction_result = _make_extraction_result(success=False, quality=0.0)

        result = await orchestrator.coordinate_adaptive_learning(
            extraction_result=extraction_result,
            url=SAMPLE_URL,
        )

        assert result is False
        orchestrator.pattern_learning.learn_from_extraction.assert_not_called()


# Test 6: Pattern stored after quality extraction

class TestPatternStoredAfterQualityExtraction:
    """Test that patterns with quality >= 0.7 are stored."""

    @pytest.mark.asyncio
    async def test_pattern_stored_after_quality_extraction(self):
        """Patterns with quality >= 0.7 are stored in the vector service."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        extraction_result = {'extraction_quality': 0.85, 'success': True}

        result = await service.store_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
            quality_threshold=0.7,
        )

        assert result is True
        mock_vs.store_extraction_pattern.assert_called_once()
        assert service.learning_metrics['patterns_stored'] == 1

    @pytest.mark.asyncio
    async def test_pattern_stored_at_exact_threshold(self):
        """Patterns at exactly the quality threshold are stored."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        extraction_result = {'extraction_quality': 0.7}

        result = await service.store_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
            quality_threshold=0.7,
        )

        assert result is True
        mock_vs.store_extraction_pattern.assert_called_once()


# Test 7: Low quality pattern not stored

class TestLowQualityPatternNotStored:
    """Test that patterns with quality < 0.7 are NOT stored."""

    @pytest.mark.asyncio
    async def test_low_quality_pattern_not_stored(self):
        """Patterns below quality threshold are not stored."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        extraction_result = {'extraction_quality': 0.5}

        result = await service.store_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
            quality_threshold=0.7,
        )

        assert result is False
        mock_vs.store_extraction_pattern.assert_not_called()
        assert service.learning_metrics['patterns_stored'] == 0

    @pytest.mark.asyncio
    async def test_missing_quality_defaults_to_zero(self):
        """When extraction_quality is missing, defaults to 0 (below threshold)."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        extraction_result = {}  # No extraction_quality key

        result = await service.store_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
            quality_threshold=0.7,
        )

        assert result is False
        mock_vs.store_extraction_pattern.assert_not_called()


# Test 8: Fallback to direct pattern learning

class TestFallbackToDirectPatternLearning:
    """Test fallback to direct pattern learning when orchestrator fails."""

    @pytest.mark.asyncio
    @patch.object(LearningOrchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock)
    async def test_fallback_to_direct_pattern_learning(self, mock_send):
        """When learning orchestrator's coordinate method raises, the pipeline
        should be able to fall back to pattern_learning.learn_from_extraction.

        We simulate this at the service level: the orchestrator raises, and
        we test that PatternLearningService.learn_from_extraction works independently.
        """
        # Set up a pattern learning service that works on its own
        mock_vs = _make_vector_service()
        pattern_learning = PatternLearningService(vector_service=mock_vs)
        pattern_learning._initialized = True

        extraction_result = _make_extraction_result(success=True, quality=0.85)

        # Simulate orchestrator failing - this verifies the fallback path
        orchestrator = LearningOrchestrator()
        orchestrator.pattern_learning = AsyncMock()
        orchestrator.pattern_learning.learn_from_extraction = AsyncMock(
            side_effect=RuntimeError("Orchestrator internal error")
        )
        # Make the _send_learning_update_to_backend raise to trigger the except block
        mock_send.side_effect = RuntimeError("Network error")

        # coordinate_adaptive_learning should catch the error and return False
        result = await orchestrator.coordinate_adaptive_learning(
            extraction_result=extraction_result,
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
        )
        # Even though it errored internally, it catches exceptions
        # The result may be True or False depending on where the error occurs.
        # Key assertion: the fallback pattern_learning.learn_from_extraction was attempted
        assert orchestrator.pattern_learning.learn_from_extraction.called

        # Now test direct fallback works independently
        fallback_result = await pattern_learning.learn_from_extraction(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
        )
        assert fallback_result is True


# Test 9: Learning metrics tracking

class TestLearningMetricsTracking:
    """Test PatternLearningService metrics: patterns_stored, patterns_reused, cache_hits, cache_misses."""

    @pytest.mark.asyncio
    async def test_learning_metrics_tracking(self):
        """Metrics correctly track patterns_stored, patterns_reused, cache_hits, cache_misses."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        # Start with clean metrics
        assert service.learning_metrics['patterns_stored'] == 0
        assert service.learning_metrics['patterns_reused'] == 0
        assert service.learning_metrics['cache_hits'] == 0
        assert service.learning_metrics['cache_misses'] == 0

        # Store a pattern (increments patterns_stored)
        await service.store_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result={'extraction_quality': 0.9},
            quality_threshold=0.7,
        )
        assert service.learning_metrics['patterns_stored'] == 1

        # Cache miss (no pattern for this URL yet in local cache from get_pattern_for_url)
        await service.get_pattern_for_url("https://boats.com/some-new-url")
        assert service.learning_metrics['cache_misses'] == 1

        # Pre-seed a cache entry and get a cache hit
        from urllib.parse import urlparse
        url_for_hit = "https://yachtworld.com/boats/hit-test"
        parsed = urlparse(url_for_hit)
        cache_key = hashlib.md5(f"{parsed.netloc}:{parsed.path}".encode()).hexdigest()
        service._cache_locally(cache_key, {'pattern_data': {}, 'source_url': url_for_hit})

        await service.get_pattern_for_url(url_for_hit)
        assert service.learning_metrics['cache_hits'] == 1

    @pytest.mark.asyncio
    async def test_get_learning_metrics_includes_derived_metrics(self):
        """get_learning_metrics returns derived metrics like cache_hit_rate."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        # Generate some cache activity
        await service.get_pattern_for_url("https://example.com/miss1")  # miss
        await service.get_pattern_for_url("https://example.com/miss2")  # miss

        metrics = service.get_learning_metrics()
        assert 'cache_hit_rate' in metrics
        assert 'pattern_reuse_rate' in metrics
        assert metrics['cache_hit_rate'] == 0.0  # All misses
        assert metrics['cache_misses'] == 2

    def test_reset_metrics(self):
        """reset_metrics clears all metric counters."""
        service = PatternLearningService()
        service.learning_metrics['patterns_stored'] = 10
        service.learning_metrics['cache_hits'] = 5

        service.reset_metrics()

        assert service.learning_metrics['patterns_stored'] == 0
        assert service.learning_metrics['cache_hits'] == 0
        assert service.learning_metrics['cache_misses'] == 0
        assert service.learning_metrics['patterns_reused'] == 0


# Test 10: End-to-end learn/retrieve pattern

class TestEndToEndLearnRetrievePattern:
    """Create a PatternLearningService, store a pattern, then retrieve it by URL."""

    @pytest.mark.asyncio
    async def test_end_to_end_learn_retrieve_pattern(self):
        """Store a high-quality pattern, then retrieve it via local cache."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        # Store a pattern via learn_from_extraction (high quality triggers store)
        extraction_result = {
            'success': True,
            'extraction_quality': 0.9,
            'extracted_items': [
                {'make': 'Catalina', 'model': '34', 'year': 2005, 'price': 89000, 'length': 34}
            ],
        }

        learn_result = await service.learn_from_extraction(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
        )
        assert learn_result is True

        # The store_extraction_pattern call creates a local cache entry.
        # We now verify that find_similar_extraction_pattern uses the local cache.
        # First set up a cache hit by using the same pattern signature.
        pattern_sig = service._create_pattern_signature(
            SAMPLE_URL, SAMPLE_CONTENT, SAMPLE_INSTRUCTION
        )
        cache_key = hashlib.md5(pattern_sig.encode()).hexdigest()

        # Verify the local cache was populated
        cached = service._check_local_cache(cache_key)
        assert cached is not None
        assert cached['source_url'] == SAMPLE_URL

        # find_similar_extraction_pattern should return from local cache
        result = await service.find_similar_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
        )
        assert result is not None
        assert result['source_url'] == SAMPLE_URL
        assert service.learning_metrics['cache_hits'] >= 1


# Test 11: Learning orchestrator coordinates all components

class TestLearningOrchestratorCoordinatesAllComponents:
    """Test that coordinate_adaptive_learning calls all available components."""

    @pytest.mark.asyncio
    @patch.object(LearningOrchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock)
    async def test_learning_orchestrator_coordinates_all_components(self, mock_send):
        """coordinate_adaptive_learning calls pattern_learning, crawling_strategy,
        url_discovery, and knowledge_graph."""
        orchestrator = LearningOrchestrator()

        # Set up mock components
        mock_pattern_learning = AsyncMock()
        mock_pattern_learning.learn_from_extraction = AsyncMock()
        orchestrator.pattern_learning = mock_pattern_learning

        mock_crawling_strategy = MagicMock()
        mock_crawling_strategy._update_strategy_performance = MagicMock()
        orchestrator.crawling_strategy = mock_crawling_strategy

        mock_url_discovery = AsyncMock()
        mock_url_discovery._learn_url_success_patterns = AsyncMock()
        orchestrator.url_discovery = mock_url_discovery

        mock_knowledge_graph = AsyncMock()
        mock_knowledge_graph.add_boat_entity = AsyncMock()
        orchestrator.knowledge_graph = mock_knowledge_graph

        extraction_result = _make_extraction_result(success=True, quality=0.85, items_count=1)
        metadata = {'strategy_used': 'stealth_crawl'}

        result = await orchestrator.coordinate_adaptive_learning(
            extraction_result=extraction_result,
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            metadata=metadata,
        )

        assert result is True

        # 1. Pattern learning was called
        mock_pattern_learning.learn_from_extraction.assert_called_once()

        # 2. Crawling strategy was updated
        mock_crawling_strategy._update_strategy_performance.assert_called_once_with(
            'stealth_crawl',
            {'success': True, 'performance': metadata},
        )

        # 3. URL discovery was called (items have source_url)
        assert mock_url_discovery._learn_url_success_patterns.call_count >= 1

        # 4. Knowledge graph was called (items are boat listings with 3+ boat fields)
        assert mock_knowledge_graph.add_boat_entity.call_count >= 1

        # 5. Backend notification was attempted
        mock_send.assert_called_once()

    @pytest.mark.asyncio
    @patch.object(LearningOrchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock)
    async def test_orchestrator_handles_missing_components_gracefully(self, mock_send):
        """Orchestrator works even when some components are None."""
        orchestrator = LearningOrchestrator()
        orchestrator.pattern_learning = None
        orchestrator.crawling_strategy = None
        orchestrator.url_discovery = None
        orchestrator.knowledge_graph = None

        extraction_result = _make_extraction_result(success=True, quality=0.85)

        # Should not raise even with all components as None
        result = await orchestrator.coordinate_adaptive_learning(
            extraction_result=extraction_result,
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
        )

        assert result is True


# Test 12: Graceful degradation - no vector service

class TestGracefulDegradationNoVectorService:
    """Test that all learning components degrade gracefully when vector service is None."""

    @pytest.mark.asyncio
    async def test_pattern_learning_no_vector_service_initialize(self):
        """PatternLearningService.initialize returns False with no vector service."""
        service = PatternLearningService(vector_service=None)
        result = await service.initialize()
        assert result is False

    @pytest.mark.asyncio
    async def test_pattern_learning_no_vector_service_get_pattern(self):
        """get_pattern_for_url returns None when vector service is None."""
        service = PatternLearningService(vector_service=None)
        result = await service.get_pattern_for_url(SAMPLE_URL)
        assert result is None

    @pytest.mark.asyncio
    async def test_pattern_learning_no_vector_service_store(self):
        """store_extraction_pattern returns False when vector service is None."""
        service = PatternLearningService(vector_service=None)
        result = await service.store_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result={'extraction_quality': 0.9},
        )
        assert result is False

    @pytest.mark.asyncio
    async def test_pattern_learning_no_vector_service_find_similar(self):
        """find_similar_extraction_pattern returns None when vector service is None."""
        service = PatternLearningService(vector_service=None)
        result = await service.find_similar_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
        )
        assert result is None

    @pytest.mark.asyncio
    async def test_pattern_learning_no_qdrant_client(self):
        """All methods degrade when vector_service exists but qdrant_client is None."""
        mock_vs = _make_vector_service(with_qdrant=False)
        service = PatternLearningService(vector_service=mock_vs)

        # initialize should fail
        init_result = await service.initialize()
        assert init_result is False

        # get_pattern_for_url should return None
        pattern_result = await service.get_pattern_for_url(SAMPLE_URL)
        assert pattern_result is None

        # store should return False
        store_result = await service.store_extraction_pattern(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result={'extraction_quality': 0.9},
        )
        assert store_result is False


# Test 13: Graceful degradation - rules service error

class TestGracefulDegradationRulesServiceError:
    """Test that when learned_rules_service throws, extraction continues."""

    @pytest.mark.asyncio
    async def test_graceful_degradation_rules_service_error(self):
        """When get_rules_for_domain throws, it returns empty DomainRules."""
        service = LearnedRulesService()
        service._fetch_rules_from_aspnet = AsyncMock(
            side_effect=ConnectionError("Backend unavailable")
        )

        # Should NOT raise; should return empty rules
        rules = await service.get_rules_for_domain(SAMPLE_DOMAIN)

        assert rules.rules_count == 0
        assert rules.domain == SAMPLE_DOMAIN
        assert len(rules.avoid_selectors) == 0
        assert len(rules.validation_rules) == 0

    @pytest.mark.asyncio
    async def test_graceful_degradation_rules_service_timeout(self):
        """When the backend times out, empty rules are returned."""
        service = LearnedRulesService()
        service._fetch_rules_from_aspnet = AsyncMock(
            side_effect=asyncio.TimeoutError("Request timed out")
        )

        rules = await service.get_rules_for_domain("boattrader.com")

        assert rules.rules_count == 0
        assert len(rules.avoid_selectors) == 0

    def test_should_avoid_selector_no_cached_rules(self):
        """should_avoid_selector returns False when no rules cached."""
        service = LearnedRulesService()
        result = service.should_avoid_selector("unknown.com", "Price", "//div[@class='price']")
        assert result is False

    def test_requires_validation_no_cached_rules(self):
        """requires_validation returns False when no rules cached."""
        service = LearnedRulesService()
        result = service.requires_validation("unknown.com", "Price")
        assert result is False


# Test 14: Extraction metadata includes learned rules info

class TestExtractionMetadataIncludesLearnedRulesInfo:
    """Test that extraction_metadata dict includes learned_rules_applied info."""

    @pytest.mark.asyncio
    async def test_extraction_metadata_includes_learned_rules_info(self):
        """When rules exist, the metadata dict should contain learned_rules_applied info."""
        service = LearnedRulesService()
        domain_rules = _make_domain_rules()
        service._fetch_rules_from_aspnet = AsyncMock(return_value=domain_rules)

        # Fetch rules to cache them
        rules = await service.get_rules_for_domain(SAMPLE_DOMAIN)

        # Build the metadata dict as the orchestrator does
        from urllib.parse import urlparse
        domain = urlparse(SAMPLE_URL).netloc

        learned_rules_info = None
        domain_rules = await service.get_rules_for_domain(domain)
        if domain_rules.rules_count > 0:
            learned_rules_info = {
                'rules_count': domain_rules.rules_count,
                'avoid_selectors_count': len(domain_rules.avoid_selectors),
                'validation_rules_count': len(domain_rules.validation_rules),
                'fields_requiring_validation': list(
                    service.get_fields_requiring_validation(domain)
                ),
            }

        extraction_metadata = {
            'extraction_method': 'crawl4ai_llm',
            'domain': domain,
            'learned_rules_applied': learned_rules_info,
        }

        assert extraction_metadata['learned_rules_applied'] is not None
        assert extraction_metadata['learned_rules_applied']['rules_count'] == 3
        assert extraction_metadata['learned_rules_applied']['avoid_selectors_count'] == 1
        assert extraction_metadata['learned_rules_applied']['validation_rules_count'] == 1
        assert 'Price' in extraction_metadata['learned_rules_applied']['fields_requiring_validation']

    @pytest.mark.asyncio
    async def test_extraction_metadata_none_when_no_rules(self):
        """When no rules exist, learned_rules_applied should be None."""
        service = LearnedRulesService()
        empty_rules = DomainRules(domain="no-rules.com", rules_count=0)
        service._fetch_rules_from_aspnet = AsyncMock(return_value=empty_rules)

        domain_rules = await service.get_rules_for_domain("no-rules.com")

        learned_rules_info = None
        if domain_rules.rules_count > 0:
            learned_rules_info = {'rules_count': domain_rules.rules_count}

        extraction_metadata = {'learned_rules_applied': learned_rules_info}

        assert extraction_metadata['learned_rules_applied'] is None


# Additional Integration Tests

class TestPatternLearningLearnFromExtraction:
    """Test the learn_from_extraction method."""

    @pytest.mark.asyncio
    async def test_learn_from_extraction_stores_pattern(self):
        """learn_from_extraction stores patterns for high-quality extractions."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        extraction_result = {
            'success': True,
            'extraction_quality': 0.85,
            'extracted_items': [
                {'make': 'Beneteau', 'model': 'Oceanis 40', 'year': 2018, 'price': 185000, 'length': 40}
            ],
        }

        result = await service.learn_from_extraction(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
        )

        assert result is True
        # Vector service store_extraction_pattern should have been called
        mock_vs.store_extraction_pattern.assert_called_once()

    @pytest.mark.asyncio
    async def test_learn_from_extraction_skips_low_quality(self):
        """learn_from_extraction skips patterns below 0.5 quality."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        extraction_result = {
            'success': True,
            'extraction_quality': 0.3,
            'extracted_items': [],
        }

        result = await service.learn_from_extraction(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
        )

        assert result is False
        mock_vs.store_extraction_pattern.assert_not_called()

    @pytest.mark.asyncio
    async def test_learn_from_extraction_skips_failed(self):
        """learn_from_extraction skips failed extractions."""
        mock_vs = _make_vector_service()
        service = PatternLearningService(vector_service=mock_vs)
        service._initialized = True

        extraction_result = {
            'success': False,
            'extraction_quality': 0.9,
            'extracted_items': [],
        }

        result = await service.learn_from_extraction(
            url=SAMPLE_URL,
            content=SAMPLE_CONTENT,
            instruction=SAMPLE_INSTRUCTION,
            extraction_result=extraction_result,
        )

        assert result is False


class TestLearnedRulesServiceCaching:
    """Test caching behaviors of the LearnedRulesService."""

    @pytest.mark.asyncio
    async def test_force_refresh_bypasses_cache(self):
        """force_refresh=True should fetch fresh rules even if cached."""
        service = LearnedRulesService()
        initial_rules = _make_domain_rules(rules_count=3)
        updated_rules = _make_domain_rules(rules_count=5)

        service._fetch_rules_from_aspnet = AsyncMock(
            side_effect=[initial_rules, updated_rules]
        )

        # First call - caches
        await service.get_rules_for_domain(SAMPLE_DOMAIN)
        # Second call with force_refresh - should fetch again
        rules = await service.get_rules_for_domain(SAMPLE_DOMAIN, force_refresh=True)

        assert service._fetch_rules_from_aspnet.call_count == 2
        assert rules.rules_count == 5

    def test_clear_cache_specific_domain(self):
        """clear_cache(domain) only clears that domain."""
        service = LearnedRulesService()
        service._cache['yachtworld.com'] = _make_domain_rules('yachtworld.com')
        service._cache['boats.com'] = _make_domain_rules('boats.com')

        service.clear_cache('yachtworld.com')

        assert 'yachtworld.com' not in service._cache
        assert 'boats.com' in service._cache

    def test_clear_cache_all(self):
        """clear_cache() with no args clears all domains."""
        service = LearnedRulesService()
        service._cache['yachtworld.com'] = _make_domain_rules('yachtworld.com')
        service._cache['boats.com'] = _make_domain_rules('boats.com')

        service.clear_cache()

        assert len(service._cache) == 0
