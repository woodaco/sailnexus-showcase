"""
Element Tracker - Tracks which DOM elements map to which extracted fields.
Enables interactive highlighting and visual debugging in the frontend.

Uses a multi-pass visible-element-only matching strategy to find the correct
DOM elements for extracted values, avoiding script/style tags and preferring
the smallest (most specific) visible container.
"""

import contextvars
import logging
import re
from typing import Any, Dict, List, Optional, Set
from bs4 import BeautifulSoup, Tag

# Dataclasses, constants, and the normalize_for_match helper live in
# ``element_tracker_models.py``. Re-exported below so the public import
# surface (``from extraction.element_tracker import BoundingBox, ...``)
# remains unchanged.
from extraction.element_tracker_models import (
    INVISIBLE_TAGS,
    VISIBLE_CONTAINER_TAGS,
    BoundingBox,  # noqa: F401 — re-exported for `from extraction.element_tracker import BoundingBox`
    TrackedElement,
    normalize_for_match,
)

logger = logging.getLogger(__name__)


class ElementTracker:
    """
    Tracks DOM elements during extraction to enable visual debugging.
    Maps extracted field values back to their source elements in the HTML.

    Uses a 5-pass matching strategy that only searches visible container elements:
    1. CSS selector hint (if provided)
    2. Exact text match in visible containers
    3. Case-insensitive exact match
    4. Numeric format variant match (prices, dimensions with units)
    5. Contains match - smallest visible container wins
    """

    def __init__(self):
        self.elements: List[TrackedElement] = []
        self._html_content: Optional[str] = None
        self._soup: Optional[BeautifulSoup] = None
        self._used_elements: Set[int] = set()

    def set_html(self, html: str) -> None:
        """Set the HTML content to search for elements."""
        self._html_content = html
        try:
            self._soup = BeautifulSoup(html, 'lxml')
        except Exception as e:
            logger.warning(f"Failed to parse HTML with lxml, trying html.parser: {e}")
            self._soup = BeautifulSoup(html, 'html.parser')

    @staticmethod
    def _is_visible_element(element: Tag) -> bool:
        """Check if an element is visible (not inside script/style/etc)."""
        current = element
        while current:
            if hasattr(current, 'name') and current.name in INVISIBLE_TAGS:
                return False
            current = current.parent
        return True

    @staticmethod
    def _format_numeric_variants(value: str) -> List[str]:
        """
        Generate format variants for numeric values.

        For "45000.0" -> ["45000", "$45,000", "45,000", "$45,000.00"]
        For "40.0" -> ["40", "40ft", "40 ft", "40.00", "40.00 ft"]
        """
        variants: List[str] = []

        # Try to parse as a number
        cleaned = value.replace(',', '').replace('$', '').strip()
        try:
            num = float(cleaned)
        except (ValueError, TypeError):
            return variants

        is_int = num == int(num)
        int_val = int(num)

        # Integer form
        variants.append(str(int_val))

        # With comma formatting
        formatted_int = f"{int_val:,}"
        if formatted_int != str(int_val):
            variants.append(formatted_int)

        # Price formats (for values >= 100, likely prices)
        if num >= 100:
            variants.append(f"${formatted_int}")
            variants.append(f"${formatted_int}.00")

        # Decimal forms
        if not is_int:
            decimal_str = f"{num:.2f}"
            variants.append(decimal_str)

        # Dimension formats (for values < 200, likely feet/meters)
        if num < 200:
            variants.append(f"{int_val}ft")
            variants.append(f"{int_val} ft")
            variants.append(f"{int_val}'")
            if not is_int:
                decimal_str = f"{num:.1f}"
                variants.append(decimal_str)
                variants.append(f"{decimal_str} ft")
                variants.append(f"{decimal_str}ft")
            else:
                variants.append(f"{int_val}.00 ft")

        return variants

    def track_field(
        self,
        field_name: str,
        extracted_value: Any,
        stage: str,
        step_number: int,
        confidence: float = 1.0,
        selector_hint: Optional[str] = None
    ) -> Optional[TrackedElement]:
        """
        Track an extracted field by finding its source element in the HTML.

        Always creates a TrackedElement — even when the DOM element can't be
        located in the static HTML. Unlocated elements are saved with metadata
        only (field name, value, confidence) so the frontend's live-DOM text
        search can handle visual highlighting.

        Args:
        field_name: Name of the field (e.g., "Price", "Make", "Model")
        extracted_value: The value that was extracted
        stage: Pipeline stage that extracted this
        step_number: Step number in pipeline
        confidence: Confidence score (0-1)
        selector_hint: Optional CSS selector hint for finding element

        Returns:
        TrackedElement (always created; None only if value is empty/None)
        """
        if extracted_value is None:
            return None

        value_str = str(extracted_value).strip()
        if not value_str:
            return None

        # Try to find the element containing this value
        element = self._find_element_by_value(value_str, selector_hint) if self._soup is not None else None

        if element is not None:
            # DOM element found — save with full locator info
            self._used_elements.add(id(element))
            tracked = TrackedElement(
                xpath=self._get_xpath(element),
                css_selector=self._get_css_selector(element),
                element_id=element.get('id'),
                field_name=field_name,
                extracted_value=value_str,
                confidence=confidence,
                inner_html=str(element.decode_contents()) if hasattr(element, 'decode_contents') else None,
                outer_html=str(element),
                text_content=element.get_text(strip=True) if hasattr(element, 'get_text') else None,
                extracted_at_stage=stage,
                step_number=step_number,
            )
        else:
            # Element not located in static HTML at scrape time — save with
            # metadata only. The .NET HtmlAnnotator re-runs matching when the
            # viewer fetches the capture, and the frontend does a live-DOM
            # search too, so "not located now" is not an authoritative
            # failure: do NOT flag or attach a stale flag_reason.
            tracked = TrackedElement(
                xpath="",
                field_name=field_name,
                extracted_value=value_str,
                confidence=confidence,
                extracted_at_stage=stage,
                step_number=step_number,
            )
            logger.debug(f"No scrape-time locator for field {field_name}={value_str[:50]} — deferring to server/frontend re-annotation")

        # Flag only genuine quality issues (low confidence). Location failures
        # are not quality issues — they get resolved at view time.
        if confidence < 0.5:
            tracked.is_flagged = True
            tracked.flag_reason = f"Low confidence: {confidence:.2f}"

        self.elements.append(tracked)
        return tracked

    # Fields that can never be meaningfully highlighted in the DOM
    _UNHIGHLIGHTABLE_FIELDS = frozenset({
        'description', 'listing_url', 'listing_id', 'image_urls',
        'main_image_url', 'equipment', 'electronics', 'safety_equipment',
        'image_count',
    })

    def track_elements_from_extracted_data(
        self,
        extracted_data: Dict[str, Any],
        stage: str,
        step_number: int,
        confidence_map: Optional[Dict[str, float]] = None
    ) -> List[TrackedElement]:
        """
        Track all fields from an extracted data dictionary.

        Skips list values (can't meaningfully track ['url1', 'url2'] in DOM),
        JSON blob strings, overly long strings, and metadata fields that aren't
        visible page content.
        Flattens dict values into sub-fields (e.g., location.city = "Miami").

        Args:
        extracted_data: Dictionary of field_name -> value
        stage: Pipeline stage
        step_number: Step number
        confidence_map: Optional dict of field_name -> confidence

        Returns:
        List of tracked elements
        """
        tracked = []
        confidence_map = confidence_map or {}

        # Clear used elements at start of each batch to allow fresh matching
        self._used_elements.clear()

        for field_name, value in extracted_data.items():
            if value is None or field_name.startswith('_'):
                continue

            # Skip fields that can't be meaningfully highlighted
            if field_name in self._UNHIGHLIGHTABLE_FIELDS:
                continue

            # Skip list values - can't track a list of URLs/features in DOM
            if isinstance(value, list):
                logger.debug(f"Skipping list field {field_name} ({len(value)} items)")
                continue

            # Skip JSON blob strings (serialized arrays/objects)
            if isinstance(value, str) and value.startswith(('[{', '{"')):
                logger.debug(f"Skipping JSON blob field {field_name}")
                continue

            # Skip overly long strings — can't match to a single DOM element
            if isinstance(value, str) and len(value) > 200:
                logger.debug(f"Skipping long field {field_name} ({len(value)} chars)")
                continue

            # Flatten dict values into sub-fields
            if isinstance(value, dict):
                for sub_key, sub_value in value.items():
                    if sub_value is None or isinstance(sub_value, (list, dict)):
                        continue
                    sub_field = f"{field_name}.{sub_key}"
                    sub_confidence = confidence_map.get(field_name, 0.8)
                    element = self.track_field(
                        field_name=sub_field,
                        extracted_value=sub_value,
                        stage=stage,
                        step_number=step_number,
                        confidence=sub_confidence
                    )
                    if element:
                        tracked.append(element)
                continue

            confidence = confidence_map.get(field_name, 0.8)
            element = self.track_field(
                field_name=field_name,
                extracted_value=value,
                stage=stage,
                step_number=step_number,
                confidence=confidence
            )
            if element:
                tracked.append(element)

        logger.info(f"Tracked {len(tracked)} elements from {len(extracted_data)} extracted fields")
        return tracked

    def _find_visible_element_multi_pass(
        self,
        soup: BeautifulSoup,
        value: str,
        selector_hint: Optional[str] = None,
        check_used: bool = True
    ) -> Optional[Tag]:
        """
        Core multi-pass matching strategy shared by track_field and get_annotated_html.

        Passes:
        1. CSS selector hint (if provided)
        2. Exact text match in visible containers
        3. Case-insensitive exact match
        4. Numeric format variant match
        5. Contains match - smallest visible container wins
        """
        if not value or len(value) < 2:
            return None

        # Pass 1: CSS selector hint
        if selector_hint:
            try:
                elements = soup.select(selector_hint)
                for el in elements:
                    if not isinstance(el, Tag) or not self._is_visible_element(el):
                        continue
                    if check_used and id(el) in self._used_elements:
                        continue
                    if value in el.get_text():
                        return el
            except Exception as e:
                logger.debug(f"CSS selector hint failed: {e}")

        # Pass 2: Exact text match in visible containers
        for tag_name in VISIBLE_CONTAINER_TAGS:
            for el in soup.find_all(tag_name):
                if not isinstance(el, Tag) or not self._is_visible_element(el):
                    continue
                if check_used and id(el) in self._used_elements:
                    continue
                text = el.get_text(strip=True)
                if text == value:
                    return el

        # Pass 3: Case-insensitive exact match
        value_lower = value.lower()
        for tag_name in VISIBLE_CONTAINER_TAGS:
            for el in soup.find_all(tag_name):
                if not isinstance(el, Tag) or not self._is_visible_element(el):
                    continue
                if check_used and id(el) in self._used_elements:
                    continue
                text = el.get_text(strip=True)
                if text.lower() == value_lower:
                    return el

        # Pass 3b: Normalised exact match — handles "$174,900" ↔ "174900",
        # "46.17 ft" ↔ "46.17'", HTML-entity-decoded variants. Prefers the
        # smallest visible container with a matching normalised text.
        value_norm = normalize_for_match(value)
        if len(value_norm) >= 2:
            best_norm: Optional[Tag] = None
            best_norm_len = float('inf')
            for tag_name in VISIBLE_CONTAINER_TAGS:
                for el in soup.find_all(tag_name):
                    if not isinstance(el, Tag) or not self._is_visible_element(el):
                        continue
                    if check_used and id(el) in self._used_elements:
                        continue
                    text = el.get_text(strip=True)
                    if normalize_for_match(text) == value_norm:
                        tlen = len(text)
                        if tlen < best_norm_len:
                            best_norm = el
                            best_norm_len = tlen
            if best_norm is not None:
                return best_norm

        # Pass 4: Numeric format variant match
        variants = self._format_numeric_variants(value)
        if variants:
            for variant in variants:
                variant_lower = variant.lower()
                for tag_name in VISIBLE_CONTAINER_TAGS:
                    for el in soup.find_all(tag_name):
                        if not isinstance(el, Tag) or not self._is_visible_element(el):
                            continue
                        if check_used and id(el) in self._used_elements:
                            continue
                        text = el.get_text(strip=True)
                        if text.lower() == variant_lower or text == variant:
                            return el

        # Pass 5: Contains match - prefer smallest container
        best_match: Optional[Tag] = None
        best_text_len = float('inf')

        for tag_name in VISIBLE_CONTAINER_TAGS:
            for el in soup.find_all(tag_name):
                if not isinstance(el, Tag) or not self._is_visible_element(el):
                    continue
                if check_used and id(el) in self._used_elements:
                    continue
                text = el.get_text(strip=True)
                # Check contains (case-insensitive) with size limit to avoid huge containers
                if value_lower in text.lower() and len(text) < len(value) * 5:
                    if len(text) < best_text_len:
                        best_match = el
                        best_text_len = len(text)

        # Also try numeric variants in contains mode
        if best_match is None and variants:
            for variant in variants:
                variant_lower = variant.lower()
                for tag_name in VISIBLE_CONTAINER_TAGS:
                    for el in soup.find_all(tag_name):
                        if not isinstance(el, Tag) or not self._is_visible_element(el):
                            continue
                        if check_used and id(el) in self._used_elements:
                            continue
                        text = el.get_text(strip=True)
                        if variant_lower in text.lower() and len(text) < len(variant) * 5:
                            if len(text) < best_text_len:
                                best_match = el
                                best_text_len = len(text)
                    if best_match is not None:
                        break

        return best_match

    def _find_element_by_value(self, value: str, selector_hint: Optional[str] = None) -> Optional[Tag]:
        """Find the best visible element containing the given value."""
        if self._soup is None:
            return None
        primary = self._find_visible_element_multi_pass(
            self._soup, value, selector_hint, check_used=True
        )
        if primary is not None:
            return primary
        # Composite fallback: title-like fields ("1973 Allegris 6/8 - 28'")
        # never live in one DOM node; locate each significant token and
        # return their smallest common ancestor.
        return self._find_composite_ancestor(self._soup, value)

    @staticmethod
    def _composite_tokens(value: str) -> List[str]:
        """
        Split a composite value into substantive tokens for ancestor search.
        Drops connector punctuation, keeps numerics (year / dimension / model),
        keeps words of 3+ chars. Returns only tokens worth locating.
        """
        # Split on whitespace and common title separators.
        raw = re.split(r"[\s\-–—|,/]+", value)
        tokens: List[str] = []
        for t in raw:
            t = t.strip().strip('"\'')
            if not t:
                continue
            # Keep tokens that carry identifying information.
            if len(t) >= 3 or re.match(r"^\d", t):
                tokens.append(t)
        return tokens

    def _find_composite_ancestor(self, soup: BeautifulSoup, value: str) -> Optional[Tag]:
        """
        For composite values (title, description_summary) locate each
        significant token in the DOM, then return the smallest common
        ancestor spanning at least two tokens. Gives the reviewer a
        meaningful container even when no single element holds the
        whole value.
        """
        tokens = self._composite_tokens(value)
        if len(tokens) < 2:
            return None

        located: List[Tag] = []
        for tok in tokens:
            # Narrow search: exact-text first, then normalised.
            tok_norm = normalize_for_match(tok)
            if len(tok_norm) < 2:
                continue
            best: Optional[Tag] = None
            best_len = float('inf')
            for tag_name in VISIBLE_CONTAINER_TAGS:
                for el in soup.find_all(tag_name):
                    if not isinstance(el, Tag) or not self._is_visible_element(el):
                        continue
                    if id(el) in self._used_elements:
                        continue
                    text = el.get_text(strip=True)
                    if not text:
                        continue
                    text_norm = normalize_for_match(text)
                    if not text_norm:
                        continue
                    if text_norm == tok_norm or (len(text) < 80 and tok_norm in text_norm):
                        tl = len(text)
                        if tl < best_len:
                            best = el
                            best_len = tl
            if best is not None:
                located.append(best)

        if len(located) < 2:
            # Not enough anchor points to infer a container.
            return located[0] if len(located) == 1 else None

        # Walk ancestors of the first located node; return the shallowest
        # node that's also an ancestor of every other located node.
        def ancestors(tag: Tag) -> List[Tag]:
            chain: List[Tag] = []
            cur: Optional[Tag] = tag
            while cur is not None and getattr(cur, 'name', None):
                chain.append(cur)
                cur = cur.parent
            return chain

        first_chain = ancestors(located[0])
        for ancestor in first_chain:
            if all(ancestor in ancestors(other) for other in located[1:]):
                # Reject <body>/<html> — too coarse to be useful provenance.
                if ancestor.name in ('body', 'html', '[document]'):
                    continue
                return ancestor
        return None

    def _get_xpath(self, element: Tag) -> str:
        """Generate XPath for an element."""
        parts = []
        current = element

        while current and current.name:
            if current.name == '[document]':
                break

            # Count preceding siblings with same tag
            siblings = list(current.find_previous_siblings(current.name))
            index = len(siblings) + 1

            if current.get('id'):
                parts.insert(0, f"{current.name}[@id='{current.get('id')}']")
                break
            else:
                parts.insert(0, f"{current.name}[{index}]")

            current = current.parent

        return "/" + "/".join(parts) if parts else "/"

    def _get_css_selector(self, element: Tag) -> Optional[str]:
        """Generate CSS selector for an element."""
        if element.get('id'):
            return f"#{element.get('id')}"

        classes = element.get('class', [])
        if classes:
            class_str = '.'.join(classes[:3])  # Limit to first 3 classes
            return f"{element.name}.{class_str}"

        return element.name

    def get_all_elements(self) -> List[Dict[str, Any]]:
        """Get all tracked elements as dictionaries."""
        return [el.to_dict() for el in self.elements]

    def get_flagged_elements(self) -> List[TrackedElement]:
        """Get elements that need review."""
        return [el for el in self.elements if el.is_flagged]

    def get_annotated_html(self) -> Optional[str]:
        """
        Returns the HTML with data-sdfi-field attributes injected for all tracked elements.
        This enables the frontend to easily find and highlight elements without XPath/CSS matching.
        """
        if self._soup is None or not self.elements:
            return self._html_content

        # Work on a copy to avoid modifying original
        soup_copy = BeautifulSoup(str(self._soup), 'lxml')

        # Use a fresh used-elements set for annotation pass
        annotation_used: Set[int] = set()
        injected_count = 0

        for tracked in self.elements:
            element = self._find_visible_element_multi_pass(
                soup_copy,
                tracked.extracted_value or "",
                tracked.css_selector,
                check_used=False  # Don't check main _used_elements for annotation
            )

            # Skip if already annotated (dedup within annotation)
            if element and isinstance(element, Tag) and id(element) not in annotation_used:
                element['data-sdfi-field'] = tracked.field_name
                element['data-sdfi-confidence'] = str(tracked.confidence)
                if tracked.is_flagged:
                    element['data-sdfi-flagged'] = 'true'
                annotation_used.add(id(element))
                injected_count += 1
                logger.debug(f"Injected data-sdfi-field='{tracked.field_name}' into DOM")

        logger.info(f"Injected {injected_count}/{len(self.elements)} field markers into HTML")
        return str(soup_copy)

    def clear(self) -> None:
        """Clear all tracked elements."""
        self.elements = []
        self._html_content = None
        self._soup = None
        self._used_elements.clear()


# Task-local tracker instance (safe for concurrent async tasks)
_tracker_var: contextvars.ContextVar[Optional[ElementTracker]] = contextvars.ContextVar(
    'element_tracker', default=None
)


def get_element_tracker() -> ElementTracker:
    """Get the task-local element tracker instance."""
    tracker = _tracker_var.get()
    if tracker is None:
        tracker = ElementTracker()
        _tracker_var.set(tracker)
    return tracker


def reset_element_tracker() -> None:
    """Reset the task-local element tracker."""
    _tracker_var.set(ElementTracker())
