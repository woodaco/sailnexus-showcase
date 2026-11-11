"""
tests for the LearningOrchestrator module.

Tests cover:
1. Dataclass initialization (GlobalDiscoveryMetrics, AdaptiveLearningTask)
2. LearningOrchestrator initialization
3. Initialization flow with mocked dependencies
4. Coordinate adaptive learning
5. Intelligent discovery coordination
6. Task processing (discovery, extraction, enrichment, quality analysis)
7. URL prioritization
8. Boat listing detection
9. Enrichment logic
10. Quality trends and improvements
11. Cancellation support
12. Shutdown behavior
13. Global discovery status
14. Seed URL retrieval
15. Global helper functions
"""

import pytest
from datetime import datetime
from unittest.mock import AsyncMock, Mock, patch, MagicMock

import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.learning_orchestrator import (
    GlobalDiscoveryMetrics,
    AdaptiveLearningTask,
    LearningOrchestrator,
    get_global_orchestrator,
)


# Fixtures

@pytest.fixture
def orchestrator():
    """Create a fresh LearningOrchestrator for each test."""
    return LearningOrchestrator()


@pytest.fixture
def mock_components():
    """Create a full set of mock adaptive components."""
    return {
        'pattern_learning': AsyncMock(),
        'crawling_strategy': Mock(),
        'site_analyzer': AsyncMock(),
        'url_discovery': AsyncMock(),
        'vector_service': Mock(qdrant_client=None),
        'similarity_engine': AsyncMock(),
        'knowledge_graph': AsyncMock(),
        'scraping_orchestrator': AsyncMock(),
    }


@pytest.fixture
def sample_extraction_result():
    """Realistic extraction result for a sailboat listing page."""
    return {
        'success': True,
        'extraction_quality': 0.85,
        'extracted_items': [
            {
                'make': 'Catalina',
                'model': '30',
                'year': 1985,
                'price': 25000,
                'length': 30,
                'source_url': 'https://www.sailboatlistings.com/view/12345',
            },
            {
                'make': 'Hunter',
                'model': '33',
                'year': 1990,
                'price': 32000,
                'length': 33,
                'source_url': 'https://www.sailboatlistings.com/view/12346',
            },
        ],
    }


# Dataclass Tests

class TestGlobalDiscoveryMetrics:
    """Tests for the GlobalDiscoveryMetrics dataclass."""

    def test_default_values(self):
        """Verify all defaults are sensible zeroes/empty."""
        m = GlobalDiscoveryMetrics()
        assert m.total_domains_discovered == 0
        assert m.total_sites_analyzed == 0
        assert m.total_boats_extracted == 0
        assert m.total_duplicates_detected == 0
        assert m.quality_improvements == 0
        assert m.successful_adaptations == 0
        assert m.average_extraction_quality == 0.0
        assert m.domains_learned == set()
        assert m.discovery_rate_per_hour == 0.0
        assert isinstance(m.start_time, datetime)

    def test_domains_learned_is_independent_set(self):
        """Verify each instance gets its own domains_learned set."""
        m1 = GlobalDiscoveryMetrics()
        m2 = GlobalDiscoveryMetrics()
        m1.domains_learned.add('example.com')
        assert 'example.com' not in m2.domains_learned

    def test_metrics_can_be_mutated(self):
        """Verify metrics fields are mutable after creation."""
        m = GlobalDiscoveryMetrics()
        m.total_boats_extracted = 42
        m.average_extraction_quality = 0.91
        assert m.total_boats_extracted == 42
        assert m.average_extraction_quality == 0.91


class TestAdaptiveLearningTask:
    """Tests for the AdaptiveLearningTask dataclass."""

    def test_required_fields(self):
        """Verify task stores required fields correctly."""
        task = AdaptiveLearningTask(
            task_id='test_1',
            task_type='discovery',
            priority=7,
            url='https://yachtworld.com/boats/',
        )
        assert task.task_id == 'test_1'
        assert task.task_type == 'discovery'
        assert task.priority == 7
        assert task.url == 'https://yachtworld.com/boats/'

    def test_default_optional_fields(self):
        """Verify optional fields have correct defaults."""
        task = AdaptiveLearningTask(
            task_id='t', task_type='extraction', priority=1, url='http://x.com'
        )
        assert task.metadata == {}
        assert task.attempts == 0
        assert task.max_attempts == 3
        assert task.last_error is None
        assert task.run_id is None
        assert isinstance(task.created_at, datetime)

    def test_metadata_isolation(self):
        """Verify each task gets its own metadata dict."""
        t1 = AdaptiveLearningTask(task_id='a', task_type='x', priority=1, url='')
        t2 = AdaptiveLearningTask(task_id='b', task_type='x', priority=1, url='')
        t1.metadata['key'] = 'val'
        assert 'key' not in t2.metadata


# LearningOrchestrator Init Tests

class TestOrchestratorInit:
    """Tests for LearningOrchestrator initial state."""

    def test_component_references_start_none(self, orchestrator):
        """Verify all component references start as None."""
        assert orchestrator.pattern_learning is None
        assert orchestrator.crawling_strategy is None
        assert orchestrator.site_analyzer is None
        assert orchestrator.url_discovery is None
        assert orchestrator.knowledge_graph is None
        assert orchestrator.similarity_engine is None
        assert orchestrator.vector_service is None
        assert orchestrator.quality_scorer is None
        assert orchestrator.scraping_orchestrator is None

    def test_global_metrics_initialized(self, orchestrator):
        """Verify global metrics is a fresh GlobalDiscoveryMetrics."""
        assert isinstance(orchestrator.global_metrics, GlobalDiscoveryMetrics)
        assert orchestrator.global_metrics.total_boats_extracted == 0

    def test_queues_initialized_empty(self, orchestrator):
        """Verify discovery and processing queues start empty."""
        assert orchestrator.discovery_queue == []
        assert orchestrator.processing_queue.empty()

    def test_not_running_initially(self, orchestrator):
        """Verify orchestrator is not running before initialization."""
        assert orchestrator._running is False
        assert orchestrator._worker_tasks == []

    def test_performance_metrics_zeroed(self, orchestrator):
        """Verify performance metrics start at zero."""
        pm = orchestrator.performance_metrics
        assert pm['total_learning_cycles'] == 0
        assert pm['successful_adaptations'] == 0
        assert pm['error_rate'] == 0.0


# Initialize Tests

class TestInitialize:
    """Tests for the initialize() method."""

    @pytest.mark.asyncio
    async def test_initialize_stores_all_components(self, orchestrator, mock_components):
        """Verify all injected components are stored."""
        with patch.object(orchestrator, '_load_learning_state', new_callable=AsyncMock):
            with patch.object(orchestrator, '_start_adaptive_workers', new_callable=AsyncMock):
                result = await orchestrator.initialize(**mock_components)

        assert result is True
        assert orchestrator.pattern_learning is mock_components['pattern_learning']
        assert orchestrator.site_analyzer is mock_components['site_analyzer']
        assert orchestrator.url_discovery is mock_components['url_discovery']
        assert orchestrator.scraping_orchestrator is mock_components['scraping_orchestrator']

    @pytest.mark.asyncio
    async def test_initialize_returns_false_on_error(self, orchestrator):
        """Verify initialization returns False when an internal step fails."""
        with patch.object(orchestrator, '_load_learning_state', new_callable=AsyncMock, side_effect=Exception("boom")):
            result = await orchestrator.initialize(
                pattern_learning=Mock(),
                scraping_orchestrator=Mock(),
                site_analyzer=Mock(),
                url_discovery=Mock(),
                vector_service=Mock(qdrant_client=None),
            )
        assert result is False

    @pytest.mark.asyncio
    async def test_initialize_lazy_imports_vector_service(self, orchestrator):
        """Verify vector service is lazy-imported when not provided."""
        mock_vs = Mock(qdrant_client=None)
        with patch.dict('sys.modules', {
            'services.vector_service': MagicMock(get_vector_service=Mock(return_value=mock_vs)),
        }):
            with patch.object(orchestrator, '_load_learning_state', new_callable=AsyncMock):
                with patch.object(orchestrator, '_start_adaptive_workers', new_callable=AsyncMock):
                    result = await orchestrator.initialize(
                        scraping_orchestrator=Mock(),
                        site_analyzer=Mock(),
                        url_discovery=Mock(),
                    )
        assert result is True
        assert orchestrator.vector_service is mock_vs


# Coordinate Adaptive Learning Tests

class TestCoordinateAdaptiveLearning:
    """Tests for the coordinate_adaptive_learning method."""

    @pytest.mark.asyncio
    async def test_returns_false_for_failed_extraction(self, orchestrator):
        """Verify failed extractions are skipped."""
        result = await orchestrator.coordinate_adaptive_learning(
            extraction_result={'success': False},
            url='https://yachtworld.com/boats/',
        )
        assert result is False

    @pytest.mark.asyncio
    async def test_calls_pattern_learning(self, orchestrator, sample_extraction_result):
        """Verify pattern learning is invoked for successful extraction."""
        orchestrator.pattern_learning = AsyncMock()
        with patch.object(orchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock):
            result = await orchestrator.coordinate_adaptive_learning(
                extraction_result=sample_extraction_result,
                url='https://sailboatlistings.com/view/12345',
                content='<html>boat data</html>',
                instruction='Extract sailboat data',
                metadata={'strategy_used': 'BASIC'},
            )
        assert result is True
        orchestrator.pattern_learning.learn_from_extraction.assert_awaited_once()

    @pytest.mark.asyncio
    async def test_updates_crawling_strategy_performance(self, orchestrator, sample_extraction_result):
        """Verify crawling strategy performance is updated."""
        mock_strategy = Mock()
        orchestrator.crawling_strategy = mock_strategy
        with patch.object(orchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock):
            await orchestrator.coordinate_adaptive_learning(
                extraction_result=sample_extraction_result,
                url='https://example.com/boats',
                metadata={'strategy_used': 'STEALTH'},
            )
        mock_strategy._update_strategy_performance.assert_called_once()

    @pytest.mark.asyncio
    async def test_updates_global_metrics_on_success(self, orchestrator, sample_extraction_result):
        """Verify global metrics are incremented on successful coordination."""
        with patch.object(orchestrator, '_send_learning_update_to_backend', new_callable=AsyncMock):
            await orchestrator.coordinate_adaptive_learning(
                extraction_result=sample_extraction_result,
                url='https://yachtworld.com/',
            )
        assert orchestrator.global_metrics.successful_adaptations == 1
        assert orchestrator.performance_metrics['successful_adaptations'] == 1

    @pytest.mark.asyncio
    async def test_handles_exception_gracefully(self, orchestrator):
        """Verify exceptions in coordination return False."""
        orchestrator.pattern_learning = AsyncMock(
            learn_from_extraction=AsyncMock(side_effect=RuntimeError("network error"))
        )
        result = await orchestrator.coordinate_adaptive_learning(
            extraction_result={'success': True, 'extracted_items': []},
            url='https://example.com',
        )
        assert result is False


# Intelligent Discovery Coordination Tests

class TestCoordinateDiscovery:
    """Tests for coordinate_discovery method."""

    @pytest.mark.asyncio
    async def test_returns_discovered_urls(self, orchestrator):
        """Verify discovered URLs are returned from coordinated discovery."""
        orchestrator.site_analyzer = AsyncMock(
            analyze_site_deep=AsyncMock(return_value={'site_type': 'marketplace'})
        )
        orchestrator.crawling_strategy = AsyncMock(
            select_optimal_strategy=AsyncMock(return_value={'strategy': 'STEALTH'})
        )
        orchestrator.url_discovery = AsyncMock(
            discover_urls=AsyncMock(return_value={
                'discovered_urls': ['https://yachtworld.com/a', 'https://yachtworld.com/b']
            })
        )
        result = await orchestrator.coordinate_discovery('https://yachtworld.com/')
        assert result['total_discovered'] == 2
        assert len(result['discovered_urls']) == 2

    @pytest.mark.asyncio
    async def test_filters_duplicates_with_similarity_engine(self, orchestrator):
        """Verify similarity engine deduplicates discovered URLs."""
        orchestrator.url_discovery = AsyncMock(
            discover_urls=AsyncMock(return_value={
                'discovered_urls': ['https://a.com/1', 'https://a.com/2', 'https://a.com/3']
            })
        )
        orchestrator.similarity_engine = AsyncMock(
            filter_duplicate_urls=AsyncMock(return_value=['https://a.com/1', 'https://a.com/3'])
        )
        result = await orchestrator.coordinate_discovery('https://a.com/')
        assert result['total_discovered'] == 2
        assert result['duplicates_filtered'] == 1

    @pytest.mark.asyncio
    async def test_returns_error_on_failure(self, orchestrator):
        """Verify error dict is returned when discovery fails."""
        orchestrator.site_analyzer = AsyncMock(
            analyze_site_deep=AsyncMock(side_effect=RuntimeError("timeout"))
        )
        result = await orchestrator.coordinate_discovery('https://bad.com/')
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_updates_metrics(self, orchestrator):
        """Verify global metrics are updated after discovery."""
        orchestrator.url_discovery = AsyncMock(
            discover_urls=AsyncMock(return_value={'discovered_urls': ['https://x.com/1']})
        )
        await orchestrator.coordinate_discovery('https://x.com/')
        assert orchestrator.global_metrics.total_sites_analyzed == 1
        assert 'x.com' in orchestrator.discovered_domains


# Task Processing Tests

class TestProcessDiscoveryTask:
    """Tests for _process_discovery_task."""

    @pytest.mark.asyncio
    async def test_fails_without_site_analyzer(self, orchestrator):
        """Verify discovery fails when site_analyzer is missing."""
        task = AdaptiveLearningTask(
            task_id='d1', task_type='discovery', priority=5,
            url='https://boats.com/', metadata={'depth': 0, 'max_depth': 2}
        )
        result = await orchestrator._process_discovery_task(task)
        assert result is False
        assert 'Site analyzer' in task.last_error

    @pytest.mark.asyncio
    async def test_fails_without_url_discovery(self, orchestrator):
        """Verify discovery fails when url_discovery is missing."""
        orchestrator.site_analyzer = AsyncMock(analyze_site=AsyncMock(return_value={}))
        task = AdaptiveLearningTask(
            task_id='d2', task_type='discovery', priority=5,
            url='https://boats.com/', metadata={'depth': 0, 'max_depth': 2}
        )
        result = await orchestrator._process_discovery_task(task)
        assert result is False
        assert 'URL discovery' in task.last_error

    @pytest.mark.asyncio
    async def test_successful_discovery(self, orchestrator):
        """Verify successful discovery creates extraction tasks."""
        orchestrator.site_analyzer = AsyncMock(analyze_site=AsyncMock(return_value={}))
        orchestrator.url_discovery = AsyncMock(
            discover_urls=AsyncMock(return_value={
                'discovered_urls': ['https://boats.com/listing/1', 'https://boats.com/listing/2']
            })
        )
        task = AdaptiveLearningTask(
            task_id='d3', task_type='discovery', priority=5,
            url='https://boats.com/', metadata={'depth': 0, 'max_depth': 2}
        )
        result = await orchestrator._process_discovery_task(task)
        assert result is True
        # Extraction tasks should be queued
        assert not orchestrator.processing_queue.empty()


class TestProcessExtractionTask:
    """Tests for _process_extraction_task."""

    @pytest.mark.asyncio
    async def test_fails_without_scraping_orchestrator(self, orchestrator):
        """Verify extraction fails when scraping orchestrator is missing."""
        task = AdaptiveLearningTask(
            task_id='e1', task_type='extraction', priority=5,
            url='https://boats.com/listing/1'
        )
        result = await orchestrator._process_extraction_task(task)
        assert result is False
        assert 'Scraping orchestrator' in task.last_error

    @pytest.mark.asyncio
    async def test_successful_extraction_updates_metrics(self, orchestrator):
        """Verify successful extraction updates boat count metrics."""
        mock_result = Mock()
        mock_result.success = True
        mock_result.extracted_data = [
            {'make': 'Catalina', 'model': '30', 'quality_score': 85},
            {'make': 'Hunter', 'model': '33', 'quality_score': 90},
        ]

        orchestrator.scraping_orchestrator = AsyncMock(scrape=AsyncMock(return_value=mock_result))

        # Patch lazy import of ScrapingRequest
        mock_module = MagicMock()
        mock_module.ScrapingRequest = Mock(return_value=Mock(start_time=None))
        with patch.dict('sys.modules', {'engines.scraping_orchestrator': mock_module}):
            task = AdaptiveLearningTask(
                task_id='e2', task_type='extraction', priority=5,
                url='https://boats.com/listing/1'
            )
            result = await orchestrator._process_extraction_task(task)

        assert result is True
        assert orchestrator.global_metrics.total_boats_extracted == 2


class TestProcessEnrichmentTask:
    """Tests for _process_enrichment_task."""

    @pytest.mark.asyncio
    async def test_returns_false_without_vector_service(self, orchestrator):
        """Verify enrichment returns False without vector service."""
        task = AdaptiveLearningTask(
            task_id='en1', task_type='enrichment', priority=6, url='',
            metadata={'boat_data': {'make': 'Catalina', 'model': '30'}, 'source_url': 'https://x.com'}
        )
        result = await orchestrator._process_enrichment_task(task)
        assert result is False

    @pytest.mark.asyncio
    async def test_enrichment_with_specifications(self, orchestrator):
        """Verify enrichment merges specification data."""
        orchestrator.vector_service = AsyncMock(
            find_boat_specifications=AsyncMock(return_value=[
                {'boat_id': 'spec1', 'spec_data': {'loa': '30ft', 'displacement': '10000lbs'}}
            ])
        )
        orchestrator.knowledge_graph = AsyncMock()
        task = AdaptiveLearningTask(
            task_id='en2', task_type='enrichment', priority=6, url='',
            metadata={
                'boat_data': {'make': 'Catalina', 'model': '30', 'year': 1985},
                'source_url': 'https://boats.com/catalina-30'
            }
        )
        result = await orchestrator._process_enrichment_task(task)
        assert result is True
        orchestrator.knowledge_graph.add_boat_entity.assert_awaited_once()


class TestProcessQualityAnalysisTask:
    """Tests for _process_quality_analysis_task."""

    @pytest.mark.asyncio
    async def test_quality_analysis_returns_true(self, orchestrator):
        """Verify quality analysis completes successfully."""
        task = AdaptiveLearningTask(
            task_id='qa1', task_type='quality_analysis', priority=5, url=''
        )
        result = await orchestrator._process_quality_analysis_task(task)
        assert result is True

    @pytest.mark.asyncio
    async def test_quality_analysis_detects_low_quality(self, orchestrator):
        """Verify quality analysis identifies low-quality domains."""
        orchestrator.global_metrics.average_extraction_quality = 50.0
        orchestrator.quality_scorer = Mock()
        task = AdaptiveLearningTask(
            task_id='qa2', task_type='quality_analysis', priority=5, url=''
        )
        result = await orchestrator._process_quality_analysis_task(task)
        assert result is True
        assert orchestrator.performance_metrics['quality_improvements_detected'] >= 1


# Boat Listing Detection Tests

class TestIsBoatListing:
    """Tests for _is_boat_listing helper."""

    def test_valid_boat_listing(self, orchestrator):
        """Verify item with 3+ boat fields is classified as a listing."""
        item = {'price': 25000, 'make': 'Catalina', 'model': '30', 'year': 1985}
        assert orchestrator._is_boat_listing(item) is True

    def test_non_boat_item(self, orchestrator):
        """Verify item with <3 boat fields is not classified as a listing."""
        item = {'title': 'Some article', 'content': 'text'}
        assert orchestrator._is_boat_listing(item) is False

    def test_non_dict_item(self, orchestrator):
        """Verify non-dict input returns False."""
        assert orchestrator._is_boat_listing("not a dict") is False
        assert orchestrator._is_boat_listing(None) is False

    def test_partial_boat_data(self, orchestrator):
        """Verify item with exactly 3 boat fields passes threshold."""
        item = {'price': 10000, 'make': 'Hunter', 'length': 33}
        assert orchestrator._is_boat_listing(item) is True

    def test_below_threshold(self, orchestrator):
        """Verify item with only 2 boat fields fails threshold."""
        item = {'price': 10000, 'make': 'Hunter'}
        assert orchestrator._is_boat_listing(item) is False


# URL Prioritization Tests

class TestPrioritizeDiscoveredUrls:
    """Tests for _prioritize_discovered_urls."""

    @pytest.mark.asyncio
    async def test_boat_keywords_boost_priority(self, orchestrator):
        """Verify URLs with boat keywords get higher priority."""
        urls = [
            'https://yachtworld.com/boats-for-sale/sailboat-listing',
            'https://example.com/about',
        ]
        result = await orchestrator._prioritize_discovered_urls(urls, {})
        # yachtworld URL should have higher priority
        assert result[0][0] == 'https://yachtworld.com/boats-for-sale/sailboat-listing'
        assert result[0][1] > result[1][1]

    @pytest.mark.asyncio
    async def test_priority_capped_at_10(self, orchestrator):
        """Verify no URL exceeds priority score of 10."""
        urls = ['https://yacht-sail-boat-marine.com/for-sale/listing/spec']
        result = await orchestrator._prioritize_discovered_urls(urls, {'sailboat_indicators': 10})
        assert result[0][1] <= 10

    @pytest.mark.asyncio
    async def test_sorted_by_priority_descending(self, orchestrator):
        """Verify results are sorted by priority descending."""
        urls = [
            'https://example.com/generic-page',
            'https://yachtworld.com/boats-for-sale',
            'https://example.com/about',
        ]
        result = await orchestrator._prioritize_discovered_urls(urls, {})
        priorities = [r[1] for r in result]
        assert priorities == sorted(priorities, reverse=True)


# Enrichment Logic Tests

class TestEnrichBoatWithSpecifications:
    """Tests for _enrich_boat_with_specifications."""

    @pytest.mark.asyncio
    async def test_merges_missing_fields(self, orchestrator):
        """Verify enrichment fills in missing fields from specifications."""
        boat_data = {'make': 'Catalina', 'model': '30', 'year': 1985}
        specs = [
            {'boat_id': 'spec1', 'spec_data': {'loa': '30ft', 'beam': '10.5ft'}},
        ]
        enriched = await orchestrator._enrich_boat_with_specifications(boat_data, specs)
        assert enriched['loa'] == '30ft'
        assert enriched['beam'] == '10.5ft'
        assert 'enrichment_timestamp' in enriched

    @pytest.mark.asyncio
    async def test_does_not_overwrite_existing_fields(self, orchestrator):
        """Verify existing boat data fields are preserved."""
        boat_data = {'make': 'Catalina', 'model': '30', 'year': 1985}
        specs = [
            {'boat_id': 'spec1', 'spec_data': {'make': 'WRONG', 'loa': '30ft'}},
        ]
        enriched = await orchestrator._enrich_boat_with_specifications(boat_data, specs)
        assert enriched['make'] == 'Catalina'
        assert enriched['loa'] == '30ft'

    @pytest.mark.asyncio
    async def test_enrichment_sources_tracked(self, orchestrator):
        """Verify enrichment sources are recorded."""
        boat_data = {'make': 'Hunter', 'model': '33'}
        specs = [
            {'boat_id': 'sid_1', 'spec_data': {}},
            {'boat_id': 'sid_2', 'spec_data': {}},
        ]
        enriched = await orchestrator._enrich_boat_with_specifications(boat_data, specs)
        assert enriched['enrichment_sources'] == ['sid_1', 'sid_2']


# Cancellation Tests

class TestCancellationSupport:
    """Tests for task cancellation awareness."""

    @pytest.mark.asyncio
    async def test_task_without_run_id_not_cancelled(self, orchestrator):
        """Verify tasks without run_id are never considered cancelled."""
        task = AdaptiveLearningTask(
            task_id='c1', task_type='discovery', priority=5, url='https://x.com'
        )
        result = await orchestrator._is_task_run_cancelled(task)
        assert result is False

    @pytest.mark.asyncio
    async def test_cancelled_run_detected(self, orchestrator):
        """Verify cancellation is detected for a cancelled run_id."""
        task = AdaptiveLearningTask(
            task_id='c2', task_type='discovery', priority=5, url='https://x.com', run_id=42
        )
        with patch('adaptive.learning_orchestrator_pkg.base.CANCELLATION_REGISTRY_AVAILABLE', True):
            with patch('adaptive.learning_orchestrator_pkg.base.is_run_cancelled', new_callable=AsyncMock, return_value=True):
                result = await orchestrator._is_task_run_cancelled(task)
        assert result is True

    @pytest.mark.asyncio
    async def test_clear_cancelled_run_tasks(self, orchestrator):
        """Verify cancelled run tasks are removed from the queue."""
        # Add tasks with different run_ids
        for i in range(5):
            task = AdaptiveLearningTask(
                task_id=f't{i}', task_type='extraction', priority=5,
                url=f'https://x.com/{i}', run_id=100 if i < 3 else 200
            )
            await orchestrator.processing_queue.put(task)

        cleared = await orchestrator.clear_cancelled_run_tasks(100)
        assert cleared == 3
        # Remaining tasks should be for run_id 200
        remaining = []
        while not orchestrator.processing_queue.empty():
            remaining.append(orchestrator.processing_queue.get_nowait())
        assert len(remaining) == 2
        assert all(t.run_id == 200 for t in remaining)


# Global Discovery Status Tests

class TestGlobalDiscoveryStatus:
    """Tests for get_global_discovery_status."""

    @pytest.mark.asyncio
    async def test_status_stopped_by_default(self, orchestrator):
        """Verify status is 'stopped' when not running."""
        status = await orchestrator.get_global_discovery_status()
        assert status['status'] == 'stopped'

    @pytest.mark.asyncio
    async def test_status_includes_metrics(self, orchestrator):
        """Verify status contains all expected metric sections."""
        orchestrator.discovered_domains.add('boats.com')
        orchestrator.global_metrics.total_boats_extracted = 42
        status = await orchestrator.get_global_discovery_status()
        assert status['global_metrics']['domains_discovered'] == 1
        assert status['global_metrics']['boats_extracted'] == 42
        assert 'performance_metrics' in status
        assert 'queue_status' in status


# Shutdown Tests

class TestShutdown:
    """Tests for the shutdown method."""

    @pytest.mark.asyncio
    async def test_shutdown_sets_running_false(self, orchestrator):
        """Verify shutdown sets _running to False."""
        orchestrator._running = True
        await orchestrator.shutdown()
        assert orchestrator._running is False

    @pytest.mark.asyncio
    async def test_shutdown_cancels_worker_tasks(self, orchestrator):
        """Verify shutdown cancels all worker tasks."""
        mock_task = Mock()
        mock_task.cancel = Mock()
        mock_task.done = Mock(return_value=False)
        orchestrator._worker_tasks = [mock_task]

        with patch('asyncio.gather', new_callable=AsyncMock):
            await orchestrator.shutdown()

        mock_task.cancel.assert_called_once()

    @pytest.mark.asyncio
    async def test_shutdown_cleans_up_components(self, orchestrator):
        """Verify shutdown calls cleanup on components that support it."""
        orchestrator.pattern_learning = AsyncMock()
        orchestrator.similarity_engine = AsyncMock()
        orchestrator.vector_service = AsyncMock()

        await orchestrator.shutdown()

        orchestrator.pattern_learning.cleanup.assert_awaited_once()
        orchestrator.similarity_engine.cleanup.assert_awaited_once()
        orchestrator.vector_service.cleanup.assert_awaited_once()


# Seed URLs Tests

class TestSeedUrls:
    """Tests for _get_default_sailboat_seed_urls."""

    @pytest.mark.asyncio
    async def test_returns_default_seed_urls_when_backend_unavailable(self, orchestrator):
        """Verify fallback seed URLs are returned when backend is unavailable."""
        with patch(
            'integrations.aspnet_http_client.get_aspnet_http_client',
            side_effect=Exception("no backend"),
        ):
            urls = await orchestrator._get_default_sailboat_seed_urls()
        assert len(urls) > 0
        assert any('yachtworld' in u for u in urls)
        assert any('sailboatlistings' in u for u in urls)

    @pytest.mark.asyncio
    async def test_returns_database_urls_when_available(self, orchestrator):
        """Verify database seed URLs are used when backend is available."""
        mock_client = AsyncMock()
        mock_client.get_seed_urls = AsyncMock(return_value=[
            'https://custom.com/boats', 'https://special.com/yachts'
        ])
        with patch('integrations.aspnet_http_client.get_aspnet_http_client', return_value=mock_client):
            urls = await orchestrator._get_default_sailboat_seed_urls()
        assert urls == ['https://custom.com/boats', 'https://special.com/yachts']


# Global Helper Functions Tests

class TestGlobalHelperFunctions:
    """Tests for module-level helper functions."""

    def test_get_global_orchestrator_returns_instance(self):
        """Verify get_global_orchestrator returns a LearningOrchestrator."""
        orch = get_global_orchestrator()
        assert isinstance(orch, LearningOrchestrator)

    def test_get_global_orchestrator_returns_singleton(self):
        """Verify repeated calls return the same instance."""
        o1 = get_global_orchestrator()
        o2 = get_global_orchestrator()
        assert o1 is o2
