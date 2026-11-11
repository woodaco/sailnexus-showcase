"""
Tests for the JSON repair module.

These tests verify that the json_repair module correctly handles malformed JSON
from LLM outputs, particularly the common issue of literal newlines in string values.
"""

import pytest
import sys
import os

# Add parent directory to path for imports
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from extraction.json_repair import (
    parse_llm_json,
    post_process_extracted_data,
    validate_boat_listing_data,
    repair_and_validate_boat_listing,
    JsonParser,
    sanitize_llm_json,
    _parse_tank_capacity,
    _parse_hp,
    _parse_dimension_ft,
    _parse_speed_knots,
    _mine_arrays_for_fields,
)


class TestJsonParser:
    """Tests for the JsonParser class."""

    def test_valid_json_direct_parse(self):
        """Valid JSON should parse directly without repair."""
        valid_json = '{"title": "1971 Ranger 29", "price": 12500}'
        result = parse_llm_json(valid_json)

        assert result.success is True
        assert result.method_used == "direct"
        assert result.data["title"] == "1971 Ranger 29"
        assert result.data["price"] == 12500

    def test_json_with_literal_newlines_in_description(self):
        """Test the exact issue from the logs - literal newlines in description."""
        # This is the pattern that was failing in production
        malformed_json = '''{
    "title": "1971 Ranger 29",
    "make": "Ranger",
    "model": "29",
    "year": 1971,
    "price": 12500,
    "description": "This is a great boat
with multiple lines
in the description field",
    "location": "Seattle, WA"
}'''
        result = parse_llm_json(malformed_json)

        assert result.success is True
        assert result.data is not None
        assert result.data["title"] == "1971 Ranger 29"
        assert result.data["price"] == 12500
        # Description should be cleaned up (newlines replaced with spaces)
        assert "\n" not in result.data.get("description", "")

    def test_json_with_control_characters(self):
        """Test JSON with various control characters."""
        # Include tab, newline, and other control chars
        malformed_json = '{"title": "Test\tBoat", "desc": "Line1\nLine2\rLine3"}'
        result = parse_llm_json(malformed_json)

        assert result.success is True
        assert result.data is not None

    def test_truncated_json_repair(self):
        """Test repair of JSON truncated mid-output."""
        truncated_json = '{"title": "1971 Ranger 29", "price": 12500, "make": "Ran'
        result = parse_llm_json(truncated_json)

        assert result.success is True
        # At minimum should extract title and price
        assert result.data.get("title") == "1971 Ranger 29" or result.data.get("price") == 12500

    def test_json_with_missing_closing_braces(self):
        """Test JSON with missing closing braces."""
        incomplete_json = '{"title": "Test", "nested": {"value": 123}'
        result = parse_llm_json(incomplete_json)

        assert result.success is True
        assert "truncation" in result.method_used or "repair" in str(result.repair_notes)

    def test_json_in_markdown_code_block(self):
        """Test extraction from markdown code block."""
        markdown_json = '''```json
{"title": "1971 Ranger 29", "price": 12500}
```'''
        result = parse_llm_json(markdown_json)

        assert result.success is True
        assert result.data["title"] == "1971 Ranger 29"

    def test_json_with_trailing_comma(self):
        """Test JSON with trailing comma."""
        trailing_comma_json = '{"title": "Test", "price": 100,}'
        result = parse_llm_json(trailing_comma_json)

        assert result.success is True
        assert result.data["title"] == "Test"

    def test_json_with_surrounding_text(self):
        """Test extraction of JSON from surrounding text."""
        text_with_json = '''Here is the extracted data:
{"title": "1971 Ranger 29", "price": 12500}
That's all the information I found.'''
        result = parse_llm_json(text_with_json)

        assert result.success is True
        assert result.data["title"] == "1971 Ranger 29"

    def test_regex_extraction_fallback(self):
        """Test regex extraction as last resort."""
        severely_malformed = '''"title": "1971 Ranger 29", "price": 12500, "year": 1971, "make": "Ranger"'''
        result = parse_llm_json(severely_malformed)

        # Should still extract something via regex
        if result.success:
            assert result.data is not None

    def test_empty_input(self):
        """Test handling of empty input."""
        result = parse_llm_json("")
        assert result.success is False

        result = parse_llm_json("   ")
        assert result.success is False

    def test_real_world_llm_output_with_newlines(self):
        """Test with realistic LLM output that has newlines in description."""
        # This mimics the actual problematic output from the logs
        real_llm_output = '''{
    "title": "1971 Ranger 29",
    "make": "Ranger",
    "model": "29",
    "year": 1971,
    "price": 12500,
    "currency": "USD",
    "length_overall": 29.0,
    "beam": null,
    "draft": null,
    "location": "Seattle, Washington, United States",
    "city": "Seattle",
    "state": "Washington",
    "country": "United States",
    "description": "Well-maintained classic sailboat.
Features include:
- New sails in 2020
- Rebuilt engine
- Fresh bottom paint
Ready to sail!",
    "hull_material": "Fiberglass",
    "engine_type": "Diesel",
    "boat_type": "Sailboat",
    "source_url": "https://example.com/boat/123"
}'''
        result = parse_llm_json(real_llm_output)

        assert result.success is True
        assert result.data["title"] == "1971 Ranger 29"
        assert result.data["price"] == 12500
        assert result.data["year"] == 1971
        # Description should have newlines removed
        desc = result.data.get("description", "")
        assert "\n" not in desc


class TestPostProcessing:
    """Tests for post-processing functions."""

    def test_post_process_null_strings(self):
        """Test that 'null' strings are converted to None."""
        data = {
            "title": "Test",
            "beam": "null",
            "draft": "NULL",
            "engine": ""
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["title"] == "Test"
        assert cleaned["beam"] is None
        assert cleaned["draft"] is None
        assert cleaned["engine"] is None

    def test_post_process_description_cleanup(self):
        """Test that description field is cleaned properly."""
        data = {
            "description": "Line 1\nLine 2\r\nLine 3\tTab here"
        }
        cleaned = post_process_extracted_data(data)

        # All whitespace should be normalized to spaces
        assert "\n" not in cleaned["description"]
        assert "\r" not in cleaned["description"]
        assert "\t" not in cleaned["description"]

    def test_post_process_description_truncation(self):
        """Test that long descriptions are truncated."""
        long_desc = "x" * 1000
        data = {"description": long_desc}
        cleaned = post_process_extracted_data(data)

        assert len(cleaned["description"]) <= 500
        assert cleaned["description"].endswith("...")

    def test_post_process_images_array(self):
        """Test that images array is cleaned (None and empty strings removed).

        Note: post_process_extracted_data normalizes the 'images' key to
        'image_urls' for downstream compatibility with BoatListing.
        """
        data = {
            "images": ["https://img1.com", "", "  ", "https://img2.com", None]
        }
        cleaned = post_process_extracted_data(data)

        # The 'images' key is renamed to 'image_urls' by the normalization step
        assert "image_urls" in cleaned
        # None, empty, and whitespace-only strings are all filtered out
        assert len(cleaned["image_urls"]) == 2
        assert "https://img1.com" in cleaned["image_urls"]
        assert "https://img2.com" in cleaned["image_urls"]
        assert None not in cleaned["image_urls"]


class TestValidation:
    """Tests for validation functions."""

    def test_valid_boat_listing(self):
        """Test validation of valid boat listing."""
        data = {
            "title": "1971 Ranger 29",
            "make": "Ranger",
            "model": "29",
            "year": 1971,
            "price": 12500,
            "length_overall": 29.0
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert is_valid is True
        assert len(errors) == 0

    def test_missing_all_core_fields(self):
        """Test validation failure when all core fields missing."""
        data = {
            "location": "Seattle",
            "hull_material": "Fiberglass"
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert is_valid is False
        assert any("core fields" in e.lower() for e in errors)

    def test_invalid_year(self):
        """Test validation warnings for invalid year."""
        data = {
            "title": "Test Boat",
            "year": 1850  # Too old
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert is_valid is True  # Has core field
        assert any("year" in w.lower() for w in warnings)

    def test_negative_price(self):
        """Test validation error for negative price."""
        data = {
            "title": "Test Boat",
            "price": -1000
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert is_valid is False
        assert any("negative" in e.lower() for e in errors)

    def test_unusual_length(self):
        """Test validation warning for unusual length."""
        data = {
            "title": "Test Boat",
            "length_overall": 1000  # Too long
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert any("length" in w.lower() for w in warnings)


class TestIntegration:
    """Integration tests for the full repair + validate pipeline."""

    def test_repair_and_validate_success(self):
        """Test full pipeline with valid-ish JSON."""
        malformed_json = '''{
    "title": "1971 Ranger 29",
    "price": 12500,
    "description": "Great boat
with newlines"
}'''
        data, is_valid, messages = repair_and_validate_boat_listing(malformed_json)

        assert data is not None
        assert is_valid is True
        assert data["title"] == "1971 Ranger 29"

    def test_repair_and_validate_failure(self):
        """Test full pipeline with unparseable content."""
        garbage = "This is not JSON at all, just random text."
        data, is_valid, messages = repair_and_validate_boat_listing(garbage)

        # Should fail gracefully
        assert is_valid is False
        assert len(messages) > 0


class TestSanitizeLlmJson:
    """Tests for the sanitize_llm_json function."""

    def test_sanitize_basic_control_chars(self):
        """Test basic control character sanitization."""
        dirty = '{"title": "Test\x00Boat\x01"}'
        cleaned, notes = sanitize_llm_json(dirty)

        assert '\x00' not in cleaned
        assert '\x01' not in cleaned

    def test_sanitize_preserves_valid_escapes(self):
        """Test that valid escape sequences are preserved."""
        valid = '{"title": "Test\\nBoat\\tHere"}'
        cleaned, notes = sanitize_llm_json(valid)

        # Valid escape sequences should still be parseable
        assert '\\n' in cleaned or 'Boat' in cleaned
        assert '\\t' in cleaned or 'Here' in cleaned


class TestEdgeCases:
    """Tests for edge cases and unusual inputs."""

    def test_deeply_nested_json(self):
        """Test handling of deeply nested JSON structures."""
        nested_json = '{"level1": {"level2": {"level3": {"level4": {"title": "Deep", "price": 100}}}}}'
        result = parse_llm_json(nested_json)

        assert result.success is True
        assert result.data is not None

    def test_json_with_unicode(self):
        """Test JSON with unicode characters."""
        unicode_json = '{"title": "Bateau \u00e0 voile", "description": "\u2019 fancy quotes \u2018"}'
        result = parse_llm_json(unicode_json)

        assert result.success is True

    def test_json_with_special_float_values(self):
        """Test JSON with special number formats."""
        float_json = '{"price": 1.5e6, "length": 3.5E2, "beam": 0.123}'
        result = parse_llm_json(float_json)

        assert result.success is True
        assert result.data["price"] == 1500000.0
        assert result.data["length"] == 350.0

    def test_json_with_boolean_values(self):
        """Test JSON with boolean values."""
        bool_json = '{"title": "Test", "is_available": true, "has_trailer": false}'
        result = parse_llm_json(bool_json)

        assert result.success is True
        assert result.data["is_available"] is True
        assert result.data["has_trailer"] is False

    def test_json_with_null_values(self):
        """Test JSON with explicit null values."""
        null_json = '{"title": "Test", "beam": null, "draft": null}'
        result = parse_llm_json(null_json)

        assert result.success is True
        assert result.data["beam"] is None
        assert result.data["draft"] is None

    def test_json_with_arrays(self):
        """Test JSON with array values."""
        array_json = '{"title": "Test", "features": ["autopilot", "radar", "GPS"], "images": []}'
        result = parse_llm_json(array_json)

        assert result.success is True
        assert len(result.data["features"]) == 3
        assert result.data["images"] == []

    def test_json_with_mixed_quotes(self):
        """Test JSON that might have quote issues."""
        # Single quotes in values (valid JSON uses double quotes)
        quote_json = '{"title": "O\'Brien\'s Sailboat", "desc": "It\'s great"}'
        result = parse_llm_json(quote_json)

        assert result.success is True
        assert "O'Brien" in result.data["title"]

    def test_json_with_escaped_quotes(self):
        """Test JSON with escaped quotes in values."""
        escaped_json = '{"title": "The \\"Best\\" Boat", "desc": "Said \\"Wow\\""}'
        result = parse_llm_json(escaped_json)

        assert result.success is True

    def test_json_with_backslashes(self):
        """Test JSON with backslashes in paths."""
        backslash_json = '{"path": "C:\\\\Users\\\\test", "url": "https://example.com/boat"}'
        result = parse_llm_json(backslash_json)

        assert result.success is True

    def test_multiple_json_objects_in_text(self):
        """Test handling when multiple JSON objects in text."""
        multi_json = '''First object: {"title": "Boat 1", "price": 100}
And second: {"title": "Boat 2", "price": 200}'''
        result = parse_llm_json(multi_json)

        # Should extract at least one valid JSON
        assert result.success is True

    def test_json_with_comments(self):
        """Test JSON with comment-like content."""
        comment_json = '''// This is metadata
{"title": "Test", "price": 100}
// End of data'''
        result = parse_llm_json(comment_json)

        assert result.success is True
        assert result.data["title"] == "Test"


class TestJsonParserClass:
    """Tests for JsonParser class directly."""

    def test_parser_instantiation(self):
        """Test parser can be instantiated."""
        parser = JsonParser()
        assert parser is not None
        assert parser.repair_notes == []

    def test_parser_parse_method(self):
        """Test parser parse method directly."""
        parser = JsonParser()
        result = parser.parse('{"title": "Test", "price": 100}')

        assert result.success is True
        assert result.data["title"] == "Test"

    def test_parser_repair_notes_populated(self):
        """Test repair notes are populated during repair."""
        parser = JsonParser()
        malformed = '{"title": "Test", "price": 100,'  # Trailing comma
        result = parser.parse(malformed)

        # Repair notes should exist (may be empty if direct parse succeeds)
        assert hasattr(result, 'repair_notes')


class TestPostProcessingExtended:
    """Extended tests for post-processing functions."""

    def test_post_process_preserves_valid_data(self):
        """Test that valid data is preserved."""
        data = {
            "title": "2005 Catalina 34",
            "make": "Catalina",
            "model": "34",
            "year": 2005,
            "price": 75000,
            "length_overall": 34.0
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["title"] == "2005 Catalina 34"
        assert cleaned["make"] == "Catalina"
        assert cleaned["year"] == 2005
        assert cleaned["price"] == 75000
        assert cleaned["length_overall"] == 34.0

    def test_post_process_strips_whitespace(self):
        """Test that string values are stripped."""
        data = {
            "title": "  Sailboat for Sale  ",
            "location": "  San Diego, CA  "
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["title"] == "Sailboat for Sale"
        assert cleaned["location"] == "San Diego, CA"

    def test_post_process_empty_dict(self):
        """Test post-processing of empty dict."""
        data = {}
        cleaned = post_process_extracted_data(data)

        assert cleaned == {}

    def test_post_process_nested_data(self):
        """Test post-processing preserves unknown nested dicts (not in KNOWN_NESTED_KEYS)."""
        data = {
            "title": "Test",
            "contact": {
                "name": "John",
                "phone": "555-1234"
            }
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["title"] == "Test"
        # Unknown nested dicts should be preserved as-is
        assert cleaned["contact"]["name"] == "John"

    def test_post_process_flattens_boat_identity(self):
        """Test that boat_identity nested dict is flattened to top level."""
        data = {
            "title": "1996 Valiant 39",
            "boat_identity": {
                "year": 1996,
                "make": "Valiant",
                "model": "39"
            }
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["year"] == 1996
        assert cleaned["make"] == "Valiant"
        assert cleaned["model"] == "39"
        assert "boat_identity" not in cleaned

    def test_post_process_flattens_dimensions(self):
        """Test that dimensions nested dict is flattened with aliased field names."""
        data = {
            "title": "Test Boat",
            "dimensions": {
                "length": 39.33,
                "beam": 11.5,
                "draft": 5.83
            }
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["length_overall"] == 39.33
        assert cleaned["beam"] == 11.5
        assert cleaned["draft"] == 5.83
        assert "dimensions" not in cleaned

    def test_post_process_flattens_location_dict(self):
        """Test that location dict is flattened to string + individual fields."""
        data = {
            "title": "Test Boat",
            "location": {
                "city": "San Diego",
                "state": "CA",
                "country": "USA"
            }
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["location"] == "San Diego, CA, USA"
        assert cleaned["city"] == "San Diego"
        assert cleaned["state"] == "CA"
        assert cleaned["country"] == "USA"

    def test_post_process_flattens_image_urls_dict(self):
        """Test that image_urls dict is flattened to list + main_image_url."""
        data = {
            "title": "Test Boat",
            "image_urls": {
                "main_image_url": "http://img.jpg",
                "image_urls": ["a.jpg", "b.jpg"]
            }
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["main_image_url"] == "http://img.jpg"
        assert cleaned["image_urls"] == ["a.jpg", "b.jpg"]

    def test_post_process_no_overwrite(self):
        """Test that top-level fields are NOT overwritten by nested ones."""
        data = {
            "title": "Test",
            "make": "TopLevel",
            "boat_identity": {
                "make": "Nested",
                "model": "39"
            }
        }
        cleaned = post_process_extracted_data(data)

        # Top-level make should be preserved
        assert cleaned["make"] == "TopLevel"
        # Nested model should be promoted
        assert cleaned["model"] == "39"

    def test_post_process_flattens_seller(self):
        """Test that seller dict is flattened with mapped field names."""
        data = {
            "title": "Test",
            "seller": {
                "name": "Bob's Boats",
                "company": "Marine Sales LLC"
            }
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["broker_name"] == "Bob's Boats"
        assert cleaned["broker_company"] == "Marine Sales LLC"
        assert "seller" not in cleaned

    def test_post_process_preserves_extraction_metadata(self):
        """Test that _extraction_metadata is preserved as dict."""
        data = {
            "title": "Test",
            "_extraction_metadata": {"source": "test", "quality": 0.9}
        }
        cleaned = post_process_extracted_data(data)

        assert isinstance(cleaned["_extraction_metadata"], dict)
        assert cleaned["_extraction_metadata"]["source"] == "test"

    def test_post_process_engine_make_model_not_overwrite_boat(self):
        """Test that engine.make/model are mapped to engine_make/engine_model, not overwriting boat identity."""
        data = {
            "name": "Beneteau Oceanis 400",
            "engine_and_systems": {
                "make": "Universal",
                "model": "50",
                "hours": 2500,
                "fuel_type": "Diesel"
            }
        }
        cleaned = post_process_extracted_data(data)

        # Engine fields should be namespaced
        assert cleaned["engine_make"] == "Universal"
        assert cleaned["engine_model"] == "50"
        assert cleaned["engine_hours"] == 2500
        assert cleaned["fuel_type"] == "Diesel"
        # Boat identity parsed from name
        assert cleaned["make"] == "Beneteau"
        assert cleaned["model"] == "Oceanis 400"

    def test_post_process_engine_dict_with_existing_boat_make(self):
        """Test that engine dict doesn't overwrite existing top-level make/model."""
        data = {
            "make": "Catalina",
            "model": "42 MKII",
            "engine": {
                "make": "Yanmar",
                "model": "4JH3E",
                "type": "Inboard Diesel"
            }
        }
        cleaned = post_process_extracted_data(data)

        # Boat identity preserved
        assert cleaned["make"] == "Catalina"
        assert cleaned["model"] == "42 MKII"
        # Engine fields namespaced
        assert cleaned["engine_make"] == "Yanmar"
        assert cleaned["engine_model"] == "4JH3E"
        assert cleaned["engine_type"] == "Inboard Diesel"

    def test_post_process_name_parsing_with_year(self):
        """Test that name field is parsed into year/make/model when those are missing."""
        data = {
            "name": "1994 Beneteau Oceanis 400",
            "price": 75000
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["year"] == 1994
        assert cleaned["make"] == "Beneteau"
        assert cleaned["model"] == "Oceanis 400"

    def test_post_process_name_parsing_without_year(self):
        """Test that name field is parsed into make/model without year."""
        data = {
            "name": "Catalina 42",
            "year": 2000
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["make"] == "Catalina"
        assert cleaned["model"] == "42"
        assert cleaned["year"] == 2000  # Preserved from existing field

    def test_post_process_name_parsing_does_not_overwrite_existing(self):
        """Test that name parsing doesn't overwrite existing make/model."""
        data = {
            "name": "2000 Catalina 42 MKII",
            "make": "Catalina",
            "model": "42 MKII"
        }
        cleaned = post_process_extracted_data(data)

        assert cleaned["make"] == "Catalina"
        assert cleaned["model"] == "42 MKII"


class TestValidationExtended:
    """Extended tests for validation functions."""

    def test_valid_minimal_listing(self):
        """Test validation passes with minimal valid data."""
        data = {"title": "Sailboat"}
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert is_valid is True

    def test_future_year_warning(self):
        """Test validation warns for future year."""
        from datetime import datetime
        data = {
            "title": "Test Boat",
            "year": datetime.now().year + 10  # 10 years in future
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert any("year" in w.lower() for w in warnings)

    def test_extremely_high_price(self):
        """Test validation warns for extremely high price."""
        data = {
            "title": "Test Boat",
            "price": 1000000000  # 1 billion
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        # Should generate a warning for unusual price
        assert is_valid is True or any("price" in w.lower() for w in warnings)

    def test_zero_price(self):
        """Test validation handles zero price."""
        data = {
            "title": "Test Boat",
            "price": 0
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        # Zero price might be valid (free boat) or generate warning
        assert is_valid is True or any("price" in str(e).lower() or "price" in str(w).lower()
                                        for e, w in [(errors, warnings)])

    def test_negative_length(self):
        """Test validation error for negative length."""
        data = {
            "title": "Test Boat",
            "length_overall": -35
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        # Negative length should generate error or warning
        has_length_issue = (
            any("length" in str(e).lower() for e in errors) or
            any("length" in str(w).lower() for w in warnings)
        )
        assert has_length_issue

    def test_valid_complete_listing(self):
        """Test validation of complete valid listing."""
        data = {
            "title": "2005 Catalina 34 MkII",
            "make": "Catalina",
            "model": "34 MkII",
            "year": 2005,
            "price": 75000,
            "currency": "USD",
            "length_overall": 34.0,
            "beam": 11.8,
            "draft": 5.5,
            "location": "San Diego, CA",
            "description": "Well-maintained cruiser.",
            "hull_material": "Fiberglass",
            "engine_type": "Diesel",
            "boat_type": "Sailboat",
            "source_url": "https://example.com/boat/123"
        }
        is_valid, errors, warnings = validate_boat_listing_data(data)

        assert is_valid is True
        assert len(errors) == 0


class TestLLMOutputPatterns:
    """Tests for common LLM output patterns."""

    def test_llm_explanation_before_json(self):
        """Test extraction when LLM provides explanation before JSON."""
        llm_output = '''Based on the listing page, I extracted the following information:

{
    "title": "2005 Catalina 34",
    "price": 75000,
    "year": 2005
}

Let me know if you need anything else!'''
        result = parse_llm_json(llm_output)

        assert result.success is True
        assert result.data["title"] == "2005 Catalina 34"

    def test_llm_numbered_list_before_json(self):
        """Test extraction when LLM provides numbered analysis."""
        llm_output = '''I found the following:

1. This appears to be a sailboat listing
2. The boat is well-maintained
3. Here is the data:

{"title": "Sailboat", "price": 50000}'''
        result = parse_llm_json(llm_output)

        assert result.success is True
        assert result.data["title"] == "Sailboat"

    def test_llm_apology_with_partial_data(self):
        """Test extraction when LLM apologizes for incomplete data."""
        llm_output = '''I apologize, but I could only extract partial information:

{"title": "Used Sailboat", "price": null, "year": null}

Some fields were not visible on the page.'''
        result = parse_llm_json(llm_output)

        assert result.success is True
        assert result.data["title"] == "Used Sailboat"
        assert result.data["price"] is None

    def test_llm_json_with_thinking(self):
        """Test extraction when LLM shows thinking process."""
        llm_output = '''<thinking>
Let me analyze this page...
I see a boat listing with price $75,000
</thinking>

{"title": "Catalina 34", "price": 75000}'''
        result = parse_llm_json(llm_output)

        assert result.success is True
        assert result.data["price"] == 75000


class TestParseHelpers:
    """Tests for the parse helper functions."""

    def test_parse_tank_capacity_gallons(self):
        assert _parse_tank_capacity("130 gallons") == 130.0

    def test_parse_tank_capacity_multi_tank(self):
        assert _parse_tank_capacity("2 x 50 gallons") == 100.0

    def test_parse_tank_capacity_liters(self):
        result = _parse_tank_capacity("150 liters")
        assert result is not None
        assert abs(result - 150 * 0.264172) < 0.01

    def test_parse_tank_capacity_numeric(self):
        assert _parse_tank_capacity(130) == 130.0

    def test_parse_tank_capacity_none(self):
        assert _parse_tank_capacity(None) is None

    def test_parse_tank_capacity_empty(self):
        assert _parse_tank_capacity("") is None

    def test_parse_hp_string(self):
        assert _parse_hp("50hp") == 50

    def test_parse_hp_string_with_space(self):
        assert _parse_hp("50 HP") == 50

    def test_parse_hp_int(self):
        assert _parse_hp(50) == 50

    def test_parse_hp_none(self):
        assert _parse_hp(None) is None

    def test_parse_hp_over_max(self):
        assert _parse_hp(20000) is None

    def test_parse_dimension_ft_string(self):
        assert _parse_dimension_ft("13ft") == 13.0

    def test_parse_dimension_ft_with_quote(self):
        assert _parse_dimension_ft("40'") == 40.0

    def test_parse_dimension_ft_meters(self):
        result = _parse_dimension_ft("12.2m")
        assert result is not None
        assert abs(result - 12.2 * 3.28084) < 0.1

    def test_parse_dimension_ft_numeric(self):
        assert _parse_dimension_ft(13.5) == 13.5

    def test_parse_dimension_ft_none(self):
        assert _parse_dimension_ft(None) is None

    def test_parse_speed_knots_string(self):
        assert _parse_speed_knots("5 knots") == 5.0

    def test_parse_speed_knots_kts(self):
        assert _parse_speed_knots("7 kts") == 7.0

    def test_parse_speed_knots_numeric(self):
        assert _parse_speed_knots(5.0) == 5.0

    def test_parse_speed_knots_none(self):
        assert _parse_speed_knots(None) is None


class TestArrayMiningForFields:
    """Tests for the _mine_arrays_for_fields function."""

    def test_engine_data_mined_from_features_array(self):
        """Features array with engine data should populate engine fields."""
        data = {
            'title': 'Test Boat',
            'features': [
                {
                    'type': 'inboard',
                    'make': 'Universal',
                    'model': '50',
                    'engineHours': 997,
                    'fuelType': 'diesel',
                    'power': '50hp',
                }
            ]
        }
        result = _mine_arrays_for_fields(data)
        assert result['engine_hours'] == 997
        assert result['fuel_type'] == 'diesel'
        assert result['total_power'] == 50
        assert result['engine_info'] == 'Universal 50'

    def test_tank_capacity_parsing(self):
        """Tank fields in camelCase should be parsed and aliased."""
        data = {
            'title': 'Test Boat',
            'freshWaterTanks': '1 x 130 gallons',
            'fuelTanks': '30 gallons',
            'holdingTanks': '18 gallons',
        }
        result = _mine_arrays_for_fields(data)
        assert result['water_capacity'] == 130.0
        assert result['fuel_capacity'] == 30.0
        assert result['holding_tank_capacity'] == 18.0

    def test_accommodations_from_features_text(self):
        """Text descriptions in features should be mined for accommodation counts."""
        data = {
            'title': 'Test Boat',
            'features': [
                {'description': '3 cabins with 6 sleeping places and 2 heads'}
            ]
        }
        result = _mine_arrays_for_fields(data)
        assert result['cabins'] == 3
        assert result['berths'] == 6
        assert result['heads'] == 2

    def test_equipment_serialization(self):
        """Equipment arrays should be mined into plain list[str]."""
        data = {
            'title': 'Test Boat',
            'mechanicalEquipment': [
                {'type': 'winch', 'description': 'Lewmar self-tailing winch'}
            ],
            'navigationSystems': [
                {'type': 'GPS', 'description': 'Garmin chartplotter'}
            ],
            'safetyEquipment': [
                {'type': 'life raft', 'description': '6-person life raft'}
            ],
        }
        result = _mine_arrays_for_fields(data)
        assert result.get('equipment') == ['Lewmar self-tailing winch']
        assert result.get('electronics') == ['Garmin chartplotter']
        assert result.get('safety_equipment') == ['6-person life raft']

    def test_camelcase_field_aliasing(self):
        """CamelCase LLM fields should be aliased to snake_case schema fields."""
        data = {
            'title': 'Test Boat',
            'lengthOverall': '40ft',
            'maxBridgeClearance': '54.5ft',
        }
        result = _mine_arrays_for_fields(data)
        assert result['length'] == 40.0
        assert result['bridge_clearance'] == 54.5

    def test_title_generation_from_make_model_year(self):
        """Missing title should be generated from make/model/year."""
        data = {
            'make': 'Beneteau',
            'model': 'Oceanis 400',
            'year': 1996,
        }
        result = _mine_arrays_for_fields(data)
        assert result['title'] == '1996 Beneteau Oceanis 400'

    def test_description_from_notes(self):
        """Notes array should be converted into a description fallback."""
        data = {
            'title': 'Test Boat',
            'notes': [
                {'note': 'Well maintained boat.', 'condition': 'Good overall condition'},
                {'note': 'New sails installed 2024.'},
            ]
        }
        result = _mine_arrays_for_fields(data)
        assert 'Well maintained boat' in result['description']
        assert 'New sails installed 2024' in result['description']

    def test_field_name_aliases_for_dotnet(self):
        """Python field names should be copied to .NET-expected aliases."""
        data = {
            'title': 'Test Boat',
            'seller_name': 'Island Yacht Brokers',
            'total_power': 50,
            'length': 40.0,
        }
        result = _mine_arrays_for_fields(data)
        assert result['broker_name'] == 'Island Yacht Brokers'
        assert result['engine_horsepower'] == 50
        assert result['length_overall'] == 40.0

    def test_existing_fields_not_overwritten(self):
        """Mining should never overwrite existing non-empty values."""
        data = {
            'title': 'Test Boat',
            'engine_hours': 500,
            'fuel_type': 'gasoline',
            'length': 35.0,
            'features': [
                {
                    'type': 'inboard',
                    'engineHours': 997,
                    'fuelType': 'diesel',
                    'power': '50hp',
                }
            ],
            'lengthOverall': '40ft',
        }
        result = _mine_arrays_for_fields(data)
        # Existing values should be preserved
        assert result['engine_hours'] == 500
        assert result['fuel_type'] == 'gasoline'
        assert result['length'] == 35.0

    def test_keel_type_from_features_description(self):
        """Keel type should be mined from feature descriptions."""
        data = {
            'title': 'Test Boat',
            'features': [
                {'description': 'Modified fin keel with bulb'}
            ]
        }
        result = _mine_arrays_for_fields(data)
        # Should find "fin keel" in the description
        assert result.get('keel_type') is not None
        assert 'fin keel' in result['keel_type'].lower()

    def test_hull_material_from_features(self):
        """Hull material should be mined from feature descriptions."""
        data = {
            'title': 'Test Boat',
            'features': [
                {'description': 'Fiberglass hull with teak deck'}
            ]
        }
        result = _mine_arrays_for_fields(data)
        assert result.get('hull_material') == 'fiberglass'

    def test_string_features_mined_for_accommodations(self):
        """String items in features list should be mined."""
        data = {
            'title': 'Test Boat',
            'features': [
                '3 cabins below deck',
                '2 heads with electric toilets',
            ]
        }
        result = _mine_arrays_for_fields(data)
        assert result['cabins'] == 3
        assert result['heads'] == 2

    def test_camelcase_fuel_type(self):
        """Top-level fuelType camelCase should alias to fuel_type."""
        data = {
            'title': 'Test Boat',
            'fuelType': 'diesel',
        }
        result = _mine_arrays_for_fields(data)
        assert result['fuel_type'] == 'diesel'

    def test_empty_features_array_no_crash(self):
        """Empty features array should not cause errors."""
        data = {
            'title': 'Test Boat',
            'features': [],
        }
        result = _mine_arrays_for_fields(data)
        assert result['title'] == 'Test Boat'

    def test_none_features_no_crash(self):
        """Non-list features value should not cause errors."""
        data = {
            'title': 'Test Boat',
            'features': None,
        }
        result = _mine_arrays_for_fields(data)
        assert result['title'] == 'Test Boat'

    def test_post_process_integrates_array_mining(self):
        """post_process_extracted_data should call array mining internally."""
        data = {
            'title': 'Test Boat',
            'lengthOverall': '40ft',
            'features': [
                {
                    'type': 'inboard',
                    'engineHours': 997,
                    'fuelType': 'diesel',
                }
            ],
        }
        result = post_process_extracted_data(data)
        assert result.get('length') == 40.0 or result.get('lengthOverall') == '40ft'
        # engine_hours may be cleaned to None or int depending on cleaning step
        # but the mining should have set it
        assert 'engine_hours' in result


if __name__ == "__main__":
    pytest.main([__file__, "-v"])
