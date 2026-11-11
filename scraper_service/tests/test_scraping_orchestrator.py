"""
Tests for the Scraping Orchestrator.

These tests verify the scraping orchestrator functionality including
request handling, component initialization, scraping modes, and error handling.
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch
from datetime import datetime, timezone

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from engines.scraping_orchestrator import (
    ScrapingOrchestrator,
    ScrapingRequest,
    ScrapingResult,
    ScrapingMode,
    ScrapingCancelledException
)


class TestScrapingMode:
    """Tests for ScrapingMode enum."""

    def test_all_modes_exist(self):
        """Test that all expected scraping modes exist."""
        expected_modes = [
            "SINGLE_URL", "BATCH_URLS", "ADAPTIVE_DISCOVERY",
            "DEEP_CRAWL", "SAILBOAT_DISCOVERY"
        ]

        for mode in expected_modes:
            assert hasattr(ScrapingMode, mode)

    def test_mode_values(self):
        """Test scraping mode string values."""
        assert ScrapingMode.SINGLE_URL.value == "single_url"
        assert ScrapingMode.BATCH_URLS.value == "batch_urls"
        assert ScrapingMode.ADAPTIVE_DISCOVERY.value == "adaptive_discovery"


class TestScrapingCancelledException:
    """Tests for ScrapingCancelledException."""

    def test_exception_creation(self):
        """Test exception creation with message."""
        exc = ScrapingCancelledException("Test cancellation")
        assert str(exc) == "Test cancellation"

    def test_exception_with_run_id(self):
        """Test exception with run_id."""
        exc = ScrapingCancelledException("Cancelled", run_id=123, reason="User request")
        assert exc.run_id == 123
        assert exc.reason == "User request"


class TestScrapingRequest:
    """Tests for ScrapingRequest dataclass."""

    def test_single_url_request(self):
        """Test creating request with single URL."""
        request = ScrapingRequest(urls="https://example.com")

        assert request.urls == "https://example.com"
        assert request.mode == ScrapingMode.SINGLE_URL
        assert request.strategy == "comprehensive"

    def test_batch_urls_request(self):
        """Test creating request with multiple URLs."""
        urls = ["https://example.com/1", "https://example.com/2"]
        request = ScrapingRequest(
            urls=urls,
            mode=ScrapingMode.BATCH_URLS
        )

        assert request.urls == urls
        assert request.mode == ScrapingMode.BATCH_URLS

    def test_default_values(self, mock_config):
        """Test default request values."""
        with patch('engines.scraping_orchestrator.config', mock_config):
            request = ScrapingRequest(urls="https://example.com")

        assert request.max_pages == 50
        assert request.max_depth == 3
        assert request.enable_deduplication is True
        assert request.enable_enrichment is True
        assert request.enable_semantic_analysis is True
        assert request.anti_bot_strategy == "auto"

    def test_custom_extraction_config(self):
        """Test request with custom extraction config."""
        config = {
            "fields": ["title", "price"],
            "selectors": {"title": "h1"}
        }
        request = ScrapingRequest(
            urls="https://example.com",
            extraction_config=config
        )

        assert request.extraction_config == config

    def test_quality_threshold_default(self, mock_config):
        """Test default quality threshold is set from config."""
        with patch('engines.scraping_orchestrator.config', mock_config):
            request = ScrapingRequest(urls="https://example.com")
            # Quality threshold should be set via post_init
            assert request.quality_threshold is not None


class TestScrapingResult:
    """Tests for ScrapingResult dataclass."""

    def test_successful_result(self, sample_boat_data):
        """Test creating successful result."""
        result = ScrapingResult(
            success=True,
            extracted_data=[sample_boat_data],
            metadata={"urls_processed": 1},
            quality_scores={"overall": 0.85},
            performance_metrics={"avg_time_ms": 500},
            errors=[],
            warnings=[],
            processing_time_ms=500.0
        )

        assert result.success is True
        assert len(result.extracted_data) == 1
        assert result.errors == []

    def test_failed_result(self):
        """Test creating failed result."""
        result = ScrapingResult(
            success=False,
            extracted_data=[],
            metadata={},
            quality_scores={},
            performance_metrics={},
            errors=["Connection timeout"],
            warnings=["Rate limited"],
            processing_time_ms=1000.0
        )

        assert result.success is False
        assert len(result.errors) == 1
        assert "Connection timeout" in result.errors


class TestScrapingOrchestrator:
    """Tests for ScrapingOrchestrator class."""

    @pytest.fixture
    def orchestrator(self):
        """Create orchestrator instance for testing."""
        with patch('engines.scraping_orchestrator.config') as mock_config:
            mock_config.get_general_threshold.return_value = 0.5
            orch = ScrapingOrchestrator()
            yield orch

    def test_initialization(self, orchestrator):
        """Test orchestrator initializes correctly."""
        assert orchestrator.is_initialized is False
        assert orchestrator.active_sessions == {}
        assert orchestrator.performance_metrics['total_requests'] == 0

    def test_initialize_components(self, orchestrator):
        """Test component initialization."""
        # Components should be None initially (lazy loading)
        assert orchestrator._anti_bot_fetcher is None
        assert orchestrator._llm_processor is None
        assert orchestrator._content_analyzer is None

    def test_performance_metrics_structure(self, orchestrator):
        """Test performance metrics structure."""
        metrics = orchestrator.performance_metrics

        assert 'total_requests' in metrics
        assert 'successful_requests' in metrics
        assert 'failed_requests' in metrics
        assert 'avg_processing_time_ms' in metrics
        assert 'total_pages_scraped' in metrics
        assert 'avg_quality_score' in metrics
        assert 'layer_performance' in metrics

    @pytest.mark.asyncio
    async def test_anti_bot_fetcher_starts_unbuilt(self, orchestrator):
        """The AntiBotFetcher is lazily constructed via build_anti_bot_fetcher
        during async initialization — before that, the sync property is None."""
        assert orchestrator.anti_bot_fetcher is None

    @pytest.mark.asyncio
    async def test_lazy_loading_llm_processor(self, orchestrator):
        """Test lazy loading of LLM processor (returns ExtractionPipeline)."""
        with patch('dependency_injection.get_extraction_pipeline') as mock_get:
            mock_pipeline = Mock()
            mock_get.return_value = mock_pipeline

            llm = orchestrator.llm_processor

            assert llm is mock_pipeline
            mock_get.assert_called_once()

    @pytest.mark.asyncio
    async def test_lazy_loading_content_analyzer(self, orchestrator):
        """Test lazy loading of content analyzer."""
        with patch('engines.orchestrator.lazy_components.get_component') as mock_get:
            mock_analyzer = Mock()
            mock_get.return_value = mock_analyzer

            analyzer = orchestrator.content_analyzer

            assert analyzer is mock_analyzer
            mock_get.assert_called_with('content_analyzer')

    @pytest.mark.asyncio
    async def test_lazy_loading_vector_service(self, orchestrator):
        """Test lazy loading of vector service."""
        with patch('engines.orchestrator.lazy_components.get_component') as mock_get:
            mock_vector = Mock()
            mock_get.return_value = mock_vector

            vector = orchestrator.vector_service

            assert vector is mock_vector
            mock_get.assert_called_with('vector_service')

    def test_cleanup_run_submission_dedup(self, orchestrator):
        """Test cleanup of run submission deduplication state."""
        # Add some state
        orchestrator._submitted_listing_ids_by_run['123'] = {'listing-1', 'listing-2'}
        orchestrator._submitted_listing_ids_by_run['456'] = {'listing-3'}

        # Cleanup run 123
        orchestrator._cleanup_run_submission_dedup(123)

        assert '123' not in orchestrator._submitted_listing_ids_by_run
        assert '456' in orchestrator._submitted_listing_ids_by_run

    def test_cleanup_run_submission_dedup_none_run_id(self, orchestrator):
        """Test cleanup handles None run_id gracefully."""
        orchestrator._submitted_listing_ids_by_run['123'] = {'listing-1'}

        # Should not raise
        orchestrator._cleanup_run_submission_dedup(None)

        # State should be unchanged
        assert '123' in orchestrator._submitted_listing_ids_by_run


class TestRobotsTxtIntegration:
    """Tests for robots.txt integration."""

    @pytest.fixture
    def orchestrator_with_robots(self):
        """Create orchestrator with robots.txt enabled."""
        with patch('engines.scraping_orchestrator.config') as mock_config:
            mock_config.get_general_threshold.return_value = 0.5
            orch = ScrapingOrchestrator()
            orch._respect_robots_txt = True
            yield orch

    @pytest.mark.asyncio
    async def test_url_allowed_by_robots_txt_disabled(self, orchestrator_with_robots):
        """Test URL is allowed when robots.txt disabled."""
        orchestrator_with_robots._respect_robots_txt = False

        result = await orchestrator_with_robots._is_url_allowed_by_robots_txt("https://example.com")

        assert result is True

    @pytest.mark.asyncio
    async def test_url_allowed_by_robots_txt_no_service(self, orchestrator_with_robots):
        """Test URL is allowed when service not available."""
        orchestrator_with_robots._robots_txt_service = None
        with patch('engines.robots_service.ROBOTS_TXT_AVAILABLE', False):
            result = await orchestrator_with_robots._is_url_allowed_by_robots_txt("https://example.com")

        assert result is True

    @pytest.mark.asyncio
    async def test_url_allowed_by_robots_txt(self, orchestrator_with_robots):
        """Test URL checking with robots.txt service."""
        mock_service = AsyncMock()
        mock_service.is_url_allowed = AsyncMock(return_value=Mock(is_allowed=True, reason=None))
        orchestrator_with_robots._robots_txt_service = mock_service

        result = await orchestrator_with_robots._is_url_allowed_by_robots_txt("https://example.com/allowed")

        assert result is True

    @pytest.mark.asyncio
    async def test_url_blocked_by_robots_txt(self, orchestrator_with_robots):
        """Test URL blocking by robots.txt."""
        mock_service = AsyncMock()
        mock_service.is_url_allowed = AsyncMock(return_value=Mock(
            is_allowed=False,
            reason="Disallowed by robots.txt"
        ))
        orchestrator_with_robots._robots_txt_service = mock_service

        result = await orchestrator_with_robots._is_url_allowed_by_robots_txt("https://example.com/blocked")

        assert result is False

    @pytest.mark.asyncio
    async def test_get_crawl_delay_disabled(self, orchestrator_with_robots):
        """Test crawl delay when robots.txt disabled."""
        orchestrator_with_robots._respect_robots_txt = False

        result = await orchestrator_with_robots._get_crawl_delay("https://example.com")

        assert result is None

    @pytest.mark.asyncio
    async def test_get_crawl_delay_with_service(self, orchestrator_with_robots):
        """Test getting crawl delay from service."""
        mock_service = AsyncMock()
        mock_service.get_crawl_delay = AsyncMock(return_value=2.0)
        orchestrator_with_robots._robots_txt_service = mock_service

        result = await orchestrator_with_robots._get_crawl_delay("https://example.com")

        assert result == 2.0


class TestASPNETClientIntegration:
    """Tests for ASP.NET client integration."""

    @pytest.fixture
    def orchestrator(self):
        """Create orchestrator instance."""
        with patch('engines.scraping_orchestrator.config') as mock_config:
            mock_config.get_general_threshold.return_value = 0.5
            yield ScrapingOrchestrator()

    def test_aspnet_client_lazy_loading(self, orchestrator):
        """The aspnet_client property lazily wraps a LazyCallbackProxy.

        Stream-eligible callbacks flow through CallbackPublisher (reached
        via the proxy); residual non-stream HTTP calls are resolved at
        call sites via get_aspnet_http_client().
        """
        from integrations._callback_proxy import LazyCallbackProxy

        # First access constructs the proxy; second access reuses it.
        first = orchestrator.aspnet_client
        assert isinstance(first, LazyCallbackProxy)
        second = orchestrator.aspnet_client
        assert second is first


class TestLearnedRulesIntegration:
    """Tests for learned rules service integration."""

    @pytest.fixture
    def orchestrator(self):
        """Create orchestrator instance."""
        with patch('engines.scraping_orchestrator.config') as mock_config:
            mock_config.get_general_threshold.return_value = 0.5
            yield ScrapingOrchestrator()

    def test_learned_rules_service_lazy_loading(self, orchestrator):
        """Test lazy loading of learned rules service."""
        with patch('extraction.learned_rules_service.get_learned_rules_service') as mock_get:
            mock_service = Mock()
            mock_get.return_value = mock_service

            service = orchestrator.learned_rules_service

            assert service is mock_service
            mock_get.assert_called_once()


class TestPropertySetters:
    """Tests for property setters (used by integration manager)."""

    @pytest.fixture
    def orchestrator(self):
        """Create orchestrator instance."""
        with patch('engines.scraping_orchestrator.config') as mock_config:
            mock_config.get_general_threshold.return_value = 0.5
            yield ScrapingOrchestrator()

    def test_pattern_learning_setter(self, orchestrator):
        """Test pattern learning service can be injected."""
        mock_service = Mock()
        orchestrator.pattern_learning = mock_service

        assert orchestrator._pattern_learning is mock_service

    def test_similarity_engine_setter(self, orchestrator):
        """Test similarity engine can be injected."""
        mock_engine = Mock()
        orchestrator.similarity_engine = mock_engine

        assert orchestrator._similarity_engine is mock_engine

    def test_site_analyzer_setter(self, orchestrator):
        """Test site analyzer can be injected."""
        mock_analyzer = Mock()
        orchestrator.site_analyzer = mock_analyzer

        assert orchestrator._site_analyzer is mock_analyzer


class TestCancellationTracking:
    """Tests for cancellation tracking functionality."""

    @pytest.fixture
    def orchestrator(self):
        """Create orchestrator instance."""
        with patch('engines.scraping_orchestrator.config') as mock_config:
            mock_config.get_general_threshold.return_value = 0.5
            yield ScrapingOrchestrator()

    def test_initial_cancellation_state(self, orchestrator):
        """Test initial cancellation state."""
        assert orchestrator._current_run_id is None
        assert orchestrator._cancelled is False
        assert orchestrator._cancellation_check_interval == 5

    def test_cancellation_state_tracking(self, orchestrator):
        """Test cancellation state can be set."""
        orchestrator._current_run_id = 123
        orchestrator._cancelled = True

        assert orchestrator._current_run_id == 123
        assert orchestrator._cancelled is True


class TestOrchestratorStateManagement:
    """Tests for orchestrator state management."""

    @pytest.fixture
    def orchestrator(self):
        """Create orchestrator instance."""
        with patch('engines.scraping_orchestrator.config') as mock_config:
            mock_config.get_general_threshold.return_value = 0.5
            yield ScrapingOrchestrator()

    def test_active_sessions_tracking(self, orchestrator):
        """Test active sessions can be tracked."""
        orchestrator.active_sessions['session-1'] = {
            'status': 'active',
            'started_at': datetime.now(timezone.utc)
        }

        assert 'session-1' in orchestrator.active_sessions
        assert orchestrator.active_sessions['session-1']['status'] == 'active'

    def test_submission_dedup_tracking(self, orchestrator):
        """Test submission deduplication tracking."""
        run_id = '123'
        orchestrator._submitted_listing_ids_by_run[run_id] = set()
        orchestrator._submitted_listing_ids_by_run[run_id].add('listing-1')
        orchestrator._submitted_listing_ids_by_run[run_id].add('listing-2')

        assert 'listing-1' in orchestrator._submitted_listing_ids_by_run[run_id]
        assert 'listing-2' in orchestrator._submitted_listing_ids_by_run[run_id]
        assert len(orchestrator._submitted_listing_ids_by_run[run_id]) == 2


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
