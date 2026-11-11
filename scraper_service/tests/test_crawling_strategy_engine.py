"""
tests for the CrawlingStrategyEngine module.

Tests cover:
1. Initialization and strategy configurations
2. Strategy enum and error class
3. Optimal strategy selection
4. Strategy configuration customization
5. Strategy execution
6. Success criteria validation
7. Performance tracking
8. Fallback and retry behavior
9. Adaptive threshold adjustment
10. Performance report and recommendations
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, Mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.crawling_strategy_engine import (
    CrawlingStrategyEngine,
    CrawlingStrategy,
    CrawlingStrategyError,
)


# Fixtures

@pytest.fixture
def engine():
    """Create a fresh CrawlingStrategyEngine for each test."""
    return CrawlingStrategyEngine()


@pytest.fixture
def engine_with_analyzer():
    """Create engine with mock site analyzer."""
    mock_analyzer = AsyncMock()
    mock_analyzer.analyze_site_comprehensively = AsyncMock(return_value={
        'site_structure': {'site_type': 'boat_marketplace'},
        'crawling_requirements': {'javascript_required': True},
        'recommended_strategies': {'primary_strategy': 'javascript_enabled'},
        'quality_assessment': {'overall_score': 0.7},
    })
    return CrawlingStrategyEngine(site_analyzer=mock_analyzer)


@pytest.fixture
def mock_crawler_session():
    """Create a mock crawler session."""
    session = AsyncMock()
    result = Mock()
    result.markdown = 'Boat listing content ' * 100
    result.cleaned_html = '<html>' + 'content ' * 500 + '</html>'
    result.html = '<html><body>' + 'content ' * 500 + '</body></html>'
    session.arun = AsyncMock(return_value=result)
    return session


@pytest.fixture
def boat_site_analysis():
    """Provide site analysis for a boat marketplace."""
    return {
        'site_structure': {'site_type': 'boat_marketplace'},
        'crawling_requirements': {
            'javascript_required': True,
            'interaction_required': False,
            'rate_limiting_needed': False,
        },
        'recommended_strategies': {
            'primary_strategy': 'javascript_enabled',
            'fallback_strategies': ['adaptive_extraction', 'basic'],
            'estimated_success_rate': 0.8,
        },
        'quality_assessment': {
            'overall_score': 0.75,
            'data_extraction_potential': 'high',
        },
        'performance_characteristics': {
            'estimated_load_time': 5.0,
        },
        'technical_analysis': {
            'framework_detected': 'react',
        },
    }


# Strategy Enum Tests

class TestCrawlingStrategyEnum:
    """Tests for CrawlingStrategy enum."""

    def test_enum_values(self):
        """Verify all strategy enum values."""
        assert CrawlingStrategy.BASIC.value == "basic"
        assert CrawlingStrategy.JAVASCRIPT_ENABLED.value == "javascript_enabled"
        assert CrawlingStrategy.JS_WITH_INTERACTION.value == "js_with_interaction"
        assert CrawlingStrategy.ADAPTIVE_EXTRACTION.value == "adaptive_extraction"
        assert CrawlingStrategy.AGGRESSIVE_CRAWLING.value == "aggressive_crawling"
        assert CrawlingStrategy.CONSERVATIVE_CRAWLING.value == "conservative_crawling"

    def test_enum_count(self):
        """Verify total number of strategies."""
        assert len(CrawlingStrategy) == 6


# Strategy Error Tests

class TestCrawlingStrategyError:
    """Tests for CrawlingStrategyError exception."""

    def test_error_message(self):
        """Verify error message is set."""
        error = CrawlingStrategyError("test error")
        assert str(error) == "test error"

    def test_error_with_metadata(self):
        """Verify error metadata is stored."""
        error = CrawlingStrategyError(
            "fail", strategy="basic", url="https://example.com",
            errors=["timeout", "parse error"]
        )
        assert error.strategy == "basic"
        assert error.url == "https://example.com"
        assert len(error.errors) == 2

    def test_error_default_errors(self):
        """Verify default empty errors list."""
        error = CrawlingStrategyError("fail")
        assert error.errors == []


# Initialization Tests

class TestEngineInit:
    """Tests for CrawlingStrategyEngine initialization."""

    def test_init_strategy_configs(self, engine):
        """Verify all strategies have configurations."""
        for strategy in CrawlingStrategy:
            assert strategy.value in engine.strategy_configs

    def test_init_basic_config(self, engine):
        """Verify basic strategy config values."""
        config = engine.strategy_configs['basic']
        assert config['js_enabled'] is False
        assert config['timeout_ms'] == 30000
        assert config['retry_attempts'] == 2

    def test_init_aggressive_config(self, engine):
        """Verify aggressive strategy config values."""
        config = engine.strategy_configs['aggressive_crawling']
        assert config['js_enabled'] is True
        assert config['timeout_ms'] == 180000
        assert config['retry_attempts'] == 5
        assert config['proxy_rotation'] is True

    def test_init_performance_metrics(self, engine):
        """Verify initial performance metrics are zeroed."""
        assert engine.performance_metrics['strategies_executed'] == 0
        assert engine.performance_metrics['successful_extractions'] == 0
        assert engine.performance_metrics['average_response_time'] == 0

    def test_init_empty_performance_tracking(self, engine):
        """Verify strategy performance tracking starts empty."""
        assert engine.strategy_performance == {}
        assert engine.active_strategies == {}


# Optimal Strategy Selection Tests

class TestSelectOptimalStrategy:
    """Tests for select_optimal_strategy method."""

    @pytest.mark.asyncio
    async def test_select_basic_without_analysis(self, engine):
        """Verify basic strategy when no analysis available."""
        result = await engine.select_optimal_strategy('https://example.com')
        assert result['strategy'] == 'basic'
        assert result['confidence'] < 0.5

    @pytest.mark.asyncio
    async def test_select_from_site_analysis(self, engine, boat_site_analysis):
        """Verify strategy is selected from site analysis recommendations."""
        result = await engine.select_optimal_strategy(
            'https://yachtworld.com', boat_site_analysis
        )
        assert result['strategy'] == 'javascript_enabled'
        assert result['confidence'] > 0.5

    @pytest.mark.asyncio
    async def test_select_avoids_failed_strategies(self, engine, boat_site_analysis):
        """Verify failed strategies are avoided."""
        previous = [{'strategy': 'javascript_enabled', 'success': False}]
        result = await engine.select_optimal_strategy(
            'https://yachtworld.com', boat_site_analysis, previous
        )
        assert result['strategy'] != 'javascript_enabled'

    @pytest.mark.asyncio
    async def test_select_aggressive_when_all_fail(self, engine, boat_site_analysis):
        """Verify aggressive strategy when all standard strategies fail."""
        previous = [
            {'strategy': 'javascript_enabled', 'success': False},
            {'strategy': 'adaptive_extraction', 'success': False},
            {'strategy': 'basic', 'success': False},
        ]
        result = await engine.select_optimal_strategy(
            'https://yachtworld.com', boat_site_analysis, previous
        )
        assert result['strategy'] in ('aggressive_crawling', 'conservative_crawling')

    @pytest.mark.asyncio
    async def test_select_returns_config(self, engine, boat_site_analysis):
        """Verify strategy config is included in result."""
        result = await engine.select_optimal_strategy(
            'https://yachtworld.com', boat_site_analysis
        )
        assert 'config' in result
        assert 'timeout_ms' in result['config']

    @pytest.mark.asyncio
    async def test_select_returns_fallbacks(self, engine, boat_site_analysis):
        """Verify fallback strategies are included."""
        result = await engine.select_optimal_strategy(
            'https://yachtworld.com', boat_site_analysis
        )
        assert 'fallback_strategies' in result

    @pytest.mark.asyncio
    async def test_select_handles_exception_gracefully(self, engine):
        """Verify basic strategy returned on exception."""
        result = await engine.select_optimal_strategy(
            'https://example.com',
            site_analysis={'bad': 'data'}
        )
        assert result['strategy'] is not None
        assert 'config' in result


# Strategy Configuration Customization Tests

class TestCustomizeStrategyConfig:
    """Tests for _customize_strategy_config method."""

    @pytest.mark.asyncio
    async def test_customize_js_requirement(self, engine):
        """Verify JS is enabled when required by analysis."""
        base = engine.strategy_configs['basic'].copy()
        analysis = {'crawling_requirements': {'javascript_required': True}, 'performance_characteristics': {}, 'technical_analysis': {}}
        result = await engine._customize_strategy_config(base, analysis, 'https://example.com')
        assert result['js_enabled'] is True

    @pytest.mark.asyncio
    async def test_customize_rate_limiting(self, engine):
        """Verify delay is increased for rate-limited sites."""
        base = engine.strategy_configs['basic'].copy()
        analysis = {'crawling_requirements': {'rate_limiting_needed': True}, 'performance_characteristics': {}, 'technical_analysis': {}}
        result = await engine._customize_strategy_config(base, analysis, 'https://example.com')
        assert result['delay_between_requests'] >= 2.0

    @pytest.mark.asyncio
    async def test_customize_slow_load_increases_timeout(self, engine):
        """Verify timeout increases for slow-loading sites."""
        base = engine.strategy_configs['basic'].copy()
        original_timeout = base['timeout_ms']
        analysis = {'crawling_requirements': {}, 'performance_characteristics': {'estimated_load_time': 15.0}, 'technical_analysis': {}}
        result = await engine._customize_strategy_config(base, analysis, 'https://example.com')
        assert result['timeout_ms'] > original_timeout

    @pytest.mark.asyncio
    async def test_customize_fast_load_decreases_timeout(self, engine):
        """Verify timeout decreases for fast-loading sites."""
        base = engine.strategy_configs['javascript_enabled'].copy()
        original_timeout = base['timeout_ms']
        analysis = {'crawling_requirements': {}, 'performance_characteristics': {'estimated_load_time': 1.0}, 'technical_analysis': {}}
        result = await engine._customize_strategy_config(base, analysis, 'https://example.com')
        assert result['timeout_ms'] < original_timeout

    @pytest.mark.asyncio
    async def test_customize_interaction_required(self, engine):
        """Verify interaction enables bypass_cache."""
        base = engine.strategy_configs['basic'].copy()
        analysis = {'crawling_requirements': {'interaction_required': True, 'scroll_strategy': 'infinite_scroll'}, 'performance_characteristics': {}, 'technical_analysis': {}}
        result = await engine._customize_strategy_config(base, analysis, 'https://example.com')
        assert result['bypass_cache'] is True
        assert result['interaction_required'] is True


# Strategy Execution Tests

class TestExecuteStrategy:
    """Tests for execute_strategy method."""

    @pytest.mark.asyncio
    async def test_execute_no_session(self, engine):
        """Verify error when no crawler session provided."""
        result = await engine.execute_strategy('https://example.com', {'strategy': 'basic'})
        assert result['success'] is False
        assert 'No crawler session' in result['errors'][0]

    @pytest.mark.asyncio
    async def test_execute_with_session(self, engine, mock_crawler_session):
        """Verify successful execution with crawler session."""
        config = {**engine.strategy_configs['basic'], 'strategy': 'basic'}
        result = await engine.execute_strategy('https://example.com', config, mock_crawler_session)
        assert result['success'] is True
        assert result['content'] is not None

    @pytest.mark.asyncio
    async def test_execute_updates_metrics(self, engine, mock_crawler_session):
        """Verify performance metrics are updated after execution."""
        config = {**engine.strategy_configs['basic'], 'strategy': 'basic'}
        await engine.execute_strategy('https://example.com', config, mock_crawler_session)
        assert engine.performance_metrics['strategies_executed'] == 1

    @pytest.mark.asyncio
    async def test_execute_tracks_time(self, engine, mock_crawler_session):
        """Verify execution time is tracked."""
        config = {**engine.strategy_configs['basic'], 'strategy': 'basic'}
        result = await engine.execute_strategy('https://example.com', config, mock_crawler_session)
        assert 'execution_time_seconds' in result['performance']
        assert result['performance']['execution_time_seconds'] >= 0


# Success Criteria Validation Tests

class TestValidateSuccessCriteria:
    """Tests for _validate_success_criteria method."""

    def test_validate_passes_with_sufficient_content(self, engine):
        """Verify validation passes when content meets criteria."""
        crawl = Mock()
        crawl.markdown = 'x' * 200
        crawl.cleaned_html = 'x' * 200
        crawl.html = '<html><body>' + 'x' * 200 + '</body></html>'
        criteria = {'min_content_length': 100, 'required_elements': ['body']}
        result = engine._validate_success_criteria(crawl, criteria)
        assert result['success'] is True

    def test_validate_fails_with_short_content(self, engine):
        """Verify validation fails when content is too short."""
        crawl = Mock()
        crawl.markdown = 'short'
        crawl.cleaned_html = 'short'
        crawl.html = '<html><body>short</body></html>'
        criteria = {'min_content_length': 1000}
        result = engine._validate_success_criteria(crawl, criteria)
        assert result['success'] is False
        assert any('Content too short' in f for f in result['failures'])

    def test_validate_fails_missing_required_element(self, engine):
        """Verify validation fails when required element is missing."""
        crawl = Mock()
        crawl.markdown = 'content'
        crawl.cleaned_html = 'content'
        crawl.html = '<html><div>no body tag</div></html>'
        criteria = {'min_content_length': 0, 'required_elements': ['form']}
        result = engine._validate_success_criteria(crawl, criteria)
        assert result['success'] is False

    def test_validate_empty_criteria(self, engine):
        """Verify validation passes with empty criteria."""
        crawl = Mock()
        result = engine._validate_success_criteria(crawl, {})
        assert result['success'] is True


# Performance Tracking Tests

class TestPerformanceTracking:
    """Tests for strategy performance tracking."""

    def test_update_performance_new_strategy(self, engine):
        """Verify new strategy performance entry is created."""
        result = {'success': True, 'performance': {'execution_time_seconds': 2.5}}
        engine._update_strategy_performance('basic', result)
        perf = engine.strategy_performance['basic']
        assert perf['total_executions'] == 1
        assert perf['successful_executions'] == 1
        assert perf['success_rate'] == 1.0

    def test_update_performance_failed_execution(self, engine):
        """Verify failed execution is tracked."""
        result = {'success': False, 'performance': {'execution_time_seconds': 1.0}}
        engine._update_strategy_performance('basic', result)
        perf = engine.strategy_performance['basic']
        assert perf['successful_executions'] == 0
        assert perf['success_rate'] == 0.0

    def test_update_performance_multiple_executions(self, engine):
        """Verify cumulative performance tracking."""
        engine._update_strategy_performance('basic', {'success': True, 'performance': {'execution_time_seconds': 2.0}})
        engine._update_strategy_performance('basic', {'success': True, 'performance': {'execution_time_seconds': 4.0}})
        engine._update_strategy_performance('basic', {'success': False, 'performance': {'execution_time_seconds': 1.0}})
        perf = engine.strategy_performance['basic']
        assert perf['total_executions'] == 3
        assert perf['successful_executions'] == 2
        assert abs(perf['success_rate'] - 2/3) < 0.01


# Confidence Calculation Tests

class TestConfidenceCalculation:
    """Tests for strategy confidence calculation."""

    def test_confidence_decreases_with_failures(self, engine):
        """Verify confidence drops with failed strategies."""
        analysis = {'quality_assessment': {}, 'crawling_requirements': {}}
        conf0 = engine._calculate_strategy_confidence('basic', analysis, [])
        conf2 = engine._calculate_strategy_confidence('basic', analysis, ['a', 'b'])
        assert conf2 < conf0

    def test_confidence_basic_non_js_site(self, engine):
        """Verify basic strategy confidence is higher for non-JS sites."""
        analysis = {
            'quality_assessment': {'overall_score': 0.7},
            'crawling_requirements': {'javascript_required': False},
        }
        conf = engine._calculate_strategy_confidence('basic', analysis, [])
        assert conf > 0.7

    def test_confidence_basic_js_site_penalty(self, engine):
        """Verify basic strategy confidence is lowered for JS sites."""
        analysis = {
            'quality_assessment': {'overall_score': 0.7},
            'crawling_requirements': {'javascript_required': True},
        }
        conf = engine._calculate_strategy_confidence('basic', analysis, [])
        assert conf < 0.7

    def test_confidence_clamped_to_bounds(self, engine):
        """Verify confidence is clamped between 0.1 and 1.0."""
        analysis = {'quality_assessment': {}, 'crawling_requirements': {}}
        conf = engine._calculate_strategy_confidence('basic', analysis, ['a'] * 20)
        assert conf >= 0.1
        assert conf <= 1.0


# Strategy Reasoning Tests

class TestStrategyReasoning:
    """Tests for strategy reasoning generation."""

    def test_reasoning_includes_site_type(self, engine, boat_site_analysis):
        """Verify reasoning mentions site type."""
        reasoning = engine._generate_strategy_reasoning('basic', boat_site_analysis, [])
        assert 'boat_marketplace' in reasoning

    def test_reasoning_includes_js_requirement(self, engine, boat_site_analysis):
        """Verify reasoning mentions JavaScript requirement."""
        reasoning = engine._generate_strategy_reasoning('javascript_enabled', boat_site_analysis, [])
        assert 'JavaScript' in reasoning

    def test_reasoning_includes_failed_strategies(self, engine, boat_site_analysis):
        """Verify reasoning mentions failed strategies."""
        reasoning = engine._generate_strategy_reasoning('basic', boat_site_analysis, ['js_enabled'])
        assert 'failed' in reasoning.lower()

    def test_reasoning_aggressive_strategy(self, engine, boat_site_analysis):
        """Verify reasoning for aggressive strategy."""
        reasoning = engine._generate_strategy_reasoning('aggressive_crawling', boat_site_analysis, [])
        assert 'aggressive' in reasoning.lower()


# Execute With Fallback Tests

class TestExecuteWithFallback:
    """Tests for execute_with_fallback method."""

    @pytest.mark.asyncio
    async def test_execute_with_fallback_success(self, engine, mock_crawler_session, boat_site_analysis):
        """Verify successful execution on first attempt."""
        result = await engine.execute_with_fallback(
            'https://example.com',
            site_analysis=boat_site_analysis,
            crawler_session=mock_crawler_session
        )
        assert result['success'] is True
        assert result['total_attempts'] == 1

    @pytest.mark.asyncio
    async def test_execute_with_fallback_raises_on_all_failures(self, engine, boat_site_analysis):
        """Verify CrawlingStrategyError raised when all attempts fail."""
        session = AsyncMock()
        session.arun = AsyncMock(return_value=None)

        with pytest.raises(CrawlingStrategyError):
            await engine.execute_with_fallback(
                'https://example.com',
                site_analysis=boat_site_analysis,
                crawler_session=session,
                max_attempts=2
            )

    @pytest.mark.asyncio
    async def test_execute_with_fallback_no_session(self, engine, boat_site_analysis):
        """Verify failure when no crawler session provided."""
        with pytest.raises(CrawlingStrategyError):
            await engine.execute_with_fallback(
                'https://example.com',
                site_analysis=boat_site_analysis,
                max_attempts=1
            )


# Performance Report Tests

class TestPerformanceReport:
    """Tests for performance report generation."""

    def test_report_structure(self, engine):
        """Verify report has all expected sections."""
        report = engine.get_strategy_performance_report()
        assert 'overall_metrics' in report
        assert 'strategy_performance' in report
        assert 'best_performing_strategy' in report
        assert 'recommendations' in report

    def test_best_performing_strategy_none_initially(self, engine):
        """Verify no best strategy when no data."""
        assert engine._get_best_performing_strategy() is None

    def test_best_performing_strategy_with_data(self, engine):
        """Verify best strategy selection with data."""
        engine.strategy_performance['basic'] = {
            'total_executions': 10, 'successful_executions': 9,
            'total_time': 20, 'average_time': 2.0, 'success_rate': 0.9
        }
        engine.strategy_performance['aggressive_crawling'] = {
            'total_executions': 10, 'successful_executions': 5,
            'total_time': 50, 'average_time': 5.0, 'success_rate': 0.5
        }
        best = engine._get_best_performing_strategy()
        assert best == 'basic'

    def test_recommendations_low_success_rate(self, engine):
        """Verify recommendations for low success rate."""
        engine.performance_metrics['strategies_executed'] = 10
        engine.performance_metrics['successful_extractions'] = 3
        recommendations = engine._generate_performance_recommendations()
        assert any('low' in r.lower() for r in recommendations)

    def test_recommendations_no_data(self, engine):
        """Verify recommendations when no data available."""
        recommendations = engine._generate_performance_recommendations()
        assert any('no performance data' in r.lower() for r in recommendations)


# Adaptive Threshold Tests

class TestAdaptiveThreshold:
    """Tests for adaptive threshold adjustment."""

    def test_threshold_no_change_insufficient_data(self, engine):
        """Verify threshold unchanged with insufficient data."""
        result = engine.apply_adaptive_threshold_adjustment(0.7, {'sample_size': 2})
        assert result == 0.7

    def test_threshold_lowered_for_low_success(self, engine):
        """Verify threshold is lowered when success rate is low."""
        result = engine.apply_adaptive_threshold_adjustment(0.7, {
            'success_rate': 0.3, 'average_quality': 0.6, 'sample_size': 10
        })
        assert result < 0.7

    def test_threshold_raised_for_high_quality(self, engine):
        """Verify threshold is raised for consistently high quality."""
        result = engine.apply_adaptive_threshold_adjustment(0.7, {
            'success_rate': 0.85, 'average_quality': 0.9, 'sample_size': 10
        })
        assert result > 0.7

    def test_threshold_clamped_to_bounds(self, engine):
        """Verify threshold stays within 0.3-0.9 range."""
        result_low = engine.apply_adaptive_threshold_adjustment(0.3, {
            'success_rate': 0.1, 'average_quality': 0.1, 'sample_size': 100
        })
        assert result_low >= 0.3

        result_high = engine.apply_adaptive_threshold_adjustment(0.9, {
            'success_rate': 1.0, 'average_quality': 1.0, 'sample_size': 100
        })
        assert result_high <= 0.9

    def test_threshold_empty_performance(self, engine):
        """Verify threshold unchanged for empty performance data."""
        result = engine.apply_adaptive_threshold_adjustment(0.7, {})
        assert result == 0.7


# Crawl Params Preparation Tests

class TestPrepareCrawlParams:
    """Tests for _prepare_crawl_params method."""

    def test_prepare_basic_params(self, engine):
        """Verify basic strategy produces correct params."""
        config = engine.strategy_configs['basic']
        params = engine._prepare_crawl_params(config)
        assert 'page_timeout' in params
        assert params['page_timeout'] == 30000

    def test_prepare_js_params(self, engine):
        """Verify JS strategy includes headless setting."""
        config = engine.strategy_configs['javascript_enabled']
        params = engine._prepare_crawl_params(config)
        assert params.get('headless') is False

    def test_prepare_user_agent_rotation(self, engine):
        """Verify user agent is set when rotation enabled."""
        config = engine.strategy_configs['aggressive_crawling']
        params = engine._prepare_crawl_params(config)
        assert 'user_agent' in params

    def test_prepare_omits_none_values(self, engine):
        """Verify None values are not included in params."""
        config = engine.strategy_configs['basic']
        params = engine._prepare_crawl_params(config)
        assert 'css_selector' not in params

    def test_random_user_agent(self, engine):
        """Verify random user agent returns a valid string."""
        ua = engine._get_random_user_agent()
        assert isinstance(ua, str)
        assert 'Mozilla' in ua


# Script Generation Tests

class TestScriptGeneration:
    """Tests for JavaScript script generation."""

    def test_interaction_script_not_empty(self, engine):
        """Verify interaction script is generated."""
        script = engine._get_interaction_script()
        assert 'scrollTo' in script
        assert 'Load More' in script

    def test_adaptive_script_not_empty(self, engine):
        """Verify adaptive script is generated."""
        script = engine._get_adaptive_script()
        assert 'adaptiveExtraction' in script

    def test_aggressive_script_not_empty(self, engine):
        """Verify aggressive script is generated."""
        script = engine._get_aggressive_script()
        assert 'aggressiveExtraction' in script

    def test_infinite_scroll_script(self, engine):
        """Verify infinite scroll script is generated."""
        script = engine._get_infinite_scroll_script()
        assert 'handleInfiniteScroll' in script

    def test_load_more_script(self, engine):
        """Verify load more script is generated."""
        script = engine._get_load_more_script()
        assert 'handleLoadMoreButtons' in script
