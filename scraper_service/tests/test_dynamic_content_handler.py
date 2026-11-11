"""
tests for the DynamicContentHandler module.

Tests cover:
1. Initialization and default state
2. Pattern detection (infinite scroll, load more, pagination, ajax, lazy loading)
3. Dynamic content handling with crawler session
4. Interaction metrics tracking
5. Complexity score and additional content estimation
6. Content extraction helpers
7. Error handling and edge cases
"""

import pytest
import sys
import os
from unittest.mock import AsyncMock, Mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.dynamic_content_handler import DynamicContentHandler


# Fixtures

@pytest.fixture
def handler():
    """Create a fresh DynamicContentHandler for each test."""
    return DynamicContentHandler()


@pytest.fixture
def html_with_infinite_scroll():
    """HTML content with infinite scroll indicators."""
    return '''
    <html>
    <head><script src="infinite-scroll.min.js"></script></head>
    <body>
        <div class="auto-load">
            <script>
                window.addEventListener('scroll', function() {
                    loadMore();
                });
                $(window).scroll(function() {
                    checkScroll();
                });
            </script>
            <div class="lazy-load-trigger"></div>
        </div>
    </body>
    </html>
    '''


@pytest.fixture
def html_with_load_more():
    """HTML content with load more buttons."""
    return '''
    <html><body>
        <button class="load-more-btn">Load More</button>
        <button>Show More Results</button>
        <a class="show-more" data-action="load">View More Boats</a>
        <div>load more listings here</div>
    </body></html>
    '''


@pytest.fixture
def html_with_pagination():
    """HTML content with pagination."""
    return '''
    <html><body>
        <nav class="pagination">
            <a href="/boats?page=1">1</a>
            <a href="/boats?page=2">2</a>
            <a href="/boats?page=3">Next</a>
            <a>Previous</a>
            <a>»</a>
        </nav>
        <div>Page 1 of 25</div>
        <ul class="pagination">
            <li><a href="/search?page=4">4</a></li>
        </ul>
    </body></html>
    '''


@pytest.fixture
def html_with_ajax():
    """HTML content with AJAX indicators."""
    return '''
    <html><body>
        <script>
            var xhr = new XMLHttpRequest();
            $.ajax({url: '/api/boats'});
            fetch('/api/listings');
            axios.get('/api/data');
            $.get('/endpoint');
        </script>
        <div data-ajax="true" class="dynamic-content">
            Loading...
        </div>
    </body></html>
    '''


@pytest.fixture
def html_with_lazy_loading():
    """HTML content with lazy loading."""
    return '''
    <html><body>
        <img data-src="boat1.jpg" class="lazy" loading="lazy" />
        <img data-src="boat2.jpg" data-lazy="true" />
        <img data-srcset="boat3.jpg 1x, boat3@2x.jpg 2x" />
        <script>
            var observer = new IntersectionObserver(function(entries) {
                entries.forEach(entry => {
                    if (entry.isIntersecting) {
                        entry.target.src = entry.target.dataset.src;
                    }
                });
            });
        </script>
    </body></html>
    '''


@pytest.fixture
def mock_crawl_result():
    """Create a mock crawl result with HTML content."""
    def _create(html='<html><body>test</body></html>'):
        result = Mock()
        result.html = html
        result.markdown = None
        result.cleaned_html = html
        return result
    return _create


@pytest.fixture
def mock_crawler_session():
    """Create a mock crawler session that supports JS evaluation."""
    session = AsyncMock()
    session.evaluate = AsyncMock(return_value={'scrollsPerformed': 5, 'finalHeight': 5000, 'success': True})
    session.get_content = AsyncMock(return_value='<html>final content</html>')
    return session


# Initialization Tests

class TestDynamicContentHandlerInit:
    """Tests for DynamicContentHandler initialization."""

    def test_init_default_interaction_patterns(self, handler):
        """Verify default interaction patterns are defined."""
        assert 'infinite_scroll' in handler.interaction_patterns
        assert 'load_more_button' in handler.interaction_patterns
        assert 'pagination' in handler.interaction_patterns
        assert 'ajax_content' in handler.interaction_patterns
        assert 'lazy_loading' in handler.interaction_patterns

    def test_init_metrics_zeroed(self, handler):
        """Verify interaction metrics start at zero."""
        assert handler.interaction_metrics['total_interactions'] == 0
        assert handler.interaction_metrics['successful_interactions'] == 0
        assert handler.interaction_metrics['content_loaded'] == 0
        assert handler.interaction_metrics['failed_interactions'] == 0

    def test_init_vector_service_stored(self):
        """Verify vector service is stored."""
        mock_vs = Mock()
        h = DynamicContentHandler(vector_service=mock_vs)
        assert h.vector_service is mock_vs

    def test_detection_scripts_are_strings(self, handler):
        """Verify detection scripts return non-empty strings."""
        assert isinstance(handler._get_infinite_scroll_detection_script(), str)
        assert isinstance(handler._get_load_more_detection_script(), str)
        assert isinstance(handler._get_pagination_detection_script(), str)
        assert isinstance(handler._get_ajax_detection_script(), str)
        assert isinstance(handler._get_lazy_loading_detection_script(), str)


# Infinite Scroll Detection Tests

class TestInfiniteScrollDetection:
    """Tests for infinite scroll pattern detection."""

    @pytest.mark.asyncio
    async def test_detect_infinite_scroll_with_indicators(self, handler, html_with_infinite_scroll):
        """Verify infinite scroll is detected from HTML indicators."""
        result = await handler._detect_infinite_scroll(html_with_infinite_scroll)
        assert result['detected'] is True
        assert result['confidence'] > 0.3
        assert len(result['evidence']) > 0

    @pytest.mark.asyncio
    async def test_detect_infinite_scroll_no_indicators(self, handler):
        """Verify no detection for plain HTML without scroll indicators."""
        plain_html = '<html><body><p>Hello world</p></body></html>'
        result = await handler._detect_infinite_scroll(plain_html)
        assert result['detected'] is False
        assert result['confidence'] == 0

    @pytest.mark.asyncio
    async def test_detect_infinite_scroll_js_handlers(self, handler):
        """Verify scroll event handlers boost confidence."""
        html = '<script>window.addEventListener("scroll", handler);</script>'
        result = await handler._detect_infinite_scroll(html)
        assert result['confidence'] > 0

    @pytest.mark.asyncio
    async def test_detect_infinite_scroll_libraries(self, handler):
        """Verify infinite scroll library references boost confidence."""
        html = '<script src="infinite-scroll.min.js"></script><link rel="stylesheet" href="masonry.css">'
        result = await handler._detect_infinite_scroll(html)
        assert result['confidence'] > 0


# Load More Button Detection Tests

class TestLoadMoreDetection:
    """Tests for load more button pattern detection."""

    @pytest.mark.asyncio
    async def test_detect_load_more_buttons(self, handler, html_with_load_more):
        """Verify load more buttons are detected."""
        result = await handler._detect_load_more_buttons(html_with_load_more)
        assert result['detected'] is True
        assert result['confidence'] > 0.2
        assert len(result['evidence']) > 0

    @pytest.mark.asyncio
    async def test_detect_no_load_more(self, handler):
        """Verify no detection when no load more buttons present."""
        html = '<html><body><p>Static content</p></body></html>'
        result = await handler._detect_load_more_buttons(html)
        assert result['detected'] is False

    @pytest.mark.asyncio
    async def test_detect_load_more_text_patterns(self, handler):
        """Verify text-based load more patterns are detected."""
        html = '<div>see more results here and load additional boats</div>'
        result = await handler._detect_load_more_buttons(html)
        assert result['confidence'] > 0


# Pagination Detection Tests

class TestPaginationDetection:
    """Tests for pagination pattern detection."""

    @pytest.mark.asyncio
    async def test_detect_pagination(self, handler, html_with_pagination):
        """Verify pagination elements are detected."""
        result = await handler._detect_pagination(html_with_pagination)
        assert result['detected'] is True
        assert result['confidence'] > 0.3

    @pytest.mark.asyncio
    async def test_detect_page_numbers(self, handler, html_with_pagination):
        """Verify page numbers are extracted."""
        result = await handler._detect_pagination(html_with_pagination)
        assert 'max_pages' in result['requirements']
        assert result['requirements']['max_pages'] == 25

    @pytest.mark.asyncio
    async def test_detect_no_pagination(self, handler):
        """Verify no detection without pagination elements."""
        html = '<html><body><p>No pages here</p></body></html>'
        result = await handler._detect_pagination(html)
        assert result['detected'] is False


# AJAX Content Detection Tests

class TestAjaxDetection:
    """Tests for AJAX content pattern detection."""

    @pytest.mark.asyncio
    async def test_detect_ajax_content(self, handler, html_with_ajax):
        """Verify AJAX content indicators are detected."""
        result = await handler._detect_ajax_content(html_with_ajax)
        assert result['detected'] is True
        assert result['confidence'] > 0.3

    @pytest.mark.asyncio
    async def test_detect_no_ajax(self, handler):
        """Verify no detection without AJAX indicators."""
        html = '<html><body><p>Static</p></body></html>'
        result = await handler._detect_ajax_content(html)
        assert result['detected'] is False


# Lazy Loading Detection Tests

class TestLazyLoadingDetection:
    """Tests for lazy loading pattern detection."""

    @pytest.mark.asyncio
    async def test_detect_lazy_loading(self, handler, html_with_lazy_loading):
        """Verify lazy loading elements are detected."""
        result = await handler._detect_lazy_loading(html_with_lazy_loading)
        assert result['detected'] is True
        assert result['confidence'] > 0.2
        assert len(result['evidence']) > 0

    @pytest.mark.asyncio
    async def test_detect_intersection_observer(self, handler, html_with_lazy_loading):
        """Verify IntersectionObserver references boost confidence."""
        result = await handler._detect_lazy_loading(html_with_lazy_loading)
        assert any('intersection' in ev.lower() for ev in result['evidence'])

    @pytest.mark.asyncio
    async def test_detect_no_lazy_loading(self, handler):
        """Verify no detection without lazy loading attributes."""
        html = '<img src="loaded.jpg" />'
        result = await handler._detect_lazy_loading(html)
        assert result['detected'] is False


# Full Detection Flow Tests

class TestDetectDynamicContentPatterns:
    """Tests for detect_dynamic_content_patterns (full detection flow)."""

    @pytest.mark.asyncio
    async def test_detect_patterns_full_page(self, handler, html_with_pagination, mock_crawl_result):
        """Verify full detection flow returns structured result."""
        crawl = mock_crawl_result(html_with_pagination)
        result = await handler.detect_dynamic_content_patterns(crawl, 'https://example.com/boats')
        assert 'patterns_detected' in result
        assert 'complexity_score' in result
        assert 'estimated_additional_content' in result
        assert isinstance(result['patterns_detected'], list)

    @pytest.mark.asyncio
    async def test_detect_patterns_empty_content(self, handler):
        """Verify graceful handling when crawl result has no content."""
        crawl = Mock()
        crawl.html = None
        crawl.markdown = None
        crawl.cleaned_html = None
        result = await handler.detect_dynamic_content_patterns(crawl, 'https://example.com')
        assert result['patterns_detected'] == []

    @pytest.mark.asyncio
    async def test_detect_patterns_error_handling(self, handler):
        """Verify error in detection returns error dict."""
        result = await handler.detect_dynamic_content_patterns(None, 'https://example.com')
        # _extract_page_content handles None by returning empty string
        assert 'patterns_detected' in result or 'error' in result


# Dynamic Content Handling Tests

class TestHandleDynamicContent:
    """Tests for handle_dynamic_content method."""

    @pytest.mark.asyncio
    async def test_handle_no_crawler_session(self, handler):
        """Verify error when no crawler session provided."""
        result = await handler.handle_dynamic_content(Mock(), 'https://example.com', {}, crawler_session=None)
        assert 'error' in result

    @pytest.mark.asyncio
    async def test_handle_with_crawler_session(self, handler, mock_crawler_session):
        """Verify handling with crawler session returns results."""
        requirements = {
            'infinite_scroll': {'max_scrolls': 3, 'scroll_delay': 100}
        }
        result = await handler.handle_dynamic_content(
            Mock(), 'https://example.com', requirements, crawler_session=mock_crawler_session
        )
        assert result['success'] is True
        assert len(result['interactions_performed']) > 0
        assert 'performance_metrics' in result

    @pytest.mark.asyncio
    async def test_handle_updates_metrics(self, handler, mock_crawler_session):
        """Verify interaction metrics are updated after handling."""
        requirements = {'infinite_scroll': {'max_scrolls': 2}}
        await handler.handle_dynamic_content(
            Mock(), 'https://example.com', requirements, crawler_session=mock_crawler_session
        )
        assert handler.interaction_metrics['total_interactions'] >= 1

    @pytest.mark.asyncio
    async def test_handle_unknown_interaction_type(self, handler, mock_crawler_session):
        """Verify unknown interaction type is handled gracefully."""
        requirements = {'unknown_type': {'param': 'value'}}
        result = await handler.handle_dynamic_content(
            Mock(), 'https://example.com', requirements, crawler_session=mock_crawler_session
        )
        # Should still complete with success since _get_final_content works
        assert result['success'] is True


# Interaction Strategy Execution Tests

class TestInteractionStrategies:
    """Tests for individual interaction strategy execution."""

    @pytest.mark.asyncio
    async def test_infinite_scroll_with_evaluate(self, handler, mock_crawler_session):
        """Verify infinite scroll strategy uses JS evaluation."""
        result = await handler._handle_infinite_scroll({'max_scrolls': 3, 'scroll_delay': 100}, mock_crawler_session)
        assert result['success'] is True
        assert 'scrolls_performed' in result

    @pytest.mark.asyncio
    async def test_infinite_scroll_without_evaluate(self, handler):
        """Verify graceful failure when session lacks evaluate."""
        session = Mock(spec=[])
        result = await handler._handle_infinite_scroll({'max_scrolls': 3}, session)
        assert result['success'] is False

    @pytest.mark.asyncio
    async def test_load_more_buttons_with_evaluate(self, handler, mock_crawler_session):
        """Verify load more strategy uses JS evaluation."""
        mock_crawler_session.evaluate = AsyncMock(return_value={'buttonsClicked': 3, 'success': True})
        result = await handler._handle_load_more_buttons({'max_clicks': 5, 'click_delay': 100}, mock_crawler_session)
        assert result['success'] is True
        assert result['buttons_clicked'] == 3

    @pytest.mark.asyncio
    async def test_pagination_with_evaluate(self, handler, mock_crawler_session):
        """Verify pagination strategy finds next page links."""
        mock_crawler_session.evaluate = AsyncMock(return_value='https://example.com/boats?page=2')
        result = await handler._handle_pagination({'max_pages': 5}, mock_crawler_session, 'https://example.com/boats')
        assert result['success'] is True

    @pytest.mark.asyncio
    async def test_ajax_content_with_evaluate(self, handler, mock_crawler_session):
        """Verify AJAX strategy monitors requests."""
        mock_crawler_session.evaluate = AsyncMock(return_value={'ajaxRequestCount': 3, 'ajaxCompleteCount': 3, 'success': True})
        result = await handler._handle_ajax_content({'ajax_timeout': 1000}, mock_crawler_session)
        assert result['success'] is True
        assert result['ajax_requests'] == 3

    @pytest.mark.asyncio
    async def test_lazy_loading_with_evaluate(self, handler, mock_crawler_session):
        """Verify lazy loading strategy processes elements."""
        mock_crawler_session.evaluate = AsyncMock(return_value={'elementsProcessed': 10, 'success': True})
        result = await handler._handle_lazy_loading({}, mock_crawler_session)
        assert result['success'] is True
        assert result['elements_processed'] == 10


# Content Extraction Tests

class TestContentExtraction:
    """Tests for content extraction helpers."""

    def test_extract_from_html(self, handler):
        """Verify extraction from html attribute."""
        crawl = Mock()
        crawl.html = '<html>content</html>'
        crawl.markdown = None
        crawl.cleaned_html = None
        assert handler._extract_page_content(crawl) == '<html>content</html>'

    def test_extract_from_markdown(self, handler):
        """Verify extraction from markdown when html absent."""
        crawl = Mock()
        crawl.html = None
        crawl.markdown = '# Title'
        crawl.cleaned_html = None
        assert handler._extract_page_content(crawl) == '# Title'

    def test_extract_from_string(self, handler):
        """Verify extraction from plain string input."""
        assert handler._extract_page_content('raw content') == 'raw content'

    def test_extract_from_empty_returns_empty(self, handler):
        """Verify empty return for unrecognized input."""
        assert handler._extract_page_content(42) == ''


# Complexity and Estimation Tests

class TestComplexityAndEstimation:
    """Tests for complexity scoring and content estimation."""

    def test_complexity_score_empty(self, handler):
        """Verify zero complexity for no detected patterns."""
        result = {'patterns_detected': []}
        assert handler._calculate_complexity_score(result) == 0.0

    def test_complexity_score_single_pattern(self, handler):
        """Verify complexity for single detected pattern."""
        result = {'patterns_detected': [
            {'type': 'pagination', 'confidence': 0.8}
        ]}
        score = handler._calculate_complexity_score(result)
        assert score > 0.0
        assert score <= 1.0

    def test_complexity_score_multiple_patterns(self, handler):
        """Verify complexity increases with more patterns."""
        single = {'patterns_detected': [
            {'type': 'pagination', 'confidence': 0.8}
        ]}
        multiple = {'patterns_detected': [
            {'type': 'pagination', 'confidence': 0.8},
            {'type': 'infinite_scroll', 'confidence': 0.7},
            {'type': 'ajax_content', 'confidence': 0.6},
        ]}
        assert handler._calculate_complexity_score(multiple) > handler._calculate_complexity_score(single)

    def test_estimate_additional_content_empty(self, handler):
        """Verify zero estimate for no patterns."""
        result = {'patterns_detected': []}
        assert handler._estimate_additional_content(result) == 0

    def test_estimate_additional_content_pagination(self, handler):
        """Verify pagination has highest content multiplier."""
        result = {'patterns_detected': [
            {'type': 'pagination', 'confidence': 1.0}
        ]}
        estimate = handler._estimate_additional_content(result)
        assert estimate == 10  # pagination multiplier


# Metrics Tests

class TestInteractionMetrics:
    """Tests for interaction metrics management."""

    def test_get_metrics_initial(self, handler):
        """Verify initial metrics structure."""
        metrics = handler.get_interaction_metrics()
        assert metrics['total_interactions'] == 0
        assert metrics['success_rate'] == 0.0
        assert metrics['most_used_interaction'] == 'none'

    def test_get_metrics_after_interactions(self, handler):
        """Verify metrics after some interactions."""
        handler.interaction_metrics['total_interactions'] = 10
        handler.interaction_metrics['successful_interactions'] = 8
        handler.interaction_metrics['content_loaded'] = 20
        handler.interaction_metrics['interaction_types'] = {'pagination': 6, 'scroll': 4}

        metrics = handler.get_interaction_metrics()
        assert metrics['success_rate'] == 0.8
        assert metrics['most_used_interaction'] == 'pagination'
        assert metrics['average_content_per_interaction'] == 2.5

    def test_reset_metrics(self, handler):
        """Verify metrics reset clears all counters."""
        handler.interaction_metrics['total_interactions'] = 10
        handler.interaction_metrics['successful_interactions'] = 5
        handler.reset_interaction_metrics()
        assert handler.interaction_metrics['total_interactions'] == 0
        assert handler.interaction_metrics['successful_interactions'] == 0
        assert handler.interaction_metrics['interaction_types'] == {}


# Final Content Retrieval Tests

class TestGetFinalContent:
    """Tests for _get_final_content method."""

    @pytest.mark.asyncio
    async def test_get_final_content_with_get_content(self, handler):
        """Verify content retrieval via get_content method."""
        session = AsyncMock()
        session.get_content = AsyncMock(return_value='<html>final</html>')
        result = await handler._get_final_content(session)
        assert result == '<html>final</html>'

    @pytest.mark.asyncio
    async def test_get_final_content_with_page(self, handler):
        """Verify content retrieval via page.content()."""
        session = Mock()
        session.get_content = None
        del session.get_content
        session.page = AsyncMock()
        session.page.content = AsyncMock(return_value='<html>page content</html>')
        result = await handler._get_final_content(session)
        assert result == '<html>page content</html>'

    @pytest.mark.asyncio
    async def test_get_final_content_returns_none_no_methods(self, handler):
        """Verify None returned when session has no content methods."""
        session = Mock(spec=[])
        result = await handler._get_final_content(session)
        assert result is None
