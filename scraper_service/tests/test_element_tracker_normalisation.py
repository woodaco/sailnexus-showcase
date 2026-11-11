"""
Parity tests for normalisation, normalised-exact matching, and the
composite-ancestor fallback. These are the three bridges that keep the
Python tracker, the .NET HtmlAnnotator, and the frontend matcher finding
the same element for any given LLM-extracted value — so divergence here
is exactly what produces the "Element not located in static HTML" lies
the viewer used to show on every row.
"""

import pytest

from extraction.element_tracker import ElementTracker, normalize_for_match


class TestNormalizeForMatch:
    """normalize_for_match must mirror the C# and TS implementations."""

    @pytest.mark.parametrize("raw,expected", [
        ("$174,900", "174900"),
        ("174,900", "174900"),
        ("174900", "174900"),
        ("46.17 ft", "46.17"),
        ("46.17'", "46.17"),
        ("Beneteau", "beneteau"),
        ("  Beneteau  ", "beneteau"),
        ("1959", "1959"),
        ("100 hp", "100"),
        ("", ""),
        (None, ""),
    ])
    def test_parity_cases(self, raw, expected):
        assert normalize_for_match(raw) == expected

    def test_decodes_html_entities(self):
        # "&amp;" should decode to "&" before punctuation stripping.
        assert normalize_for_match("&amp;") == "&"

    def test_casefolds(self):
        assert normalize_for_match("BENETEAU OCEANIS") == "beneteauoceanis"


class TestNormalisedExactMatch:
    """Values extracted from markdown must match rendered HTML text after normalisation."""

    def test_price_markdown_vs_html_drift(self):
        tracker = ElementTracker()
        tracker.set_html('<html><body><div><span class="price">$174,900</span></div></body></html>')
        tracked = tracker.track_field(
            field_name="price",
            extracted_value="174900",
            stage="llm_extraction",
            step_number=1,
            confidence=0.95,
        )
        assert tracked is not None
        assert tracked.xpath != ""
        assert "174,900" in (tracked.text_content or "")

    def test_length_unit_drift(self):
        tracker = ElementTracker()
        tracker.set_html('<html><body><div><span>46.17\'</span></div></body></html>')
        tracked = tracker.track_field(
            field_name="length_overall",
            extracted_value="46.17 ft",
            stage="llm_extraction",
            step_number=1,
            confidence=0.9,
        )
        assert tracked is not None
        assert tracked.xpath != ""

    def test_no_stale_flag_reason_on_miss(self):
        """Location failures must NOT persist a flag — server/frontend re-match at view time."""
        tracker = ElementTracker()
        tracker.set_html('<html><body><div>nothing here</div></body></html>')
        tracked = tracker.track_field(
            field_name="make",
            extracted_value="Beneteau",
            stage="llm_extraction",
            step_number=1,
            confidence=0.95,
        )
        assert tracked is not None
        assert tracked.xpath == ""
        # The old code set flag_reason="Element not located in static HTML" —
        # that lie is what made every panel row show a red badge. High-
        # confidence misses should not be flagged.
        assert tracked.is_flagged is False
        assert tracked.flag_reason is None

    def test_low_confidence_still_flagged(self):
        tracker = ElementTracker()
        tracker.set_html('<html><body></body></html>')
        tracked = tracker.track_field(
            field_name="make",
            extracted_value="Beneteau",
            stage="llm_extraction",
            step_number=1,
            confidence=0.3,  # Low confidence
        )
        assert tracked is not None
        assert tracked.is_flagged is True
        assert tracked.flag_reason is not None
        assert "Low confidence" in tracked.flag_reason


class TestCompositeAncestor:
    """Title-like values span multiple DOM nodes — we should still give
    reviewers a useful container rather than a null match."""

    def test_title_splits_into_tokens_and_finds_common_ancestor(self):
        html = """
        <html><body>
            <section class="header">
                <h1><span>1973</span> <span>Allegris</span> 6/8 - <span>28'</span></h1>
            </section>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)
        tracked = tracker.track_field(
            field_name="title",
            extracted_value="1973 Allegris 6/8 - 28'",
            stage="llm_extraction",
            step_number=1,
            confidence=0.9,
        )
        assert tracked is not None
        # The ancestor should be the <h1> or <section>, not <body> / <html> / empty.
        assert tracked.xpath != ""
        tag_in_xpath = tracked.xpath.lower()
        assert "h1" in tag_in_xpath or "section" in tag_in_xpath

    def test_composite_returns_none_when_fewer_than_two_tokens_located(self):
        html = "<html><body><div>nothing relevant</div></body></html>"
        tracker = ElementTracker()
        tracker.set_html(html)
        tracked = tracker.track_field(
            field_name="title",
            extracted_value="Completely Absent Nonexistent",
            stage="llm_extraction",
            step_number=1,
            confidence=0.8,
        )
        # Can't find two+ tokens → no composite ancestor → unlocated (fine).
        assert tracked is not None
        assert tracked.xpath == ""
        assert tracked.is_flagged is False  # still not a flag reason
