"""Tests for PageNavigator — the coordinator between AntiBotFetcher and
the extraction pipeline.

The heavy anti-bot logic lives in integrations.anti_bot.* and has its own
test suite (tests/anti_bot/). These tests cover PageNavigator's own
responsibilities: the wiring contract (constructor fields), the markdown
cleaning helper, the error-page heuristic, and the remaining-truncation
detector.
"""


from engines.page_navigator import PageNavigator


class TestPageNavigatorInit:
    def test_default_init(self):
        nav = PageNavigator()
        assert nav._anti_bot_fetcher is None
        assert nav._llm_processor is None
        assert nav._session_manager is None

    def test_with_dependencies(self):
        from unittest.mock import Mock
        fetcher = Mock()
        llm = Mock()
        sm = Mock()
        nav = PageNavigator(anti_bot_fetcher=fetcher, llm_processor=llm, session_manager=sm)
        assert nav._anti_bot_fetcher is fetcher
        assert nav._llm_processor is llm
        assert nav._session_manager is sm


class TestResolveStrategy:
    def test_default_is_auto(self):
        class R:
            pass
        assert PageNavigator._resolve_strategy(R()) == "auto"

    def test_explicit_anti_bot_strategy_wins(self):
        class R:
            anti_bot_strategy = "force_flaresolverr"
        assert PageNavigator._resolve_strategy(R()) == "force_flaresolverr"



class TestCleanMarkdown:
    def test_removes_copyright(self):
        md = "Some content\n\nCopyright © 2024 Company Inc. All rights reserved."
        result = PageNavigator.clean_markdown_for_extraction(md, "http://example.com")
        assert "Copyright" not in result
        assert "Some content" in result

    def test_collapses_whitespace(self):
        md = "Line 1\n\n\n\n\n\n\nLine 2"
        result = PageNavigator.clean_markdown_for_extraction(md, "http://example.com")
        assert "\n\n\n\n" not in result

    def test_empty_input(self):
        result = PageNavigator.clean_markdown_for_extraction("", "http://example.com")
        assert result == ""

    def test_none_input(self):
        result = PageNavigator.clean_markdown_for_extraction(None, "http://example.com")
        assert result is None

    def test_preserves_regular_content(self):
        md = "# Boat Listing\n\nPrice: $50,000\nYear: 2020"
        result = PageNavigator.clean_markdown_for_extraction(md, "http://example.com")
        assert "Boat Listing" in result
        assert "$50,000" in result


class TestErrorPageDetection:
    def test_empty_content_is_error(self):
        assert PageNavigator.is_error_page_content("") is True
        assert PageNavigator.is_error_page_content(None) is True

    def test_access_denied(self):
        assert PageNavigator.is_error_page_content("Sorry, access denied to this resource") is True

    def test_bot_detection(self):
        assert PageNavigator.is_error_page_content("We detected unusual traffic from your IP") is True

    def test_rate_limit(self):
        assert PageNavigator.is_error_page_content("Too many requests, please try again later") is True

    def test_cloudflare(self):
        assert PageNavigator.is_error_page_content("Checking your browser before accessing") is True

    def test_normal_boat_listing_not_error(self):
        content = """
        2005 Catalina 34 MkII Sailboat For Sale
        Price: $75,000
        Length: 34 feet
        Located in San Diego, CA
        Beautiful well-maintained sailboat with new sails.
        """
        assert PageNavigator.is_error_page_content(content) is False

    def test_short_error_content(self):
        assert PageNavigator.is_error_page_content("Sorry, error occurred") is True

    def test_short_normal_content(self):
        assert PageNavigator.is_error_page_content("Welcome to our boat shop listings page today") is False

    def test_geo_blocking(self):
        assert PageNavigator.is_error_page_content("This content is not available in your area") is True


class TestCheckRemainingTruncation:
    def test_detects_show_more(self):
        html = '<div>Content <button>Show More</button></div>'
        # Should not raise, just logs
        PageNavigator._check_remaining_truncation(html, "http://example.com")

    def test_handles_none(self):
        PageNavigator._check_remaining_truncation(None, "http://example.com")

    def test_handles_empty(self):
        PageNavigator._check_remaining_truncation("", "http://example.com")
