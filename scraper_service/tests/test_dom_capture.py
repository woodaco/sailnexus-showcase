"""
Tests for the DOM Capture module.

These tests verify DOM state capture functionality including:
- DOM state initialization and capture
- Compression algorithms (gzip)
- Base64 encoding/decoding operations
- Metadata extraction (page title, viewport, scroll position)
- Edge cases: empty DOM, large documents, special characters
"""

import pytest
import sys
import os
import base64
import gzip
import json
from unittest.mock import AsyncMock, patch

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.dom_capture import (
    DomCapture,
    get_dom_capture,
    reset_dom_capture,
    capture_html_state,
    capture_page_state,
    inline_external_css,
    _resolve_css_urls,
)


class TestDomCaptureInitialization:
    """Tests for DomCapture dataclass initialization."""

    def test_default_initialization(self):
        """Test DomCapture initializes with default values."""
        capture = DomCapture()

        assert capture.capture_id is None
        assert capture.extraction_capture_id is None
        assert capture.full_html == ""
        assert capture.computed_styles is None
        assert capture.viewport_width == 1920
        assert capture.viewport_height == 1080
        assert capture.scroll_position == {"x": 0, "y": 0}
        assert capture.screenshot_base64 is None
        assert capture.thumbnail_base64 is None
        assert capture.compression_type == "gzip"
        assert capture.original_size == 0
        assert capture.compressed_size == 0
        assert capture.page_title is None
        assert capture.user_agent is None
        assert capture.captured_at is None

    def test_initialization_with_custom_values(self):
        """Test DomCapture initializes with custom values."""
        capture = DomCapture(
            capture_id=123,
            extraction_capture_id=456,
            full_html="<html></html>",
            viewport_width=1280,
            viewport_height=720,
            page_title="Test Page"
        )

        assert capture.capture_id == 123
        assert capture.extraction_capture_id == 456
        assert capture.full_html == "<html></html>"
        assert capture.viewport_width == 1280
        assert capture.viewport_height == 720
        assert capture.page_title == "Test Page"


class TestStartCapture:
    """Tests for the start_capture method."""

    def test_start_capture_basic(self):
        """Test starting a capture with basic HTML."""
        capture = DomCapture()
        html = "<html><body><h1>Test</h1></body></html>"

        capture.start_capture(html)

        assert capture.full_html == html
        assert capture.original_size == len(html.encode('utf-8'))
        assert capture.element_tracker is not None

    def test_start_capture_with_metadata(self):
        """Test starting a capture with metadata."""
        capture = DomCapture()
        html = "<html><body><h1>Test</h1></body></html>"

        capture.start_capture(
            html=html,
            page_title="Test Page Title",
            user_agent="TestAgent/1.0",
            viewport_width=1440,
            viewport_height=900
        )

        assert capture.full_html == html
        assert capture.page_title == "Test Page Title"
        assert capture.user_agent == "TestAgent/1.0"
        assert capture.viewport_width == 1440
        assert capture.viewport_height == 900

    def test_start_capture_unicode_content(self):
        """Test starting a capture with Unicode content."""
        capture = DomCapture()
        html = "<html><body><h1>Unicode: \u00e9\u00e8\u00ea \u4e2d\u6587 \U0001F600</h1></body></html>"

        capture.start_capture(html)

        assert capture.full_html == html
        assert capture.original_size == len(html.encode('utf-8'))

    def test_start_capture_empty_html(self):
        """Test starting a capture with empty HTML."""
        capture = DomCapture()

        capture.start_capture("")

        assert capture.full_html == ""
        assert capture.original_size == 0


class TestSetScreenshot:
    """Tests for the set_screenshot method."""

    def test_set_screenshot_basic(self):
        """Test setting a screenshot."""
        capture = DomCapture()
        screenshot_data = b'\x89PNG\r\n\x1a\n' + b'fake_image_data'

        capture.set_screenshot(screenshot_data)

        assert capture.screenshot_base64 is not None
        decoded = base64.b64decode(capture.screenshot_base64)
        assert decoded == screenshot_data

    def test_set_thumbnail(self):
        """Test setting a thumbnail screenshot."""
        capture = DomCapture()
        thumbnail_data = b'\x89PNG\r\n\x1a\n' + b'thumbnail_data'

        capture.set_screenshot(thumbnail_data, is_thumbnail=True)

        assert capture.thumbnail_base64 is not None
        assert capture.screenshot_base64 is None
        decoded = base64.b64decode(capture.thumbnail_base64)
        assert decoded == thumbnail_data

    def test_set_both_screenshots(self):
        """Test setting both screenshot and thumbnail."""
        capture = DomCapture()
        screenshot_data = b'full_screenshot'
        thumbnail_data = b'thumbnail'

        capture.set_screenshot(screenshot_data, is_thumbnail=False)
        capture.set_screenshot(thumbnail_data, is_thumbnail=True)

        assert capture.screenshot_base64 is not None
        assert capture.thumbnail_base64 is not None
        assert base64.b64decode(capture.screenshot_base64) == screenshot_data
        assert base64.b64decode(capture.thumbnail_base64) == thumbnail_data


class TestCompression:
    """Tests for HTML compression functionality."""

    def test_compress_html_basic(self):
        """Test basic HTML compression."""
        capture = DomCapture()
        html = "<html><body>" + "x" * 1000 + "</body></html>"
        capture.start_capture(html)

        compressed = capture.compress_html(use_annotated=False)

        assert compressed != ""
        assert capture.original_size > 0
        assert capture.compressed_size > 0
        assert capture.compressed_size < capture.original_size

    def test_compress_html_decompresses_correctly(self):
        """Test that compressed HTML can be decompressed."""
        capture = DomCapture()
        html = "<html><body><h1>Test Content</h1></body></html>"
        capture.start_capture(html)

        compressed = capture.compress_html(use_annotated=False)

        # Decompress and verify
        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == html

    def test_compress_empty_html(self):
        """Test compression of empty HTML returns empty string."""
        capture = DomCapture()
        capture.full_html = ""

        compressed = capture.compress_html()

        assert compressed == ""

    def test_compress_html_with_unicode(self):
        """Test compression of HTML with Unicode characters."""
        capture = DomCapture()
        html = "<html><body>\u00e9\u00e8\u00ea \u4e2d\u6587 \U0001F600</body></html>"
        capture.start_capture(html)

        compressed = capture.compress_html(use_annotated=False)

        # Decompress and verify
        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == html

    def test_compress_html_compression_ratio(self):
        """Test that compression achieves meaningful reduction for repetitive content."""
        capture = DomCapture()
        # Highly repetitive content should compress well
        html = "<html><body>" + "<div>Repeated content</div>" * 100 + "</body></html>"
        capture.start_capture(html)

        capture.compress_html(use_annotated=False)

        # Check compression ratio
        compression_ratio = capture.compressed_size / capture.original_size
        assert compression_ratio < 0.5  # Should achieve at least 50% compression

    def test_compress_html_updates_compression_type(self):
        """Test that compression updates the compression type."""
        capture = DomCapture()
        html = "<html><body>Test</body></html>"
        capture.start_capture(html)

        capture.compress_html()

        assert capture.compression_type == "gzip"


class TestCompressIfPresent:
    """Tests for the _compress_if_present helper method."""

    def test_compress_if_present_with_content(self):
        """Test compression of present content."""
        capture = DomCapture()
        content = "body { background: white; }" * 50

        compressed = capture._compress_if_present(content)

        assert compressed is not None
        # Decompress and verify
        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == content

    def test_compress_if_present_with_none(self):
        """Test compression returns None for None input."""
        capture = DomCapture()

        compressed = capture._compress_if_present(None)

        assert compressed is None

    def test_compress_if_present_with_empty_string(self):
        """Test compression returns None for empty string."""
        capture = DomCapture()

        compressed = capture._compress_if_present("")

        assert compressed is None


class TestTrackExtraction:
    """Tests for the track_extraction method."""

    def test_track_extraction_basic(self, sample_html):
        """Test basic extraction tracking."""
        capture = DomCapture()
        capture.start_capture(sample_html)

        extracted_data = {
            "title": "2005 Catalina 34 MkII",
            "price": "$75,000"
        }

        tracked = capture.track_extraction(
            extracted_data=extracted_data,
            stage="llm_extraction",
            step_number=1
        )

        # Should find at least one element
        assert isinstance(tracked, list)

    def test_track_extraction_with_confidence_map(self, sample_html):
        """Test extraction tracking with confidence map."""
        capture = DomCapture()
        capture.start_capture(sample_html)

        extracted_data = {
            "title": "2005 Catalina 34 MkII",
            "price": "$75,000"
        }
        confidence_map = {
            "title": 0.95,
            "price": 0.88
        }

        tracked = capture.track_extraction(
            extracted_data=extracted_data,
            stage="llm_extraction",
            step_number=1,
            confidence_map=confidence_map
        )

        assert isinstance(tracked, list)


class TestToApiPayload:
    """Tests for the to_api_payload method."""

    def test_to_api_payload_basic(self):
        """Test API payload generation."""
        capture = DomCapture()
        html = "<html><body>Test</body></html>"
        capture.start_capture(html, page_title="Test Page")
        capture.extraction_capture_id = 123

        payload = capture.to_api_payload()

        assert payload["extraction_capture_id"] == 123
        assert "full_html_base64" in payload
        assert payload["full_html_base64"] != ""
        assert payload["viewport_width"] == 1920
        assert payload["viewport_height"] == 1080
        assert payload["page_title"] == "Test Page"
        assert payload["compression_type"] == "gzip"
        assert "captured_at" in payload
        assert "extracted_elements" in payload

    def test_to_api_payload_includes_scroll_position(self):
        """Test API payload includes scroll position as JSON."""
        capture = DomCapture()
        capture.start_capture("<html></html>")
        capture.scroll_position = {"x": 100, "y": 200}

        payload = capture.to_api_payload()

        scroll_json = json.loads(payload["scroll_position_json"])
        assert scroll_json["x"] == 100
        assert scroll_json["y"] == 200

    def test_to_api_payload_includes_screenshots(self):
        """Test API payload includes screenshot data."""
        capture = DomCapture()
        capture.start_capture("<html></html>")
        capture.set_screenshot(b"screenshot_data", is_thumbnail=False)
        capture.set_screenshot(b"thumbnail_data", is_thumbnail=True)

        payload = capture.to_api_payload()

        assert payload["screenshot_base64"] is not None
        assert payload["thumbnail_base64"] is not None

    def test_to_api_payload_with_computed_styles(self):
        """Test API payload includes compressed computed styles."""
        capture = DomCapture()
        capture.start_capture("<html></html>")
        capture.computed_styles = "body { margin: 0; }" * 100

        payload = capture.to_api_payload()

        assert payload["computed_styles_base64"] is not None
        # Verify it decompresses correctly
        decoded = base64.b64decode(payload["computed_styles_base64"])
        decompressed = gzip.decompress(decoded).decode('utf-8')
        assert decompressed == capture.computed_styles


class TestGetFlaggedElements:
    """Tests for the get_flagged_elements method."""

    def test_get_flagged_elements_empty(self):
        """Test getting flagged elements when none exist."""
        capture = DomCapture()
        capture.start_capture("<html></html>")

        flagged = capture.get_flagged_elements()

        assert flagged == []

    def test_get_element_count_empty(self):
        """Test element count when no elements tracked."""
        capture = DomCapture()
        capture.start_capture("<html></html>")

        count = capture.get_element_count()

        assert count == 0


class TestGlobalDomCapture:
    """Tests for global DOM capture management functions."""

    def test_get_dom_capture_singleton(self):
        """Test that get_dom_capture returns a singleton."""
        reset_dom_capture()

        capture1 = get_dom_capture()
        capture2 = get_dom_capture()

        assert capture1 is capture2

    def test_reset_dom_capture(self):
        """Test that reset_dom_capture creates new instance."""
        capture1 = get_dom_capture()
        capture1.page_title = "Modified"

        reset_dom_capture()
        capture2 = get_dom_capture()

        assert capture1 is not capture2
        assert capture2.page_title is None


class TestCaptureHtmlState:
    """Tests for the capture_html_state function."""

    @pytest.mark.asyncio
    async def test_capture_html_state_basic(self):
        """Test basic HTML state capture."""
        html = "<html><body><h1>Test</h1></body></html>"

        capture = await capture_html_state(
            html=html,
            extraction_capture_id=123
        )

        assert capture.extraction_capture_id == 123
        assert capture.full_html == html
        assert capture.original_size == len(html.encode('utf-8'))

    @pytest.mark.asyncio
    async def test_capture_html_state_with_metadata(self):
        """Test HTML state capture with metadata."""
        html = "<html><body><h1>Test</h1></body></html>"

        capture = await capture_html_state(
            html=html,
            extraction_capture_id=456,
            page_title="Test Title",
            screenshot_base64="base64_screenshot_data"
        )

        assert capture.extraction_capture_id == 456
        assert capture.page_title == "Test Title"
        assert capture.screenshot_base64 == "base64_screenshot_data"


class TestCapturePageStateAsync:
    """Tests for the async capture_page_state function."""

    @pytest.fixture
    def mock_playwright_page(self):
        """Create a mock Playwright page object."""
        page = AsyncMock()
        page.content = AsyncMock(return_value="<html><body>Test</body></html>")
        page.title = AsyncMock(return_value="Test Page Title")
        page.viewport_size = {"width": 1920, "height": 1080}
        page.evaluate = AsyncMock(return_value={"x": 0, "y": 0})
        page.screenshot = AsyncMock(return_value=b"screenshot_data")
        return page

    @pytest.mark.asyncio
    async def test_capture_page_state_basic(self, mock_playwright_page):
        """Test basic page state capture."""
        capture = await capture_page_state(
            page=mock_playwright_page,
            extraction_capture_id=123
        )

        assert capture.extraction_capture_id == 123
        assert capture.full_html == "<html><body>Test</body></html>"
        assert capture.page_title == "Test Page Title"
        assert capture.viewport_width == 1920
        assert capture.viewport_height == 1080

    @pytest.mark.asyncio
    async def test_capture_page_state_with_screenshot(self, mock_playwright_page):
        """Test page state capture with screenshots."""
        capture = await capture_page_state(
            page=mock_playwright_page,
            extraction_capture_id=123,
            take_screenshot=True
        )

        assert capture.screenshot_base64 is not None
        assert capture.thumbnail_base64 is not None

    @pytest.mark.asyncio
    async def test_capture_page_state_without_screenshot(self, mock_playwright_page):
        """Test page state capture without screenshots."""
        capture = await capture_page_state(
            page=mock_playwright_page,
            extraction_capture_id=123,
            take_screenshot=False
        )

        assert capture.screenshot_base64 is None
        assert capture.thumbnail_base64 is None

    @pytest.mark.asyncio
    async def test_capture_page_state_scroll_position(self, mock_playwright_page):
        """Test page state capture includes scroll position."""
        mock_playwright_page.evaluate = AsyncMock(return_value={"x": 100, "y": 500})

        capture = await capture_page_state(
            page=mock_playwright_page,
            extraction_capture_id=123
        )

        assert capture.scroll_position == {"x": 100, "y": 500}

    @pytest.mark.asyncio
    async def test_capture_page_state_handles_screenshot_error(self, mock_playwright_page):
        """Test page state capture handles screenshot errors gracefully."""
        mock_playwright_page.screenshot = AsyncMock(side_effect=Exception("Screenshot failed"))

        capture = await capture_page_state(
            page=mock_playwright_page,
            extraction_capture_id=123,
            take_screenshot=True
        )

        # Should still capture HTML even if screenshot fails
        assert capture.full_html == "<html><body>Test</body></html>"
        assert capture.screenshot_base64 is None

    @pytest.mark.asyncio
    async def test_capture_page_state_handles_content_error(self, mock_playwright_page):
        """Test page state capture handles content errors gracefully."""
        mock_playwright_page.content = AsyncMock(side_effect=Exception("Content failed"))

        capture = await capture_page_state(
            page=mock_playwright_page,
            extraction_capture_id=123
        )

        # Should return capture with extraction_capture_id set even on error
        assert capture.extraction_capture_id == 123

    @pytest.mark.asyncio
    async def test_capture_page_state_null_viewport(self, mock_playwright_page):
        """Test page state capture handles null viewport."""
        mock_playwright_page.viewport_size = None

        capture = await capture_page_state(
            page=mock_playwright_page,
            extraction_capture_id=123
        )

        # Should use default viewport values
        assert capture.viewport_width == 1920
        assert capture.viewport_height == 1080


class TestEdgeCases:
    """Tests for edge cases and special scenarios."""

    def test_large_html_document(self):
        """Test handling of large HTML documents."""
        capture = DomCapture()
        # Create a large HTML document (1MB+)
        large_content = "<div>" + "x" * 100 + "</div>"
        html = "<html><body>" + large_content * 10000 + "</body></html>"

        capture.start_capture(html)
        compressed = capture.compress_html(use_annotated=False)

        # Should compress successfully
        assert compressed != ""
        assert capture.compressed_size < capture.original_size

    def test_html_with_special_characters(self):
        """Test HTML with special characters."""
        capture = DomCapture()
        html = '<html><body><script>var x = 1 < 2 && 3 > 1;</script><p>&amp;&lt;&gt;</p></body></html>'

        capture.start_capture(html)
        compressed = capture.compress_html(use_annotated=False)

        # Decompress and verify
        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == html

    def test_html_with_null_bytes(self):
        """Test HTML with embedded null bytes."""
        capture = DomCapture()
        html = "<html><body>Content\x00MoreContent</body></html>"

        capture.start_capture(html)
        compressed = capture.compress_html(use_annotated=False)

        # Should handle null bytes
        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == html

    def test_multiple_start_capture_calls(self):
        """Test that multiple start_capture calls replace previous data."""
        capture = DomCapture()

        capture.start_capture("<html>First</html>", page_title="First")
        assert capture.page_title == "First"

        capture.start_capture("<html>Second</html>", page_title="Second")
        assert capture.page_title == "Second"
        assert capture.full_html == "<html>Second</html>"

    def test_html_with_binary_content_reference(self):
        """Test HTML referencing binary content (images, etc.)."""
        capture = DomCapture()
        html = '<html><body><img src="data:image/png;base64,iVBORw0KGgo=" /></body></html>'

        capture.start_capture(html)
        compressed = capture.compress_html(use_annotated=False)

        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == html

    def test_html_with_nested_quotes(self):
        """Test HTML with nested quotes in attributes."""
        capture = DomCapture()
        html = '''<html><body><div onclick="alert('hello')" data-json='{"key": "value"}'>Test</div></body></html>'''

        capture.start_capture(html)
        compressed = capture.compress_html(use_annotated=False)

        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == html


class TestCompressionWithAnnotatedHtml:
    """Tests for compression with annotated HTML (data-sdfi-field attributes)."""

    def test_compress_uses_annotated_html_by_default(self, sample_html):
        """Test that compress_html uses annotated HTML by default when elements exist."""
        capture = DomCapture()
        capture.start_capture(sample_html)

        # Track some elements to generate annotated HTML
        capture.track_extraction(
            extracted_data={"title": "2005 Catalina 34 MkII"},
            stage="test",
            step_number=1
        )

        compressed = capture.compress_html(use_annotated=True)

        assert compressed != ""

    def test_compress_skips_annotated_when_no_elements(self):
        """Test that compress_html uses original HTML when no elements tracked."""
        capture = DomCapture()
        html = "<html><body>Test</body></html>"
        capture.start_capture(html)

        compressed = capture.compress_html(use_annotated=True)

        # Should still compress the original HTML
        decoded = base64.b64decode(compressed)
        decompressed = gzip.decompress(decoded)
        assert decompressed.decode('utf-8') == html


class TestResolveCssUrls:
    """Tests for the _resolve_css_urls helper function."""

    def test_resolves_relative_path(self):
        """Test that relative url() paths are resolved to absolute."""
        css = "body { background: url(../images/bg.png); }"
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert "url(https://example.com/images/bg.png)" in result

    def test_leaves_absolute_urls_unchanged(self):
        """Test that absolute url() references are not modified."""
        css = "body { background: url(https://cdn.example.com/bg.png); }"
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert "url(https://cdn.example.com/bg.png)" in result

    def test_leaves_data_uris_unchanged(self):
        """Test that data: URIs are not modified."""
        css = "body { background: url(data:image/png;base64,abc123); }"
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert "url(data:image/png;base64,abc123)" in result

    def test_handles_quoted_urls(self):
        """Test url() with quoted paths."""
        css = "body { background: url('../images/bg.png'); }"
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert "url('https://example.com/images/bg.png')" in result

    def test_handles_double_quoted_urls(self):
        """Test url() with double-quoted paths."""
        css = 'body { background: url("../images/bg.png"); }'
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert 'url("https://example.com/images/bg.png")' in result

    def test_handles_protocol_relative_urls(self):
        """Test that protocol-relative URLs (//...) are left unchanged."""
        css = "body { background: url(//cdn.example.com/bg.png); }"
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert "url(//cdn.example.com/bg.png)" in result

    def test_resolves_root_relative_path(self):
        """Test root-relative paths like /images/bg.png."""
        css = "body { background: url(/images/bg.png); }"
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert "url(https://example.com/images/bg.png)" in result

    def test_multiple_urls_in_css(self):
        """Test resolving multiple url() references in one CSS file."""
        css = (
            ".a { background: url(../img/a.png); }\n"
            ".b { background: url(../img/b.png); }"
        )
        result = _resolve_css_urls(css, "https://example.com/css/style.css")
        assert "url(https://example.com/img/a.png)" in result
        assert "url(https://example.com/img/b.png)" in result


class TestInlineExternalCss:
    """Tests for the inline_external_css function."""

    def test_replaces_link_with_inline_style(self):
        """Test that a <link> stylesheet is replaced with <style>."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="https://example.com/style.css">'
            '</head><body>Hello</body></html>'
        )
        css_content = "body { color: red; }"

        with patch('extraction.dom_capture._fetch_css', return_value=css_content):
            result = inline_external_css(html)

        assert "<style>" in result
        assert "body { color: red; }" in result
        assert 'rel="stylesheet"' not in result

    def test_resolves_relative_href_with_source_url(self):
        """Test that relative CSS hrefs are resolved using source_url."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="/css/style.css">'
            '</head><body>Hello</body></html>'
        )
        css_content = "body { margin: 0; }"

        with patch('extraction.dom_capture._fetch_css', return_value=css_content) as mock_fetch:
            result = inline_external_css(html, source_url="https://example.com/page.html")

        # Should have called fetch with the resolved URL
        mock_fetch.assert_called_once()
        fetched_url = mock_fetch.call_args[0][0]
        assert fetched_url == "https://example.com/css/style.css"
        assert "<style>" in result

    def test_resolves_url_from_base_tag(self):
        """Test that <base href> is used for URL resolution."""
        html = (
            '<html><head>'
            '<base href="https://cdn.example.com/">'
            '<link rel="stylesheet" href="css/style.css">'
            '</head><body>Hello</body></html>'
        )
        css_content = "h1 { font-size: 24px; }"

        with patch('extraction.dom_capture._fetch_css', return_value=css_content) as mock_fetch:
            result = inline_external_css(html)

        fetched_url = mock_fetch.call_args[0][0]
        assert fetched_url == "https://cdn.example.com/css/style.css"
        assert "<style>" in result

    def test_graceful_degradation_on_fetch_failure(self):
        """Test that failed CSS fetch leaves original <link> in place."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="https://example.com/style.css">'
            '</head><body>Hello</body></html>'
        )

        with patch('extraction.dom_capture._fetch_css', return_value=None):
            result = inline_external_css(html)

        # Original link should still be present
        assert 'href="https://example.com/style.css"' in result
        assert "<style>" not in result

    def test_non_stylesheet_links_untouched(self):
        """Test that <link> tags for icons/preload are not modified."""
        html = (
            '<html><head>'
            '<link rel="icon" href="/favicon.ico">'
            '<link rel="preload" href="/font.woff2" as="font">'
            '</head><body>Hello</body></html>'
        )

        result = inline_external_css(html)

        assert 'rel="icon"' in result
        assert 'rel="preload"' in result
        assert "<style>" not in result

    def test_handles_import_in_css(self):
        """Test that @import url() within CSS is inlined one level deep."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="https://example.com/main.css">'
            '</head><body>Hello</body></html>'
        )
        main_css = '@import url("reset.css");\nbody { color: blue; }'
        reset_css = "* { margin: 0; padding: 0; }"

        def mock_fetch(url, timeout, client):
            if url == "https://example.com/main.css":
                return main_css
            elif url == "https://example.com/reset.css":
                return reset_css
            return None

        with patch('extraction.dom_capture._fetch_css', side_effect=mock_fetch):
            result = inline_external_css(html)

        assert "* { margin: 0; padding: 0; }" in result
        assert "body { color: blue; }" in result

    def test_resolves_css_url_references(self):
        """Test that url() references in fetched CSS are resolved to absolute."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="https://example.com/css/style.css">'
            '</head><body>Hello</body></html>'
        )
        css_content = "body { background: url(../images/bg.png); }"

        with patch('extraction.dom_capture._fetch_css', return_value=css_content):
            result = inline_external_css(html)

        assert "url(https://example.com/images/bg.png)" in result

    def test_no_source_url_absolute_href_still_works(self):
        """Test that absolute CSS hrefs work without source_url."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="https://example.com/style.css">'
            '</head><body>Hello</body></html>'
        )
        css_content = "p { color: green; }"

        with patch('extraction.dom_capture._fetch_css', return_value=css_content):
            result = inline_external_css(html)

        assert "p { color: green; }" in result

    def test_no_source_url_relative_href_skipped(self):
        """Test that relative CSS hrefs are skipped when no source_url given."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="/css/style.css">'
            '</head><body>Hello</body></html>'
        )

        result = inline_external_css(html)

        # Link should remain since we can't resolve it
        assert 'href="/css/style.css"' in result

    def test_empty_html_returns_empty(self):
        """Test that empty HTML returns empty."""
        result = inline_external_css("")
        assert result == ""

    def test_html_without_links_returns_unchanged(self):
        """Test that HTML without <link> tags returns unchanged."""
        html = "<html><head><style>body { color: red; }</style></head><body>Hi</body></html>"
        result = inline_external_css(html)
        assert result == html

    def test_multiple_stylesheets_inlined(self):
        """Test that multiple stylesheet links are all inlined."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="https://example.com/a.css">'
            '<link rel="stylesheet" href="https://example.com/b.css">'
            '</head><body>Hello</body></html>'
        )

        def mock_fetch(url, timeout, client):
            if "a.css" in url:
                return ".a { color: red; }"
            elif "b.css" in url:
                return ".b { color: blue; }"
            return None

        with patch('extraction.dom_capture._fetch_css', side_effect=mock_fetch):
            result = inline_external_css(html)

        assert ".a { color: red; }" in result
        assert ".b { color: blue; }" in result
        assert result.count("<style>") == 2

    def test_protocol_relative_href(self):
        """Test that //cdn.example.com/style.css is handled."""
        html = (
            '<html><head>'
            '<link rel="stylesheet" href="//cdn.example.com/style.css">'
            '</head><body>Hello</body></html>'
        )
        css_content = "body { font-size: 14px; }"

        with patch('extraction.dom_capture._fetch_css', return_value=css_content) as mock_fetch:
            result = inline_external_css(html)

        fetched_url = mock_fetch.call_args[0][0]
        assert fetched_url == "https://cdn.example.com/style.css"
        assert "<style>" in result

    def test_link_with_no_href_ignored(self):
        """Test that <link rel='stylesheet'> without href is ignored."""
        html = (
            '<html><head>'
            '<link rel="stylesheet">'
            '</head><body>Hello</body></html>'
        )
        result = inline_external_css(html)
        assert "<style>" not in result


class TestStartCaptureWithSourceUrl:
    """Tests that start_capture passes source_url to inline_external_css."""

    def test_start_capture_calls_inline_css(self):
        """Test that start_capture calls inline_external_css with source_url."""
        capture = DomCapture()
        html = '<html><head><link rel="stylesheet" href="https://example.com/s.css"></head><body></body></html>'

        with patch('extraction.dom_capture.inline_external_css', return_value=html) as mock_inline:
            capture.start_capture(html, source_url="https://example.com/page.html")

        mock_inline.assert_called_once_with(html, source_url="https://example.com/page.html", cookies=None, user_agent=None)

    def test_start_capture_without_source_url(self):
        """Test that start_capture works without source_url (defaults to None)."""
        capture = DomCapture()
        html = "<html><body>Simple</body></html>"

        with patch('extraction.dom_capture.inline_external_css', return_value=html) as mock_inline:
            capture.start_capture(html)

        mock_inline.assert_called_once_with(html, source_url=None, cookies=None, user_agent=None)


class TestCaptureHtmlStateWithSourceUrl:
    """Tests that capture_html_state passes source_url through."""

    @pytest.mark.asyncio
    async def test_capture_html_state_passes_source_url(self):
        """Test that capture_html_state passes source_url to start_capture."""
        html = "<html><body>Test</body></html>"

        with patch('extraction.dom_capture.inline_external_css', return_value=html) as mock_inline:
            capture = await capture_html_state(
                html=html,
                extraction_capture_id=1,
                source_url="https://sailboatlistings.com/view/12345"
            )

        mock_inline.assert_called_once_with(html, source_url="https://sailboatlistings.com/view/12345", cookies=None, user_agent=None)
        assert capture.extraction_capture_id == 1


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
