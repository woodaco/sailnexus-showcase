"""Tests for ContentExtractor - LLM extraction orchestration."""

import pytest
import os
import sys
import json
from unittest.mock import Mock, AsyncMock
from types import SimpleNamespace

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from engines.content_extractor import ContentExtractor


class TestContentExtractorInit:
    def test_default_init(self):
        ce = ContentExtractor()
        assert ce._pattern_learning is None

    def test_with_pattern_learning(self):
        pl = Mock()
        ce = ContentExtractor(pattern_learning=pl)
        assert ce._pattern_learning is pl


class TestExtractAndClassifyContent:
    @pytest.mark.asyncio
    async def test_valid_json_array(self):
        ce = ContentExtractor()
        listings = [{"title": "Catalina 34", "price": 75000}]
        page_data = SimpleNamespace(
            extracted_content=json.dumps(listings),
            url="http://example.com"
        )
        result = await ce.extract_and_classify_content(page_data, {})
        assert len(result) == 1
        assert result[0]["title"] == "Catalina 34"
        assert result[0]["_extraction_method"] == "crawl4ai_llm"
        assert "_quality_score" not in result[0], "ContentExtractor must not hardcode _quality_score"

    @pytest.mark.asyncio
    async def test_valid_json_dict_with_items_key(self):
        ce = ContentExtractor()
        data = {"items": [{"title": "Boat 1"}, {"title": "Boat 2"}]}
        page_data = SimpleNamespace(
            extracted_content=json.dumps(data),
            url="http://example.com"
        )
        result = await ce.extract_and_classify_content(page_data, {})
        assert len(result) == 2

    @pytest.mark.asyncio
    async def test_valid_json_single_dict(self):
        ce = ContentExtractor()
        data = {"title": "My Boat", "price": 50000}
        page_data = SimpleNamespace(
            extracted_content=json.dumps(data),
            url="http://example.com"
        )
        result = await ce.extract_and_classify_content(page_data, {})
        assert len(result) == 1
        assert result[0]["title"] == "My Boat"

    @pytest.mark.asyncio
    async def test_empty_array(self):
        ce = ContentExtractor()
        page_data = SimpleNamespace(
            extracted_content="[]",
            url="http://example.com"
        )
        result = await ce.extract_and_classify_content(page_data, {})
        assert len(result) == 0

    @pytest.mark.asyncio
    async def test_invalid_json(self):
        ce = ContentExtractor()
        page_data = SimpleNamespace(
            extracted_content="not valid json {{{",
            url="http://example.com"
        )
        result = await ce.extract_and_classify_content(page_data, {})
        assert len(result) == 1
        assert result[0]["_extraction_failed"] is True
        assert result[0]["_failure_reason"] == "json_parse_error"

    @pytest.mark.asyncio
    async def test_no_extracted_content(self):
        ce = ContentExtractor()
        page_data = SimpleNamespace(
            extracted_content=None,
            url="http://example.com"
        )
        result = await ce.extract_and_classify_content(page_data, {})
        assert len(result) == 1
        assert result[0]["_extraction_failed"] is True
        assert result[0]["_failure_reason"] == "missing_extracted_content"

    @pytest.mark.asyncio
    async def test_no_extracted_content_attr(self):
        ce = ContentExtractor()
        page_data = SimpleNamespace(url="http://example.com")
        result = await ce.extract_and_classify_content(page_data, {})
        assert len(result) == 1
        assert result[0]["_extraction_failed"] is True


class TestNoHardcodedQualityScore:
    @pytest.mark.asyncio
    async def test_no_hardcoded_quality_score(self):
        """ContentExtractor must not stamp _quality_score: 0.85 on items."""
        extractor = ContentExtractor()
        page_data = SimpleNamespace(
            extracted_content='[{"title": "Test Boat", "price": 10000, "make": "Test", "source_url": "http://example.com"}]',
            url="http://example.com/boat"
        )
        site_analysis = {"site_type": "boat_listing"}
        items = await extractor.extract_and_classify_content(page_data, site_analysis)
        assert len(items) >= 1
        for item in items:
            if not item.get('_extraction_failed'):
                assert item.get('_quality_score') != 0.85, "ContentExtractor must not hardcode _quality_score: 0.85"


class TestExtractSailboatContent:
    @pytest.mark.asyncio
    async def test_filters_error_items(self):
        ce = ContentExtractor()
        mock_processor = Mock()
        mock_processor.is_sailboat_content = Mock(return_value=True)
        mock_processor.enhance_sailboat_item = Mock(side_effect=lambda item, info: item)
        mock_processor.validate_sailboat_schema = Mock(return_value=True)

        listings = [
            {"title": "Good boat", "_extraction_method": "crawl4ai_llm", "_quality_score": 0.85},
            {"_extraction_failed": True, "_failure_reason": "error"},
        ]
        page_data = SimpleNamespace(
            extracted_content=json.dumps(listings),
            url="http://example.com"
        )

        result = await ce.extract_sailboat_content(page_data, {}, {}, {}, listing_processor=mock_processor)
        assert len(result) == 1
        assert result[0]["title"] == "Good boat"

    @pytest.mark.asyncio
    async def test_without_processor_accepts_llm_items(self):
        ce = ContentExtractor()
        listings = [{"title": "Boat", "_extraction_method": "crawl4ai_llm", "_quality_score": 0.85}]
        page_data = SimpleNamespace(
            extracted_content=json.dumps(listings),
            url="http://example.com"
        )
        result = await ce.extract_sailboat_content(page_data, {}, {}, {})
        assert len(result) == 1


class TestGetSailboatExtractionPattern:
    @pytest.mark.asyncio
    async def test_default_pattern(self):
        ce = ContentExtractor()
        pattern = await ce.get_sailboat_extraction_pattern("http://example.com", {})
        assert pattern["sailboat_optimized"] is True
        assert "title" in pattern["target_fields"]

    @pytest.mark.asyncio
    async def test_cached_pattern(self):
        mock_pl = AsyncMock()
        mock_pl.get_pattern_for_url = AsyncMock(return_value={"sailboat_optimized": True, "cached": True})
        ce = ContentExtractor(pattern_learning=mock_pl)
        pattern = await ce.get_sailboat_extraction_pattern("http://example.com", {})
        assert pattern.get("cached") is True

    @pytest.mark.asyncio
    async def test_enhanced_with_site_analysis(self):
        ce = ContentExtractor()
        site_analysis = {"extraction_strategy": {"selectors": [".boat-card"]}}
        pattern = await ce.get_sailboat_extraction_pattern("http://example.com", site_analysis)
        assert pattern.get("enhanced") is True
