"""
Tests for the Crawl4AI Engine backward compatibility layer.

These tests verify that the crawl4ai_engine module correctly provides backward
compatibility with the old engine API while using the new scraping orchestrator.

Key areas tested:
1. Backward compatibility layer functionality
2. Mode detection (legacy vs new)
3. Configuration/strategy translation
4. Result format conversion
5. Edge cases: missing config, invalid mode, error handling
6. Singleton orchestrator management
7. Crawl4AIEngine class methods
8. Session management
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))


# Test Fixtures


@pytest.fixture(autouse=True)
def _bind_engine_to_functions_module():
    """The ``engines.crawl4ai_pkg.engine`` module imports ``get_orchestrator``
    and ``_config`` at module load via ``from .functions import ...`` /
    ``from config import config as _config``. Tests patch the names on the
    ``functions`` module, but the ``engine`` module already holds its own
    bound references. Without a bridge, those tests fall through to the
    real orchestrator (DNS lookup → embedding retry → 15s timeout).

    Re-bind ``engine.get_orchestrator`` and ``engine._config`` to a thin
    proxy that always reads the *current* attribute on the ``functions``
    module, so when a test does ``patch('engines.crawl4ai_pkg.functions.
    get_orchestrator', ...)`` the engine class picks it up too.
    """
    import engines.crawl4ai_pkg.engine as _engine_mod
    import engines.crawl4ai_pkg.functions as _functions_mod

    original_get_orchestrator = _engine_mod.get_orchestrator
    original_config = _engine_mod._config

    async def _proxy_get_orchestrator():
        return await _functions_mod.get_orchestrator()

    class _ConfigProxy:
        def __getattr__(self, name):
            return getattr(_functions_mod._config, name)

    _engine_mod.get_orchestrator = _proxy_get_orchestrator
    _engine_mod._config = _ConfigProxy()
    try:
        yield
    finally:
        _engine_mod.get_orchestrator = original_get_orchestrator
        _engine_mod._config = original_config


@pytest.fixture
def mock_config():
    """Create a mock configuration for testing."""
    mock = Mock()
    mock.get = Mock(side_effect=lambda key, default=None: {
        'LLM_URL': 'http://localhost:1234',
        'LLM_MODEL': 'llama3',
        'MAX_CONCURRENT_SCRAPERS': 10,
        'MAX_CONCURRENT_REQUESTS': 5,
        'MAX_PAGES_PER_SCRAPER': 50,
        'MAX_DEPTH': 3,
    }.get(key, default))
    mock.get_int = Mock(side_effect=lambda key, default=0: {
        'MAX_CONCURRENT_SCRAPERS': 10,
        'MAX_CONCURRENT_REQUESTS': 5,
        'MAX_PAGES_PER_SCRAPER': 50,
        'MAX_DEPTH': 3,
    }.get(key, default))
    mock.get_float = Mock(side_effect=lambda key, default=0.0: {
        'QUALITY_THRESHOLD': 0.5,
        'SAILBOAT_QUALITY_THRESHOLD': 50.0,
        'GENERAL_QUALITY_THRESHOLD': 70.0,
    }.get(key, default))
    mock.get_sailboat_threshold = Mock(return_value=50.0)
    mock.get_general_threshold = Mock(return_value=70.0)
    return mock


@pytest.fixture
def mock_orchestrator():
    """Create a mock scraping orchestrator."""
    mock = AsyncMock()
    mock.is_initialized = True
    mock.initialize = AsyncMock()
    mock.shutdown = AsyncMock()

    # Mock scrape method to return a proper result
    mock_result = Mock()
    mock_result.success = True
    mock_result.extracted_data = [{'title': 'Test Boat', 'price': 50000}]
    mock_result.metadata = {'urls_processed': 1}
    mock_result.quality_scores = {'avg_quality_score': 0.85, 'avg_validation_score': 0.9}
    mock_result.performance_metrics = {'avg_time_ms': 500}
    mock_result.errors = []
    mock_result.warnings = []
    mock_result.processing_time_ms = 500.0

    mock.scrape = AsyncMock(return_value=mock_result)
    mock.get_orchestrator_status = AsyncMock(return_value={'status': 'healthy'})

    # Mock site analyzer for analyze_website_architecture
    mock.site_analyzer = AsyncMock()
    mock.site_analyzer.analyze_site = AsyncMock(return_value={'structure': 'detected'})

    # Mock URL discovery for discover_urls
    mock.url_discovery = AsyncMock()
    mock.url_discovery.discover_urls = AsyncMock(return_value={
        'discovered_urls': ['https://example.com/page1', 'https://example.com/page2']
    })

    return mock


@pytest.fixture
def mock_scraping_result():
    """Create a mock ScrapingResult for testing."""
    mock = Mock()
    mock.success = True
    mock.extracted_data = [{'title': 'Test Boat', 'price': 50000}]
    mock.metadata = {'urls_processed': 1, 'pages_scraped': 1}
    mock.quality_scores = {
        'avg_quality_score': 0.85,
        'avg_validation_score': 0.9,
        'high_quality_items': 1
    }
    mock.performance_metrics = {'avg_time_ms': 500}
    mock.errors = []
    mock.warnings = []
    mock.processing_time_ms = 500.0
    return mock


@pytest.fixture
def sample_scrape_request():
    """Create sample request object for Crawl4AIEngine.scrape_single."""
    mock = Mock()
    mock.url = 'https://example.com/boat/123'
    mock.config = None
    mock.run_id = None
    mock.scraper_id = None
    mock.data_type = 'general'
    mock.discovery_config = None
    return mock


# Strategy Mapping Tests

class TestStrategyMapping:
    """Tests for strategy string to enum mapping."""

    @pytest.mark.asyncio
    async def test_fast_strategy_mapping(self, mock_config, mock_orchestrator):
        """Test that 'fast' strategy maps to 'fast' string."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(
                url='https://example.com',
                strategy='fast'
            )

            # Verify the orchestrator was called with correct strategy
            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.strategy == "fast"

    @pytest.mark.asyncio
    async def test_comprehensive_strategy_mapping(self, mock_config, mock_orchestrator):
        """Test that '' strategy maps to '' string."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(
                url='https://example.com',
                strategy='comprehensive'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.strategy == "comprehensive"

    @pytest.mark.asyncio
    async def test_stealth_strategy_mapping(self, mock_config, mock_orchestrator):
        """Test that 'stealth' strategy maps to 'stealth' string."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(
                url='https://example.com',
                strategy='stealth'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.strategy == "stealth"

    @pytest.mark.asyncio
    async def test_quality_strategy_mapping(self, mock_config, mock_orchestrator):
        """Test that 'quality' strategy maps to 'quality_focused' string."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(
                url='https://example.com',
                strategy='quality'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.strategy == "quality_focused"

    @pytest.mark.asyncio
    async def test_invalid_strategy_defaults_to_comprehensive(self, mock_config, mock_orchestrator):
        """Test that invalid strategy defaults to ''."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(
                url='https://example.com',
                strategy='invalid_strategy'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.strategy == "comprehensive"


# Mode Detection Tests

class TestModeDetection:
    """Tests for scraping mode detection based on inputs."""

    @pytest.mark.asyncio
    async def test_single_mode_with_string_url(self, mock_config, mock_orchestrator):
        """Test that single URL mode is selected for single URL with mode='single'."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import crawl_website

            result = await crawl_website(
                urls='https://example.com',
                mode='single'
            )

            assert result['success'] is True

    @pytest.mark.asyncio
    async def test_adaptive_mode_selected_by_default(self, mock_config, mock_orchestrator):
        """Test that adaptive mode is selected for single URL by default."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import crawl_website
            from engines.scraping_orchestrator import ScrapingMode

            await crawl_website(
                urls='https://example.com',
                mode='adaptive'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.mode == ScrapingMode.ADAPTIVE_DISCOVERY

    @pytest.mark.asyncio
    async def test_deep_mode_selected(self, mock_config, mock_orchestrator):
        """Test that deep crawl mode is selected when mode='deep'."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import crawl_website
            from engines.scraping_orchestrator import ScrapingMode

            await crawl_website(
                urls='https://example.com',
                mode='deep'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.mode == ScrapingMode.DEEP_CRAWL

    @pytest.mark.asyncio
    async def test_sailboat_mode_selected(self, mock_config, mock_orchestrator):
        """Test that sailboat discovery mode is selected when mode='sailboat'."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import crawl_website
            from engines.scraping_orchestrator import ScrapingMode

            await crawl_website(
                urls='https://example.com',
                mode='sailboat'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.mode == ScrapingMode.SAILBOAT_DISCOVERY

    @pytest.mark.asyncio
    async def test_batch_mode_for_list_of_urls(self, mock_config, mock_orchestrator):
        """Test that batch mode is selected when URLs is a list."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import crawl_website
            from engines.scraping_orchestrator import ScrapingMode

            await crawl_website(
                urls=['https://example.com/1', 'https://example.com/2']
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.mode == ScrapingMode.BATCH_URLS


# Result Format Conversion Tests

class TestResultFormatConversion:
    """Tests for backward-compatible result format conversion."""

    @pytest.mark.asyncio
    async def test_single_url_result_format(self, mock_config, mock_orchestrator, mock_scraping_result):
        """Test result format for single URL scraping."""
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            result = await scrape_single_url(url='https://example.com')

            # Verify backward-compatible result format
            assert result['success'] is True
            assert result['data'] is not None
            assert isinstance(result['results'], list)
            assert len(result['results']) == 1
            assert result['errors'] == []
            assert isinstance(result['warnings'], list)
            assert 'quality_assessment' in result

            # Verify metadata contains expected fields with correct types
            assert result['metadata']['quality_score'] == 0.85
            assert result['metadata']['validation_score'] == 0.9
            assert result['metadata']['processing_time_ms'] == 500.0
            assert isinstance(result['metadata']['engine_version'], str)

    @pytest.mark.asyncio
    async def test_multiple_urls_result_format(self, mock_config, mock_orchestrator, mock_scraping_result):
        """Test result format for multiple URLs scraping."""
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_multiple_urls

            result = await scrape_multiple_urls(
                urls=['https://example.com/1', 'https://example.com/2']
            )

            # Verify backward-compatible result format with actual values
            assert result['success'] is True
            assert isinstance(result['results'], list)
            assert result['total_items'] == len(result['results'])
            assert isinstance(result['metadata'], dict)
            assert result['errors'] == []
            assert isinstance(result['warnings'], list)
            assert isinstance(result['quality_summary'], dict)
            assert isinstance(result['deduplication_stats'], dict)

    @pytest.mark.asyncio
    async def test_adaptive_crawl_result_format(self, mock_config, mock_orchestrator, mock_scraping_result):
        """Test result format for adaptive crawling."""
        mock_scraping_result.metadata = {
            'urls_discovered': 10,
            'pages_scraped': 5
        }
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import adaptive_crawl_site

            result = await adaptive_crawl_site(base_url='https://example.com')

            # Verify backward-compatible result format with actual values
            assert result['success'] is True
            assert isinstance(result['results'], list)
            assert result['total_items'] == len(result['results'])
            assert isinstance(result['metadata'], dict)
            assert isinstance(result['quality_summary'], dict)
            assert isinstance(result['discovery_stats'], dict)
            assert result['errors'] == []
            assert isinstance(result['warnings'], list)
            assert isinstance(result['performance_metrics'], dict)

    @pytest.mark.asyncio
    async def test_sailboat_discovery_result_format(self, mock_config, mock_orchestrator, mock_scraping_result):
        """Test result format for sailboat discovery."""
        mock_scraping_result.metadata = {
            'discovery_stats': {'urls_found': 20}
        }
        mock_scraping_result.quality_scores = {
            'avg_quality_score': 0.85,
            'avg_sailboat_confidence': 0.9,
            'sailboat_completeness': 0.8,
            'high_quality_items': 5
        }
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import sailboat_discovery

            result = await sailboat_discovery(base_url='https://example.com')

            # Verify backward-compatible result format with actual values
            assert result['success'] is True
            assert isinstance(result['results'], list)
            assert result['total_items'] == len(result['results'])
            assert isinstance(result['metadata'], dict)
            assert isinstance(result['discovery_stats'], dict)
            assert isinstance(result['sailboat_quality'], dict)
            assert isinstance(result['quality_summary'], dict)


# Configuration Handling Tests

class TestConfigurationHandling:
    """Tests for configuration handling and defaults."""

    @pytest.mark.asyncio
    async def test_default_quality_threshold_from_config(self, mock_config, mock_orchestrator):
        """Test that quality threshold defaults to config value."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(url='https://example.com')

            # Verify config.get_sailboat_threshold was called
            mock_config.get_sailboat_threshold.assert_called()

    @pytest.mark.asyncio
    async def test_custom_quality_threshold_used(self, mock_config, mock_orchestrator):
        """Test that custom quality threshold overrides default."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(
                url='https://example.com',
                quality_threshold=0.75
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert request.quality_threshold == 0.75

    @pytest.mark.asyncio
    async def test_default_max_pages_from_config(self, mock_config, mock_orchestrator):
        """Test that max_pages defaults to config value."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import adaptive_crawl_site

            await adaptive_crawl_site(base_url='https://example.com')

            # Verify config.get_int was called for MAX_PAGES_PER_SCRAPER
            calls = [str(c) for c in mock_config.get_int.call_args_list]
            assert any('MAX_PAGES_PER_SCRAPER' in c for c in calls)

    @pytest.mark.asyncio
    async def test_custom_config_passed_through(self, mock_config, mock_orchestrator):
        """Test that custom config is passed through to request."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            await scrape_single_url(
                url='https://example.com',
                custom_key='custom_value'
            )

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]
            assert 'custom_key' in request.custom_config
            assert request.custom_config['custom_key'] == 'custom_value'


# Error Handling Tests

class TestErrorHandling:
    """Tests for error handling in the backward compatibility layer."""

    @pytest.mark.asyncio
    async def test_scrape_single_url_handles_exception(self, mock_config, mock_orchestrator):
        """Test that scrape_single_url handles exceptions gracefully."""
        mock_orchestrator.scrape = AsyncMock(side_effect=Exception("Test error"))

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_single_url

            result = await scrape_single_url(url='https://example.com')

            assert result['success'] is False
            assert 'Test error' in result['errors']
            assert result['data'] is None

    @pytest.mark.asyncio
    async def test_scrape_multiple_urls_handles_exception(self, mock_config, mock_orchestrator):
        """Test that scrape_multiple_urls handles exceptions gracefully."""
        mock_orchestrator.scrape = AsyncMock(side_effect=Exception("Batch error"))

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import scrape_multiple_urls

            result = await scrape_multiple_urls(
                urls=['https://example.com/1', 'https://example.com/2']
            )

            assert result['success'] is False
            assert 'Batch error' in result['errors']
            assert result['total_items'] == 0

    @pytest.mark.asyncio
    async def test_adaptive_crawl_handles_exception(self, mock_config, mock_orchestrator):
        """Test that adaptive_crawl_site handles exceptions gracefully."""
        mock_orchestrator.scrape = AsyncMock(side_effect=Exception("Crawl error"))

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import adaptive_crawl_site

            result = await adaptive_crawl_site(base_url='https://example.com')

            assert result['success'] is False
            assert 'Crawl error' in result['errors']
            assert result['total_items'] == 0

    @pytest.mark.asyncio
    async def test_crawl_website_handles_exception(self, mock_config, mock_orchestrator):
        """Test that crawl_website handles exceptions gracefully."""
        mock_orchestrator.scrape = AsyncMock(side_effect=Exception("Generic error"))

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import crawl_website

            result = await crawl_website(urls='https://example.com')

            assert result['success'] is False
            assert 'Generic error' in result['errors']


# Orchestrator Singleton Tests

class TestOrchestratorSingleton:
    """Tests for orchestrator singleton management."""

    @pytest.mark.asyncio
    async def test_get_orchestrator_initializes_once(self, mock_config):
        """Test that orchestrator is initialized only once."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions._orchestrator_instance', None), \
             patch('engines.crawl4ai_pkg.functions.ScrapingOrchestrator') as MockOrch:

            mock_orch = AsyncMock()
            mock_orch.initialize = AsyncMock()
            MockOrch.return_value = mock_orch

            from engines import crawl4ai_engine
            # Reset singleton
            crawl4ai_engine._orchestrator_instance = None

            # Get orchestrator twice
            orch1 = await crawl4ai_engine.get_orchestrator()
            orch2 = await crawl4ai_engine.get_orchestrator()

            # Should only create once
            assert MockOrch.call_count == 1
            assert orch1 is orch2

    @pytest.mark.asyncio
    async def test_cleanup_orchestrator(self, mock_config, mock_orchestrator):
        """Test that cleanup_orchestrator properly cleans up."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config):
            from engines import crawl4ai_engine
            from engines.crawl4ai_pkg import functions as _functions

            # Set up the instance on the underlying module that owns the global
            _functions._orchestrator_instance = mock_orchestrator

            await crawl4ai_engine.cleanup_orchestrator()

            assert _functions._orchestrator_instance is None
            mock_orchestrator.shutdown.assert_called_once()


# Crawl4AIEngine Class Tests

class TestCrawl4AIEngineClass:
    """Tests for the Crawl4AIEngine class."""

    @pytest.mark.asyncio
    async def test_engine_initialization(self, mock_config, mock_orchestrator):
        """Test engine initialization."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()
            assert engine.is_initialized is False

            result = await engine.initialize()

            assert result is True
            assert engine.is_initialized is True

    @pytest.mark.asyncio
    async def test_engine_scrape_single(self, mock_config, mock_orchestrator, mock_scraping_result, sample_scrape_request):
        """Test engine scrape_single method."""
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()
            await engine.initialize()

            result = await engine.scrape_single(sample_scrape_request)

            assert result is not None
            # Verify the orchestrator was actually called with the right URL
            mock_orchestrator.scrape.assert_called_once()
            call_args = mock_orchestrator.scrape.call_args
            request_arg = call_args[0][0]
            assert request_arg.urls == 'https://example.com/boat/123'

    @pytest.mark.asyncio
    async def test_engine_scrape_single_missing_url(self, mock_config, mock_orchestrator):
        """Test engine scrape_single with missing URL."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()
            await engine.initialize()

            request = Mock()
            request.url = ''

            result = await engine.scrape_single(request)

            # Should return error response - check both possible return types
            if isinstance(result, dict):
                assert result['success'] is False
            else:
                assert result.success is False

    @pytest.mark.asyncio
    async def test_engine_session_management(self, mock_config, mock_orchestrator):
        """Test engine session create and destroy."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()
            await engine.initialize()

            # Create session
            result = await engine.create_session(
                session_id='test-session-1',
                config={'scraper_id': 1, 'target_url': 'https://example.com'}
            )
            assert result is True
            assert engine.get_session_count() == 1

            # Get session info
            info = engine.get_session_info('test-session-1')
            assert info is not None
            assert info['id'] == 'test-session-1'

            # Destroy session
            result = await engine.destroy_session('test-session-1')
            assert result is True
            assert engine.get_session_count() == 0

    @pytest.mark.asyncio
    async def test_engine_destroy_nonexistent_session(self, mock_config, mock_orchestrator):
        """Test destroying a nonexistent session returns False."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()

            result = await engine.destroy_session('nonexistent-session')

            assert result is False

    @pytest.mark.asyncio
    async def test_engine_close(self, mock_config, mock_orchestrator):
        """Test engine close cleans up properly."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator), \
             patch('engines.crawl4ai_pkg.functions.cleanup_orchestrator', new_callable=AsyncMock) as mock_cleanup:

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()
            await engine.initialize()

            # Create a session
            await engine.create_session('test', {'scraper_id': 1})

            await engine.close()

            assert engine.is_initialized is False
            assert engine.get_session_count() == 0


# Engine Status Tests

class TestEngineStatus:
    """Tests for engine status reporting."""

    @pytest.mark.asyncio
    async def test_get_engine_status_initialized(self, mock_config, mock_orchestrator):
        """Test get_engine_status when orchestrator is initialized."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions._orchestrator_instance', mock_orchestrator):

            from engines.crawl4ai_engine import get_engine_status

            status = await get_engine_status()

            assert status['status'] == 'healthy'

    @pytest.mark.asyncio
    async def test_get_engine_status_not_initialized(self, mock_config):
        """Test get_engine_status when orchestrator is not initialized."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions._orchestrator_instance', None):

            from engines.crawl4ai_engine import get_engine_status

            status = await get_engine_status()

            assert status['status'] == 'not_initialized'

    @pytest.mark.asyncio
    async def test_get_engine_status_handles_error(self, mock_config, mock_orchestrator):
        """Test get_engine_status handles errors gracefully."""
        mock_orchestrator.get_orchestrator_status = AsyncMock(side_effect=Exception("Status error"))

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions._orchestrator_instance', mock_orchestrator):

            from engines.crawl4ai_engine import get_engine_status

            status = await get_engine_status()

            assert status['status'] == 'error'
            assert 'Status error' in status['error']


# Website Analysis Tests

class TestWebsiteAnalysis:
    """Tests for website architecture analysis."""

    @pytest.mark.asyncio
    async def test_analyze_website_architecture_success(self, mock_config, mock_orchestrator):
        """Test successful website architecture analysis."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import analyze_website_architecture

            result = await analyze_website_architecture('https://example.com')

            assert result['success'] is True
            assert 'analysis' in result
            assert result['url'] == 'https://example.com'

    @pytest.mark.asyncio
    async def test_analyze_website_architecture_error(self, mock_config, mock_orchestrator):
        """Test website architecture analysis error handling."""
        mock_orchestrator.site_analyzer.analyze_site = AsyncMock(
            side_effect=Exception("Analysis failed")
        )

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import analyze_website_architecture

            result = await analyze_website_architecture('https://example.com')

            assert result['success'] is False
            assert 'Analysis failed' in result['error']


# Deep Crawl Tests

class TestDeepCrawl:
    """Tests for deep crawling functionality."""

    @pytest.mark.asyncio
    async def test_deep_crawl_uses_increased_limits(self, mock_config, mock_orchestrator):
        """Test that deep crawl uses increased max_pages and max_depth."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import deep_crawl_site

            await deep_crawl_site(base_url='https://example.com')

            call_args = mock_orchestrator.scrape.call_args
            request = call_args[0][0]

            # Deep crawl should have max_pages = default * 2
            # and max_depth = default + 2
            assert request.max_pages == 100  # 50 * 2
            assert request.max_depth == 5    # 3 + 2

    @pytest.mark.asyncio
    async def test_deep_crawl_result_format(self, mock_config, mock_orchestrator, mock_scraping_result):
        """Test deep crawl result format."""
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import deep_crawl_site

            result = await deep_crawl_site(base_url='https://example.com')

            assert result['success'] is True
            assert isinstance(result['results'], list)
            assert isinstance(result['coverage_stats'], dict)
            assert result['metadata']['crawl_type'] == 'deep_crawl'


# Global Engine Instance Tests

class TestGlobalEngineInstance:
    """Tests for global engine instance management."""

    def test_get_crawl4ai_engine_returns_singleton(self, mock_config):
        """Test that get_crawl4ai_engine returns a singleton."""
        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.engine._engine_instance', None):

            from engines import crawl4ai_engine
            crawl4ai_engine._engine_instance = None

            engine1 = crawl4ai_engine.get_crawl4ai_engine()
            engine2 = crawl4ai_engine.get_crawl4ai_engine()

            assert engine1 is engine2


# Data Type Detection Tests

class TestDataTypeDetection:
    """Tests for data type detection in Crawl4AIEngine.scrape_single."""

    @pytest.mark.asyncio
    async def test_boat_discovery_data_type(self, mock_config, mock_orchestrator, mock_scraping_result):
        """Test that boat_discovery data type triggers sailboat discovery mode."""
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()
            await engine.initialize()

            request = Mock()
            request.url = 'https://example.com/boats'
            request.config = None
            request.run_id = None
            request.scraper_id = None
            request.data_type = 'boat_discovery'
            request.discovery_config = None

            await engine.scrape_single(request)

            # Should have called sailboat_discovery internally
            # which uses SAILBOAT_DISCOVERY mode
            call_args = mock_orchestrator.scrape.call_args
            request_arg = call_args[0][0]
            from engines.scraping_orchestrator import ScrapingMode
            assert request_arg.mode == ScrapingMode.SAILBOAT_DISCOVERY

    @pytest.mark.asyncio
    async def test_general_data_type_uses_single_url(self, mock_config, mock_orchestrator, mock_scraping_result):
        """Test that general data type uses single URL mode."""
        mock_orchestrator.scrape = AsyncMock(return_value=mock_scraping_result)

        with patch('engines.crawl4ai_pkg.functions._config', mock_config), \
             patch('engines.crawl4ai_pkg.functions.get_orchestrator', return_value=mock_orchestrator):

            from engines.crawl4ai_engine import Crawl4AIEngine

            engine = Crawl4AIEngine()
            await engine.initialize()

            request = Mock()
            request.url = 'https://example.com/page'
            request.config = None
            request.run_id = None
            request.scraper_id = None
            request.data_type = 'general'
            request.discovery_config = None

            await engine.scrape_single(request)

            call_args = mock_orchestrator.scrape.call_args
            request_arg = call_args[0][0]
            from engines.scraping_orchestrator import ScrapingMode
            assert request_arg.mode == ScrapingMode.SINGLE_URL
