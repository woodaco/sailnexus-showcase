"""PageNavigator markdown cleanup helpers: clean_markdown_for_extraction
and is_error_page_content. Both are pure static methods.
"""
from __future__ import annotations

import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from engines.page_navigator import PageNavigator


def test_clean_markdown_returns_empty_when_input_empty():
    assert PageNavigator.clean_markdown_for_extraction("", "https://x/") == ""


def test_clean_markdown_strips_trailing_copyright_line():
    md = "Real content about the boat.\n\nCopyright © 2026 SomeCorp. All rights reserved."
    out = PageNavigator.clean_markdown_for_extraction(md, "https://x/")
    assert "Copyright" not in out
    assert "Real content about the boat." in out


def test_clean_markdown_strips_c_symbol_copyright():
    md = "Useful content.\n\n© 2026 YachtWorld. All rights reserved."
    out = PageNavigator.clean_markdown_for_extraction(md, "https://x/")
    assert "© 2026" not in out
    assert "Useful content." in out


def test_clean_markdown_strips_all_rights_reserved_standalone():
    md = "Listing details here.\n\nAll Rights Reserved"
    out = PageNavigator.clean_markdown_for_extraction(md, "https://x/")
    assert "Listing details here." in out
    assert "All Rights Reserved" not in out


def test_clean_markdown_collapses_4_plus_newlines_to_3():
    md = "A\n\n\n\n\n\nB"
    out = PageNavigator.clean_markdown_for_extraction(md, "https://x/")
    assert "\n\n\n\n" not in out
    assert "A" in out and "B" in out


def test_clean_markdown_trims_leading_and_trailing_whitespace():
    md = "   \n\n  Content  \n\n   "
    out = PageNavigator.clean_markdown_for_extraction(md, "https://x/")
    assert out == "Content"


def test_clean_markdown_preserves_mid_content_blank_lines():
    md = "Para 1.\n\nPara 2.\n\nPara 3."
    out = PageNavigator.clean_markdown_for_extraction(md, "https://x/")
    assert "Para 1." in out
    assert "Para 2." in out
    assert "Para 3." in out


def test_clean_markdown_case_insensitive_copyright_match():
    md = "Content.\n\nALL RIGHTS RESERVED by some vendor"
    out = PageNavigator.clean_markdown_for_extraction(md, "https://x/")
    assert "ALL RIGHTS RESERVED" not in out


def test_error_page_detects_empty_content():
    assert PageNavigator.is_error_page_content("") is True
    assert PageNavigator.is_error_page_content(None) is True  # type: ignore[arg-type]


def test_error_page_detects_access_denied():
    content = "<html>Access Denied. You are not permitted to view this page." + "X" * 200 + "</html>"
    assert PageNavigator.is_error_page_content(content) is True


def test_error_page_detects_geo_block():
    content = "<html>" + "X" * 200 + "This content is not available in your area</html>"
    assert PageNavigator.is_error_page_content(content) is True


def test_error_page_detects_cloudflare_interstitial():
    content = "<html>" + "X" * 200 + "Just a moment... checking your browser before accessing</html>"
    assert PageNavigator.is_error_page_content(content) is True


def test_error_page_detects_rate_limit():
    content = "<html>" + "X" * 200 + "Too many requests. Rate limit exceeded. Please try again later.</html>"
    assert PageNavigator.is_error_page_content(content) is True


def test_error_page_does_not_flag_legit_content():
    content = (
        "<html><body>"
        "<h1>1976 Westsail 32 Ketch</h1>"
        "<p>This cruising sailboat has a full keel and is in good condition.</p>"
        + "A" * 500 +
        "</body></html>"
    )
    assert PageNavigator.is_error_page_content(content) is False


def test_error_page_short_content_with_sorry_is_flagged():
    content = "<html>Sorry, this page is not available.</html>"
    assert PageNavigator.is_error_page_content(content) is True


def test_error_page_short_content_without_error_words_not_flagged():
    content = "<html>Brief listing: 2013 Hunter 33, price on request.</html>"
    assert PageNavigator.is_error_page_content(content) is False


def test_error_page_case_insensitive():
    content = "<html>" + "X" * 200 + "PAGE NOT FOUND</html>"
    assert PageNavigator.is_error_page_content(content) is True
