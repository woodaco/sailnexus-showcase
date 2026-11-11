"""Tests for ListingProcessor - dedup, quality scoring, validation."""

import pytest
import os
import sys
from unittest.mock import Mock

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from engines.listing_processor import ListingProcessor


class TestListingProcessorInit:
    def test_default_init(self):
        lp = ListingProcessor()
        assert lp._content_validator is None
        assert lp._quality_scorer is None


class TestIsSailboatContent:
    def test_llm_extracted_item(self):
        lp = ListingProcessor()
        item = {"title": "Boat", "_extraction_method": "crawl4ai_llm"}
        assert lp.is_sailboat_content(item) is True

    def test_extraction_failed(self):
        lp = ListingProcessor()
        item = {"_extraction_failed": True}
        assert lp.is_sailboat_content(item) is False

    def test_boat_with_fields(self):
        lp = ListingProcessor()
        item = {"title": "My Yacht", "make": "Beneteau", "year": 2020}
        assert lp.is_sailboat_content(item) is True

    def test_non_boat_item(self):
        lp = ListingProcessor()
        item = {"title": "Something"}
        assert lp.is_sailboat_content(item) is False

    def test_empty_item(self):
        lp = ListingProcessor()
        assert lp.is_sailboat_content({}) is False


class TestValidateSailboatData:
    def test_valid_boat(self):
        lp = ListingProcessor()
        item = {
            "title": "2005 Catalina 34 MkII",
            "price": 75000,
            "year": 2005,
            "make": "Catalina",
            "description": "Beautiful sailboat with new sails"
        }
        assert lp.validate_sailboat_data(item) is True

    def test_missing_title_but_has_price_and_info(self):
        lp = ListingProcessor()
        # Title is required for meaningful content check — item with no title fails
        item = {"price": 50000, "make": "Hunter", "model": "36"}
        assert lp.validate_sailboat_data(item) is False

    def test_minimal_valid_with_title_and_price(self):
        lp = ListingProcessor()
        item = {"title": "Hunter 36", "price": 50000, "make": "Hunter"}
        assert lp.validate_sailboat_data(item) is True

    def test_spam_title(self):
        lp = ListingProcessor()
        item = {"title": "test boat", "make": "Test"}
        assert lp.validate_sailboat_data(item) is False

    def test_empty_title(self):
        lp = ListingProcessor()
        item = {"title": ""}
        assert lp.validate_sailboat_data(item) is False

    def test_known_boat_site_url(self):
        lp = ListingProcessor()
        item = {
            "title": "Great boat for sale",
            "price": 100000,
            "source_url": "https://www.yachtworld.com/boats/123"
        }
        assert lp.validate_sailboat_data(item) is True


class TestValidateSailboatSchema:
    def test_valid_schema(self):
        lp = ListingProcessor()
        item = {"title": "Boat", "url": "http://example.com/boat", "make": "Catalina"}
        assert lp.validate_sailboat_schema(item) is True

    def test_missing_url(self):
        lp = ListingProcessor()
        item = {"title": "Boat", "make": "Catalina"}
        assert lp.validate_sailboat_schema(item) is False

    def test_missing_boat_data(self):
        lp = ListingProcessor()
        item = {"title": "Page", "url": "http://example.com"}
        assert lp.validate_sailboat_schema(item) is False

    def test_empty_title(self):
        lp = ListingProcessor()
        item = {"title": "  ", "url": "http://example.com", "make": "X"}
        assert lp.validate_sailboat_schema(item) is False


class TestNormalizeDataTypes:
    def test_normalizes_price(self):
        lp = ListingProcessor()
        item = {"price": "$75,000"}
        result = lp.normalize_data_types(item)
        assert result["price"] == 75000.0

    def test_normalizes_year(self):
        lp = ListingProcessor()
        item = {"year": "2005"}
        result = lp.normalize_data_types(item)
        assert result["year"] == 2005

    def test_normalizes_length(self):
        lp = ListingProcessor()
        item = {"length_overall": "34.5 feet"}
        result = lp.normalize_data_types(item)
        assert result["length_overall"] == 34.5

    def test_handles_invalid_price(self):
        lp = ListingProcessor()
        item = {"price": "Call for price"}
        result = lp.normalize_data_types(item)
        assert result["price"] is None

    def test_normalizes_string_fields(self):
        lp = ListingProcessor()
        item = {"make": "  Catalina  "}
        result = lp.normalize_data_types(item)
        assert result["make"] == "Catalina"

    def test_empty_string_to_none(self):
        lp = ListingProcessor()
        item = {"make": ""}
        result = lp.normalize_data_types(item)
        assert result["make"] is None

    def test_source_url_fallback(self):
        lp = ListingProcessor()
        item = {"url": "http://example.com/boat"}
        result = lp.normalize_data_types(item)
        assert result["source_url"] == "http://example.com/boat"

    def test_images_normalization(self):
        lp = ListingProcessor()
        item = {"images": ["http://img1.jpg", "", "http://img2.jpg"]}
        result = lp.normalize_data_types(item)
        assert len(result["images"]) == 2

    def test_adds_normalization_metadata(self):
        lp = ListingProcessor()
        item = {"title": "Boat"}
        result = lp.normalize_data_types(item)
        assert result["_data_normalized"] is True


class TestCalculateQualityScores:
    def test_empty_list(self):
        lp = ListingProcessor()
        assert lp.calculate_quality_scores([]) == {}

    def test_with_scores(self):
        lp = ListingProcessor()
        items = [
            {"_quality_score": 90, "_validation_score": 0.9, "_is_valid": True},
            {"_quality_score": 70, "_validation_score": 0.7, "_is_valid": True},
        ]
        scores = lp.calculate_quality_scores(items)
        assert scores["avg_quality_score"] == 80
        assert scores["total_items"] == 2
        assert scores["high_quality_items"] == 1


class TestCanonicalizeUrl:
    def test_strips_tracking_params(self):
        url = "https://example.com/boat?fbclid=abc&utm_source=google"
        result = ListingProcessor.canonicalize_url(url)
        assert "fbclid" not in result
        assert "utm_source" not in result

    def test_removes_fragment(self):
        url = "https://example.com/boat#section"
        result = ListingProcessor.canonicalize_url(url)
        assert "#" not in result

    def test_normalizes_case(self):
        url = "HTTPS://EXAMPLE.COM/boat"
        result = ListingProcessor.canonicalize_url(url)
        assert result.startswith("https://example.com")

    def test_empty_url(self):
        assert ListingProcessor.canonicalize_url("") == ""

    def test_preserves_content_params(self):
        url = "https://example.com/search?make=Catalina&year=2020"
        result = ListingProcessor.canonicalize_url(url)
        assert "make=Catalina" in result
        assert "year=2020" in result


class TestDeduplicateUrls:
    @pytest.mark.asyncio
    async def test_removes_duplicates(self):
        lp = ListingProcessor()
        urls = [
            "https://example.com/boat1",
            "https://example.com/boat1",
            "https://example.com/boat2"
        ]
        result = await lp.deduplicate_urls(urls)
        assert len(result) == 2

    @pytest.mark.asyncio
    async def test_case_insensitive(self):
        lp = ListingProcessor()
        urls = [
            "https://EXAMPLE.COM/boat",
            "https://example.com/boat"
        ]
        result = await lp.deduplicate_urls(urls)
        assert len(result) == 1

    @pytest.mark.asyncio
    async def test_strips_tracking(self):
        lp = ListingProcessor()
        urls = [
            "https://example.com/boat?utm_source=google",
            "https://example.com/boat"
        ]
        result = await lp.deduplicate_urls(urls)
        assert len(result) == 1


# NOTE: TestPrioritizeSailboatUrls was removed as part of the Phase 5
# rewrite. ListingProcessor no longer owns URL prioritization — that
# job moved to FrontierService (see test_frontier_service.py::TestHeapPopOrdering
# for the replacement coverage).


class TestEnhanceSailboatItem:
    def test_adds_metadata(self):
        lp = ListingProcessor()
        item = {"title": "Boat", "source_url": "http://a.com"}
        url_info = {"type": "detail", "priority": 1, "url": "http://a.com"}
        result = lp.enhance_sailboat_item(item, url_info)
        assert result["_sailboat_focused"] is True
        assert result["_url_type"] == "detail"
        assert result["url"] == "http://a.com"

    def test_preserves_existing_url(self):
        lp = ListingProcessor()
        item = {"title": "Boat", "url": "http://existing.com"}
        url_info = {"url": "http://other.com"}
        result = lp.enhance_sailboat_item(item, url_info)
        assert result["url"] == "http://existing.com"


class TestExtractUniqueItems:
    def test_no_duplicates(self):
        lp = ListingProcessor()
        items = [{"id": "a"}, {"id": "b"}]
        dedup_result = Mock(duplicate_groups=[])
        result = lp.extract_unique_items(items, dedup_result)
        assert len(result) == 2

    def test_removes_duplicates(self):
        lp = ListingProcessor()
        items = [{"id": "a"}, {"id": "b"}, {"id": "c"}]
        dedup_result = Mock(duplicate_groups=[["a", "b"]])
        result = lp.extract_unique_items(items, dedup_result)
        # Keeps "a" from group, plus "c" (not in any group)
        assert len(result) == 2


class TestDetectContentType:
    def test_boat_url(self):
        lp = ListingProcessor()
        request = Mock(urls="https://yachtworld.com/boats")
        assert lp.detect_content_type([], request) == "sailboat"

    def test_boat_items(self):
        lp = ListingProcessor()
        request = Mock(urls="https://example.com")
        items = [{"beam": 10, "draft": 5, "hull_material": "fiberglass"}]
        assert lp.detect_content_type(items, request) == "sailboat"

    def test_general_items(self):
        lp = ListingProcessor()
        request = Mock(urls="https://example.com")
        items = [{"title": "Something", "price": 100}]
        assert lp.detect_content_type(items, request) == "general"
