"""
SailboatData.com Navigator Service

Handles intelligent navigation of sailboatdata.com to find and match boats
with DOM capture for moderation review.

This service:
1. Searches sailboatdata.com for boat specifications
2. Navigates search results and captures DOM snapshots
3. Extracts specifications from detail pages
4. Calculates match confidence scores
5. Returns full match data with DOM captures for review
"""

import json
from dataclasses import dataclass, field, asdict
from datetime import datetime, timezone
from typing import Dict, List, Optional, Any
from urllib.parse import quote_plus
from enum import Enum

import structlog

logger = structlog.get_logger(__name__)
from config import config
from integrations.anti_bot import ResponseClass, ResponseClassifier

# The old ``services.sailboatdata_llm_extractor`` module (789 lines) was
# deleted in Phase 2e. The DB-driven ``extraction_pipeline.ExtractionPipeline``
# now handles sailboatdata.com extractions via the ``sailboat_specs``
# template plus a pre-extraction hook registered on the ``SiteProfile``
# row. This navigator dispatches through that pipeline instead of
# keeping its own extractor instance.


# Module-level classifier (stateless, safe to share)
_CLASSIFIER = ResponseClassifier()


def _is_cloudflare_challenge(html: str) -> bool:
    """Thin helper over ResponseClassifier for Cloudflare-challenge detection
    on raw HTML. Used by the Crawl4AI fallback path to decide whether to
    retry via FlareSolverr."""
    return _CLASSIFIER.classify(html) == ResponseClass.CLOUDFLARE


class MatchConfidence(Enum):
    """Confidence levels for boat matches"""
    EXACT = "exact"           # 95%+ - Exact make/model match
    HIGH = "high"             # 85-94% - Strong match with minor variations
    MEDIUM = "medium"         # 70-84% - Likely match, needs review
    LOW = "low"               # 50-69% - Possible match, needs verification
    UNCERTAIN = "uncertain"   # <50% - Weak match, likely incorrect


def calculate_data_quality_score(specs: Dict[str, Any]) -> float:
    """
    Calculate data quality score based on actual fields populated.

    This gives a realistic quality score for display in the UI, rather than
    using a config threshold which may be misleading.

    Returns:
    Quality score as percentage (0-100)
    """
    if not specs:
        return 0.0

    # Critical fields - most important for boat identification and comparison
    critical_fields = ['length_overall', 'beam', 'draft', 'displacement', 'hull_type']
    # Important fields - valuable additional information
    important_fields = ['rig_type', 'designer', 'builder', 'sail_area', 'ballast']
    # Nice-to-have fields - enhance the data but not essential
    bonus_fields = [
        'year_introduced', 'year_discontinued', 'construction',
        'i_measurement', 'j_measurement', 'p_measurement', 'e_measurement',
        'sail_area_displacement_ratio', 'displacement_length_ratio',
        'comfort_ratio', 'water_capacity', 'fuel_capacity', 'headroom'
    ]

    # Count populated fields
    critical_count = sum(1 for f in critical_fields if specs.get(f) is not None)
    important_count = sum(1 for f in important_fields if specs.get(f) is not None)
    bonus_count = sum(1 for f in bonus_fields if specs.get(f) is not None)

    # Weight: 50% critical, 30% important, 20% bonus (capped at 100%)
    critical_score = (critical_count / len(critical_fields)) * 50
    important_score = (important_count / len(important_fields)) * 30
    bonus_score = min((bonus_count / len(bonus_fields)) * 30, 20)  # Cap at 20%

    total_score = critical_score + important_score + bonus_score

    logger.debug(
        f"Quality score calculation: critical={critical_count}/{len(critical_fields)}, "
        f"important={important_count}/{len(important_fields)}, "
        f"bonus={bonus_count}/{len(bonus_fields)} => {total_score:.1f}%"
    )

    return round(total_score, 1)


@dataclass
class DomCapture:
    """Captured DOM state from a sailboatdata.com page"""
    url: str
    page_title: str
    full_html_base64: str  # gzip compressed, base64 encoded
    screenshot_base64: Optional[str] = None
    thumbnail_base64: Optional[str] = None
    viewport_width: int = 1920
    viewport_height: int = 1080
    scroll_x: int = 0
    scroll_y: int = 0
    compression_type: str = "gzip"
    original_size: int = 0
    compressed_size: int = 0
    extracted_elements_json: Optional[str] = None
    captured_at: str = field(default_factory=lambda: datetime.now(timezone.utc).isoformat())

    def to_dict(self) -> Dict[str, Any]:
        return asdict(self)


@dataclass
class ExtractedSpec:
    """A single extracted specification"""
    label: str
    value: str
    unit: Optional[str] = None
    normalized_value: Optional[float] = None
    confidence: float = 1.0


@dataclass
class SailboatDataMatch:
    """A potential match from sailboatdata.com"""
    boat_name: str
    sailboatdata_url: str
    sailboatdata_slug: str
    confidence_score: float
    confidence_reason: str
    rank: int

    # Key specifications
    loa: Optional[float] = None
    lwl: Optional[float] = None
    beam: Optional[float] = None
    draft: Optional[float] = None
    displacement: Optional[float] = None
    ballast: Optional[float] = None
    sail_area: Optional[float] = None
    hull_type: Optional[str] = None
    rig_type: Optional[str] = None
    construction: Optional[str] = None
    designer: Optional[str] = None
    builder: Optional[str] = None
    year_introduced: Optional[int] = None
    year_discontinued: Optional[int] = None

    # Sail plan dimensions (I, J, P, E)
    i_measurement: Optional[float] = None
    j_measurement: Optional[float] = None
    p_measurement: Optional[float] = None
    e_measurement: Optional[float] = None
    sail_area_fore: Optional[float] = None
    forestay_length: Optional[float] = None
    mast_height: Optional[float] = None

    # Performance ratios
    sail_area_displacement_ratio: Optional[float] = None
    displacement_length_ratio: Optional[float] = None
    stiffness_number: Optional[float] = None
    keel_sail_plan_ratio: Optional[float] = None
    ballast_number: Optional[float] = None
    comfort_ratio: Optional[float] = None

    # Accommodation
    headroom: Optional[float] = None
    water_capacity: Optional[int] = None
    fuel_capacity: Optional[int] = None

    # Engine
    engine_count: Optional[int] = None
    engine_power: Optional[int] = None
    engine_make: Optional[str] = None
    engine_type: Optional[str] = None

    # Images
    main_image_url: Optional[str] = None
    sail_plan_image_url: Optional[str] = None

    # Full specs JSON
    extracted_specs_json: Optional[str] = None

    # Image URLs extracted from sailboatdata.com page
    image_urls: List[str] = field(default_factory=list)

    # DOM capture for review
    dom_capture: Optional[DomCapture] = None

    created_at: str = field(default_factory=lambda: datetime.now(timezone.utc).isoformat())

    def to_dict(self) -> Dict[str, Any]:
        result = asdict(self)
        if self.dom_capture:
            result['dom_capture'] = self.dom_capture.to_dict()
        # Ensure image_urls is always included
        result['image_urls'] = self.image_urls or []
        return result


@dataclass
class EnrichmentSearchResult:
    """Result of searching sailboatdata.com for a boat"""
    success: bool
    search_query: str
    search_url: str
    matches_found: int
    matches: List[SailboatDataMatch]
    search_dom_capture: Optional[DomCapture] = None
    error_message: Optional[str] = None
    processing_time_ms: int = 0

    def to_dict(self) -> Dict[str, Any]:
        return {
            'success': self.success,
            'search_query': self.search_query,
            'search_url': self.search_url,
            'matches_found': self.matches_found,
            'matches': [m.to_dict() for m in self.matches],
            'search_dom_capture': self.search_dom_capture.to_dict() if self.search_dom_capture else None,
            'error_message': self.error_message,
            'processing_time_ms': self.processing_time_ms
        }


from services.sailboatdata import FetchMixin, DomMixin, MatchingMixin


class SailboatDataNavigator(FetchMixin, DomMixin, MatchingMixin):
    """
    Navigator for sailboatdata.com that provides intelligent boat matching
    with full DOM capture for moderation review.
    """

    def __init__(self):
        self.base_url = config.get('SAILBOATDATA_BASE_URL', 'https://sailboatdata.com')
        self.timeout = config.get_int('SAILBOATDATA_TIMEOUT_SECONDS', 30)
        self.max_matches = config.get_int('SAILBOATDATA_MAX_MATCHES', 10)
        self.capture_screenshots = config.get_bool('SAILBOATDATA_CAPTURE_SCREENSHOTS', True)

        self._crawl4ai_engine = None
        self._initialized = False

        # Last FlareSolverr session data (for CSS inlining in DOM captures)
        self._last_flare_cookies: Optional[list] = None
        self._last_flare_user_agent: Optional[str] = None

        # DB-driven extraction pipeline (replaces the deleted
        # ``SailboatDataLLMExtractor``). Lazily acquired on first use via
        # ``dependency_injection.get_extraction_pipeline``.
        self._llm_extractor: Optional[Any] = None

    async def initialize(self) -> bool:
        """Initialize the navigator with browser engine and LLM extractor"""
        if self._initialized:
            return True

        try:
            from engines.crawl4ai_engine import Crawl4AIEngine
            self._crawl4ai_engine = Crawl4AIEngine()

            # Acquire the shared ExtractionPipeline singleton. This
            # replaces the old ``SailboatDataLLMExtractor`` instance.
            from dependency_injection import get_extraction_pipeline
            self._llm_extractor = get_extraction_pipeline()
            if self._llm_extractor is None:
                logger.warning(
                    "SailboatData navigator: ExtractionPipeline unavailable; "
                    "spec extraction calls will fail until the LLM client is "
                    "initialized."
                )

            self._initialized = True
            logger.info("SailboatData navigator initialized with ExtractionPipeline")
            return True
        except Exception as e:
            logger.error(f"Failed to initialize SailboatData navigator: {e}")
            return False
    async def search_and_match(
        self,
        make: str,
        model: str,
        year: Optional[int] = None,
        capture_dom: bool = True
    ) -> EnrichmentSearchResult:
        """
        Search sailboatdata.com for matching boats and return results

        Args:
        make: Boat manufacturer (e.g., "Catalina")
        model: Boat model (e.g., "27" or "Catalina 27")
        year: Optional year filter
        capture_dom: Whether to capture full DOM for each match

        Returns:
        EnrichmentSearchResult with all matches and DOM captures
        """
        start_time = datetime.now(timezone.utc)

        if not await self.initialize():
            return EnrichmentSearchResult(
                success=False,
                search_query=f"{make} {model}",
                search_url="",
                matches_found=0,
                matches=[],
                error_message="Navigator not initialized"
            )

        try:
            # Build search query
            search_query = self._build_search_query(make, model, year)
            search_url = f"{self.base_url}/?keyword={quote_plus(search_query)}"

            logger.info(f"Searching sailboatdata.com: {search_query} at {search_url}")

            # Fetch search results page with Crawl4AI (Algolia needs JS execution)
            search_html = await self._fetch_page(
                search_url,
                wait_for_selector="table.sailboats-table tbody tr"
            )
            if not search_html:
                return EnrichmentSearchResult(
                    success=False,
                    search_query=search_query,
                    search_url=search_url,
                    matches_found=0,
                    matches=[],
                    error_message="Failed to fetch search results"
                )

            # Capture search page DOM
            search_dom_capture = None
            if capture_dom:
                search_dom_capture = self._create_dom_capture(
                    url=search_url,
                    html=search_html,
                    page_title=f"Search: {search_query}"
                )

            # Parse search results to find boat links
            # Crawl4AI executes Algolia's JS, so the table should be populated
            boat_links = self._parse_search_results(search_html)

            logger.info(f"Found {len(boat_links)} boat links in search results")

            if not boat_links:
                return EnrichmentSearchResult(
                    success=True,
                    search_query=search_query,
                    search_url=search_url,
                    matches_found=0,
                    matches=[],
                    search_dom_capture=search_dom_capture,
                    error_message="No boats found in search results"
                )

            # Pre-sort search results by quick name-based confidence so the most
            # likely matches get their (expensive) detail pages fetched first.
            # This prevents a situation where a low-confidence boat (e.g. "AERO 20
            # (CATALINA)") is the only one processed when detail page fetches fail
            # for later entries due to rate limiting or Cloudflare blocks.
            boat_links = self._presort_by_name_confidence(boat_links, make, model)

            # Process each boat link to extract specs and calculate confidence
            matches = []
            for rank, boat_info in enumerate(boat_links[:self.max_matches], 1):
                try:
                    match = await self._process_boat_match(
                        boat_info=boat_info,
                        search_make=make,
                        search_model=model,
                        search_year=year,
                        rank=rank,
                        capture_dom=capture_dom
                    )
                    if match:
                        matches.append(match)
                except Exception as e:
                    logger.error(f"Error processing boat {boat_info.get('name', 'unknown')}: {e}")

            # Sort by confidence score descending
            matches.sort(key=lambda m: m.confidence_score, reverse=True)

            # Update ranks after sorting
            for i, match in enumerate(matches, 1):
                match.rank = i

            processing_time = int((datetime.now(timezone.utc) - start_time).total_seconds() * 1000)

            return EnrichmentSearchResult(
                success=True,
                search_query=search_query,
                search_url=search_url,
                matches_found=len(matches),
                matches=matches,
                search_dom_capture=search_dom_capture,
                processing_time_ms=processing_time
            )

        except Exception as e:
            logger.error(f"Error in sailboatdata search: {e}")
            processing_time = int((datetime.now(timezone.utc) - start_time).total_seconds() * 1000)
            return EnrichmentSearchResult(
                success=False,
                search_query=f"{make} {model}",
                search_url="",
                matches_found=0,
                matches=[],
                error_message=str(e),
                processing_time_ms=processing_time
            )
    async def get_boat_details(
        self,
        boat_url: str,
        capture_dom: bool = True
    ) -> Optional[SailboatDataMatch]:
        """
        Get detailed specifications from a specific sailboatdata.com boat page

        Args:
        boat_url: Full URL to the boat page
        capture_dom: Whether to capture full DOM

        Returns:
        SailboatDataMatch with full specs and optional DOM capture
        """
        if not await self.initialize():
            return None

        try:
            logger.info(f"Fetching boat details from: {boat_url}")

            html = await self._fetch_page(boat_url)
            if not html:
                return None

            # Parse boat specs using LLM-based extraction
            specs = await self._parse_boat_specs(html, boat_url)
            boat_name = self._extract_boat_name(html)
            slug = self._extract_slug_from_url(boat_url)

            # Create DOM capture if requested (pass specs for element tracking)
            dom_capture = None
            image_urls: List[str] = []
            if capture_dom:
                dom_capture = self._create_dom_capture(
                    url=boat_url,
                    html=html,
                    page_title=boat_name or f"Boat: {slug}",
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

            # Build match object (support both old field names and new BoatSpecifications names)
            match = SailboatDataMatch(
                boat_name=boat_name or "Unknown",
                sailboatdata_url=boat_url,
                sailboatdata_slug=slug,
                confidence_score=0.0,  # Not calculated for direct fetch
                confidence_reason="Direct fetch - no confidence calculation",
                rank=0,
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

            return match

        except Exception as e:
            logger.error(f"Error fetching boat details from {boat_url}: {e}")
            return None
    async def cleanup(self):
        """Cleanup resources"""
        if self._crawl4ai_engine:
            try:
                await self._crawl4ai_engine.cleanup()
            except Exception as e:
                logger.error(f"Error cleaning up Crawl4AI engine: {e}")
        self._initialized = False


# Global navigator instance
_navigator: Optional[SailboatDataNavigator] = None


async def get_sailboatdata_navigator() -> SailboatDataNavigator:
    """Get or create the global navigator instance"""
    global _navigator
    if _navigator is None:
        _navigator = SailboatDataNavigator()
        await _navigator.initialize()
    return _navigator


async def search_sailboatdata(
    make: str,
    model: str,
    year: Optional[int] = None,
    capture_dom: bool = True
) -> EnrichmentSearchResult:
    """
    Convenience function to search sailboatdata.com

    Args:
    make: Boat manufacturer
    model: Boat model
    year: Optional year filter
    capture_dom: Whether to capture DOM for review

    Returns:
    EnrichmentSearchResult with matches and DOM captures
    """
    navigator = await get_sailboatdata_navigator()
    return await navigator.search_and_match(make, model, year, capture_dom)
