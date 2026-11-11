"""
Tests for the MinimalCrawlResult dataclass.

This module provides tests for the crawl_result module, covering:
- MinimalCrawlResult dataclass initialization and defaults
- __post_init__ behavior for computed defaults
- __str__ method behavior
- Field validation and types
- Edge cases with None values, empty strings, and default values
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.crawl_result import MinimalCrawlResult


class TestMinimalCrawlResultInitialization:
    """Tests for MinimalCrawlResult initialization and field defaults."""

    def test_initialization_with_required_fields_only(self):
        """Test creating MinimalCrawlResult with only required fields."""
        result = MinimalCrawlResult(
            url="https://example.com/boat/123",
            html="<html><body>Test content</body></html>"
        )

        assert result.url == "https://example.com/boat/123"
        assert result.html == "<html><body>Test content</body></html>"

    def test_initialization_with_all_fields(self):
        """Test creating MinimalCrawlResult with all fields explicitly set."""
        metadata = {"source": "test", "timestamp": "2024-01-01"}
        result = MinimalCrawlResult(
            url="https://example.com/boat/123",
            html="<html>Raw HTML</html>",
            final_url="https://example.com/boat/123?redirected=true",
            cleaned_html="<html>Cleaned HTML</html>",
            markdown="# Boat Listing\nContent here",
            success=True,
            status_code=200,
            metadata=metadata
        )

        assert result.url == "https://example.com/boat/123"
        assert result.html == "<html>Raw HTML</html>"
        assert result.final_url == "https://example.com/boat/123?redirected=true"
        assert result.cleaned_html == "<html>Cleaned HTML</html>"
        assert result.markdown == "# Boat Listing\nContent here"
        assert result.success is True
        assert result.status_code == 200
        assert result.metadata == metadata

    def test_default_values_set_correctly(self):
        """Test that default values are correctly applied."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        # Check explicit defaults before post_init
        assert result.success is True
        assert result.status_code == 200
        assert result.markdown == ""

    def test_failed_crawl_result(self):
        """Test creating a failed crawl result."""
        result = MinimalCrawlResult(
            url="https://example.com/boat/404",
            html="",
            success=False,
            status_code=404
        )

        assert result.url == "https://example.com/boat/404"
        assert result.success is False
        assert result.status_code == 404


class TestMinimalCrawlResultPostInit:
    """Tests for __post_init__ behavior."""

    def test_final_url_defaults_to_url(self):
        """Test that final_url defaults to url if not provided."""
        result = MinimalCrawlResult(
            url="https://example.com/boat/123",
            html="<html>Test</html>"
        )

        assert result.final_url == result.url
        assert result.final_url == "https://example.com/boat/123"

    def test_final_url_preserved_when_provided(self):
        """Test that final_url is preserved when explicitly provided."""
        result = MinimalCrawlResult(
            url="https://example.com/original",
            html="<html>Test</html>",
            final_url="https://example.com/redirected"
        )

        assert result.final_url == "https://example.com/redirected"
        assert result.final_url != result.url

    def test_cleaned_html_defaults_to_html(self):
        """Test that cleaned_html defaults to html if not provided."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html><body>Content</body></html>"
        )

        assert result.cleaned_html == result.html
        assert result.cleaned_html == "<html><body>Content</body></html>"

    def test_cleaned_html_preserved_when_provided(self):
        """Test that cleaned_html is preserved when explicitly provided."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html><script>alert('x')</script><body>Content</body></html>",
            cleaned_html="<html><body>Content</body></html>"
        )

        assert result.cleaned_html == "<html><body>Content</body></html>"
        assert result.cleaned_html != result.html

    def test_metadata_defaults_with_url(self):
        """Test that metadata defaults include url and source_url."""
        result = MinimalCrawlResult(
            url="https://example.com/boat/456",
            html="<html>Test</html>"
        )

        assert result.metadata is not None
        assert result.metadata["url"] == "https://example.com/boat/456"
        assert result.metadata["source_url"] == "https://example.com/boat/456"

    def test_metadata_preserved_when_provided(self):
        """Test that provided metadata is preserved."""
        custom_metadata = {
            "custom_field": "custom_value",
            "timestamp": "2024-01-15"
        }
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            metadata=custom_metadata
        )

        assert result.metadata == custom_metadata
        assert "custom_field" in result.metadata

    def test_empty_final_url_triggers_default(self):
        """Test that empty string final_url triggers default behavior."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            final_url=""
        )

        assert result.final_url == result.url

    def test_empty_cleaned_html_triggers_default(self):
        """Test that empty string cleaned_html triggers default behavior."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html><body>Raw content</body></html>",
            cleaned_html=""
        )

        assert result.cleaned_html == result.html

    def test_empty_metadata_triggers_default(self):
        """Test that empty dict metadata triggers default behavior."""
        result = MinimalCrawlResult(
            url="https://example.com/boat/789",
            html="<html>Test</html>",
            metadata={}
        )

        assert result.metadata["url"] == "https://example.com/boat/789"
        assert result.metadata["source_url"] == "https://example.com/boat/789"


class TestMinimalCrawlResultStrMethod:
    """Tests for __str__ method behavior."""

    def test_str_returns_html_content(self):
        """Test that __str__ returns the html field."""
        html_content = "<html><body>Boat listing content</body></html>"
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=html_content
        )

        assert str(result) == html_content

    def test_str_with_empty_html(self):
        """Test __str__ with empty html content."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=""
        )

        assert str(result) == ""

    def test_str_with_large_html(self):
        """Test __str__ with large html content."""
        large_html = "<html>" + "x" * 10000 + "</html>"
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=large_html
        )

        assert str(result) == large_html
        assert len(str(result)) == len(large_html)

    def test_str_with_unicode_html(self):
        """Test __str__ with unicode characters in html."""
        unicode_html = "<html><body>Bateau a voile - Prix: 50 000 EUR</body></html>"
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=unicode_html
        )

        assert str(result) == unicode_html

    def test_str_with_special_characters(self):
        """Test __str__ with special characters in html."""
        special_html = '<html><body>Boat "Special" & <custom> chars</body></html>'
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=special_html
        )

        assert str(result) == special_html


class TestMinimalCrawlResultFieldTypes:
    """Tests for field validation and types."""

    def test_url_is_string(self):
        """Test that url field is a string."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        assert isinstance(result.url, str)

    def test_html_is_string(self):
        """Test that html field is a string."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        assert isinstance(result.html, str)

    def test_final_url_is_string(self):
        """Test that final_url field is a string."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        assert isinstance(result.final_url, str)

    def test_cleaned_html_is_string(self):
        """Test that cleaned_html field is a string."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        assert isinstance(result.cleaned_html, str)

    def test_markdown_is_string(self):
        """Test that markdown field is a string."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            markdown="# Title"
        )

        assert isinstance(result.markdown, str)

    def test_success_is_boolean(self):
        """Test that success field is a boolean."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        assert isinstance(result.success, bool)

    def test_status_code_is_integer(self):
        """Test that status_code field is an integer."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        assert isinstance(result.status_code, int)

    def test_metadata_is_dict(self):
        """Test that metadata field is a dictionary."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        assert isinstance(result.metadata, dict)


class TestMinimalCrawlResultEdgeCases:
    """Tests for edge cases with None values, empty strings, and defaults."""

    def test_empty_url_string(self):
        """Test handling of empty url string."""
        result = MinimalCrawlResult(
            url="",
            html="<html>Test</html>"
        )

        assert result.url == ""
        # final_url defaults to url (empty string)
        assert result.final_url == ""

    def test_empty_html_string(self):
        """Test handling of empty html string."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=""
        )

        assert result.html == ""
        # cleaned_html defaults to html (empty string)
        assert result.cleaned_html == ""

    def test_whitespace_only_url(self):
        """Test handling of whitespace-only url."""
        result = MinimalCrawlResult(
            url="   ",
            html="<html>Test</html>"
        )

        assert result.url == "   "
        # Whitespace is truthy, so final_url would be set to whitespace if empty
        # Since url is whitespace (truthy), final_url defaults to url
        assert result.final_url == "   "

    def test_whitespace_only_html(self):
        """Test handling of whitespace-only html."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="   "
        )

        assert result.html == "   "
        assert result.cleaned_html == "   "

    def test_zero_status_code(self):
        """Test handling of zero status code."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            status_code=0
        )

        assert result.status_code == 0

    def test_error_status_codes(self):
        """Test handling of various error status codes."""
        for code in [400, 403, 404, 500, 502, 503]:
            result = MinimalCrawlResult(
                url="https://example.com/boat",
                html="<html>Error</html>",
                success=False,
                status_code=code
            )

            assert result.status_code == code
            assert result.success is False

    def test_success_false_status_code_200(self):
        """Test that success can be False even with status_code 200."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Bot detection page</html>",
            success=False,
            status_code=200
        )

        assert result.success is False
        assert result.status_code == 200

    def test_multiline_html(self):
        """Test handling of multiline html content."""
        multiline_html = """<!DOCTYPE html>
<html>
<head>
    <title>Boat Listing</title>
</head>
<body>
    <h1>2005 Catalina 34</h1>
    <p>Price: $75,000</p>
</body>
</html>"""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=multiline_html
        )

        assert result.html == multiline_html
        assert "\n" in result.html

    def test_html_with_control_characters(self):
        """Test handling of html with control characters."""
        control_html = "<html><body>Tab\there\nNewline\rCarriage</body></html>"
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html=control_html
        )

        assert result.html == control_html
        assert "\t" in result.html
        assert "\n" in result.html
        assert "\r" in result.html


class TestMinimalCrawlResultMetadata:
    """Tests for metadata field behavior."""

    def test_metadata_with_nested_dict(self):
        """Test metadata with nested dictionary."""
        nested_metadata = {
            "url": "https://example.com/boat",
            "headers": {
                "content-type": "text/html",
                "server": "nginx"
            },
            "timing": {
                "dns_lookup": 0.05,
                "connect": 0.1,
                "total": 1.5
            }
        }
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            metadata=nested_metadata
        )

        assert result.metadata["headers"]["content-type"] == "text/html"
        assert result.metadata["timing"]["total"] == 1.5

    def test_metadata_with_list_values(self):
        """Test metadata with list values."""
        list_metadata = {
            "url": "https://example.com/boat",
            "cookies": ["session=abc123", "tracking=xyz"],
            "redirects": ["https://example.com/redirect1", "https://example.com/redirect2"]
        }
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            metadata=list_metadata
        )

        assert len(result.metadata["cookies"]) == 2
        assert len(result.metadata["redirects"]) == 2

    def test_metadata_with_mixed_types(self):
        """Test metadata with mixed value types."""
        mixed_metadata = {
            "url": "https://example.com/boat",
            "attempt": 3,
            "cached": True,
            "response_time": 1.234,
            "tags": ["sailboat", "listing"],
            "error": None
        }
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            metadata=mixed_metadata
        )

        assert result.metadata["attempt"] == 3
        assert result.metadata["cached"] is True
        assert result.metadata["response_time"] == 1.234
        assert result.metadata["error"] is None


class TestMinimalCrawlResultDataclassBehavior:
    """Tests for dataclass-specific behavior."""

    def test_equality_same_values(self):
        """Test that two instances with same values are equal."""
        result1 = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            final_url="https://example.com/boat",
            cleaned_html="<html>Test</html>",
            markdown="",
            success=True,
            status_code=200,
            metadata={"url": "https://example.com/boat", "source_url": "https://example.com/boat"}
        )
        result2 = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>",
            final_url="https://example.com/boat",
            cleaned_html="<html>Test</html>",
            markdown="",
            success=True,
            status_code=200,
            metadata={"url": "https://example.com/boat", "source_url": "https://example.com/boat"}
        )

        assert result1 == result2

    def test_inequality_different_values(self):
        """Test that two instances with different values are not equal."""
        result1 = MinimalCrawlResult(
            url="https://example.com/boat/1",
            html="<html>Test 1</html>"
        )
        result2 = MinimalCrawlResult(
            url="https://example.com/boat/2",
            html="<html>Test 2</html>"
        )

        assert result1 != result2

    def test_repr_contains_class_name(self):
        """Test that repr contains the class name."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        repr_str = repr(result)
        assert "MinimalCrawlResult" in repr_str

    def test_repr_contains_field_values(self):
        """Test that repr contains field values."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Test</html>"
        )

        repr_str = repr(result)
        assert "https://example.com/boat" in repr_str

    def test_fields_are_mutable(self):
        """Test that fields can be modified after creation."""
        result = MinimalCrawlResult(
            url="https://example.com/boat",
            html="<html>Original</html>"
        )

        result.html = "<html>Modified</html>"
        result.success = False

        assert result.html == "<html>Modified</html>"
        assert result.success is False


class TestMinimalCrawlResultIntegration:
    """Integration tests simulating real-world usage patterns."""

    def test_typical_successful_crawl(self, sample_html):
        """Test typical successful crawl result using sample_html fixture."""
        result = MinimalCrawlResult(
            url="https://example.com/boat/12345",
            html=sample_html,
            final_url="https://example.com/boat/12345",
            cleaned_html=sample_html,
            success=True,
            status_code=200,
            metadata={
                "url": "https://example.com/boat/12345",
                "source_url": "https://example.com/boat/12345",
                "crawl_timestamp": "2024-01-15T10:30:00Z"
            }
        )

        assert result.success is True
        assert "listing-title" in result.html
        assert "Catalina" in str(result)

    def test_redirect_scenario(self):
        """Test crawl result after URL redirect."""
        result = MinimalCrawlResult(
            url="https://short.url/abc",
            html="<html>Final destination content</html>",
            final_url="https://example.com/boats/sailboat/catalina-34",
            success=True,
            status_code=200,
            metadata={
                "original_url": "https://short.url/abc",
                "url": "https://example.com/boats/sailboat/catalina-34",
                "source_url": "https://example.com/boats/sailboat/catalina-34",
                "redirected": True
            }
        )

        assert result.url != result.final_url
        assert result.metadata["redirected"] is True

    def test_failed_crawl_with_error_page(self):
        """Test failed crawl that returned an error page."""
        result = MinimalCrawlResult(
            url="https://example.com/boat/deleted",
            html="<html><body>404 - Page Not Found</body></html>",
            success=False,
            status_code=404,
            metadata={
                "url": "https://example.com/boat/deleted",
                "source_url": "https://example.com/boat/deleted",
                "error": "Listing no longer available"
            }
        )

        assert result.success is False
        assert result.status_code == 404
        assert "404" in result.html

    def test_bot_detection_scenario(self):
        """Test crawl that was blocked by bot detection."""
        captcha_html = "<html><body>Please verify you are human</body></html>"
        result = MinimalCrawlResult(
            url="https://example.com/boat/123",
            html=captcha_html,
            success=False,
            status_code=200,  # Often returns 200 with captcha page
            metadata={
                "url": "https://example.com/boat/123",
                "source_url": "https://example.com/boat/123",
                "blocked": True,
                "reason": "captcha_detected"
            }
        )

        assert result.success is False
        assert result.status_code == 200
        assert result.metadata["blocked"] is True


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
