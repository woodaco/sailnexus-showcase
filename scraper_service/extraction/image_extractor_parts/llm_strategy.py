"""LLM-first image extraction strategy mixin."""

import json
import logging
import re
from typing import List

from bs4 import BeautifulSoup

from extraction.json_repair import parse_llm_json

logger = logging.getLogger(__name__)


class LLMStrategyMixin:
    """Async LLM-first image extraction with JSON-LD + CSS-selector fallbacks."""

    async def extract_listing_images_with_llm(
        self, markdown_content: str, llm_processor=None
    ):
        """
        Extract listing images using an LLM-first strategy.

        Strategy order:
        1. JSON-LD structured data (fast, no LLM needed)
        2. LLM analysis of markdown content (if llm_processor provided)
        3. CSS selector fallback (existing HTML-based extraction)

        Args:
        markdown_content: Markdown or HTML content of the listing page
        llm_processor: Optional LLM processor instance with a
        comprehensive_analysis(crawl_result, instruction) method.
        If None, LLM strategy is skipped.

        Returns:
        ImageExtractionResult with extracted images and metadata
        """
        # Imported here to avoid a circular import at module load time
        # (host module imports this mixin, defines the dataclass).
        from extraction.image_extractor import ImageExtractionResult

        result = ImageExtractionResult()
        result.extraction_attempted = True

        try:
            # Strategy 1: Try JSON-LD from the content (works on raw HTML too)
            result.strategies_tried.append("json_ld")
            try:
                soup = BeautifulSoup(markdown_content, 'html.parser')
                jsonld_images = self._extract_from_jsonld(soup, "")
                if jsonld_images:
                    result.extraction_method = "json_ld"
                    result.images = jsonld_images
                    result.main_image = jsonld_images[0]
                    result.image_count = len(jsonld_images)
                    logger.info(f"LLM strategy: Found {len(jsonld_images)} images from JSON-LD")
                    return result
            except Exception as e:
                logger.debug(f"JSON-LD extraction failed in LLM strategy: {e}")

            # Strategy 2: LLM analysis of markdown content
            if llm_processor is not None:
                result.strategies_tried.append("llm_analysis")
                try:
                    prompt = (
                        "Analyze the following content from a boat listing page. "
                        "Identify all image URLs that show the actual boat (photos of the boat exterior, "
                        "interior, cockpit, rigging, engine room, etc.). "
                        "Exclude logos, icons, advertisements, social media images, and tracking pixels. "
                        "Return ONLY a JSON object with this structure: "
                        '{"images": ["url1", "url2", ...], "main_image": "url_of_primary_photo"}\n\n'
                        f"Content:\n{markdown_content[:8000]}"
                    )

                    # Use a simple mock crawl_result wrapper for the LLM processor
                    class _ContentWrapper:
                        def __init__(self, text):
                            self.markdown = text
                            self.html = text
                            self.cleaned_html = text
                            self.text = text

                    llm_result = await llm_processor.comprehensive_analysis(
                        crawl_result=_ContentWrapper(prompt),
                        instruction=prompt,
                    )

                    if llm_result and hasattr(llm_result, 'extracted_data') and llm_result.extracted_data:
                        extracted = llm_result.extracted_data
                        llm_images = self._extract_images_from_llm_response(
                            json.dumps(extracted) if isinstance(extracted, dict) else str(extracted)
                        )
                        if llm_images:
                            result.extraction_method = "llm_analysis"
                            result.images = llm_images
                            result.main_image = llm_images[0]
                            result.image_count = len(llm_images)
                            logger.info(f"LLM strategy: Found {len(llm_images)} images from LLM analysis")
                            return result

                except Exception as e:
                    logger.warning(f"LLM image extraction failed: {e}")
                    result.error = f"LLM extraction failed: {e}"

            # Strategy 3: CSS selector fallback (existing HTML-based extraction)
            result.strategies_tried.append("css_selector_fallback")
            try:
                fallback_result = self.extract_listing_images(markdown_content, "")
                if fallback_result.images:
                    result.extraction_method = "css_selector_fallback"
                    result.images = fallback_result.images
                    result.main_image = fallback_result.main_image
                    result.gallery_found = fallback_result.gallery_found
                    result.image_count = len(fallback_result.images)
                    # Clear error if fallback succeeded
                    result.error = None
                    logger.info(
                        f"LLM strategy: Found {len(fallback_result.images)} images "
                        f"from CSS fallback ({fallback_result.extraction_method})"
                    )
                    return result
            except Exception as e:
                logger.warning(f"CSS selector fallback failed: {e}")
                if not result.error:
                    result.error = f"CSS selector fallback failed: {e}"

        except Exception as e:
            logger.error(f"LLM image extraction strategy failed: {e}")
            result.error = str(e)

        return result

    def _extract_images_from_llm_response(self, llm_response: str) -> List[str]:
        """
        Parse LLM JSON response to extract image URLs.

        Handles both well-formed and malformed LLM responses gracefully.

        Args:
        llm_response: Raw LLM response string (expected JSON with images/main_image)

        Returns:
        List of validated image URLs
        """
        images = []

        try:
            # Try to parse as JSON first
            parse_result = parse_llm_json(llm_response)
            if parse_result.success and parse_result.data:
                data = parse_result.data

                # Extract from "images" key
                if isinstance(data.get('images'), list):
                    for url in data['images']:
                        if isinstance(url, str) and self._looks_like_image_url(url):
                            images.append(url)

                # Extract from "main_image" key
                main_image = data.get('main_image')
                if isinstance(main_image, str) and self._looks_like_image_url(main_image):
                    if main_image not in images:
                        images.insert(0, main_image)

            else:
                # Fallback: try to find URLs in the raw response
                url_pattern = re.compile(
                    r'https?://[^\s"\'<>\]]+\.(?:jpg|jpeg|png|webp|gif|avif)(?:\?[^\s"\'<>\]]*)?',
                    re.IGNORECASE
                )
                found_urls = url_pattern.findall(llm_response)
                for url in found_urls:
                    if self._looks_like_image_url(url) and url not in images:
                        images.append(url)

        except Exception as e:
            logger.debug(f"Failed to parse LLM response for images: {e}")

        # Filter out non-image or excluded URLs
        filtered = []
        for url in images:
            if self._is_valid_listing_image(url):
                filtered.append(url)

        return filtered[:self.MAX_IMAGES]
