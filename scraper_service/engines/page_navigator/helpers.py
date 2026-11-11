"""Static helpers: schema, strategy resolution, preprocessing, error-page detection."""

import re
from typing import Any, Dict

from ._shared import (
    TEMPLATE_PREPROCESSOR_AVAILABLE,
    extract_json_ld_data,
    extract_listings_from_json_ld,
    get_template_for_site,
    html_to_markdown,
    logger,
    preprocess_html_with_template,
)


class HelpersMixin:
    """Mixin: schema lookup, anti-bot strategy resolution, preprocessing, error detection."""

    @staticmethod
    def _resolve_strategy(request):
        """Extract the anti-bot fetch strategy from a ScrapingRequest.

        Returns request.anti_bot_strategy if set, else "auto". The string
        is one that AntiBotFetcher.FetchStrategy.parse() accepts.
        """
        return getattr(request, "anti_bot_strategy", None) or "auto"

    def _get_schema(self, request) -> Dict[str, Any]:
        """Load sailboat schema from request config or fallback."""
        sailboat_schema = None

        if hasattr(request, 'config') and request.config and hasattr(request.config, 'extraction_strategy'):
            extraction_strategy_config = request.config.extraction_strategy
            if hasattr(extraction_strategy_config, 'extraction_schema') and extraction_strategy_config.extraction_schema:
                sailboat_schema = extraction_strategy_config.extraction_schema

        if not sailboat_schema and hasattr(request, 'custom_config') and request.custom_config:
            config_from_aspnet = request.custom_config.get('config')
            if config_from_aspnet and hasattr(config_from_aspnet, 'extraction_strategy'):
                extraction_strategy_config = config_from_aspnet.extraction_strategy
                if hasattr(extraction_strategy_config, 'extraction_schema') and extraction_strategy_config.extraction_schema:
                    sailboat_schema = extraction_strategy_config.extraction_schema

        if not sailboat_schema:
            sailboat_schema = self._get_default_sailboat_schema()

        if not sailboat_schema:
            raise Exception("No schema available")

        return sailboat_schema

    def _get_default_sailboat_schema(self) -> Dict[str, Any]:
        """Generate default sailboat listing schema covering all BoatListing fields."""
        return {
            "type": "array",
            "items": {
                "type": "object",
                "properties": {
                    "title": {"type": "string", "description": "Full listing title"},
                    "make": {"type": "string", "description": "Manufacturer/builder (e.g. Beneteau, Catalina)"},
                    "model": {"type": "string", "description": "Model name (e.g. Oceanis 40.1)"},
                    "year": {"type": "integer", "description": "Year built"},
                    "price": {"type": "number", "description": "Asking price as a number"},
                    "currency": {"type": "string", "description": "Currency code (USD, EUR, GBP, etc.)"},
                    "length_overall": {"type": "number", "description": "Length overall in feet"},
                    "beam": {"type": "number", "description": "Beam width in feet"},
                    "draft": {"type": "number", "description": "Draft in feet"},
                    "displacement": {"type": "number", "description": "Displacement in pounds"},
                    "hull_material": {"type": "string", "description": "Hull material (Fiberglass, Wood, Steel, Aluminum, etc.)"},
                    "keel_type": {"type": "string", "description": "Keel type (Fin, Full, Wing, Bulb, etc.)"},
                    "rig_type": {"type": "string", "description": "Rig type (Sloop, Cutter, Ketch, Yawl, etc.)"},
                    "boat_type": {"type": "string", "description": "Boat type (Sailboat, Catamaran, etc.)"},
                    "condition": {"type": "string", "description": "Condition (New, Excellent, Good, Fair, Poor)"},
                    "engine_type": {"type": "string", "description": "Engine type (Diesel, Gasoline, Electric, etc.)"},
                    "engine_horsepower": {"type": "integer", "description": "Engine horsepower"},
                    "engine_hours": {"type": "integer", "description": "Total engine hours"},
                    "fuel_type": {"type": "string", "description": "Fuel type (Diesel, Gasoline, etc.)"},
                    "fuel_capacity": {"type": "number", "description": "Fuel tank capacity in gallons"},
                    "water_capacity": {"type": "number", "description": "Water tank capacity in gallons"},
                    "cabins": {"type": "integer", "description": "Number of cabins"},
                    "berths": {"type": "integer", "description": "Number of berths/sleeping places"},
                    "heads": {"type": "integer", "description": "Number of heads/bathrooms"},
                    "city": {"type": "string", "description": "City where boat is located"},
                    "state": {"type": "string", "description": "State/Province"},
                    "country": {"type": "string", "description": "Country"},
                    "description": {"type": "string", "description": "Full listing description"},
                    "main_image": {"type": "string", "description": "URL of main listing image"},
                    "images": {"type": "array", "items": {"type": "string"}, "description": "All image URLs"},
                    "broker_name": {"type": "string", "description": "Broker or seller name"},
                    "broker_phone": {"type": "string", "description": "Broker phone number"},
                    "broker_company": {"type": "string", "description": "Brokerage company name"},
                    "source_url": {"type": "string", "description": "URL of the listing page"},
                },
                "required": ["title"]
            }
        }

    def _apply_template_preprocessing(self, url, raw_html, markdown_content, extracted_images_data, capture):
        """Apply HTML preprocessing + sanitization to the page markdown.

        Always runs, regardless of whether a per-site template matches.
        `preprocess_html_with_template` falls back to `_generic_preprocess`
        for unknown domains; both paths apply the same Cleaner-based
        sanitization that strips data: URIs and other token-hostile
        inline content. Without this, the Crawl4AI-path markdown from
        `fetch_page_content` line 378 would ship to the LLM untouched.
        """
        if not TEMPLATE_PREPROCESSOR_AVAILABLE or not raw_html:
            return markdown_content, extracted_images_data

        try:
            template = get_template_for_site(url)
            # JSON-LD extraction still runs on raw HTML; it's safe whether
            # we have a template or not.
            json_ld_data = extract_json_ld_data(raw_html)
            if json_ld_data:
                json_ld_listings = extract_listings_from_json_ld(json_ld_data, url)
                if json_ld_listings:
                    capture.metadata['json_ld_listings'] = json_ld_listings

            cleaned_html, template_images, reduction_pct, template_used = preprocess_html_with_template(
                html=raw_html, url=url, template=template
            )

            # Merge template images (generic path may return an empty list).
            if template_images:
                if extracted_images_data is None:
                    extracted_images_data = {'images': [], 'main_image': None}
                existing_images = set(extracted_images_data.get('images', []))
                for img in template_images:
                    if img not in existing_images:
                        extracted_images_data['images'].append(img)
                        existing_images.add(img)
                if not extracted_images_data.get('main_image') and template_images:
                    extracted_images_data['main_image'] = template_images[0]

            capture.record_stage(
                "template_preprocessing",
                input_data={"html_length": len(raw_html)},
                output_data={
                    "cleaned_length": len(cleaned_html),
                    "reduction_pct": round(reduction_pct, 1),
                    "template_name": template.name if template else "generic",
                    "images_extracted": len(template_images),
                },
                metadata={"template_domain": template.domain if template else None},
                success=True,
            )

            # Always re-convert the sanitized HTML to markdown when the
            # cleaner actually reduced size meaningfully. The 20% floor
            # is a defensive check — a preprocessor run that reduced
            # nothing is more likely a parsing failure than a real
            # noise-free page, so we keep the raw-HTML markdown path.
            if cleaned_html and reduction_pct > 20:
                try:
                    cleaned_markdown = html_to_markdown(cleaned_html)
                    if cleaned_markdown and len(cleaned_markdown) > 100:
                        markdown_content = cleaned_markdown
                except Exception as md_exc:
                    logger.debug("html_to_markdown on cleaned HTML failed; keeping raw: %s", md_exc)

        except Exception as template_err:
            logger.warning(f"Template preprocessing failed: {template_err}")

        return markdown_content, extracted_images_data

    async def _apply_boilerplate_detection(self, url, markdown_content, capture):
        """Apply boilerplate detection to remove template content."""
        from boilerplate.template_detector import get_template_detector
        capture.start_stage("content_cleaning")
        original_len = len(markdown_content)
        try:
            template_detector = get_template_detector()
            markdown_content = await template_detector.extract_unique_content(markdown_content, url)
            final_len = len(markdown_content)
            removed_pct = 100 * (original_len - final_len) / original_len if original_len > 0 else 0
            logger.info(f"Boilerplate removed: {removed_pct:.1f}% ({original_len} -> {final_len} chars)")
            capture.record_stage(
                "content_cleaning",
                input_data={"original_length": original_len},
                output_data={"cleaned_length": final_len, "removed_percentage": round(removed_pct, 1)},
                metadata={"method": "template_detection"},
                success=True
            )
        except Exception as e:
            logger.warning(f"Template detection failed, using raw markdown: {e}")
            capture.record_stage(
                "content_cleaning",
                input_data={"original_length": original_len},
                output_data={"cleaned_length": original_len},
                metadata={"method": "none_fallback"},
                success=False,
                error=str(e)
            )
        return markdown_content

    def _merge_images_into_listings(self, parsed_data, extracted_images_data):
        """Merge extracted images into listing data."""
        image_list = extracted_images_data.get('images', [])
        main_image = extracted_images_data.get('main_image')

        if isinstance(parsed_data, list):
            for item in parsed_data:
                if not item.get('main_image') and not item.get('main_image_url'):
                    item['main_image'] = main_image
                    item['main_image_url'] = main_image
                if not item.get('images') or len(item.get('images', [])) == 0:
                    item['images'] = image_list
                item['image_count'] = len(item.get('images', []))
        elif isinstance(parsed_data, dict):
            if not parsed_data.get('main_image') and not parsed_data.get('main_image_url'):
                parsed_data['main_image'] = main_image
                parsed_data['main_image_url'] = main_image
            if not parsed_data.get('images') or len(parsed_data.get('images', [])) == 0:
                parsed_data['images'] = image_list
            parsed_data['image_count'] = len(parsed_data.get('images', []))

        return parsed_data

    @staticmethod
    def clean_markdown_for_extraction(markdown: str, source_url: str) -> str:
        """Minimal preprocessing for Crawl4AI callback."""
        if not markdown:
            return markdown

        footer_markers = [
            r'\n\s*Copyright\s+©\s*\d{4}.*',
            r'\n\s*©\s*\d{4}\s+.*',
            r'\n\s*All [Rr]ights [Rr]eserved.*',
        ]
        for marker in footer_markers:
            match = re.search(marker, markdown, flags=re.IGNORECASE | re.DOTALL)
            if match:
                markdown = markdown[:match.start()]
                break

        markdown = re.sub(r'\n{4,}', '\n\n\n', markdown)
        return markdown.strip()

    @staticmethod
    def _check_remaining_truncation(html: str, url: str) -> None:
        """Log warnings if HTML still contains signs of truncated content."""
        if not html:
            return
        html_lower = html.lower()
        show_more_patterns = [
            "show more", "read more", "view more", "show full description",
            "continue reading", "load more", "view details",
        ]
        found_text = [p for p in show_more_patterns if p in html_lower]
        if found_text:
            logger.warning(f"Possible remaining truncation at {url}: found text indicators: {found_text}")

        css_truncation_re = re.compile(
            r'style="[^"]*('
            r'overflow\s*:\s*hidden|'
            r'text-overflow\s*:\s*ellipsis|'
            r'-webkit-line-clamp\s*:\s*\d+'
            r')[^"]*"',
            re.IGNORECASE,
        )
        css_matches = css_truncation_re.findall(html)
        if css_matches:
            logger.warning(f"Possible CSS truncation remaining at {url}: {len(css_matches)} inline style(s)")

    @staticmethod
    def is_error_page_content(content: str) -> bool:
        """
        Detect if content is an error page, blocked page, or access denied response.
        Returns True if content IS an error page (should be skipped).
        """
        if not content:
            return True

        content_lower = content.lower()

        error_indicators = [
            'this resource is not available',
            'resource is not available in your area',
            'not authorized to view this resource',
            'access denied', 'access forbidden',
            'you have been blocked', 'your ip has been blocked',
            'ip address has been blocked', 'temporarily blocked',
            'your access to this site has been limited',
            'your request has been blocked',
            'aws/ec2 ip ranges have had to be temporarily blocked',
            'amazon aws/ec2',
            'not available in your region', 'not available in your country',
            'not available in your area', 'unavailable in your location',
            'this content is not available in your area',
            'please visit our international site', 'blocked in your country',
            'bot detected', 'automated access', 'suspicious activity detected',
            'unusual traffic', 'please verify you are human',
            'are you a robot', 'captcha required', 'prove you are not a robot',
            'too many requests', 'rate limit exceeded', 'please try again later',
            'page not found', '404 error', '403 forbidden',
            '401 unauthorized', '500 internal server error',
            'something went wrong', 'an error occurred',
            'service unavailable', 'temporarily unavailable', 'under maintenance',
            'checking your browser', 'just a moment',
            'ddos protection by', 'enable javascript and cookies',
        ]

        for indicator in error_indicators:
            if indicator in content_lower:
                return True

        if len(content) < 200:
            short_error_words = ['sorry', 'error', 'denied', 'blocked', 'unavailable', 'forbidden']
            if any(word in content_lower for word in short_error_words):
                return True

        return False
