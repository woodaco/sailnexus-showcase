"""
Content Extractor - LLM extraction orchestration.

Extracted from ScrapingOrchestrator to handle:
- Parsing and classifying LLM extraction results
- Extracting sailboat-specific content
- Getting sailboat extraction patterns
- Schema management
"""

from typing import Dict, List, Optional, Any

import structlog

logger = structlog.get_logger(__name__)
from extraction.json_repair import parse_llm_json


class ContentExtractor:
    """
    Orchestrates content extraction from page data.

    Handles parsing LLM extraction results, classifying content,
    and applying sailboat-specific extraction logic. Delegates
    actual LLM calls to `extraction/llm_processor.py` but adds
    orchestrator-level parsing, error handling, and classification.
    """

    def __init__(self, pattern_learning=None):
        """
        Args:
        pattern_learning: Pattern learning service for cached extraction patterns.
        """
        self._pattern_learning = pattern_learning

    async def extract_and_classify_content(
        self,
        page_data,
        site_analysis: Dict[str, Any],
        cached_pattern: Optional[Dict[str, Any]] = None
    ) -> List[Dict[str, Any]]:
        """
        Extract and classify content from page data (CrawlResult object).

        Parses the JSON in page_data.extracted_content, validates structure,
        and returns a list of extracted items with quality metadata.
        """
        try:
            extracted_items = []

            if hasattr(page_data, 'extracted_content') and page_data.extracted_content:
                logger.info("[START] Processing Crawl4AI LLM extraction results")

                try:
                    logger.debug(f"Raw extracted content length: {len(page_data.extracted_content)}")

                    parse_result = parse_llm_json(page_data.extracted_content)
                    if not parse_result.success:
                        raise ValueError(f"JSON parsing failed: {parse_result.original_error}")
                    extracted_data = parse_result.data
                    logger.info(f"[STATS] Parsed JSON via '{parse_result.method_used}' - type: {type(extracted_data)}")

                    if isinstance(extracted_data, list):
                        extracted_items = extracted_data
                        logger.info(f"[OK] Extracted {len(extracted_items)} boat items directly")

                        if extracted_items:
                            sample_item = extracted_items[0]
                            required_fields = ['title', 'source_url']
                            optional_fields = ['price', 'make', 'model', 'year', 'length_overall']
                            has_required = all(field in sample_item for field in required_fields)
                            has_optional = sum(1 for f in optional_fields if f in sample_item and sample_item[f])
                            logger.info(f"Data quality - Required: {has_required}, Optional: {has_optional}/{len(optional_fields)}")

                        # Validate structure
                        valid_items = 0
                        for i, item in enumerate(extracted_items):
                            if not isinstance(item, dict):
                                continue
                            if not item.get('title'):
                                continue
                            valid_items += 1
                        logger.info(f"[STATS] Validation: {valid_items}/{len(extracted_items)} items have valid structure")

                    elif isinstance(extracted_data, dict):
                        for key in ['items', 'listings', 'boats', 'data', 'results']:
                            if key in extracted_data and isinstance(extracted_data[key], list):
                                extracted_items = extracted_data[key]
                                logger.info(f"[OK] Extracted {len(extracted_items)} items from '{key}' key")
                                break
                        else:
                            extracted_items = [extracted_data]
                            logger.info("[OK] Extracted 1 item (wrapped dict)")
                    else:
                        logger.error(f"[FAIL] Unexpected extraction format: {type(extracted_data)}")
                        extracted_items = []

                    if extracted_items:
                        for item in extracted_items:
                            item['_extraction_method'] = 'crawl4ai_llm'

                    return extracted_items

                except ValueError as e:
                    logger.error(f"[FAIL] Failed to parse extracted_content as JSON: {e}")
                    error_item = {
                        '_extraction_failed': True,
                        '_json_parse_error': str(e),
                        '_raw_content': str(page_data.extracted_content)[:2000] if page_data.extracted_content else None,
                        '_source_url': page_data.url if hasattr(page_data, 'url') else None,
                        '_quality_score': 0.0,
                        '_extraction_method': 'crawl4ai_llm_failed',
                        '_failure_reason': 'json_parse_error'
                    }
                    return [error_item]

            logger.error("[FAIL] No extracted_content in page_data")
            error_item = {
                '_extraction_failed': True,
                '_json_parse_error': 'No extracted_content in page_data',
                '_source_url': page_data.url if hasattr(page_data, 'url') else None,
                '_quality_score': 0.0,
                '_extraction_method': 'crawl4ai_no_content',
                '_failure_reason': 'missing_extracted_content'
            }
            return [error_item]

        except Exception as e:
            logger.error(f"Content extraction and classification failed: {e}", exc_info=True)
            error_item = {
                '_extraction_failed': True,
                '_json_parse_error': str(e),
                '_source_url': page_data.url if hasattr(page_data, 'url') else None,
                '_quality_score': 0.0,
                '_extraction_method': 'crawl4ai_exception',
                '_failure_reason': 'extraction_exception'
            }
            return [error_item]

    async def extract_sailboat_content(
        self,
        page_data: Dict,
        site_analysis: Dict,
        pattern: Dict,
        url_info: Dict,
        listing_processor=None
    ) -> List[Dict]:
        """
        Extract sailboat-specific content from page data with schema validation.

        Args:
        page_data: Page data from navigator.
        site_analysis: Site analysis results.
        pattern: Extraction pattern.
        url_info: URL categorization info.
        listing_processor: ListingProcessor for validation helpers.
        """
        try:
            extracted_items = await self.extract_and_classify_content(page_data, site_analysis, pattern)

            sailboat_items = []
            rejected_items = []
            error_items_skipped = 0

            for item in extracted_items:
                if item.get('_extraction_failed'):
                    error_items_skipped += 1
                    continue

                if listing_processor and listing_processor.is_sailboat_content(item):
                    enhanced_item = listing_processor.enhance_sailboat_item(item, url_info)
                    if listing_processor.validate_sailboat_schema(enhanced_item):
                        sailboat_items.append(enhanced_item)
                    else:
                        rejected_items.append(enhanced_item)
                elif not listing_processor:
                    # Without listing_processor, accept items with boat-like fields
                    if item.get('_extraction_method') == 'crawl4ai_llm':
                        sailboat_items.append(item)

            if error_items_skipped > 0:
                logger.info(f"Skipped {error_items_skipped} error items")
            if rejected_items:
                logger.info(f"Schema validation rejected {len(rejected_items)} items")

            return sailboat_items

        except Exception as e:
            logger.error(f"Sailboat content extraction failed: {e}")
            return []

    async def get_sailboat_extraction_pattern(self, url: str, site_analysis: Dict) -> Dict:
        """Get sailboat-specific extraction patterns."""
        try:
            if self._pattern_learning and hasattr(self._pattern_learning, 'get_pattern_for_url'):
                try:
                    cached_pattern = await self._pattern_learning.get_pattern_for_url(url)
                    if cached_pattern and cached_pattern.get('sailboat_optimized'):
                        logger.debug(f"[OK] Using cached sailboat pattern for {url}")
                        return cached_pattern
                except Exception as e:
                    logger.debug(f"Pattern learning lookup failed: {e}")

            sailboat_pattern = {
                'sailboat_optimized': True,
                'target_fields': [
                    'title', 'price', 'year', 'make', 'model', 'length',
                    'beam', 'draft', 'description', 'location', 'images',
                    'specifications', 'features', 'contact_info'
                ],
                'priority_selectors': [
                    '[class*="boat"]', '[class*="yacht"]', '[class*="listing"]',
                    '[id*="boat"]', '[id*="yacht"]', '[data-boat]'
                ],
                'content_indicators': [
                    'sailboat', 'yacht', 'boat', 'vessel', 'sailing',
                    'price', 'length', 'year', 'make', 'model'
                ]
            }

            extraction_strategy = site_analysis.get('extraction_strategy', {})
            if extraction_strategy:
                sailboat_pattern.update({
                    'site_patterns': extraction_strategy,
                    'enhanced': True
                })

            return sailboat_pattern

        except Exception as e:
            logger.error(f"Failed to get sailboat extraction pattern: {e}")
            return {'sailboat_optimized': True, 'fallback': True}
