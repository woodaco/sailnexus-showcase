"""
Boat listing extraction schemas for marketplace sites.

This schema is used for extracting boat FOR SALE listings from marketplace sites
like YachtWorld, BoatTrader, SailboatListings, and Boats.com.

IMPORTANT: This is different from boat_extraction_schema.py which extracts
boat MODEL specifications from reference sites like SailboatData.com.

Listings have:
- Specific asking price (not price ranges)
- Specific year of manufacture (this actual boat)
- Location where the boat is for sale
- Condition grade (new/excellent/good/fair/poor)
- Seller information
- Individual listing URL
"""

from typing import List, Optional
from pydantic import AliasChoices, BaseModel, ConfigDict, Field, field_validator
import math
import re
import logging

logger = logging.getLogger(__name__)


class BoatListing(BaseModel):
    """A single boat for sale listing extracted from a marketplace page."""

    # The seeded FieldSchemas catalog (Data/ExtractionTemplatesSeeder.cs)
    # is the source of truth for wire names. Accept both the Pythonic
    # attr name and the seeded wire name as input via validation_alias
    # entries below, and serialize using the seeded wire name so the
    # fixtures tool produces JSON the .NET callback DTO can consume.
    model_config = ConfigDict(populate_by_name=True)

    # Required identification
    title: str = Field(description="Full listing title (e.g., '2013 Beneteau Oceanis 45')")

    # Price information
    price: Optional[float] = Field(description="Asking price in USD (numeric, no currency symbol)", default=None)
    price_currency: str = Field(description="Currency code (USD, EUR, GBP)", default="USD")
    price_status: Optional[str] = Field(description="Price status: 'listed', 'reduced', 'contact', 'auction'", default="listed")

    # Boat identification
    year: Optional[int] = Field(description="Year of manufacture", default=None)
    make: Optional[str] = Field(description="Manufacturer/brand (e.g., Beneteau)", default=None)
    model: Optional[str] = Field(description="Model name (e.g., Oceanis 45)", default=None)

    # Dimensions
    # The seeded catalog names this field `length_overall`. Accept either
    # the short `length` or the wire name `length_overall` on input, and
    # serialize as `length_overall` so round-trips through the .NET
    # ExtractedListingData DTO ([JsonPropertyName("length_overall")])
    # don't silently drop the value.
    length: Optional[float] = Field(
        default=None,
        description="Length overall in feet",
        validation_alias=AliasChoices("length", "length_overall"),
        serialization_alias="length_overall",
    )
    beam: Optional[float] = Field(description="Beam/width in feet", default=None)
    draft: Optional[float] = Field(description="Draft depth in feet", default=None)

    # Classification
    boat_class: Optional[str] = Field(description="Boat class: 'monohull', 'catamaran', 'trimaran', 'center_console', etc.", default=None)
    boat_type: Optional[str] = Field(description="Boat type: 'sail', 'power', 'other'", default="sail")
    hull_material: Optional[str] = Field(description="Hull material: 'fiberglass', 'aluminum', 'steel', 'wood', 'composite'", default=None)

    # Engine
    engine_info: Optional[str] = Field(description="Engine description (make, model, power)", default=None)
    engine_make: Optional[str] = Field(description="Engine manufacturer (e.g. 'Yanmar', 'Volvo', 'Perkins', 'Westerbeke')", default=None)
    engine_model: Optional[str] = Field(description="Engine model designation (e.g. '4JH-TE', 'MD21A', 'D2-40')", default=None)
    engine_hours: Optional[int] = Field(description="Engine hours if reported", default=None)
    total_power: Optional[int] = Field(description="Total engine power in HP", default=None)
    fuel_type: Optional[str] = Field(description="Fuel type: 'diesel', 'gasoline', 'electric'", default=None)

    # Condition grade (NOT listing status like "used" or "brokerage")
    condition: Optional[str] = Field(
        description="Condition grade: 'new', 'excellent', 'good', 'fair', 'poor'. Leave null if only listing status (used/brokerage) is available.",
        default=None
    )

    @field_validator('condition', mode='before')
    @classmethod
    def validate_condition(cls, v):
        if v is None:
            return None
        val = str(v).strip().lower()
        # Reject listing statuses - these aren't condition grades
        if val in ('used', 'brokerage', 'pre-owned', 'preowned', 'second hand', 'secondhand'):
            return None
        # Map to canonical values
        canonical = {
            'new': 'new', 'brand new': 'new', 'never used': 'new',
            'excellent': 'excellent', 'pristine': 'excellent', 'perfect': 'excellent',
            'mint': 'excellent', 'like new': 'excellent', 'immaculate': 'excellent',
            'very good': 'excellent', 'superb': 'excellent', 'outstanding': 'excellent',
            'bristol': 'excellent', 'turnkey': 'excellent',
            'good': 'good', 'solid': 'good', 'well maintained': 'good', 'clean': 'good',
            'fair': 'fair', 'okay': 'fair', 'ok': 'fair', 'average': 'fair',
            'decent': 'fair', 'tired': 'fair', 'weathered': 'fair',
            'poor': 'poor', 'project': 'poor', 'fixer': 'poor', 'rough': 'poor',
            'damaged': 'poor', 'needs work': 'poor', 'restoration': 'poor', 'salvage': 'poor',
        }
        if val in canonical:
            return canonical[val]
        # If it's a long description, don't store it - let C# normalizer handle
        if len(val) > 30:
            return None
        return val if val in ('new', 'excellent', 'good', 'fair', 'poor') else None

    # Location
    location: Optional[str] = Field(description="Location (city, state/country)", default=None)
    country: Optional[str] = Field(description="Country code (US, UK, FR, etc.)", default=None)

    # Listing metadata. Wire names match the seeded BoatListingFields
    # catalog (Data/ExtractionTemplatesSeeder.cs) and the .NET DTO
    # (DTOs/Scrapers/ExtractedListingData.cs [JsonPropertyName]) so
    # round-tripping through the scraper callback doesn't silently
    # drop values the LLM produced.
    listing_url: Optional[str] = Field(
        default=None,
        description="Full URL to the listing detail page",
        validation_alias=AliasChoices("listing_url", "source_url"),
        serialization_alias="source_url",
    )
    listing_id: Optional[str] = Field(
        default=None,
        description="Unique listing ID from the source site",
        validation_alias=AliasChoices("listing_id", "external_listing_id"),
        serialization_alias="external_listing_id",
    )
    source_site: Optional[str] = Field(
        default=None,
        description="Source site name (yachtworld, boattrader, etc.)",
        validation_alias=AliasChoices("source_site", "source"),
        serialization_alias="source",
    )

    # Images
    main_image_url: Optional[str] = Field(description="Primary listing image URL", default=None)
    image_urls: Optional[List[str]] = Field(
        default=None,
        description="All listing image URLs",
        validation_alias=AliasChoices("image_urls", "images"),
        serialization_alias="images",
    )
    image_count: Optional[int] = Field(description="Total number of images", default=None)

    # ── Description field ────────────────────────────────────────────
    # ``description`` — a polished 2-4 paragraph marketing synthesis
    # written by the LLM from the extraction context. This is the
    # primary text block the buyer sees.
    description: Optional[str] = Field(
        description=(
            "Polished 2-4 paragraph marketing description synthesized from "
            "this page's seller prose + extracted structured fields. "
            "Paragraph breaks as '\\n\\n'. Never emit 'null'/'N/A'/'-' "
            "tokens or empty labels — omit unknown fields. Do NOT repeat "
            "specs captured in structured fields (dimensions, tanks, "
            "engine, equipment/electronics/safety arrays). Do NOT repeat "
            "sentences verbatim. Plain flowing paragraphs only — no "
            "bullets, headings, markdown, or LABEL:VALUE syntax. Target "
            "150-350 words. Ground every claim in the seller's text or "
            "extracted fields — do not invent provenance."
        ),
        default=None,
    )

    # Seller info (limited)
    seller_name: Optional[str] = Field(description="Seller/dealer name", default=None)
    seller_type: Optional[str] = Field(description="Seller type: 'dealer', 'broker', 'private'", default=None)

    # Accommodations
    cabins: Optional[int] = Field(description="Number of cabins/staterooms", default=None)
    berths: Optional[int] = Field(description="Number of berths/sleeping places", default=None)
    heads: Optional[int] = Field(description="Number of heads/bathrooms", default=None)

    # Tank capacities (in gallons)
    water_capacity: Optional[float] = Field(description="Fresh water tank capacity in gallons", default=None)
    fuel_capacity: Optional[float] = Field(description="Fuel tank capacity in gallons", default=None)
    holding_tank_capacity: Optional[float] = Field(description="Holding tank capacity in gallons", default=None)

    # Additional dimensions
    bridge_clearance: Optional[float] = Field(description="Bridge clearance / mast height in feet", default=None)

    # Construction
    keel_type: Optional[str] = Field(description="Keel type: 'fin keel', 'full keel', 'wing keel', etc.", default=None)
    rig_type: Optional[str] = Field(description="Rig type: 'sloop', 'cutter', 'ketch', 'schooner', etc.", default=None)

    # Equipment (plain string arrays, e.g. ["Windlass", "Bimini"])
    equipment: Optional[List[str]] = Field(description="Mechanical/deck equipment as list of short strings", default=None)
    electronics: Optional[List[str]] = Field(description="Navigation/electronics equipment as list of short strings", default=None)
    safety_equipment: Optional[List[str]] = Field(description="Safety equipment as list of short strings", default=None)

    # Performance
    cruising_speed: Optional[float] = Field(description="Cruising speed in knots", default=None)
    max_speed: Optional[float] = Field(description="Maximum speed in knots", default=None)

    @field_validator('title', mode='before')
    @classmethod
    def validate_title(cls, v):
        if not v or not str(v).strip():
            raise ValueError("Title is required")
        return str(v).strip()[:500]  # Limit length

    @field_validator('price', mode='before')
    @classmethod
    def validate_price(cls, v):
        if v is None:
            return None
        try:
            # Handle string prices like "$289,000" or "289000"
            if isinstance(v, str):
                # Remove currency symbols and commas
                cleaned = re.sub(r'[^\d.]', '', v)
                if not cleaned:
                    return None
                v = cleaned
            price = float(v)
            if math.isnan(price) or math.isinf(price):
                return None
            if price < 0 or price > 100000000:  # Max $100M
                logger.warning(f"Price {price} out of range, setting to None")
                return None
            return price
        except (ValueError, TypeError):
            return None

    @field_validator('year', mode='before')
    @classmethod
    def validate_year(cls, v):
        if v is None:
            return None
        try:
            year = int(v)
            if year < 1800 or year > 2030:
                return None
            return year
        except (ValueError, TypeError):
            return None

    @field_validator('length', 'beam', 'draft', mode='before')
    @classmethod
    def validate_dimensions(cls, v):
        if v is None:
            return None
        try:
            # Handle string dimensions like "41 ft" or "41'"
            if isinstance(v, str):
                match = re.search(r'([\d.]+)', v)
                if not match:
                    return None
                v = match.group(1)
            value = float(v)
            if math.isnan(value) or math.isinf(value):
                return None
            if value <= 0 or value > 500:  # Max 500 ft
                return None
            return value
        except (ValueError, TypeError):
            return None

    @field_validator('engine_hours', 'total_power', 'image_count', 'cabins', 'berths', 'heads', mode='before')
    @classmethod
    def validate_integers(cls, v, info):
        if v is None:
            return None
        try:
            if isinstance(v, str):
                # Parse int from strings like "3 cabins" → 3
                m = re.search(r'(\d+)', v)
                if not m:
                    return None
                v = m.group(1)
            value = int(v)
            if value < 0:
                return None
            # Field-specific max values
            max_values = {
                'engine_hours': 100000,
                'total_power': 10000,
                'image_count': 500,
                'cabins': 50,
                'berths': 50,
                'heads': 20,
            }
            max_val = max_values.get(info.field_name, 1000000)
            if value > max_val:
                logger.warning(f"{info.field_name} {value} exceeds max {max_val}")
                return None
            return value
        except (ValueError, TypeError):
            return None

    @field_validator('water_capacity', 'fuel_capacity', 'holding_tank_capacity',
                     'bridge_clearance', 'cruising_speed', 'max_speed', mode='before')
    @classmethod
    def validate_capacity_fields(cls, v, info):
        if v is None:
            return None
        try:
            if isinstance(v, str):
                # Check for liters and convert
                is_liters = bool(re.search(r'lit(?:er|re)s?', v.lower()))
                # Handle "N x M gallons" pattern
                multi = re.search(r'(\d+)\s*[xX×]\s*([\d.]+)', v)
                if multi:
                    total = int(multi.group(1)) * float(multi.group(2))
                    if is_liters:
                        total *= 0.264172
                    return total if total > 0 else None
                # Extract numeric value
                m = re.search(r'([\d.]+)', v)
                if not m:
                    return None
                val = float(m.group(1))
                if is_liters and info.field_name in ('water_capacity', 'fuel_capacity', 'holding_tank_capacity'):
                    val *= 0.264172
                # Convert meters to feet for bridge_clearance
                if info.field_name == 'bridge_clearance' and re.search(r'm(?:eter|etre)?s?\b', v.lower()):
                    val *= 3.28084
                return val if val > 0 else None
            value = float(v)
            return value if value > 0 else None
        except (ValueError, TypeError):
            return None

    @field_validator('listing_url', 'main_image_url', mode='before')
    @classmethod
    def validate_url(cls, v):
        if not v:
            return None
        url = str(v).strip()
        if not url:
            return None
        # Make relative URLs absolute-ish
        if url.startswith('//'):
            url = 'https:' + url
        elif url.startswith('/'):
            # Keep relative URLs for now, will need base URL to resolve
            pass
        return url

    @field_validator('image_urls', mode='before')
    @classmethod
    def validate_image_urls(cls, v):
        if not v:
            return None
        if isinstance(v, str):
            v = [v]
        if not isinstance(v, list):
            return None
        # Filter and clean URLs
        urls = []
        for url in v[:100]:  # Max 100 images
            if url and isinstance(url, str):
                url = url.strip()
                if url.startswith('//'):
                    url = 'https:' + url
                if url:
                    urls.append(url)
        return urls if urls else None

    model_config = {"extra": "ignore"}


class BoatListingPage(BaseModel):
    """Result of extracting listings from a marketplace page."""

    listings: List[BoatListing] = Field(
        description="Array of boat listings extracted from the page",
        default_factory=list
    )

    # Pagination info
    total_count: Optional[int] = Field(description="Total number of listings available", default=None)
    current_page: Optional[int] = Field(description="Current page number", default=None)
    total_pages: Optional[int] = Field(description="Total number of pages", default=None)
    has_more: Optional[bool] = Field(description="Whether more pages exist", default=None)
    next_page_url: Optional[str] = Field(description="URL to next page if available", default=None)

    # Page metadata
    source_url: Optional[str] = Field(description="URL of the scraped page", default=None)
    source_site: Optional[str] = Field(description="Source site name", default=None)
    extraction_quality: Optional[float] = Field(description="Quality score 0-1", default=None)
