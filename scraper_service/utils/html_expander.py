"""
HTML Content Expander - Force-opens collapsed/hidden content in captured HTML.

Shared utility used by both capture_fixture.py (post-capture cleanup) and
extract_fixtures.py (pre-extraction safety net). Ensures that <details> elements
are open and content-bearing display:none elements are visible before extraction.

This is a static HTML transformation (no browser needed). It complements the
Crawl4AI JS-based expansion that runs in the browser during capture - this
catches anything the JS missed or handles fixtures captured before the JS
expansion was added.
"""

import logging
import re
from typing import Tuple

from bs4 import BeautifulSoup

logger = logging.getLogger(__name__)

# Patterns for elements that should KEEP display:none (not content elements)
_SKIP_DISPLAY_NONE_PATTERNS = re.compile(
    r"(?i)"
    r"(cookie|consent|gdpr|privacy|banner|overlay|modal|popup|"
    r"dialog|lightbox|interstitial|notification|snackbar|toast|"
    r"nav|header|menu|sidebar|toolbar|tooltip|"
    r"ad[s\-_]?|sponsor|promo|campaign|"
    r"skip|sr-only|screen-reader|visually-hidden|"
    r"recaptcha|captcha|challenge)"
)

# Minimum text length for a display:none element to be considered
# content-bearing (smaller elements are likely UI chrome / icons / labels).
_MIN_DISPLAY_NONE_TEXT_LEN = 20

# Minimum text length for a CSS-truncated element to be considered a
# meaningful description worth un-clipping.
_MIN_CSS_TRUNCATED_TEXT_LEN = 50

# Maximum ancestor depth to inspect when classifying a Show More button as
# navigation vs. a content toggle. Bounded so a single <nav> high in the
# tree doesn't suppress every Show More button on the page.
_SHOW_MORE_ANCESTOR_LOOKBACK = 3


def force_open_details(html: str) -> Tuple[str, int]:
    """Add the `open` attribute to all <details> elements.

    SailboatData and some marketplace sites use <details>/<summary> for
    collapsible spec sections (Measurements, Propulsion, Features). The content
    IS in the DOM but hidden unless the element has the `open` attribute.

    Returns:
    Tuple of (modified_html, count_of_details_opened)
    """
    soup = BeautifulSoup(html, "html.parser")
    details_elements = soup.find_all("details")
    count = 0
    for el in details_elements:
        if not el.has_attr("open"):
            el["open"] = ""
            count += 1
    if count > 0:
        return str(soup), count
    return html, 0


def remove_content_display_none(html: str) -> Tuple[str, int]:
    """Remove display:none from inline styles on content-bearing elements.

    Marketplace sites like BoatTrader/YachtWorld hide content behind
    display:none that gets revealed by JS clicks (Show More buttons).
    When capturing HTML, some of this content stays hidden.

    Skips non-content elements (cookie banners, modals, ads, nav) identified
    by class/id pattern matching to avoid revealing UI chrome.

    Returns:
    Tuple of (modified_html, count_of_elements_unhidden)
    """
    soup = BeautifulSoup(html, "html.parser")
    count = 0

    # Find all elements with inline style containing display:none
    for el in soup.find_all(style=re.compile(r"display\s*:\s*none", re.IGNORECASE)):
        # Check if this element should stay hidden (nav/cookie/ad/modal)
        el_classes = " ".join(el.get("class", []))
        el_id = el.get("id", "")
        combined = f"{el_classes} {el_id}"

        if _SKIP_DISPLAY_NONE_PATTERNS.search(combined):
            continue

        # Also skip elements with no meaningful text content
        text = el.get_text(strip=True)
        if len(text) < _MIN_DISPLAY_NONE_TEXT_LEN:
            continue

        # Remove display:none from the inline style
        old_style = el["style"]
        new_style = re.sub(
            r"display\s*:\s*none\s*;?\s*",
            "",
            old_style,
            flags=re.IGNORECASE,
        ).strip()

        if new_style:
            el["style"] = new_style
        else:
            del el["style"]
        count += 1

    if count > 0:
        return str(soup), count
    return html, 0


# CSS truncation properties to strip from inline styles
_CSS_TRUNCATION_PATTERNS = [
    (re.compile(r"overflow\s*:\s*hidden\s*;?\s*", re.IGNORECASE), ""),
    (re.compile(r"text-overflow\s*:\s*ellipsis\s*;?\s*", re.IGNORECASE), ""),
    (re.compile(r"-webkit-line-clamp\s*:\s*\d+\s*;?\s*", re.IGNORECASE), ""),
    (re.compile(r"max-height\s*:\s*[^;]+;?\s*", re.IGNORECASE), ""),
    (re.compile(r"display\s*:\s*-webkit-box\s*;?\s*", re.IGNORECASE), ""),
]


def remove_css_truncation(html: str) -> Tuple[str, int]:
    """Remove CSS truncation styles from inline styles on content-bearing elements.

    Marketplace sites like YachtWorld/BoatTrader use CSS truncation
    (overflow:hidden, text-overflow:ellipsis, -webkit-line-clamp, max-height)
    to visually clip descriptions. When JS expansion clicks don't fully
    reveal content, these CSS properties keep it hidden even though the
    text is in the DOM.

    Skips nav/cookie/modal elements and elements with less than 50 chars
    of text content (unlikely to be meaningful truncated descriptions).

    Returns:
    Tuple of (modified_html, count_of_elements_fixed)
    """
    soup = BeautifulSoup(html, "html.parser")
    count = 0

    # Find all elements with inline styles containing truncation properties
    truncation_style_re = re.compile(
        r"(overflow\s*:\s*hidden|text-overflow\s*:\s*ellipsis|"
        r"-webkit-line-clamp|max-height|display\s*:\s*-webkit-box)",
        re.IGNORECASE,
    )

    for el in soup.find_all(style=truncation_style_re):
        # Skip non-content elements
        el_classes = " ".join(el.get("class", []))
        el_id = el.get("id", "")
        combined = f"{el_classes} {el_id}"

        if _SKIP_DISPLAY_NONE_PATTERNS.search(combined):
            continue

        # Skip elements with little text content
        text = el.get_text(strip=True)
        if len(text) < _MIN_CSS_TRUNCATED_TEXT_LEN:
            continue

        # Strip truncation properties from inline style
        old_style = el["style"]
        new_style = old_style
        for pattern, replacement in _CSS_TRUNCATION_PATTERNS:
            new_style = pattern.sub(replacement, new_style)
        new_style = new_style.strip()

        if new_style == old_style:
            continue

        if new_style:
            el["style"] = new_style
        else:
            del el["style"]
        count += 1

    if count > 0:
        return str(soup), count
    return html, 0


# Text patterns that indicate a "Show More" toggle button
_SHOW_MORE_BUTTON_RE = re.compile(
    r"^(show\s*more|read\s*more|view\s*more|see\s*more|"
    r"show\s*full\s*description|continue\s*reading|"
    r"load\s*more|view\s*details|show\s*details|more\s*details)$",
    re.IGNORECASE,
)

# data-e2e / data-testid patterns used by React marketplace sites
_SHOW_MORE_DATA_ATTRS = {
    "data-e2e": re.compile(r"show-more|read-more", re.IGNORECASE),
    "data-testid": re.compile(r"show-more|read-more", re.IGNORECASE),
}


def remove_show_more_truncation(html: str) -> Tuple[str, int]:
    """Remove Show More / Read More button elements and their parent truncation.

    Marketplace sites (BoatTrader, YachtWorld) render the full description text
    into the DOM but hide most of it behind CSS truncation (max-height,
    overflow:hidden) with a "Show More" toggle. When JS expansion in the browser
    misses the click (or the fixture was captured without JS), this function
    ensures the content is accessible by:

    1. Finding Show More/Read More button-like elements (by text and data attrs)
    2. Removing inline truncation styles from the parent content container
    3. Removing the button element itself (the full content is already in the DOM)

    Returns:
    Tuple of (modified_html, count_of_buttons_removed)
    """
    soup = BeautifulSoup(html, "html.parser")
    count = 0
    already_removed = set()  # Track decomposed elements to avoid double-processing

    def _is_button_only_wrapper(parent, button_el):
        """Check if parent is a thin wrapper that ONLY contains the button.

        A wrapper like <div class="show-more-wrapper"><button>Show More</button></div>
        contains no other meaningful content — safe to remove the whole wrapper.
        A container like <div><p>Description...</p><button>Show More</button></div>
        has other content — only remove the button itself.
        """
        if not parent or parent.name not in ("div", "span"):
            return False
        for child in parent.children:
            if child is button_el:
                continue
            # Skip whitespace-only text nodes
            if isinstance(child, str):
                if child.strip():
                    return False
                continue
            # Check for NavigableString (whitespace)
            if not hasattr(child, "name"):
                if child.string and child.string.strip():
                    return False
                continue
            # Any other element means this wrapper has real content
            return False
        return True

    def _remove_parent_truncation(target):
        """Strip CSS truncation from the target's parent container."""
        content_parent = target.parent
        if not content_parent:
            return
        old_style = content_parent.get("style", "")
        if not old_style:
            return
        new_style = old_style
        for pattern, _ in _CSS_TRUNCATION_PATTERNS:
            new_style = pattern.sub("", new_style)
        new_style = new_style.strip()
        if new_style != old_style:
            if new_style:
                content_parent["style"] = new_style
            elif "style" in content_parent.attrs:
                del content_parent["style"]

    # Strategy 1: Find buttons/links by text content (only actual button-like elements)
    for el in soup.find_all(["button", "a"]):
        if id(el) in already_removed:
            continue
        text = el.get_text(strip=True)
        if not _SHOW_MORE_BUTTON_RE.match(text):
            continue

        # Skip if this is a navigation/pagination element (not a content toggle)
        # Only check the button itself and up to 3 ancestor levels — checking
        # the entire tree would skip buttons on any page that has a <nav>.
        el_classes = " ".join(el.get("class", []))
        near_context = el_classes
        ancestor = el.parent
        for _ in range(_SHOW_MORE_ANCESTOR_LOOKBACK):
            if not ancestor or not ancestor.name:
                break
            near_context += " " + ancestor.name + " " + " ".join(ancestor.get("class", []))
            ancestor = ancestor.parent
        if _SKIP_DISPLAY_NONE_PATTERNS.search(near_context):
            continue

        # Find the interaction wrapper (e.g., div.show-more-less-interaction)
        # Only use wrapper if it contains NOTHING but the button
        wrapper = el.parent
        if _is_button_only_wrapper(wrapper, el):
            target = wrapper
        else:
            target = el

        _remove_parent_truncation(target)
        already_removed.add(id(target))
        target.decompose()
        count += 1

    # Strategy 2: Find by data attributes (data-e2e="show-more-less", etc.)
    for attr_name, attr_re in _SHOW_MORE_DATA_ATTRS.items():
        for el in soup.find_all(attrs={attr_name: attr_re}):
            if id(el) in already_removed:
                continue

            wrapper = el.parent
            if _is_button_only_wrapper(wrapper, el):
                target = wrapper
            else:
                target = el

            _remove_parent_truncation(target)
            already_removed.add(id(target))
            target.decompose()
            count += 1

    if count > 0:
        return str(soup), count
    return html, 0


def expand_all_content(html: str) -> Tuple[str, int]:
    """Apply all HTML content expansion transformations.

    Combines force_open_details(), remove_content_display_none(), and
    remove_css_truncation() into a single call. Returns the expanded HTML
    and total count of expansions.

    This is the main entry point used by capture_fixture.py,
    extract_fixtures.py, and the production scraping orchestrator.

    Returns:
    Tuple of (expanded_html, total_expansion_count)
    """
    total = 0

    html, details_count = force_open_details(html)
    total += details_count

    html, unhidden_count = remove_content_display_none(html)
    total += unhidden_count

    html, truncation_count = remove_css_truncation(html)
    total += truncation_count

    html, show_more_count = remove_show_more_truncation(html)
    total += show_more_count

    if total > 0:
        logger.info(
            f"  HTML expansion: {details_count} <details> opened, "
            f"{unhidden_count} display:none removed, "
            f"{truncation_count} CSS truncation removed, "
            f"{show_more_count} Show More buttons removed ({total} total)"
        )

    return html, total
