"""Boat match processing, spec parsing, confidence calculation, name/slug extraction.

Auto-extracted from sailboatdata_navigator.py during the navigator split.
Behavior unchanged. State (self.* attributes) lives on SailboatDataNavigator.
"""

import asyncio
import json
import re
from typing import Any, Dict, List, Optional, Tuple

from bs4 import BeautifulSoup
from rapidfuzz import fuzz

import structlog

logger = structlog.get_logger(__name__)

from services.sailboatdata_navigator import (
    SailboatDataMatch,
)


def __getattr__(name):
    # Forward attribute lookup to services.sailboatdata_navigator so
    # mock.patch('services.sailboatdata_navigator.NAME', ...) reaches
    # mixin call sites (config, _is_cloudflare_challenge, ...).
    if name in ('config', '_is_cloudflare_challenge'):
        from services import sailboatdata_navigator as _so
        return getattr(_so, name)
    raise AttributeError(name)


class MatchingMixin:
    async def _process_boat_match(
        self,
        boat_info: Dict[str, str],
        search_make: str,
        search_model: str,
        search_year: Optional[int],
        rank: int,
        capture_dom: bool
    ) -> Optional[SailboatDataMatch]:
        """Process a single boat match, fetching details and calculating confidence"""
        try:
            boat_url = boat_info['url']
            boat_name = boat_info['name']

            # Fetch the boat's detail page
            html = await self._fetch_page(boat_url)
            if not html:
                return None

            # Parse specifications using LLM-based extraction
            specs = await self._parse_boat_specs(html, boat_url)

            # Extract full boat name from page (more reliable than search result)
            page_boat_name = self._extract_boat_name(html) or boat_name

            # Log specs BEFORE creating match for debugging data flow
            logger.info(
                f"Creating match for '{page_boat_name}' | "
                f"Specs count: {len(specs)} | "
                f"LOA: {specs.get('length_overall') or specs.get('loa')} | "
                f"Beam: {specs.get('beam')} | "
                f"Draft: {specs.get('draft')} | "
                f"Displacement: {specs.get('displacement')} | "
                f"Hull: {specs.get('hull_type')} | "
                f"Designer: {specs.get('designer')}"
            )

            # Calculate confidence score
            confidence_score, confidence_reason = self._calculate_confidence(
                boat_name=page_boat_name,
                specs=specs,
                search_make=search_make,
                search_model=search_model,
                search_year=search_year
            )

            # Create DOM capture if requested (pass specs for element tracking)
            dom_capture = None
            image_urls: List[str] = []
            if capture_dom:
                dom_capture = self._create_dom_capture(
                    url=boat_url,
                    html=html,
                    page_title=page_boat_name,
                    extracted_specs=specs
                )

                # Use LLM-extracted image_urls from specs when available,
                # only fall back to HTML extraction when LLM data is missing
                llm_image_urls = specs.get('image_urls')
                if llm_image_urls and isinstance(llm_image_urls, list) and len(llm_image_urls) > 0:
                    image_urls = [url for url in llm_image_urls if isinstance(url, str)]
                    logger.debug(
                        f"Using {len(image_urls)} LLM-extracted image URLs for {boat_url}"
                    )
                else:
                    image_urls = self._extract_image_urls(html)
                    logger.debug(
                        f"Falling back to HTML image extraction ({len(image_urls)} images) for {boat_url}"
                    )

            slug = self._extract_slug_from_url(boat_url)

            # Build match object (support both old field names and new BoatSpecifications names)
            return SailboatDataMatch(
                boat_name=page_boat_name,
                sailboatdata_url=boat_url,
                sailboatdata_slug=slug,
                confidence_score=confidence_score,
                confidence_reason=confidence_reason,
                rank=rank,
                # Basic dimensions
                loa=specs.get('length_overall') or specs.get('loa'),
                lwl=specs.get('length_waterline') or specs.get('lwl'),
                beam=specs.get('beam'),
                draft=specs.get('draft'),
                displacement=specs.get('displacement'),
                ballast=specs.get('ballast'),
                sail_area=specs.get('sail_area_total') or specs.get('sail_area'),
                hull_type=specs.get('hull_type'),
                rig_type=specs.get('rig_type'),
                construction=specs.get('hull_material') or specs.get('construction'),
                designer=specs.get('designer'),
                builder=specs.get('builder'),
                year_introduced=specs.get('year_introduced') or specs.get('first_built'),
                year_discontinued=specs.get('year_discontinued') or specs.get('last_built'),
                # Sail plan dimensions (I, J, P, E)
                i_measurement=specs.get('i_measurement'),
                j_measurement=specs.get('j_measurement'),
                p_measurement=specs.get('p_measurement'),
                e_measurement=specs.get('e_measurement'),
                sail_area_fore=specs.get('sail_area_fore'),
                forestay_length=specs.get('forestay_length'),
                mast_height=specs.get('mast_height'),
                # Performance ratios
                sail_area_displacement_ratio=specs.get('sail_area_displacement_ratio'),
                displacement_length_ratio=specs.get('displacement_length_ratio'),
                stiffness_number=specs.get('stiffness_number'),
                keel_sail_plan_ratio=specs.get('keel_sail_plan_ratio'),
                ballast_number=specs.get('ballast_number'),
                comfort_ratio=specs.get('comfort_ratio'),
                # Accommodation
                headroom=specs.get('headroom'),
                water_capacity=specs.get('water_capacity'),
                fuel_capacity=specs.get('fuel_capacity'),
                # Engine
                engine_count=specs.get('engine_count'),
                engine_power=specs.get('engine_power'),
                engine_make=specs.get('engine_make'),
                engine_type=specs.get('engine_type'),
                # Images
                main_image_url=specs.get('main_image_url'),
                sail_plan_image_url=specs.get('sail_plan_image_url'),
                # Full specs and image URLs
                extracted_specs_json=json.dumps(specs),
                image_urls=image_urls,
                dom_capture=dom_capture
            )

        except Exception as e:
            logger.error(f"Error processing boat match: {e}")
            return None

    async def _parse_boat_specs(self, html: str, url: str) -> Dict[str, Any]:
        """
        Parse specifications from a sailboatdata.com boat page via the
        DB-driven :class:`extraction_pipeline.ExtractionPipeline`.

        The pipeline resolves the ``sailboat_specs`` template (plus the
        ``sailboatdata.com`` site profile and its pre-extraction hook),
        runs cleaning / truncation / LLM call / validation / enum
        normalization, and returns an
        :class:`ExtractionResult`. This method flattens that into a
        plain dict for the caller and retries on transient failures.

        Args:
        html: Raw HTML content from the boat page.
        url: URL of the page.

        Returns:
        Dictionary of extracted specifications (empty on failure).
        """
        if not self._llm_extractor:
            raise RuntimeError(
                f"ExtractionPipeline not initialized - cannot parse specs for {url}"
            )

        max_retries = 2
        last_error = None

        for attempt in range(max_retries + 1):
            try:
                result = await self._llm_extractor.extract(
                    content=html,
                    url=url,
                    template_key="sailboat_specs",
                )

                if result and result.success and result.extracted_data:
                    specs = result.extracted_data

                    critical_fields = [
                        "length_overall",
                        "beam",
                        "hull_type",
                        "displacement",
                    ]
                    found_critical = [
                        f for f in critical_fields if specs.get(f) is not None
                    ]

                    if found_critical:
                        logger.info(
                            f"Specification extraction successful | "
                            f"URL: {url} | "
                            f"Template: {result.template_key} | "
                            f"Quality: {result.quality_score:.2f} | "
                            f"Fields: {len(specs)} | "
                            f"Critical fields found: {found_critical}"
                        )
                        logger.debug(
                            f"Extracted specs for {url}: "
                            f"length_overall={specs.get('length_overall')}, "
                            f"beam={specs.get('beam')}, "
                            f"draft={specs.get('draft')}, "
                            f"displacement={specs.get('displacement')}, "
                            f"hull_type={specs.get('hull_type')}, "
                            f"rig_type={specs.get('rig_type')}, "
                            f"designer={specs.get('designer')}"
                        )
                        return specs
                    else:
                        logger.warning(
                            f"Extraction returned no critical fields for {url} "
                            f"(attempt {attempt + 1}/{max_retries + 1}) | "
                            f"All fields returned: {list(specs.keys())}"
                        )
                        if attempt < max_retries:
                            await asyncio.sleep(2 ** attempt)
                            continue
                else:
                    last_error = (
                        result.error if result and result.error else "Unknown extraction error"
                    )
                    logger.warning(
                        f"Specification extraction failed "
                        f"(attempt {attempt + 1}/{max_retries + 1}) | "
                        f"URL: {url} | "
                        f"Error: {last_error}"
                    )
                    if attempt < max_retries:
                        await asyncio.sleep(2 ** attempt)
                        continue

            except Exception as e:
                last_error = str(e)
                logger.warning(
                    f"Extraction attempt {attempt + 1}/{max_retries + 1} failed for {url}: {e}"
                )
                if attempt < max_retries:
                    await asyncio.sleep(2 ** attempt)
                    continue

        logger.error(
            f"All extraction attempts failed for {url} after {max_retries + 1} attempts. "
            f"Last error: {last_error}"
        )
        return {}

    def _extract_boat_name(self, html: str) -> Optional[str]:
        """Extract the boat name from a detail page"""
        try:
            soup = BeautifulSoup(html, 'lxml')

            # Try H1 first
            h1 = soup.find('h1')
            if h1:
                name = h1.get_text(strip=True)
                if name and len(name) < 200:
                    return name

            # Try title
            title = soup.find('title')
            if title:
                title_text = title.get_text(strip=True)
                # Remove site name suffix
                title_text = re.sub(r'\s*[-|]\s*SailboatData.*$', '', title_text, flags=re.I)
                if title_text and len(title_text) < 200:
                    return title_text

            return None

        except Exception as e:
            logger.error(f"Error extracting boat name: {e}")
            return None

    def _extract_slug_from_url(self, url: str) -> str:
        """Extract the boat slug from a sailboatdata.com URL"""
        # URL pattern: https://sailboatdata.com/sailboat/catalina-27/
        match = re.search(r'/sailboat/([^/]+)/?', url)
        if match:
            return match.group(1)
        return ""

    def _presort_by_name_confidence(
        self,
        boat_links: List[Dict[str, str]],
        search_make: str,
        search_model: str
    ) -> List[Dict[str, str]]:
        """Pre-sort search result links by quick name-based confidence.

        Uses fuzzy matching on the boat name from search results (before
        fetching detail pages) to prioritize the most likely matches.
        This ensures that when detail page fetches fail due to rate limiting
        or Cloudflare blocks, the best candidates are processed first.

        Also considers the URL slug which often contains a normalized form
        of the boat name (e.g. /sailboat/catalina-27/).
        """
        make_lower = search_make.lower()
        model_lower = search_model.lower()
        full_name = f"{make_lower} {model_lower}"

        scored = []
        for boat in boat_links:
            name_lower = boat.get('name', '').lower()
            url_lower = boat.get('url', '').lower()

            # Quick score based on name fuzzy match
            make_ratio = fuzz.token_set_ratio(make_lower, name_lower)
            model_ratio = fuzz.partial_ratio(model_lower, name_lower)
            phrase_ratio = fuzz.token_set_ratio(full_name, name_lower)

            # Also check URL slug (e.g. /sailboat/catalina-27/)
            slug = ''
            slug_match = re.search(r'/sailboat/([^/]+)', url_lower)
            if slug_match:
                slug = slug_match.group(1).replace('-', ' ')
            slug_phrase_ratio = fuzz.token_set_ratio(full_name, slug) if slug else 0

            # Composite quick score (name + slug)
            quick_score = (make_ratio * 0.3) + (model_ratio * 0.3) + (phrase_ratio * 0.2) + (slug_phrase_ratio * 0.2)
            scored.append((quick_score, boat))

        scored.sort(key=lambda x: x[0], reverse=True)

        if scored:
            logger.debug(
                f"Pre-sorted {len(scored)} results by name confidence. "
                f"Top: '{scored[0][1].get('name')}' (score={scored[0][0]:.1f}), "
                f"Bottom: '{scored[-1][1].get('name')}' (score={scored[-1][0]:.1f})"
            )

        return [boat for _, boat in scored]

    def _calculate_confidence(
        self,
        boat_name: str,
        specs: Dict[str, Any],
        search_make: str,
        search_model: str,
        search_year: Optional[int]
    ) -> Tuple[float, str]:
        """Calculate confidence score for a match using fuzzy string matching.

        Uses rapidfuzz for matching that handles:
        - Word order differences ("Hallberg Rassy" vs "Rassy Hallberg")
        - Partial model matches ("27" in "Catalina 27")
        - Typos and minor variations
        """
        score = 0.0
        reasons = []

        boat_name_lower = boat_name.lower()
        make_lower = search_make.lower()
        model_lower = search_model.lower()

        # Make matching (40% weight) - use token_set_ratio for word order independence
        make_ratio = fuzz.token_set_ratio(make_lower, boat_name_lower)
        if make_ratio >= 90:
            score += 0.40
            reasons.append(f"Make '{search_make}' matched (fuzzy {make_ratio}%)")
        elif make_ratio >= 70:
            partial_score = 0.20 * (make_ratio / 100.0)
            score += partial_score
            reasons.append(f"Partial make match (fuzzy {make_ratio}%)")
        elif make_ratio >= 50:
            partial_score = 0.10 * (make_ratio / 100.0)
            score += partial_score
            reasons.append(f"Weak make match (fuzzy {make_ratio}%)")

        # Model matching (40% weight) - use partial_ratio for substring matching
        model_ratio = fuzz.partial_ratio(model_lower, boat_name_lower)
        if model_ratio >= 90:
            score += 0.40
            reasons.append(f"Model '{search_model}' matched (fuzzy {model_ratio}%)")
        elif model_ratio >= 70:
            partial_score = 0.20 * (model_ratio / 100.0)
            score += partial_score
            reasons.append(f"Partial model match (fuzzy {model_ratio}%)")
        elif model_ratio >= 50:
            partial_score = 0.10 * (model_ratio / 100.0)
            score += partial_score
            reasons.append(f"Weak model match (fuzzy {model_ratio}%)")

        # Exact phrase match bonus (10%) - use token_set_ratio on full make+model
        full_name = f"{make_lower} {model_lower}"
        phrase_ratio = fuzz.token_set_ratio(full_name, boat_name_lower)
        if phrase_ratio >= 95:
            score += 0.10
            reasons.append(f"Exact make+model phrase match (fuzzy {phrase_ratio}%)")

        # Year matching (10% weight if provided)
        if search_year:
            year_introduced = specs.get('year_introduced')
            year_discontinued = specs.get('year_discontinued')

            if year_introduced and year_discontinued:
                if year_introduced <= search_year <= year_discontinued:
                    score += 0.10
                    reasons.append(f"Year {search_year} in production range {year_introduced}-{year_discontinued}")
            elif year_introduced:
                if year_introduced <= search_year:
                    score += 0.05
                    reasons.append(f"Year {search_year} after production start {year_introduced}")
        else:
            # No year specified, give partial credit if specs exist
            if specs.get('year_introduced') or specs.get('year_discontinued'):
                score += 0.05
                reasons.append("Year data available")

        # Spec completeness bonus (up to 5%)
        key_specs = ['loa', 'beam', 'draft', 'displacement']
        found_specs = sum(1 for spec in key_specs if specs.get(spec) is not None)
        if found_specs > 0:
            spec_bonus = 0.05 * (found_specs / len(key_specs))
            score += spec_bonus
            reasons.append(f"Has {found_specs}/{len(key_specs)} key specs")

        # Clamp score to 0-1 range
        score = min(max(score, 0.0), 1.0)

        confidence_reason = "; ".join(reasons) if reasons else "No match criteria met"

        return round(score, 4), confidence_reason
