"""
Tests for content expansion utilities - JS scripts and HTML expander.

Covers:
- JS expansion script generation (text patterns, selector patterns, CSS truncation removal)
- HTML expander CSS truncation removal (overflow, line-clamp, max-height, text-overflow)
- HTML expander integration (expand_all_content runs all transforms)
- Orchestrator truncation detection (_check_remaining_truncation)
"""

import pytest

from utils.js_expansion_scripts import get_content_expansion_js, get_aggressive_expansion_js
from utils.html_expander import (
    expand_all_content,
    force_open_details,
    remove_content_display_none,
    remove_css_truncation,
    remove_show_more_truncation,
)


# JS Expansion Script Tests

class TestGetContentExpansionJs:
    """Tests for get_content_expansion_js() output."""

    def test_returns_nonempty_js(self):
        js = get_content_expansion_js()
        assert isinstance(js, str)
        assert len(js) > 100

    def test_contains_expandAllContent_function(self):
        js = get_content_expansion_js()
        assert "async function expandAllContent()" in js

    # --- Text patterns ---

    @pytest.mark.parametrize("pattern", [
        "show more",
        "read more",
        "view more",
        "show full description",
        "see more",
        "expand",
        "show all",
        "view full",
        "full description",
        "continue reading",
        "load more",
        "view details",
        "show details",
        "more details",
    ])
    def test_text_pattern_present(self, pattern):
        js = get_content_expansion_js()
        assert f"'{pattern}'" in js, f"Text pattern '{pattern}' missing from JS"

    # --- Element selectors ---

    @pytest.mark.parametrize("selector_fragment", [
        "button",
        'a[role="button"]',
        '[class*="btn"]',
        'span[role="button"]',
        'div[role="button"]',
        "[onclick]",
        '[class*="toggle"]',
    ])
    def test_element_selector_present(self, selector_fragment):
        js = get_content_expansion_js()
        assert selector_fragment in js, f"Selector '{selector_fragment}' missing from JS"

    # --- Selector-based show more ---

    @pytest.mark.parametrize("selector", [
        'button[class*="show-more"]',
        '[data-e2e="show-more-less"]',
        '[data-testid*="show-more"]',
        '[class*="showMore"]',
        '[class*="read-more"]',
        '[class*="readMore"]',
        '[class*="expand-content"]',
        '[class*="view-more"]',
        '[class*="viewMore"]',
        '[class*="full-description"]',
        '[class*="fullDescription"]',
        '[data-action="expand"]',
        '[aria-label*="show more"]',
        '[aria-label*="read more"]',
    ])
    def test_selector_show_more_present(self, selector):
        js = get_content_expansion_js()
        assert selector in js, f"Show-more selector '{selector}' missing from JS"

    # --- CSS truncation removal step ---

    def test_css_truncation_removal_step_present(self):
        js = get_content_expansion_js()
        assert "truncationProps" in js or "truncation" in js.lower()
        assert "overflow" in js
        assert "text-overflow" in js or "textOverflow" in js
        assert "webkitLineClamp" in js or "webkit-line-clamp" in js
        assert "maxHeight" in js or "max-height" in js

    def test_css_truncation_skips_nav_elements(self):
        js = get_content_expansion_js()
        assert "cookie" in js.lower()
        assert "nav" in js.lower()
        assert "modal" in js.lower()

    # --- Parameterization ---

    def test_custom_parameters(self):
        js = get_content_expansion_js(
            scroll_increments=10,
            button_click_delay_ms=1500,
            accordion_click_delay_ms=1000,
            scroll_step_delay_ms=500,
            final_wait_ms=3000,
        )
        assert "1500" in js  # button_click_delay_ms
        assert "3000" in js  # final_wait_ms

    def test_details_expansion_step(self):
        js = get_content_expansion_js()
        assert "details:not([open])" in js

    def test_rendering_frame_delay_after_details(self):
        """After opening <details>, must wait for browser to render before clicking buttons."""
        js = get_content_expansion_js()
        assert "requestAnimationFrame" in js

    def test_react_compatible_click(self):
        """Must use MouseEvent dispatch for React compatibility, not just el.click()."""
        js = get_content_expansion_js()
        assert "MouseEvent" in js
        assert "dispatchEvent" in js
        assert "bubbles: true" in js

    def test_post_click_verification(self):
        """After clicking Show More, force-remove truncation if parent didn't expand."""
        js = get_content_expansion_js()
        assert "clickedShowMoreButtons" in js
        assert "Force-removed truncation" in js

    def test_accordion_expansion_step(self):
        js = get_content_expansion_js()
        assert 'aria-expanded="false"' in js

    def test_lazy_image_step(self):
        js = get_content_expansion_js()
        assert "data-src" in js

    def test_scroll_step(self):
        js = get_content_expansion_js()
        assert "scrollTo" in js


class TestGetAggressiveExpansionJs:
    """Tests for get_aggressive_expansion_js() output."""

    def test_returns_nonempty_js(self):
        js = get_aggressive_expansion_js()
        assert isinstance(js, str)
        assert len(js) > 100

    def test_has_scrolling_logic(self):
        js = get_aggressive_expansion_js()
        assert "scrollHeight" in js

    def test_custom_parameters(self):
        js = get_aggressive_expansion_js(max_scrolls=20, scroll_delay_ms=2000)
        assert "20" in js
        assert "2000" in js


# HTML Expander Tests

class TestRemoveCssTruncation:
    """Tests for remove_css_truncation()."""

    def test_removes_overflow_hidden(self):
        html = '<div style="overflow: hidden;">This is a long description that should be fully visible to the user reading the boat listing page.</div>'
        result, count = remove_css_truncation(html)
        assert count == 1
        assert "overflow" not in result or "hidden" not in result

    def test_removes_text_overflow_ellipsis(self):
        html = '<p style="text-overflow: ellipsis; overflow: hidden;">This is a long paragraph of text content that gets truncated by CSS on the listing page display.</p>'
        result, count = remove_css_truncation(html)
        assert count == 1
        assert "text-overflow" not in result

    def test_removes_webkit_line_clamp(self):
        html = '<div style="-webkit-line-clamp: 3; display: -webkit-box; overflow: hidden;">This is a description that is clamped to three lines by CSS webkit properties on the page.</div>'
        result, count = remove_css_truncation(html)
        assert count == 1
        assert "-webkit-line-clamp" not in result
        assert "-webkit-box" not in result

    def test_removes_max_height(self):
        html = '<div style="max-height: 100px; overflow: hidden;">A very long boat description that is constrained by a size limitation CSS property on the page here.</div>'
        result, count = remove_css_truncation(html)
        assert count == 1
        assert "max-height" not in result

    def test_skips_short_text_elements(self):
        html = '<div style="overflow: hidden;">Short</div>'
        result, count = remove_css_truncation(html)
        assert count == 0  # text < 50 chars

    def test_skips_nav_elements(self):
        html = '<div class="navigation" style="overflow: hidden;">This is a navigation element with long enough text content to pass the length check easily.</div>'
        result, count = remove_css_truncation(html)
        assert count == 0

    def test_skips_cookie_banner(self):
        html = '<div class="cookie-consent" style="overflow: hidden;">This cookie consent banner has enough text but should not be modified by the expander at all.</div>'
        result, count = remove_css_truncation(html)
        assert count == 0

    def test_skips_modal_elements(self):
        html = '<div id="modal-overlay" style="overflow: hidden;">This is a modal dialog overlay that should retain its display none style as it is not content.</div>'
        result, count = remove_css_truncation(html)
        assert count == 0

    def test_preserves_other_styles(self):
        html = '<div style="color: red; overflow: hidden; font-size: 14px;">Long boat description text that has other CSS properties besides the truncation ones we want to remove.</div>'
        result, count = remove_css_truncation(html)
        assert count == 1
        assert "color: red" in result
        assert "font-size: 14px" in result
        assert "overflow" not in result or "hidden" not in result

    def test_no_changes_returns_original(self):
        html = '<div style="color: blue;">Normal content without any truncation styles applied to it whatsoever.</div>'
        result, count = remove_css_truncation(html)
        assert count == 0
        assert result == html

    def test_multiple_elements(self):
        html = (
            '<div style="overflow: hidden;">First element has truncation and long enough text content for the check to pass.</div>'
            '<p style="text-overflow: ellipsis; overflow: hidden;">Second element also has truncation and long enough text content here.</p>'
        )
        result, count = remove_css_truncation(html)
        assert count == 2

    def test_removes_style_attr_when_empty(self):
        html = '<div style="overflow: hidden;">This element only has overflow hidden and no other styles so the attribute should be removed.</div>'
        result, count = remove_css_truncation(html)
        assert count == 1
        assert 'style=""' not in result


class TestExpandAllContent:
    """Tests for expand_all_content() integration."""

    def test_opens_details(self):
        html = "<details><summary>Specs</summary><p>LOA: 40ft</p></details>"
        result, count = expand_all_content(html)
        assert count >= 1
        assert 'open=""' in result or "open" in result

    def test_removes_display_none(self):
        html = '<div style="display: none;">Hidden boat description text that is long enough to pass the minimum length check for content.</div>'
        result, count = expand_all_content(html)
        assert count >= 1
        assert "display" not in result or "none" not in result

    def test_removes_css_truncation(self):
        html = '<div style="overflow: hidden; text-overflow: ellipsis;">Long description of the sailboat that should be fully visible to the user reading this listing.</div>'
        result, count = expand_all_content(html)
        assert count >= 1
        assert "ellipsis" not in result

    def test_all_three_transforms(self):
        html = (
            "<details><summary>Click</summary><p>Details content</p></details>"
            '<div style="display: none;">Hidden content that is long enough to pass the minimum twenty character length check.</div>'
            '<p style="overflow: hidden;">Truncated paragraph with long enough text content for the fifty char threshold check to pass.</p>'
        )
        result, count = expand_all_content(html)
        assert count >= 3

    def test_no_changes(self):
        html = "<p>Normal visible content.</p>"
        result, count = expand_all_content(html)
        assert count == 0
        assert result == html


class TestForceOpenDetails:
    """Tests for force_open_details()."""

    def test_opens_closed_details(self):
        html = "<details><summary>Info</summary><p>Content</p></details>"
        result, count = force_open_details(html)
        assert count == 1
        assert "open" in result

    def test_skips_already_open(self):
        html = '<details open=""><summary>Info</summary><p>Content</p></details>'
        result, count = force_open_details(html)
        assert count == 0

    def test_multiple_details(self):
        html = (
            "<details><summary>A</summary><p>1</p></details>"
            "<details><summary>B</summary><p>2</p></details>"
            '<details open=""><summary>C</summary><p>3</p></details>'
        )
        result, count = force_open_details(html)
        assert count == 2

    def test_no_details(self):
        html = "<div>No details here</div>"
        result, count = force_open_details(html)
        assert count == 0
        assert result == html


class TestRemoveShowMoreTruncation:
    """Tests for remove_show_more_truncation()."""

    def test_removes_show_more_button_by_text(self):
        html = (
            '<div style="max-height: 100px; overflow: hidden;">'
            '<p>Long description text that is being truncated by CSS.</p>'
            '<div class="show-more-wrapper"><button>Show More</button></div>'
            '</div>'
        )
        result, count = remove_show_more_truncation(html)
        assert count == 1
        assert "Show More" not in result
        assert "Long description text" in result

    def test_removes_read_more_link(self):
        html = (
            '<div>'
            '<p>Boat listing description content here with enough text.</p>'
            '<a>Read More</a>'
            '</div>'
        )
        result, count = remove_show_more_truncation(html)
        assert count == 1
        assert "Read More" not in result
        assert "Boat listing" in result

    def test_removes_by_data_e2e_attribute(self):
        """BoatTrader pattern: data-e2e="show-more-less" on button."""
        html = (
            '<div>'
            '<p>Description content.</p>'
            '<div class="show-more-less-interaction" data-e2e="show-more-less-interaction">'
            '<button data-e2e="show-more-less">Show More</button>'
            '</div>'
            '</div>'
        )
        result, count = remove_show_more_truncation(html)
        assert count >= 1
        assert "show-more-less" not in result
        assert "Description content" in result

    def test_preserves_non_button_content(self):
        html = (
            '<div>'
            '<p>First paragraph of the description.</p>'
            '<p>Second paragraph with more details about the boat.</p>'
            '<button>Show More</button>'
            '</div>'
        )
        result, count = remove_show_more_truncation(html)
        assert count == 1
        assert "First paragraph" in result
        assert "Second paragraph" in result

    def test_skips_navigation_elements(self):
        html = '<nav><a>Show More</a></nav>'
        result, count = remove_show_more_truncation(html)
        assert count == 0

    def test_no_show_more_returns_original(self):
        html = '<div><p>Normal content without any show more buttons.</p></div>'
        result, count = remove_show_more_truncation(html)
        assert count == 0
        assert result == html

    def test_removes_parent_truncation_style(self):
        html = (
            '<div style="max-height: 150px; overflow: hidden; color: blue;">'
            '<p>Content.</p>'
            '<div><button>Show More</button></div>'
            '</div>'
        )
        result, count = remove_show_more_truncation(html)
        assert count == 1
        assert "max-height" not in result
        assert "color: blue" in result

    def test_integrated_with_expand_all_content(self):
        """expand_all_content() should include Show More removal."""
        html = (
            '<details><summary>Description</summary>'
            '<div><p>Full description text content here.</p>'
            '<button>Show More</button></div></details>'
        )
        result, count = expand_all_content(html)
        assert count >= 2  # details opened + show more removed
        assert "Show More" not in result
        assert "Full description" in result


class TestRemoveContentDisplayNone:
    """Tests for remove_content_display_none()."""

    def test_removes_display_none_from_content(self):
        html = '<div style="display: none;">This is a hidden description with enough characters to pass the minimum length check.</div>'
        result, count = remove_content_display_none(html)
        assert count == 1
        assert "display" not in result or "none" not in result

    def test_skips_short_text(self):
        html = '<div style="display: none;">Short</div>'
        result, count = remove_content_display_none(html)
        assert count == 0

    def test_skips_cookie_banners(self):
        html = '<div class="cookie-banner" style="display: none;">This is a cookie consent banner that should not be revealed by the content expander.</div>'
        result, count = remove_content_display_none(html)
        assert count == 0

    def test_preserves_other_styles(self):
        html = '<div style="display: none; color: red;">Content that is hidden but also has color red and is long enough for the check to pass.</div>'
        result, count = remove_content_display_none(html)
        assert count == 1
        assert "color: red" in result


# Orchestrator truncation detection tests

class TestCheckRemainingTruncation:
    """Tests for ScrapingOrchestrator._check_remaining_truncation()."""

    def _make_orchestrator(self):
        """Create a minimal orchestrator with just the truncation check method."""
        from engines.scraping_orchestrator import ScrapingOrchestrator

        class MinimalOrchestrator:
            _check_remaining_truncation = ScrapingOrchestrator._check_remaining_truncation
        return MinimalOrchestrator()

    def test_detects_show_more_text(self, capsys):
        orch = self._make_orchestrator()
        html = '<div>Some content here. <button>Show More</button></div>'
        orch._check_remaining_truncation(html, "https://example.com")
        captured = capsys.readouterr()
        assert "show more" in captured.out.lower()

    def test_detects_read_more_text(self, capsys):
        orch = self._make_orchestrator()
        html = '<div>Some content. <a>Read More</a></div>'
        orch._check_remaining_truncation(html, "https://example.com")
        captured = capsys.readouterr()
        assert "read more" in captured.out.lower()

    def test_detects_css_truncation_in_style(self, capsys):
        orch = self._make_orchestrator()
        html = '<div style="overflow: hidden; text-overflow: ellipsis;">Content</div>'
        orch._check_remaining_truncation(html, "https://example.com")
        captured = capsys.readouterr()
        assert "css truncation" in captured.out.lower()

    def test_no_warning_for_clean_html(self, capsys):
        orch = self._make_orchestrator()
        html = '<div>Clean content with no truncation indicators at all.</div>'
        orch._check_remaining_truncation(html, "https://example.com")
        captured = capsys.readouterr()
        assert "truncation" not in captured.out.lower()

    def test_handles_empty_html(self):
        orch = self._make_orchestrator()
        # Should not raise
        orch._check_remaining_truncation("", "https://example.com")
        orch._check_remaining_truncation(None, "https://example.com")


# BoatTrader template integration tests

class TestBoatTraderTemplatePreservation:
    """Verify BoatTrader template selectors don't destroy section headings or seller info."""

    BOATTRADER_HTML = """
    <div class="boat-details">
        <div class="page-header">Site Navigation</div>
        <header class="main nav-slide">Top Nav</header>
        <details open class="style-module_details-wrapper__LnHj-">
            <summary class="style-module_details-header__yG-RP">Description</summary>
            <div><p>Full boat description here.</p></div>
        </details>
        <details class="style-module_details-wrapper__LnHj-">
            <summary class="style-module_details-header__yG-RP">Measurements</summary>
            <div><p>Nominal Length: 39ft</p><p>Beam: 11.5ft</p></div>
        </details>
        <details class="style-module_details-wrapper__LnHj-">
            <summary class="style-module_details-header__yG-RP">Propulsion</summary>
            <div><p>Total Power: 35hp</p><p>Engine Make: Westerbeke</p></div>
        </details>
        <details class="style-module_details-wrapper__LnHj-">
            <summary class="style-module_details-header__yG-RP">Features</summary>
            <div><p>Autopilot: yes</p></div>
        </details>
        <details class="style-module_details-wrapper__LnHj-">
            <summary class="style-module_details-header__yG-RP">More Details</summary>
            <div><p>Additional description text.</p></div>
        </details>
        <span class="dealer-name">Rubicon Yachts</span>
        <p class="profile-info__dealer-name">Rubicon Yachts</p>
        <div class="enhanced-seller-details-card">Seller card chrome to remove.</div>
        <div class="dealerListingsCarouselWrapper">Related dealer listings.</div>
        <footer>Site footer.</footer>
    </div>
    """

    def test_section_headings_survive_preprocessing(self):
        """[class*='header'] must NOT match style-module_details-header__* summaries."""
        from extraction.template_preprocessor import preprocess_html_with_template
        from templates.boattrader_template import BOATTRADER_TEMPLATE

        cleaned, images, pct, tmpl = preprocess_html_with_template(
            self.BOATTRADER_HTML,
            "https://www.boattrader.com/boat/test-123/",
            template=BOATTRADER_TEMPLATE,
        )
        for heading in ["Description", "Measurements", "Propulsion", "Features", "More Details"]:
            assert heading in cleaned, f"Section heading '{heading}' was destroyed by template selectors"

    def test_seller_name_survives_preprocessing(self):
        """[class*='dealer'] must NOT match dealer-name elements."""
        from extraction.template_preprocessor import preprocess_html_with_template
        from templates.boattrader_template import BOATTRADER_TEMPLATE

        cleaned, images, pct, tmpl = preprocess_html_with_template(
            self.BOATTRADER_HTML,
            "https://www.boattrader.com/boat/test-123/",
            template=BOATTRADER_TEMPLATE,
        )
        assert "Rubicon Yachts" in cleaned, "Seller name was destroyed by template selectors"

    def test_noise_elements_still_removed(self):
        """Specific noise elements should still be removed."""
        from extraction.template_preprocessor import preprocess_html_with_template
        from templates.boattrader_template import BOATTRADER_TEMPLATE

        cleaned, images, pct, tmpl = preprocess_html_with_template(
            self.BOATTRADER_HTML,
            "https://www.boattrader.com/boat/test-123/",
            template=BOATTRADER_TEMPLATE,
        )
        assert "Site Navigation" not in cleaned, "page-header should be removed"
        assert "Site footer" not in cleaned, "footer should be removed"
        assert "Seller card chrome" not in cleaned, "enhanced-seller-details-card should be removed"
        assert "Related dealer listings" not in cleaned, "dealerListingsCarouselWrapper should be removed"

    def test_spec_values_survive(self):
        """Key spec values must survive preprocessing."""
        from extraction.template_preprocessor import preprocess_html_with_template
        from utils.html_expander import expand_all_content
        from templates.boattrader_template import BOATTRADER_TEMPLATE

        expanded, _ = expand_all_content(self.BOATTRADER_HTML)
        cleaned, images, pct, tmpl = preprocess_html_with_template(
            expanded,
            "https://www.boattrader.com/boat/test-123/",
            template=BOATTRADER_TEMPLATE,
        )
        for spec in ["39ft", "11.5ft", "35hp", "Westerbeke"]:
            assert spec in cleaned, f"Spec value '{spec}' was lost during preprocessing"
