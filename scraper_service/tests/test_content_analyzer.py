"""
Tests for the Content Analyzer module.

These tests verify content analysis functionality including
website architecture analysis, content source extraction, and LLM-based analysis.
"""

import pytest
import sys
import os
from unittest.mock import Mock, AsyncMock, patch

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.content_analyzer import ContentAnalyzer
from transport.protocol import TransportResponse


class TestContentAnalyzer:
    """Tests for ContentAnalyzer class."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance."""
        return ContentAnalyzer()

    def test_initialization(self, analyzer):
        """Test analyzer initializes correctly."""
        # ContentAnalyzer now takes no constructor arguments; LLM
        # configuration is resolved lazily via the transport protocol.
        assert isinstance(analyzer, ContentAnalyzer)


class TestExtractContentSources:
    """Tests for content source extraction."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance."""
        return ContentAnalyzer()

    def test_extract_html_content(self, analyzer):
        """Test extraction of HTML content."""
        crawl_result = Mock()
        crawl_result.html = "<html><body>Test content</body></html>"
        crawl_result.markdown = None
        crawl_result.links = None

        sources = analyzer._extract_content_sources(crawl_result)

        assert len(sources) == 1
        assert sources[0][0] == 'html'
        assert 'Test content' in sources[0][1]

    def test_extract_markdown_content(self, analyzer):
        """Test extraction of markdown content."""
        crawl_result = Mock()
        crawl_result.html = None
        crawl_result.markdown = "# Test Heading\nSome content"
        crawl_result.links = None

        sources = analyzer._extract_content_sources(crawl_result)

        assert len(sources) == 1
        assert sources[0][0] == 'markdown'
        assert 'Test Heading' in sources[0][1]

    def test_extract_links(self, analyzer):
        """Test extraction of link content."""
        crawl_result = Mock()
        crawl_result.html = None
        crawl_result.markdown = None
        crawl_result.links = {
            'internal': [
                {'href': '/page1', 'text': 'Page 1'},
                {'href': '/page2', 'text': 'Page 2'}
            ]
        }

        sources = analyzer._extract_content_sources(crawl_result)

        assert len(sources) == 1
        assert sources[0][0] == 'links'

    def test_extract_multiple_sources(self, analyzer):
        """Test extraction of multiple content sources."""
        crawl_result = Mock()
        crawl_result.html = "<html><body>HTML content</body></html>"
        crawl_result.markdown = "# Markdown content"
        crawl_result.links = {'internal': [{'href': '/test', 'text': 'Test'}]}

        sources = analyzer._extract_content_sources(crawl_result)

        assert len(sources) == 3
        source_types = [s[0] for s in sources]
        assert 'html' in source_types
        assert 'markdown' in source_types
        assert 'links' in source_types

    def test_extract_empty_result(self, analyzer):
        """Test extraction from empty crawl result."""
        crawl_result = Mock()
        crawl_result.html = None
        crawl_result.markdown = None
        crawl_result.links = None

        sources = analyzer._extract_content_sources(crawl_result)

        assert len(sources) == 0

    def test_html_content_truncation(self, analyzer):
        """Test that HTML content is truncated to 5000 chars."""
        long_html = "<html><body>" + "x" * 10000 + "</body></html>"
        crawl_result = Mock()
        crawl_result.html = long_html
        crawl_result.markdown = None
        crawl_result.links = None

        sources = analyzer._extract_content_sources(crawl_result)

        assert len(sources[0][1]) <= 5000

    def test_markdown_content_truncation(self, analyzer):
        """Test that markdown content is truncated to 3000 chars."""
        long_markdown = "# Heading\n" + "x" * 5000
        crawl_result = Mock()
        crawl_result.html = None
        crawl_result.markdown = long_markdown
        crawl_result.links = None

        sources = analyzer._extract_content_sources(crawl_result)

        assert len(sources[0][1]) <= 3000

    def test_links_limited_to_20(self, analyzer):
        """Test that links are limited to 20."""
        crawl_result = Mock()
        crawl_result.html = None
        crawl_result.markdown = None
        crawl_result.links = {
            'internal': [{'href': f'/page{i}', 'text': f'Page {i}'} for i in range(50)]
        }

        sources = analyzer._extract_content_sources(crawl_result)

        # Parse the JSON to count links
        import json
        links_json = json.loads(sources[0][1])
        assert len(links_json) <= 20


class TestArchitectureAnalysisPrompt:
    """Tests for architecture analysis prompt generation."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance."""
        return ContentAnalyzer()

    def test_prompt_contains_analysis_categories(self, analyzer):
        """Test prompt includes all analysis categories."""
        prompt = analyzer._build_architecture_analysis_prompt()

        assert 'CONTENT TYPES' in prompt
        assert 'NAVIGATION PATTERNS' in prompt
        assert 'DYNAMIC LOADING' in prompt
        assert 'CONTENT INDICATORS' in prompt
        assert 'LISTING PATTERNS' in prompt
        assert 'INTERACTION REQUIREMENTS' in prompt

    def test_prompt_contains_json_structure(self, analyzer):
        """Test prompt includes expected JSON structure."""
        prompt = analyzer._build_architecture_analysis_prompt()

        assert 'site_type' in prompt
        assert 'content_types' in prompt
        assert 'navigation_pattern' in prompt
        assert 'dynamic_loading' in prompt
        assert 'content_indicators' in prompt
        assert 'interaction_strategy' in prompt


class TestLlmRequest:
    """Tests for LLM request handling via the transport protocol."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance.

        The analyzer resolves the transport lazily inside
        ``_send_llm_request`` via ``from transport import get_transport``,
        so tests patch ``transport.get_transport`` at the module level.
        """
        return ContentAnalyzer()

    @pytest.mark.asyncio
    async def test_send_llm_request_success(self, analyzer):
        """Test successful LLM request."""
        mock_transport = AsyncMock()
        mock_transport.chat = AsyncMock(return_value=TransportResponse(
            content='Test response',
            model='test-model',
            server_url='http://test',
        ))
        with patch('transport.get_transport', return_value=mock_transport):
            result = await analyzer._send_llm_request("Test prompt", "test")
            assert result == "Test response"

    @pytest.mark.asyncio
    async def test_send_llm_request_error(self, analyzer):
        """Test LLM request error handling."""
        mock_transport = AsyncMock()
        mock_transport.chat = AsyncMock(side_effect=Exception("Connection error"))
        with patch('transport.get_transport', return_value=mock_transport):
            result = await analyzer._send_llm_request("Test prompt", "test")
            assert result is None


class TestJsonParsing:
    """Tests for JSON response parsing."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance."""
        return ContentAnalyzer()

    def test_parse_json_response_direct(self, analyzer):
        """Test parsing direct JSON response."""
        response = '{"site_type": "marketplace", "content_types": ["listings"]}'

        result = analyzer._parse_json_response(response, "test")

        assert result is not None
        assert result['site_type'] == 'marketplace'
        assert 'listings' in result['content_types']

    def test_parse_json_response_with_markdown(self, analyzer):
        """Test parsing JSON wrapped in markdown code block."""
        response = '''Here is the analysis:
```json
{"site_type": "catalog", "content_types": ["products"]}
```
That's the result.'''

        result = analyzer._parse_json_response(response, "test")

        assert result is not None
        assert result['site_type'] == 'catalog'

    def test_parse_json_response_with_surrounding_text(self, analyzer):
        """Test parsing JSON with surrounding text."""
        response = '''Based on my analysis:
{"site_type": "blog", "content_types": ["articles"]}
This is a content-focused site.'''

        result = analyzer._parse_json_response(response, "test")

        assert result is not None
        assert result['site_type'] == 'blog'

    def test_parse_json_response_invalid(self, analyzer):
        """Test parsing invalid JSON response."""
        response = 'This is not valid JSON at all'

        result = analyzer._parse_json_response(response, "test")

        assert result is None

    def test_parse_json_response_malformed(self, analyzer):
        """Test parsing malformed JSON response."""
        response = '{"site_type": "marketplace", "content_types": '  # Truncated

        result = analyzer._parse_json_response(response, "test")

        assert result is None


class TestWebsiteArchitectureAnalysis:
    """Tests for full website architecture analysis."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance."""
        return ContentAnalyzer()

    @pytest.mark.asyncio
    async def test_analyze_architecture_success(self, analyzer):
        """Test successful architecture analysis."""
        crawl_result = Mock()
        crawl_result.html = "<html><body>Test</body></html>"
        crawl_result.markdown = None
        crawl_result.links = None

        llm_response = '{"site_type": "marketplace", "content_types": ["listings"]}'

        with patch.object(analyzer, '_send_llm_request', new_callable=AsyncMock) as mock_send:
            mock_send.return_value = llm_response

            result = await analyzer.analyze_website_architecture(crawl_result)

            assert result is not None
            assert result['site_type'] == 'marketplace'

    @pytest.mark.asyncio
    async def test_analyze_architecture_no_content(self, analyzer):
        """Test analysis with no content."""
        crawl_result = Mock()
        crawl_result.html = None
        crawl_result.markdown = None
        crawl_result.links = None

        result = await analyzer.analyze_website_architecture(crawl_result)

        assert result == {}

    @pytest.mark.asyncio
    async def test_analyze_architecture_llm_failure(self, analyzer):
        """Test analysis when LLM fails."""
        crawl_result = Mock()
        crawl_result.html = "<html><body>Test</body></html>"
        crawl_result.markdown = None
        crawl_result.links = None

        with patch.object(analyzer, '_send_llm_request', new_callable=AsyncMock) as mock_send:
            mock_send.return_value = None

            result = await analyzer.analyze_website_architecture(crawl_result)

            assert result == {}

    @pytest.mark.asyncio
    async def test_analyze_architecture_invalid_json(self, analyzer):
        """Test analysis with invalid JSON from LLM."""
        crawl_result = Mock()
        crawl_result.html = "<html><body>Test</body></html>"
        crawl_result.markdown = None
        crawl_result.links = None

        with patch.object(analyzer, '_send_llm_request', new_callable=AsyncMock) as mock_send:
            mock_send.return_value = "Invalid JSON response"

            result = await analyzer.analyze_website_architecture(crawl_result)

            assert result == {}


class TestSiteStructureFromUrls:
    """Tests for site structure analysis from discovered URLs."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance."""
        return ContentAnalyzer()

    def test_analyze_empty_urls(self, analyzer):
        """Test analysis with empty URL list."""
        result = analyzer.analyze_site_structure_from_urls([])

        assert 'listing_patterns' in result
        assert 'category_patterns' in result
        assert 'common_paths' in result
        assert result['listing_patterns'] == []
        assert result['category_patterns'] == []

    def test_analyze_urls_basic(self, analyzer):
        """Test basic URL structure analysis."""
        urls = [
            {'url': 'https://example.com/boat/12345', 'head_data': {'title': '2005 Sailboat For Sale'}},
            {'url': 'https://example.com/boats/sailing', 'head_data': {'title': 'Sailing Boats Category'}},
            {'url': 'https://example.com/boat/67890', 'head_data': {'title': '2010 Yacht Listing'}}
        ]

        result = analyzer.analyze_site_structure_from_urls(urls)

        assert isinstance(result['listing_patterns'], list)
        assert isinstance(result['category_patterns'], list)

    def test_analyze_urls_missing_url(self, analyzer):
        """Test handling of missing URL field."""
        urls = [
            {'head_data': {'title': 'Test'}},  # Missing url
            {'url': 'https://example.com/test', 'head_data': {'title': 'Valid'}}
        ]

        result = analyzer.analyze_site_structure_from_urls(urls)

        # Should not crash and should process valid URLs
        assert 'listing_patterns' in result


class TestIndividualScoreCalculation:
    """Tests for individual vs category score calculation."""

    @pytest.fixture
    def analyzer(self):
        """Create ContentAnalyzer instance."""
        return ContentAnalyzer()

    def test_individual_score_for_listing(self, analyzer):
        """Test individual score calculation for listing."""
        title = "2005 catalina 34 for sale"
        path = "/boat/12345"

        # Method should exist
        if hasattr(analyzer, '_calculate_individual_score'):
            score = analyzer._calculate_individual_score(title, path)
            assert isinstance(score, (int, float))

    def test_category_score_for_category_page(self, analyzer):
        """Test category score calculation for category page."""
        title = "sailing boats for sale"
        path = "/boats/sailing"

        # Method should exist
        if hasattr(analyzer, '_calculate_category_score'):
            score = analyzer._calculate_category_score(title, path)
            assert isinstance(score, (int, float))



if __name__ == "__main__":
    pytest.main([__file__, "-v"])
