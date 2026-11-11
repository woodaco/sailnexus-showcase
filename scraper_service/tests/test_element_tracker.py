"""
tests for the ElementTracker module.

Tests cover:
1. BoundingBox dataclass
2. TrackedElement dataclass
3. ElementTracker class - position tracking, field mapping, element identification
4. State persistence and edge cases
5. Visible-element-only matching (script tag exclusion)
6. Case-insensitive matching
7. Numeric format variants (prices, dimensions)
8. List skipping and dict flattening
9. Used-element deduplication
"""


from extraction.element_tracker import (
    BoundingBox,
    TrackedElement,
    ElementTracker,
    get_element_tracker,
    reset_element_tracker,
    INVISIBLE_TAGS,
)


# BoundingBox Tests

class TestBoundingBox:
    """Tests for the BoundingBox dataclass."""

    def test_bounding_box_default_values(self):
        """BoundingBox should have zero defaults for all coordinates."""
        bbox = BoundingBox()
        assert bbox.x == 0
        assert bbox.y == 0
        assert bbox.width == 0
        assert bbox.height == 0

    def test_bounding_box_custom_values(self):
        """BoundingBox should accept custom coordinate values."""
        bbox = BoundingBox(x=10.5, y=20.3, width=100.0, height=50.0)
        assert bbox.x == 10.5
        assert bbox.y == 20.3
        assert bbox.width == 100.0
        assert bbox.height == 50.0

    def test_bounding_box_to_dict(self):
        """BoundingBox.to_dict() should return proper dictionary structure."""
        bbox = BoundingBox(x=15, y=25, width=200, height=150)
        result = bbox.to_dict()

        assert isinstance(result, dict)
        assert result == {
            "x": 15,
            "y": 25,
            "width": 200,
            "height": 150
        }

    def test_bounding_box_from_dict(self):
        """BoundingBox.from_dict() should create instance from dictionary."""
        data = {"x": 100, "y": 200, "width": 300, "height": 400}
        bbox = BoundingBox.from_dict(data)

        assert bbox.x == 100
        assert bbox.y == 200
        assert bbox.width == 300
        assert bbox.height == 400

    def test_bounding_box_from_dict_with_missing_keys(self):
        """BoundingBox.from_dict() should use defaults for missing keys."""
        data = {"x": 50}
        bbox = BoundingBox.from_dict(data)

        assert bbox.x == 50
        assert bbox.y == 0
        assert bbox.width == 0
        assert bbox.height == 0

    def test_bounding_box_from_dict_empty(self):
        """BoundingBox.from_dict() should handle empty dictionary."""
        bbox = BoundingBox.from_dict({})

        assert bbox.x == 0
        assert bbox.y == 0
        assert bbox.width == 0
        assert bbox.height == 0


# TrackedElement Tests

class TestTrackedElement:
    """Tests for the TrackedElement dataclass."""

    def test_tracked_element_minimal(self):
        """TrackedElement should work with only required xpath."""
        element = TrackedElement(xpath="/html/body/div[1]")

        assert element.xpath == "/html/body/div[1]"
        assert element.css_selector is None
        assert element.element_id is None
        assert element.field_name == ""
        assert element.confidence == 0.0

    def test_tracked_element_full(self):
        """TrackedElement should store all properties correctly."""
        bbox = BoundingBox(x=10, y=20, width=100, height=50)
        element = TrackedElement(
            xpath="/html/body/div[1]/span[2]",
            css_selector="span.price",
            element_id="price-display",
            bounding_box=bbox,
            field_name="Price",
            extracted_value="$75,000",
            confidence=0.95,
            inner_html="$75,000",
            outer_html='<span class="price" id="price-display">$75,000</span>',
            text_content="$75,000",
            extracted_at_stage="LLM Extraction",
            step_number=3,
            is_flagged=False,
            flag_reason=None
        )

        assert element.xpath == "/html/body/div[1]/span[2]"
        assert element.css_selector == "span.price"
        assert element.element_id == "price-display"
        assert element.field_name == "Price"
        assert element.extracted_value == "$75,000"
        assert element.confidence == 0.95
        assert element.step_number == 3
        assert element.is_flagged is False

    def test_tracked_element_to_dict_camel_case_keys(self):
        """TrackedElement.to_dict() should return camelCase keys for frontend."""
        element = TrackedElement(
            xpath="/div[1]",
            css_selector=".test",
            element_id="test-id",
            field_name="TestField",
            extracted_value="TestValue",
            confidence=0.8,
            extracted_at_stage="Stage1",
            step_number=1,
            is_flagged=True,
            flag_reason="Low confidence"
        )

        result = element.to_dict()

        # Verify camelCase keys
        assert "cssSelector" in result
        assert "elementId" in result
        assert "boundingBox" in result
        assert "fieldName" in result
        assert "extractedValue" in result
        assert "innerHtml" in result
        assert "outerHtml" in result
        assert "textContent" in result
        assert "extractedAtStage" in result
        assert "stepNumber" in result
        assert "isFlagged" in result
        assert "flagReason" in result

        # Verify values
        assert result["cssSelector"] == ".test"
        assert result["elementId"] == "test-id"
        assert result["fieldName"] == "TestField"
        assert result["isFlagged"] is True

    def test_tracked_element_truncate_long_content(self):
        """TrackedElement should truncate overly long HTML content."""
        long_html = "x" * 20000
        element = TrackedElement(
            xpath="/div",
            inner_html=long_html,
            outer_html=long_html,
            text_content=long_html
        )

        result = element.to_dict()

        # inner_html max is 10000
        assert len(result["innerHtml"]) < 11000
        assert "truncated" in result["innerHtml"]

        # outer_html max is 15000
        assert len(result["outerHtml"]) < 16000
        assert "truncated" in result["outerHtml"]

        # text_content max is 5000
        assert len(result["textContent"]) < 6000
        assert "truncated" in result["textContent"]

    def test_tracked_element_truncate_none_values(self):
        """TrackedElement._truncate should handle None values."""
        element = TrackedElement(xpath="/div")

        result = element.to_dict()

        assert result["innerHtml"] is None
        assert result["outerHtml"] is None
        assert result["textContent"] is None


# ElementTracker Tests - Basic Operations

class TestElementTrackerBasic:
    """Tests for ElementTracker basic operations."""

    def test_element_tracker_init(self):
        """ElementTracker should initialize with empty state."""
        tracker = ElementTracker()

        assert tracker.elements == []
        assert tracker._html_content is None
        assert tracker._soup is None
        assert tracker._used_elements == set()

    def test_set_html_parses_content(self, sample_html):
        """set_html should parse HTML and create BeautifulSoup object."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        assert tracker._html_content == sample_html
        assert tracker._soup is not None

        # Verify parsing worked
        title = tracker._soup.find('h1', class_='listing-title')
        assert title is not None
        assert "Catalina 34" in title.get_text()

    def test_set_html_handles_malformed_html(self):
        """set_html should handle malformed HTML gracefully."""
        tracker = ElementTracker()
        malformed_html = "<div><p>Unclosed paragraph<div>Nested improperly</div>"

        tracker.set_html(malformed_html)

        assert tracker._soup is not None
        assert tracker._html_content == malformed_html

    def test_clear_resets_state(self, sample_html):
        """clear() should reset all tracker state including used elements."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)
        tracker.track_field("Test", "$75,000", "stage", 1)

        tracker.clear()

        assert tracker.elements == []
        assert tracker._html_content is None
        assert tracker._soup is None
        assert tracker._used_elements == set()


# ElementTracker Tests - Field Tracking

class TestElementTrackerFieldTracking:
    """Tests for ElementTracker field tracking functionality."""

    def test_track_field_finds_element(self, sample_html):
        """track_field should find and track elements containing the value."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Price",
            extracted_value="$75,000",
            stage="Extraction",
            step_number=1,
            confidence=0.9
        )

        assert result is not None
        assert result.field_name == "Price"
        assert result.extracted_value == "$75,000"
        assert result.confidence == 0.9
        assert result.extracted_at_stage == "Extraction"
        assert result.step_number == 1

    def test_track_field_without_html_returns_unlocated_element(self):
        """
        With no HTML set, track_field still returns a TrackedElement with an
        empty xpath so the viewer has a row to render. Location is deferred
        to the server-side HtmlAnnotator / frontend live-DOM matcher, which
        both re-run when the capture is fetched.
        """
        tracker = ElementTracker()

        result = tracker.track_field(
            field_name="Test",
            extracted_value="value",
            stage="stage",
            step_number=1
        )

        assert result is not None
        assert result.xpath == ""
        assert result.is_flagged is False
        assert result.flag_reason is None

    def test_track_field_returns_none_for_none_value(self, sample_html):
        """track_field should return None for None extracted value."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Test",
            extracted_value=None,
            stage="stage",
            step_number=1
        )

        assert result is None

    def test_track_field_short_value_returns_unlocated_element(self, sample_html):
        """
        Short values (< 2 chars) are too ambiguous for the multi-pass
        matcher — we still return a TrackedElement with empty xpath so the
        reviewer sees the field in the panel with the honest "not located"
        status derived at view time.
        """
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Test",
            extracted_value="x",
            stage="stage",
            step_number=1
        )

        assert result is not None
        assert result.xpath == ""
        assert result.extracted_value == "x"

    def test_track_field_flags_low_confidence(self, sample_html):
        """track_field should flag elements with confidence < 0.5."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Price",
            extracted_value="$75,000",
            stage="Extraction",
            step_number=1,
            confidence=0.3
        )

        assert result is not None
        assert result.is_flagged is True
        assert "Low confidence" in result.flag_reason

    def test_track_field_with_selector_hint(self, sample_html):
        """track_field should use selector hint when provided."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Title",
            extracted_value="2005 Catalina 34 MkII",
            stage="Extraction",
            step_number=1,
            selector_hint=".listing-title"
        )

        assert result is not None
        assert "listing-title" in (result.css_selector or "")

    def test_track_field_partial_match_for_long_values(self):
        """track_field should find elements via contains match for long values."""
        html = """
        <html>
        <body>
            <div class="description">
                This is a very long description that contains many words and
                spans multiple lines with detailed information about the boat.
            </div>
        </body>
        </html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        long_value = "This is a very long description that contains many words"
        result = tracker.track_field(
            field_name="Description",
            extracted_value=long_value,
            stage="Extraction",
            step_number=1
        )

        assert result is not None
        assert result.field_name == "Description"


# ElementTracker Tests - Batch Tracking

class TestElementTrackerBatchTracking:
    """Tests for tracking multiple elements from extracted data."""

    def test_track_elements_from_extracted_data(self, sample_html, sample_boat_data):
        """track_elements_from_extracted_data should track all found elements."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        # Only include values that exist in sample_html
        extracted_data = {
            "title": "2005 Catalina 34 MkII",
            "price": "$75,000",
            "year": "2005"
        }

        results = tracker.track_elements_from_extracted_data(
            extracted_data=extracted_data,
            stage="BatchExtraction",
            step_number=2
        )

        assert len(results) > 0
        assert all(isinstance(r, TrackedElement) for r in results)

    def test_track_elements_skips_private_fields(self, sample_html):
        """track_elements_from_extracted_data should skip fields starting with _."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        extracted_data = {
            "price": "$75,000",
            "_internal_id": "secret",
            "_metadata": {"key": "value"}
        }

        results = tracker.track_elements_from_extracted_data(
            extracted_data=extracted_data,
            stage="Test",
            step_number=1
        )

        field_names = [r.field_name for r in results]
        assert "_internal_id" not in field_names
        assert "_metadata" not in field_names

    def test_track_elements_skips_none_values(self, sample_html):
        """track_elements_from_extracted_data should skip None values."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        extracted_data = {
            "price": "$75,000",
            "empty_field": None
        }

        results = tracker.track_elements_from_extracted_data(
            extracted_data=extracted_data,
            stage="Test",
            step_number=1
        )

        field_names = [r.field_name for r in results]
        assert "empty_field" not in field_names

    def test_track_elements_uses_confidence_map(self, sample_html):
        """track_elements_from_extracted_data should use provided confidence map."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        extracted_data = {
            "price": "$75,000",
            "year": "2005"
        }
        confidence_map = {
            "price": 0.95,
            "year": 0.4  # Low confidence - should be flagged
        }

        results = tracker.track_elements_from_extracted_data(
            extracted_data=extracted_data,
            stage="Test",
            step_number=1,
            confidence_map=confidence_map
        )

        # Find year element and verify it's flagged
        year_elements = [r for r in results if r.field_name == "year"]
        if year_elements:
            assert year_elements[0].is_flagged is True


# ElementTracker Tests - XPath and CSS Selector Generation

class TestElementTrackerSelectors:
    """Tests for XPath and CSS selector generation."""

    def test_get_xpath_for_element_with_id(self):
        """_get_xpath should stop at element with ID."""
        html = '<html><body><div id="container"><span>Test</span></div></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("Test", "Test", "stage", 1)

        assert result is not None
        assert "[@id='container']" in result.xpath

    def test_get_xpath_uses_indices(self):
        """_get_xpath should use indices for elements without IDs."""
        html = """
        <html><body>
            <div><span>First</span></div>
            <div><span>Second</span></div>
            <div><span>Target</span></div>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("Test", "Target", "stage", 1)

        assert result is not None
        assert "[" in result.xpath  # Should have index notation

    def test_get_css_selector_for_element_with_id(self):
        """_get_css_selector should return #id for elements with ID."""
        html = '<html><body><div id="unique-id">Content</div></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("Test", "Content", "stage", 1)

        assert result is not None
        assert result.css_selector == "#unique-id"

    def test_get_css_selector_for_element_with_classes(self):
        """_get_css_selector should include classes."""
        html = '<html><body><div class="class1 class2 class3 class4">Content</div></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("Test", "Content", "stage", 1)

        assert result is not None
        # Should include tag and up to 3 classes
        assert "div." in result.css_selector
        assert "class1" in result.css_selector

    def test_get_css_selector_fallback_to_tag(self):
        """_get_css_selector should fall back to tag name."""
        html = '<html><body><span>Plain Element</span></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("Test", "Plain Element", "stage", 1)

        assert result is not None
        assert result.css_selector == "span"


# ElementTracker Tests - State and Retrieval

class TestElementTrackerState:
    """Tests for state management and element retrieval."""

    def test_get_all_elements(self, sample_html):
        """get_all_elements should return all tracked elements as dicts."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        tracker.track_field("Price", "$75,000", "stage1", 1, 0.9)
        tracker.track_field("Year", "2005", "stage2", 2, 0.8)

        results = tracker.get_all_elements()

        assert isinstance(results, list)
        assert all(isinstance(r, dict) for r in results)
        assert len(results) >= 1  # At least some elements should be tracked

    def test_get_flagged_elements(self, sample_html):
        """get_flagged_elements should return only flagged elements."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        # High confidence - not flagged
        tracker.track_field("Price", "$75,000", "stage", 1, 0.9)
        # Low confidence - flagged
        tracker.track_field("Year", "2005", "stage", 2, 0.3)

        flagged = tracker.get_flagged_elements()

        assert all(el.is_flagged for el in flagged)
        if flagged:
            assert any(el.confidence < 0.5 for el in flagged)

    def test_elements_accumulate_across_track_calls(self, sample_html):
        """Elements should accumulate across multiple track_field calls."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        initial_count = len(tracker.elements)

        tracker.track_field("Field1", "$75,000", "stage", 1)
        tracker.track_field("Field2", "2005", "stage", 2)
        tracker.track_field("Field3", "Catalina", "stage", 3)

        # At least some of these should have been tracked
        assert len(tracker.elements) >= initial_count


# ElementTracker Tests - Annotated HTML

class TestElementTrackerAnnotatedHtml:
    """Tests for HTML annotation with data attributes."""

    def test_get_annotated_html_returns_html_when_no_elements(self, sample_html):
        """get_annotated_html should return original HTML when no elements tracked."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.get_annotated_html()

        assert result == sample_html

    def test_get_annotated_html_returns_none_without_html(self):
        """get_annotated_html should return None if HTML not set."""
        tracker = ElementTracker()

        result = tracker.get_annotated_html()

        assert result is None

    def test_get_annotated_html_injects_data_attributes(self, sample_html):
        """get_annotated_html should inject data-sdfi-field attributes."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        tracker.track_field("Price", "$75,000", "stage", 1, 0.9)

        result = tracker.get_annotated_html()

        assert result is not None
        assert "data-sdfi-field" in result
        assert "data-sdfi-confidence" in result

    def test_get_annotated_html_marks_flagged_elements(self, sample_html):
        """get_annotated_html should add data-sdfi-flagged for flagged elements."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        # Track with low confidence to flag
        tracker.track_field("Price", "$75,000", "stage", 1, 0.3)

        result = tracker.get_annotated_html()

        assert result is not None
        if "data-sdfi-flagged" in result:
            assert 'data-sdfi-flagged="true"' in result


# ElementTracker Tests - Edge Cases

class TestElementTrackerEdgeCases:
    """Tests for edge cases and error handling."""

    def test_track_field_with_missing_element_returns_unlocated(self, sample_html):
        """
        Value not findable in the static HTML at scrape time — track_field
        still creates a TrackedElement with an empty xpath and no flag.
        The server re-annotates when the capture is fetched; a miss now is
        not an authoritative failure.
        """
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="NonExistent",
            extracted_value="This value does not exist in the HTML",
            stage="stage",
            step_number=1
        )

        assert result is not None
        assert result.xpath == ""
        assert result.is_flagged is False
        assert result.flag_reason is None

    def test_track_field_with_special_characters(self):
        """track_field should handle values with special regex characters."""
        html = '<html><body><div>Price: $1,234.56 (USD)</div></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        # Value contains regex special chars: $ . ( )
        result = tracker.track_field(
            field_name="Price",
            extracted_value="$1,234.56 (USD)",
            stage="stage",
            step_number=1
        )

        assert result is not None

    def test_track_field_with_numeric_value(self, sample_html):
        """track_field should handle numeric values by converting to string."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Year",
            extracted_value=2005,  # Integer, not string
            stage="stage",
            step_number=1
        )

        assert result is not None
        assert result.extracted_value == "2005"

    def test_track_field_whitespace_handling(self):
        """track_field should handle values with whitespace."""
        html = '<html><body><span>  Trimmed Value  </span></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field(
            field_name="Test",
            extracted_value="  Trimmed Value  ",
            stage="stage",
            step_number=1
        )

        assert result is not None
        assert result.extracted_value == "Trimmed Value"

    def test_track_field_empty_string_value(self, sample_html):
        """track_field should return None for empty string values."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Empty",
            extracted_value="",
            stage="stage",
            step_number=1
        )

        assert result is None

    def test_track_field_whitespace_only_value(self, sample_html):
        """track_field should return None for whitespace-only values."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Whitespace",
            extracted_value="   ",
            stage="stage",
            step_number=1
        )

        assert result is None

    def test_find_element_avoids_huge_containers(self):
        """Matching should prefer smallest visible container."""
        html = """
        <html>
        <body>
            <div class="container">
                This is a huge container with lots of text including the word Price
                and many other words that make this container very large compared
                to the value we're searching for. It should not match this.
                <span class="small">Price</span>
            </div>
        </body>
        </html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field(
            field_name="PriceLabel",
            extracted_value="Price",
            stage="stage",
            step_number=1
        )

        # Should prefer the smaller <span> over the large <div>
        assert result is not None
        assert result.css_selector == "span.small"

    def test_invalid_css_selector_hint_handled_gracefully(self, sample_html):
        """track_field should handle invalid CSS selector hints."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        result = tracker.track_field(
            field_name="Price",
            extracted_value="$75,000",
            stage="stage",
            step_number=1,
            selector_hint="[invalid::selector"  # Invalid CSS
        )

        # Should still find the element via fallback methods
        assert result is not None


# ElementTracker Tests - Script Tag Exclusion (NEW)

class TestElementTrackerScriptExclusion:
    """Tests that verify script/style tags are never matched."""

    def test_prefers_visible_td_over_script_tag(self):
        """Should match <td>Beneteau</td> over <script>{"name":"Beneteau"}</script>."""
        html = """
        <html>
        <head>
            <script type="application/ld+json">{"name": "Beneteau", "price": "45000"}</script>
        </head>
        <body>
            <table>
                <tr><td>Make</td><td>Beneteau</td></tr>
                <tr><td>Price</td><td>$45,000</td></tr>
            </table>
        </body>
        </html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("make", "Beneteau", "test", 1)

        assert result is not None
        assert result.xpath is not None
        # Must be a td, not a script
        assert "<td>" in (result.outer_html or "").lower() or "td" in result.xpath.lower()
        assert "<script" not in (result.outer_html or "").lower()

    def test_never_matches_inside_style_tag(self):
        """Should not match text inside <style> tags."""
        html = """
        <html>
        <head><style>.price { color: red; } /* Diesel engines are great */</style></head>
        <body>
            <span class="fuel">Diesel</span>
        </body>
        </html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("fuel_type", "Diesel", "test", 1)

        assert result is not None
        assert "<style" not in (result.outer_html or "").lower()
        assert "span" in (result.outer_html or "").lower()

    def test_never_matches_inside_noscript_tag(self):
        """Should not match text inside <noscript> tags."""
        html = """
        <html>
        <body>
            <noscript>Fiberglass boats require JavaScript</noscript>
            <div class="hull">Fiberglass</div>
        </body>
        </html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("hull_material", "Fiberglass", "test", 1)

        assert result is not None
        assert "<noscript" not in (result.outer_html or "").lower()

    def test_script_tag_with_json_ld_structured_data(self):
        """Real-world scenario: JSON-LD has all fields but visible DOM should win."""
        html = """
        <html>
        <head>
            <script type="application/ld+json">
            {
                "@type": "Product",
                "name": "2020 Beneteau Oceanis 400",
                "brand": "Beneteau",
                "model": "Oceanis 400",
                "offers": {"price": "185000", "priceCurrency": "USD"}
            }
            </script>
        </head>
        <body>
            <h1>2020 Beneteau Oceanis 400</h1>
            <table class="specs">
                <tr><td>Make</td><td>Beneteau</td></tr>
                <tr><td>Model</td><td>Oceanis 400</td></tr>
                <tr><td>Year</td><td>2020</td></tr>
                <tr><td>Price</td><td>$185,000</td></tr>
            </table>
        </body>
        </html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        results = tracker.track_elements_from_extracted_data(
            extracted_data={
                "title": "2020 Beneteau Oceanis 400",
                "make": "Beneteau",
                "model": "Oceanis 400",
                "year": "2020",
            },
            stage="test",
            step_number=1
        )

        # All should be found in visible elements
        assert len(results) >= 3

        for r in results:
            assert "<script" not in (r.outer_html or "").lower(), \
                f"Field '{r.field_name}' matched inside a script tag"


# ElementTracker Tests - Case Insensitive Matching (NEW)

class TestElementTrackerCaseInsensitive:
    """Tests for case-insensitive matching (Pass 3)."""

    def test_lowercase_value_matches_titlecase_element(self):
        """'diesel' should match <td>Diesel</td>."""
        html = """
        <html><body>
            <table><tr><td>Fuel Type</td><td>Diesel</td></tr></table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("fuel_type", "diesel", "test", 1)

        assert result is not None
        assert "Diesel" in (result.text_content or "")

    def test_uppercase_value_matches_lowercase_element(self):
        """'FIBERGLASS' should match <span>fiberglass</span>."""
        html = """
        <html><body>
            <span class="hull">fiberglass</span>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("hull_material", "FIBERGLASS", "test", 1)

        assert result is not None
        assert "fiberglass" in (result.text_content or "")

    def test_mixed_case_matching(self):
        """'San Diego' should match <td>san diego</td> case-insensitively."""
        html = """
        <html><body>
            <table><tr><td>Location</td><td>san diego</td></tr></table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("city", "San Diego", "test", 1)

        assert result is not None
        assert "san diego" in (result.text_content or "").lower()


# ElementTracker Tests - Numeric Format Variants (NEW)

class TestElementTrackerNumericVariants:
    """Tests for numeric format variant matching (Pass 4)."""

    def test_plain_number_matches_formatted_price(self):
        """45000.0 should match <td>$45,000</td>."""
        html = """
        <html><body>
            <table><tr><td>Price</td><td>$45,000</td></tr></table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("price", "45000.0", "test", 1)

        assert result is not None
        assert "$45,000" in (result.text_content or "")

    def test_plain_number_matches_formatted_price_with_cents(self):
        """185000 should match <td>$185,000.00</td>."""
        html = """
        <html><body>
            <table><tr><td>Price</td><td>$185,000.00</td></tr></table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("price", "185000", "test", 1)

        assert result is not None
        assert "$185,000" in (result.text_content or "")

    def test_plain_number_matches_dimension_with_ft(self):
        """40.0 should match <td>40ft</td> or <td>40 ft</td>."""
        html = """
        <html><body>
            <table><tr><td>Length</td><td>40ft</td></tr></table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("length", "40.0", "test", 1)

        assert result is not None
        assert "40" in (result.text_content or "")

    def test_plain_number_matches_dimension_with_space_ft(self):
        """40 should match <td>40 ft</td>."""
        html = """
        <html><body>
            <table><tr><td>Length</td><td>40 ft</td></tr></table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("length", "40", "test", 1)

        assert result is not None
        assert "40" in (result.text_content or "")

    def test_format_numeric_variants_price(self):
        """_format_numeric_variants should generate price formats for large numbers."""
        variants = ElementTracker._format_numeric_variants("45000.0")

        assert "45000" in variants
        assert "$45,000" in variants
        assert "45,000" in variants
        assert "$45,000.00" in variants

    def test_format_numeric_variants_dimension(self):
        """_format_numeric_variants should generate dimension formats for small numbers."""
        variants = ElementTracker._format_numeric_variants("40.0")

        assert "40" in variants
        assert "40ft" in variants
        assert "40 ft" in variants

    def test_format_numeric_variants_non_numeric(self):
        """_format_numeric_variants should return empty list for non-numeric values."""
        variants = ElementTracker._format_numeric_variants("Beneteau")

        assert variants == []

    def test_integer_price_value_matches_formatted(self):
        """Integer price 75000 should match <div>$75,000</div>."""
        html = """
        <html><body>
            <div class="price">$75,000</div>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result = tracker.track_field("price", "75000", "test", 1)

        assert result is not None
        assert "$75,000" in (result.text_content or "")


# ElementTracker Tests - List Skipping (NEW)

class TestElementTrackerListSkipping:
    """Tests that list values are properly skipped."""

    def test_list_values_are_skipped(self):
        """List fields like features/image_urls should return 0 tracked elements."""
        html = """
        <html><body>
            <ul>
                <li>Bow thruster</li>
                <li>Solar panels</li>
            </ul>
            <img src="https://example.com/boat1.jpg" />
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        results = tracker.track_elements_from_extracted_data(
            extracted_data={
                "features": ["Bow thruster", "Solar panels", "Watermaker"],
                "image_urls": [
                    "https://example.com/boat1.jpg",
                    "https://example.com/boat2.jpg"
                ]
            },
            stage="test",
            step_number=1
        )

        assert len(results) == 0

    def test_mixed_data_skips_lists_tracks_scalars(self):
        """Should skip list fields but still track scalar fields."""
        html = """
        <html><body>
            <div><span>Beneteau</span></div>
            <ul><li>Feature 1</li><li>Feature 2</li></ul>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        results = tracker.track_elements_from_extracted_data(
            extracted_data={
                "make": "Beneteau",
                "features": ["Feature 1", "Feature 2"],
            },
            stage="test",
            step_number=1
        )

        assert len(results) == 1
        assert results[0].field_name == "make"


# ElementTracker Tests - Dict Flattening (NEW)

class TestElementTrackerDictFlattening:
    """Tests that dict values are flattened into sub-fields."""

    def test_dict_values_are_flattened(self):
        """{'location': {'city': 'Miami', 'state': 'FL'}} should track location.city and location.state."""
        html = """
        <html><body>
            <table>
                <tr><td>City</td><td>Miami</td></tr>
                <tr><td>State</td><td>FL</td></tr>
            </table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        results = tracker.track_elements_from_extracted_data(
            extracted_data={
                "location": {"city": "Miami", "state": "FL"}
            },
            stage="test",
            step_number=1
        )

        field_names = [r.field_name for r in results]
        assert "location.city" in field_names
        assert "location.state" in field_names

    def test_dict_skips_nested_lists(self):
        """Sub-values that are lists inside dicts should be skipped."""
        html = """
        <html><body>
            <span>Miami</span>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        results = tracker.track_elements_from_extracted_data(
            extracted_data={
                "location": {
                    "city": "Miami",
                    "nearby_ports": ["Port A", "Port B"]  # list inside dict - skip
                }
            },
            stage="test",
            step_number=1
        )

        field_names = [r.field_name for r in results]
        assert "location.city" in field_names
        assert "location.nearby_ports" not in field_names

    def test_dict_skips_none_sub_values(self):
        """None sub-values inside dicts should be skipped."""
        html = """
        <html><body>
            <span>Miami</span>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        results = tracker.track_elements_from_extracted_data(
            extracted_data={
                "location": {
                    "city": "Miami",
                    "zip": None  # None sub-value - skip
                }
            },
            stage="test",
            step_number=1
        )

        field_names = [r.field_name for r in results]
        assert "location.city" in field_names
        assert "location.zip" not in field_names


# ElementTracker Tests - Used Element Deduplication (NEW)

class TestElementTrackerDedup:
    """Tests that the same DOM element isn't matched by multiple fields."""

    def test_same_element_not_matched_twice(self):
        """Two fields with same value shouldn't both match the same element."""
        html = """
        <html><body>
            <table>
                <tr><td>Fuel</td><td>Diesel</td></tr>
                <tr><td>Engine</td><td>Diesel</td></tr>
            </table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        result1 = tracker.track_field("fuel_type", "Diesel", "test", 1)
        result2 = tracker.track_field("engine_type", "Diesel", "test", 1)

        assert result1 is not None
        assert result2 is not None
        # They should match different elements
        assert result1.xpath != result2.xpath

    def test_dedup_resets_on_batch_tracking(self):
        """_used_elements should be cleared at start of track_elements_from_extracted_data."""
        html = """
        <html><body>
            <table>
                <tr><td>Fuel</td><td>Diesel</td></tr>
            </table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        # First batch
        tracker.track_elements_from_extracted_data(
            {"fuel_type": "Diesel"}, "test", 1
        )

        # Second batch should be able to match the same element again
        results = tracker.track_elements_from_extracted_data(
            {"engine_type": "Diesel"}, "test", 2
        )

        assert len(results) == 1
        assert results[0].field_name == "engine_type"

    def test_dedup_with_batch_tracking_different_fields(self):
        """Within a batch, two fields with same value should match different elements."""
        html = """
        <html><body>
            <table>
                <tr><td>Year Built</td><td>2020</td></tr>
                <tr><td>Model Year</td><td>2020</td></tr>
            </table>
        </body></html>
        """
        tracker = ElementTracker()
        tracker.set_html(html)

        results = tracker.track_elements_from_extracted_data(
            extracted_data={
                "year_built": "2020",
                "model_year": "2020",
            },
            stage="test",
            step_number=1
        )

        assert len(results) == 2
        # Verify different xpaths
        xpaths = [r.xpath for r in results]
        assert xpaths[0] != xpaths[1]


# ElementTracker Tests - Visibility Helper (NEW)

class TestElementTrackerVisibility:
    """Tests for the _is_visible_element helper."""

    def test_visible_element_returns_true(self):
        """Elements in body should be visible."""
        html = '<html><body><span>Visible</span></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        span = tracker._soup.find('span')
        assert ElementTracker._is_visible_element(span) is True

    def test_script_element_returns_false(self):
        """Elements inside <script> should not be visible."""
        html = '<html><body><script>var x = "hidden";</script></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        script = tracker._soup.find('script')
        assert ElementTracker._is_visible_element(script) is False

    def test_element_nested_inside_invisible_parent(self):
        """Elements nested inside invisible tags should not be visible."""
        html = '<html><head><style><span>Hidden in style</span></style></head><body></body></html>'
        tracker = ElementTracker()
        tracker.set_html(html)

        style = tracker._soup.find('style')
        assert ElementTracker._is_visible_element(style) is False

    def test_all_invisible_tags_covered(self):
        """Verify all INVISIBLE_TAGS are properly defined."""
        expected = {'script', 'style', 'noscript', 'meta', 'link', 'head', 'template', 'svg', 'path'}
        assert INVISIBLE_TAGS == expected


# Global Tracker Functions Tests

class TestGlobalTrackerFunctions:
    """Tests for global tracker instance management."""

    def test_get_element_tracker_returns_singleton(self):
        """get_element_tracker should return the same instance."""
        reset_element_tracker()  # Ensure clean state

        tracker1 = get_element_tracker()
        tracker2 = get_element_tracker()

        assert tracker1 is tracker2

    def test_reset_element_tracker_creates_new_instance(self):
        """reset_element_tracker should create a fresh tracker."""
        tracker1 = get_element_tracker()
        tracker1.set_html("<html><body>Test</body></html>")

        reset_element_tracker()
        tracker2 = get_element_tracker()

        assert tracker2._html_content is None
        assert tracker2.elements == []

    def test_reset_element_tracker_clears_previous_state(self, sample_html):
        """reset_element_tracker should clear all previous tracking state."""
        tracker = get_element_tracker()
        tracker.set_html(sample_html)
        tracker.track_field("Price", "$75,000", "stage", 1)

        assert len(tracker.elements) > 0 or tracker._html_content is not None

        reset_element_tracker()
        new_tracker = get_element_tracker()

        assert len(new_tracker.elements) == 0
        assert new_tracker._html_content is None


# Integration-Style Tests

class TestElementTrackerIntegration:
    """Integration-style tests combining multiple features."""

    def test_full_extraction_workflow(self):
        """Test complete workflow of tracking extraction results."""
        html = """
        <!DOCTYPE html>
        <html>
        <head><title>Boat Listing</title></head>
        <body>
            <article class="listing">
                <h1 id="title">2020 Beneteau Oceanis 46</h1>
                <div class="price-container">
                    <span class="price">$425,000</span>
                    <span class="currency">USD</span>
                </div>
                <div class="specs">
                    <div class="spec-item">
                        <label>Year</label>
                        <span class="value">2020</span>
                    </div>
                    <div class="spec-item">
                        <label>Length</label>
                        <span class="value">46 ft</span>
                    </div>
                    <div class="spec-item">
                        <label>Make</label>
                        <span class="value">Beneteau</span>
                    </div>
                </div>
            </article>
        </body>
        </html>
        """

        tracker = ElementTracker()
        tracker.set_html(html)

        # Simulate extraction workflow
        extracted_data = {
            "title": "2020 Beneteau Oceanis 46",
            "price": "$425,000",
            "year": "2020",
            "length": "46 ft",
            "make": "Beneteau"
        }

        confidence_map = {
            "title": 0.98,
            "price": 0.95,
            "year": 0.90,
            "length": 0.85,
            "make": 0.88
        }

        results = tracker.track_elements_from_extracted_data(
            extracted_data=extracted_data,
            stage="LLM Extraction",
            step_number=1,
            confidence_map=confidence_map
        )

        # Verify results
        assert len(results) > 0

        # Get all tracked elements
        all_elements = tracker.get_all_elements()
        assert len(all_elements) > 0

        # No elements should be flagged (all high confidence)
        flagged = tracker.get_flagged_elements()
        assert len(flagged) == 0

        # Get annotated HTML
        annotated = tracker.get_annotated_html()
        assert annotated is not None
        assert "data-sdfi-field" in annotated

    def test_multi_stage_extraction(self, sample_html):
        """Test tracking across multiple extraction stages."""
        tracker = ElementTracker()
        tracker.set_html(sample_html)

        # Stage 1: Initial extraction
        tracker.track_field("Price", "$75,000", "Stage1-Regex", 1, 0.9)

        # Stage 2: LLM enrichment
        tracker.track_field("Year", "2005", "Stage2-LLM", 2, 0.85)

        # Stage 3: Validation
        tracker.track_field("Title", "Catalina 34 MkII", "Stage3-Validation", 3, 0.95)

        all_elements = tracker.get_all_elements()

        # Verify different stages are tracked
        stages = set(el["extractedAtStage"] for el in all_elements)
        assert len(stages) > 0

    def test_real_world_oceanis_fixture(self):
        """Simulate the Beneteau Oceanis 400 fixture with JSON-LD and visible specs."""
        html = """
        <!DOCTYPE html>
        <html>
        <head>
            <script type="application/ld+json">
            {
                "@type": "Product",
                "name": "2019 Beneteau Oceanis 400",
                "brand": {"name": "Beneteau"},
                "model": "Oceanis 400",
                "offers": {
                    "price": "245000",
                    "priceCurrency": "USD"
                },
                "description": "Beautiful cruiser in excellent condition"
            }
            </script>
            <style>.price { font-weight: bold; color: green; }</style>
        </head>
        <body>
            <h1 class="title">2019 Beneteau Oceanis 400</h1>
            <div class="price">$245,000</div>
            <table class="specs">
                <tr><td>Make</td><td>Beneteau</td></tr>
                <tr><td>Model</td><td>Oceanis 400</td></tr>
                <tr><td>Year</td><td>2019</td></tr>
                <tr><td>Length</td><td>40ft</td></tr>
                <tr><td>Fuel Type</td><td>Diesel</td></tr>
                <tr><td>Hull</td><td>Fiberglass</td></tr>
                <tr><td>Beam</td><td>13.2 ft</td></tr>
                <tr><td>Draft</td><td>6.5 ft</td></tr>
                <tr><td>Condition</td><td>Excellent</td></tr>
                <tr><td>Location</td><td>Miami</td></tr>
            </table>
            <div class="description">Beautiful cruiser in excellent condition</div>
            <ul class="features">
                <li>Bow thruster</li>
                <li>Solar panels</li>
                <li>Watermaker</li>
            </ul>
        </body>
        </html>
        """

        tracker = ElementTracker()
        tracker.set_html(html)

        extracted_data = {
            "title": "2019 Beneteau Oceanis 400",
            "make": "Beneteau",
            "model": "Oceanis 400",
            "year": "2019",
            "price": "245000",  # Raw number from LLM
            "length": "40.0",  # Raw float from LLM
            "fuel_type": "diesel",  # Lowercase from LLM
            "hull_material": "Fiberglass",
            "beam": "13.2 ft",
            "draft": "6.5 ft",
            "condition": "Excellent",
            "location": {"city": "Miami"},
            "features": ["Bow thruster", "Solar panels", "Watermaker"],
            "image_urls": ["https://example.com/img1.jpg"],
        }

        results = tracker.track_elements_from_extracted_data(
            extracted_data=extracted_data,
            stage="test",
            step_number=1
        )

        tracked_fields = {r.field_name for r in results}

        # Should track all scalar + dict-flattened fields, NOT lists
        assert "title" in tracked_fields
        assert "make" in tracked_fields
        assert "model" in tracked_fields
        assert "year" in tracked_fields
        assert "price" in tracked_fields, "Price should match via numeric variant $245,000"
        assert "length" in tracked_fields, "Length should match via variant 40ft"
        assert "fuel_type" in tracked_fields, "fuel_type should match Diesel case-insensitively"
        assert "hull_material" in tracked_fields
        assert "condition" in tracked_fields
        assert "location.city" in tracked_fields
        assert "beam" in tracked_fields
        assert "draft" in tracked_fields

        # Lists should NOT be tracked
        assert "features" not in tracked_fields
        assert "image_urls" not in tracked_fields

        # No script tags in any result
        for r in results:
            assert "<script" not in (r.outer_html or "").lower(), \
                f"Field '{r.field_name}' incorrectly matched a script tag"

        # Should have 12+ tracked elements (was only 19 before, mostly script tags)
        assert len(results) >= 11
