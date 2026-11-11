"""Fixture serialization helpers — normalize raw LLM extractions into the
shape ``BoatSeeder`` (.NET side) expects, plus reporting/progress helpers.

Extracted from ``extract_fixtures.py`` so the main extraction tool can stay
focused on orchestration.
"""

from __future__ import annotations

import html as html_module
import json
import logging
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional

logger = logging.getLogger(__name__)


# ─── Location parsing ──────────────────────────────────────────────────────


def _parse_location(location_str, country_code: Optional[str]) -> Dict[str, Any]:
    """Parse a location string like 'Nanaimo, British Columbia, Canada' into city/state/country.

    Returns dict with city, state, country keys (any may be None).
    Handles formats:
    - "City, State, Country"
    - "City, State"
    - "City, Country"
    - "City"
    - dict with city/state/country keys (LLM sometimes returns structured dicts)
    """
    result: Dict[str, Any] = {"city": None, "state": None, "country": None}

    if not location_str:
        return result

    # Handle dict location (LLM sometimes returns {'city': 'X', 'state': 'Y',...})
    if isinstance(location_str, dict):
        loc = location_str
        result["city"] = loc.get("city") or loc.get("City")
        result["state"] = (
            loc.get("state") or loc.get("State")
            or loc.get("region") or loc.get("Region")
            or loc.get("province") or loc.get("Province")
        )
        result["country"] = (
            loc.get("country") or loc.get("Country")
            or loc.get("countryCode") or loc.get("country_code")
        )
        # Apply country_code override if dict didn't have country
        if not result["country"] and country_code:
            code = country_code.upper()
            if code in ("US", "USA"):
                result["country"] = "USA"
            elif code in ("CA", "CAN"):
                result["country"] = "Canada"
            else:
                result["country"] = code
        return result

    # Safety net: convert non-string types to string
    if not isinstance(location_str, str):
        location_str = str(location_str)

    parts = [p.strip() for p in location_str.split(",") if p.strip()]

    # Strip zip/postal codes from parts (e.g., "FL 33133" → "FL", "CA 94965" → "CA")
    import re as _re
    parts = [_re.sub(r'\s+\d{5}(?:-\d{4})?$', '', p).strip() for p in parts]
    parts = [p for p in parts if p]  # Remove any now-empty parts

    # Map common country names to standard codes
    country_names = {
        "united states": "USA", "us": "USA", "usa": "USA",
        "canada": "Canada", "ca": "Canada",
        "united kingdom": "UK", "uk": "UK", "gb": "UK",
        "france": "France", "fr": "France",
        "australia": "Australia", "au": "Australia",
    }

    # US state abbreviations for detection
    us_states = {
        "AL", "AK", "AZ", "AR", "CA", "CO", "CT", "DE", "FL", "GA",
        "HI", "ID", "IL", "IN", "IA", "KS", "KY", "LA", "ME", "MD",
        "MA", "MI", "MN", "MS", "MO", "MT", "NE", "NV", "NH", "NJ",
        "NM", "NY", "NC", "ND", "OH", "OK", "OR", "PA", "RI", "SC",
        "SD", "TN", "TX", "UT", "VT", "VA", "WA", "WV", "WI", "WY",
    }

    # US state full names
    us_state_names = {
        "alabama": "AL", "alaska": "AK", "arizona": "AZ", "arkansas": "AR",
        "california": "CA", "colorado": "CO", "connecticut": "CT", "delaware": "DE",
        "florida": "FL", "georgia": "GA", "hawaii": "HI", "idaho": "ID",
        "illinois": "IL", "indiana": "IN", "iowa": "IA", "kansas": "KS",
        "kentucky": "KY", "louisiana": "LA", "maine": "ME", "maryland": "MD",
        "massachusetts": "MA", "michigan": "MI", "minnesota": "MN", "mississippi": "MS",
        "missouri": "MO", "montana": "MT", "nebraska": "NE", "nevada": "NV",
        "new hampshire": "NH", "new jersey": "NJ", "new mexico": "NM", "new york": "NY",
        "north carolina": "NC", "north dakota": "ND", "ohio": "OH", "oklahoma": "OK",
        "oregon": "OR", "pennsylvania": "PA", "rhode island": "RI", "south carolina": "SC",
        "south dakota": "SD", "tennessee": "TN", "texas": "TX", "utah": "UT",
        "vermont": "VT", "virginia": "VA", "washington": "WA", "west virginia": "WV",
        "wisconsin": "WI", "wyoming": "WY",
    }

    # Canadian province names and abbreviations
    ca_province_names = {
        "british columbia": "BC", "alberta": "AB", "saskatchewan": "SK",
        "manitoba": "MB", "ontario": "ON", "quebec": "QC",
        "new brunswick": "NB", "nova scotia": "NS",
        "prince edward island": "PE", "newfoundland": "NL",
    }
    ca_provinces = {"BC", "AB", "SK", "MB", "ON", "QC", "NB", "NS", "PE", "NL"}

    if len(parts) == 1:
        # Check if single part is a country code/name, not a city
        if parts[0].lower() in country_names:
            result["country"] = country_names[parts[0].lower()]
        else:
            result["city"] = parts[0]
    elif len(parts) == 2:
        first = parts[0]
        second = parts[1]

        # Check if first part is a country code/name (e.g., "US, MD" or "USA, FL")
        if first.lower() in country_names and (second.upper() in us_states or second.lower() in ca_province_names):
            result["country"] = country_names[first.lower()]
            if second.upper() in us_states:
                result["state"] = second.upper()
            else:
                result["state"] = ca_province_names[second.lower()]
        else:
            # Normal case: "City, State" or "City, Country"
            result["city"] = first
            if second.upper() in us_states:
                result["state"] = second.upper()
                result["country"] = "USA"
            elif second.upper() in ca_provinces:
                result["state"] = second.upper()
                result["country"] = "Canada"
            elif second.lower() in us_state_names:
                result["state"] = us_state_names[second.lower()]
                result["country"] = "USA"
            elif second.lower() in ca_province_names:
                result["state"] = ca_province_names[second.lower()]
                result["country"] = "Canada"
            elif second.lower() in country_names:
                result["country"] = country_names[second.lower()]
            else:
                # Assume it's a state/region
                result["state"] = second
    elif len(parts) >= 3:
        result["city"] = parts[0]
        last = parts[-1]
        middle = parts[1] if len(parts) == 3 else ", ".join(parts[1:-1])

        # Check if last part is a country
        if last.lower() in country_names:
            result["country"] = country_names[last.lower()]
            result["state"] = middle
            # Abbreviate US state names
            if result["country"] == "USA" and middle.lower() in us_state_names:
                result["state"] = us_state_names[middle.lower()]
            elif result["country"] == "Canada" and middle.lower() in ca_province_names:
                result["state"] = ca_province_names[middle.lower()]
        else:
            # Last part might be state, or "City, State, Region"
            result["state"] = middle
            result["country"] = last

    # Apply country_code override if provided and we don't have country yet
    if not result["country"] and country_code:
        code = country_code.upper()
        if code in ("US", "USA"):
            result["country"] = "USA"
        elif code in ("CA", "CAN"):
            result["country"] = "Canada"
        else:
            result["country"] = code

    return result


def _synthesize_title(listing: Dict[str, Any], fallback: str) -> str:
    """Synthesize a boat title from year/make/model when title is missing or 'N/A'.

    BoatTrader and YachtWorld show year/make/model separately, so the LLM often
    returns title='N/A'. This builds a human-readable title from available fields.
    """
    title = listing.get("title")
    if title and title.strip() and title.strip().upper() not in ("N/A", "NONE", "NULL", "UNKNOWN", ""):
        return title.strip()

    # Build title from components
    parts = []
    year = listing.get("year")
    if year and str(year).strip() not in ("N/A", "None", "0"):
        parts.append(str(year).strip())

    make = listing.get("make")
    if make and str(make).strip() not in ("N/A", "None", "Unknown"):
        parts.append(str(make).strip())

    model = listing.get("model")
    if model and str(model).strip() not in ("N/A", "None", "Unknown"):
        parts.append(str(model).strip())

    if parts:
        return " ".join(parts)

    return fallback


def _stringify_list(value: Any) -> Optional[str]:
    """Convert a list to a JSON array string for C# string? fields.

    The C# ExtractedListing stores equipment/electronics/safety as JSON
    array strings (e.g. '["GPS","Radar"]') in nvarchar columns. If the
    value is already a string, pass it through. If it's a list, JSON-encode it.
    """
    if value is None:
        return None
    if isinstance(value, list):
        import json as _json
        return _json.dumps(value)
    return str(value)


def _coerce_numeric(value: Any) -> Any:
    """Coerce a value to a number, stripping unit suffixes like 'ft', 'hp', 'lbs'.

    Returns the original value if it cannot be parsed.
    """
    if value is None or isinstance(value, (int, float)):
        return value
    if not isinstance(value, str):
        return value
    # Strip common unit suffixes (case-insensitive)
    import re as _re
    cleaned = _re.sub(
        r'\s*(ft|feet|hp|lbs|lb|kg|kts|knots|gal|gallons|liters|litres|m|meters|metres|inches|in)\s*$',
        '', value.strip(), flags=_re.IGNORECASE
    ).strip()
    if not cleaned:
        return value
    try:
        # Try int first, then float
        if '.' in cleaned:
            return float(cleaned)
        return int(cleaned)
    except (ValueError, TypeError):
        return value


_FALLBACK_LOCATIONS = [
    {"city": "Annapolis", "state": "MD", "country": "USA", "lat": 38.9784, "lon": -76.4951},
    {"city": "Fort Lauderdale", "state": "FL", "country": "USA", "lat": 26.1224, "lon": -80.1373},
    {"city": "San Diego", "state": "CA", "country": "USA", "lat": 32.7157, "lon": -117.1611},
    {"city": "Seattle", "state": "WA", "country": "USA", "lat": 47.6062, "lon": -122.3321},
    {"city": "Miami", "state": "FL", "country": "USA", "lat": 25.7617, "lon": -80.1918},
    {"city": "Newport", "state": "RI", "country": "USA", "lat": 41.4901, "lon": -71.3128},
    {"city": "Charleston", "state": "SC", "country": "USA", "lat": 32.7765, "lon": -79.9311},
]


def _normalize_listing_for_seed(listing: Dict[str, Any], index: int = 0) -> Dict[str, Any]:
    """Normalize a raw extracted listing into the PascalCase seed format
    expected by BoatSeeder.ExtractedListing on the .NET side."""
    parsed_loc = _parse_location(listing.get("location"), listing.get("country"))
    fallback = _FALLBACK_LOCATIONS[index % len(_FALLBACK_LOCATIONS)]
    city = parsed_loc["city"] or fallback["city"]
    state = parsed_loc["state"] or fallback["state"]
    country = parsed_loc["country"] or fallback["country"]
    used_fallback = not parsed_loc["city"] and not parsed_loc["state"] and not parsed_loc["country"]

    llm_images = listing.get("images", []) or []
    preproc_images = listing.get("image_urls", []) or []
    all_images = llm_images if llm_images else preproc_images

    from extraction.image_url_optimizer import optimize_image_url
    from urllib.parse import urljoin
    source_url = listing.get("source_url") or listing.get("listing_url") or listing.get("_extraction_metadata", {}).get("source_url") or ""
    resolved_images = []
    for url in all_images:
        if not isinstance(url, str) or not url.strip():
            continue
        decoded = html_module.unescape(url)
        if decoded.startswith("/") and source_url:
            decoded = urljoin(source_url, decoded)
        resolved_images.append(optimize_image_url(decoded))
    all_images = resolved_images

    llm_main = listing.get("main_image") or listing.get("main_image_url")
    if llm_main and isinstance(llm_main, str):
        decoded_main = html_module.unescape(llm_main)
        if decoded_main.startswith("/") and source_url:
            decoded_main = urljoin(source_url, decoded_main)
        llm_main = optimize_image_url(decoded_main)
    if not llm_main and all_images:
        llm_main = all_images[0]

    return {
        "title": _synthesize_title(listing, f"Extracted Listing #{index+1}"),
        "make": listing.get("make"),
        "model": listing.get("model"),
        "year": _coerce_numeric(listing.get("year")),
        "price": _coerce_numeric(listing.get("price")),
        "lengthOverall": _coerce_numeric(listing.get("length_overall") or listing.get("length")),
        "description": listing.get("description") or None,
        "sourceUrl": source_url or None,
        "mainImageUrl": llm_main,
        "imageUrls": all_images[:10],
        "condition": listing.get("condition", "Used"),
        "hullMaterial": listing.get("hull_material"),
        "hullConfiguration": listing.get("boat_class") or listing.get("boat_type", "Monohull"),
        "engineType": listing.get("engine_type") or listing.get("fuel_type"),
        "engineHorsepower": _coerce_numeric(listing.get("engine_horsepower") or listing.get("total_power")),
        "engineHours": _coerce_numeric(listing.get("engine_hours")),
        "draft": _coerce_numeric(listing.get("draft")),
        "beam": _coerce_numeric(listing.get("beam")),
        "rigType": listing.get("rig_type"),
        "keelType": listing.get("keel_type"),
        "source": listing.get("source_site") or listing.get("_extraction_metadata", {}).get("source_fixture", "").split("/")[0].title(),
        "brokerName": listing.get("broker_name") or listing.get("seller_name"),
        "brokerCompany": listing.get("broker_company"),
        "sellerType": listing.get("seller_type"),
        "city": city,
        "state": state,
        "country": country,
        "latitude": listing.get("latitude") or listing.get("lat") or fallback.get("lat"),
        "longitude": listing.get("longitude") or listing.get("lon") or fallback.get("lon"),
        "location_source": "fallback" if used_fallback else "extracted",
        "berths": _coerce_numeric(listing.get("berths")),
        "cabins": _coerce_numeric(listing.get("cabins")),
        "heads": _coerce_numeric(listing.get("heads")),
        "waterCapacity": _coerce_numeric(listing.get("water_capacity")),
        "fuelCapacity": _coerce_numeric(listing.get("fuel_capacity")),
        "holdingTankCapacity": _coerce_numeric(listing.get("holding_tank_capacity")),
        "engineMake": listing.get("engine_make"),
        "engineModel": listing.get("engine_model"),
        "fuelType": listing.get("fuel_type"),
        "equipment": _stringify_list(listing.get("equipment")),
        "electronics": _stringify_list(listing.get("electronics")),
        "safetyEquipment": _stringify_list(listing.get("safety_equipment")),
        "cruisingSpeed": _coerce_numeric(listing.get("cruising_speed")),
        "maxSpeed": _coerce_numeric(listing.get("max_speed")),
        "listingId": listing.get("listing_id"),
        "priceCurrency": listing.get("price_currency", "USD"),
        "_extractionQuality": listing.get("_extraction_metadata", {}).get("extraction_quality", 0),
        "_sourceFixture": listing.get("_extraction_metadata", {}).get("source_fixture", ""),
    }


def _normalize_spec_for_seed(spec: Dict[str, Any]) -> Dict[str, Any]:
    """Normalize a raw extracted spec into the PascalCase seed format
    expected by BoatSeeder.ExtractedBoatModel on the .NET side.

    Defensive backfills handle two cases the LLM occasionally produces:

    1. Combined ``name`` ("CATALINA 22") instead of separate make/model.
    2. Free-form ``aux_power_hp`` string ("Recommended 5 - 7") instead of
       a numeric ``engine_power``. The validator's alias lookup will have
       routed a raw integer to ``engine_power`` already; this fallback
       only fires when the LLM emitted the range string.
    """
    import re

    make = spec.get("make")
    model = spec.get("model")
    if not make and not model and spec.get("name"):
        head, _, tail = str(spec["name"]).strip().rpartition(" ")
        if head and tail:
            make = head.title()
            model = tail

    engine_power = spec.get("engine_power")
    if engine_power is None:
        aux_hp = spec.get("aux_power_hp")
        if isinstance(aux_hp, str):
            m = re.search(r"\d+", aux_hp)
            if m:
                engine_power = int(m.group(0))

    return {
        "make": make,
        "model": model,
        "lengthOverall": spec.get("length_overall"),
        "lengthWaterline": spec.get("length_waterline"),
        "beam": spec.get("beam"),
        "draft": spec.get("draft"),
        "draftMin": spec.get("draft_min"),
        "displacement": spec.get("displacement"),
        "ballast": spec.get("ballast"),
        "ballastType": spec.get("ballast_type"),
        "sailArea": spec.get("sail_area_total"),
        "sailAreaMain": spec.get("sail_area_main"),
        "sailAreaFore": spec.get("sail_area_fore"),
        "sailAreaReported": spec.get("sail_area_reported"),
        "iMeasurement": spec.get("i_measurement"),
        "jMeasurement": spec.get("j_measurement"),
        "pMeasurement": spec.get("p_measurement"),
        "eMeasurement": spec.get("e_measurement"),
        "hullType": spec.get("hull_type"),
        "hullMaterial": spec.get("hull_material"),
        "keelType": spec.get("keel_type"),
        "rigType": spec.get("rig_type"),
        "designer": spec.get("designer"),
        "builder": spec.get("builder") or spec.get("manufacturer"),
        "yearIntroduced": spec.get("year_introduced") or spec.get("first_built"),
        "lastBuilt": spec.get("last_built"),
        "numberBuilt": spec.get("number_built"),
        "sailAreaDisplacementRatio": spec.get("sail_area_displacement_ratio"),
        "displacementLengthRatio": spec.get("displacement_length_ratio"),
        "ballastDisplacementRatio": spec.get("ballast_displacement_ratio"),
        "comfortRatio": spec.get("comfort_ratio"),
        "capsizeScreeningFormula": spec.get("capsize_screening_formula"),
        "stiffnessNumber": spec.get("stiffness_number"),
        "hullSpeed": spec.get("hull_speed"),
        "poundsPerInchImmersion": spec.get("pounds_per_inch_immersion"),
        "enginePower": engine_power,
        "engineMake": spec.get("engine_make"),
        "engineModel": spec.get("engine_model"),
        "engineType": spec.get("engine_type"),
        "fuelCapacity": spec.get("fuel_capacity"),
        "waterCapacity": spec.get("water_capacity"),
        "berths": spec.get("berths"),
        "cabins": spec.get("cabins"),
        "heads": spec.get("heads"),
        "headroom": spec.get("headroom"),
        "notes": spec.get("notes"),
        "mainImageUrl": spec.get("main_image_url"),
        "sailPlanImageUrl": spec.get("sail_plan_image_url"),
        "imageUrls": spec.get("image_urls", []),
        "sourceUrl": spec.get("_extraction_metadata", {}).get("source_url"),
        "_extractionQuality": spec.get("_extraction_metadata", {}).get("extraction_quality", 0),
        "_sourceFixture": spec.get("_extraction_metadata", {}).get("source_fixture", ""),
    }


def _sanitize_listings_for_seed(listings: List[Dict[str, Any]]) -> List[Dict[str, Any]]:
    """Sanitize extracted listings to fix known problematic data shapes.

    This is a safety net for generate_seed_data_json() - it fixes data shapes
    that would cause crashes (e.g., dict locations) before seed generation.
    """
    for listing in listings:
        # Fix dict locations that would crash _parse_location()
        loc = listing.get("location")
        if isinstance(loc, dict):
            parts = []
            city = loc.get("city") or loc.get("City")
            state = loc.get("state") or loc.get("State") or loc.get("region")
            country = loc.get("country") or loc.get("Country")
            if city:
                parts.append(str(city))
            if state:
                parts.append(str(state))
            if country:
                parts.append(str(country))
            listing["location"] = ", ".join(parts) if parts else None
    return listings


# ─── Reporting / progress ──────────────────────────────────────────────────


def print_extraction_report(listings: List[Dict], specs: List[Dict]):
    """Print a human-readable extraction report."""
    print("\n" + "=" * 90)
    print("FIXTURE EXTRACTION REPORT")
    print("=" * 90)

    if listings:
        print(f"\n--- Marketplace Listings ({len(listings)}) ---")
        for listing in listings:
            meta = listing.get("_extraction_metadata", {})
            print(f"  [{meta.get('source_fixture', '?'):30s}]")
            print(f"    Title:   {listing.get('title', 'N/A')[:70]}")
            print(f"    Make:    {listing.get('make', 'N/A')}  Model: {listing.get('model', 'N/A')}  Year: {listing.get('year', 'N/A')}")
            print(f"    Price:   ${listing.get('price', 'N/A'):>12}  Length: {listing.get('length', 'N/A')} ft")
            print(f"    Quality: {meta.get('extraction_quality', 0):.2f}  Completeness: {meta.get('extraction_completeness', 0):.2f}")
            imgs = listing.get("image_urls", [])
            print(f"    Images:  {len(imgs)} URL(s)")
            print()

    if specs:
        print(f"\n--- SailboatData Specifications ({len(specs)}) ---")
        for spec in specs:
            meta = spec.get("_extraction_metadata", {})
            print(f"  [{meta.get('source_fixture', '?'):30s}]")
            print(f"    Make:    {spec.get('make', 'N/A')}  Model: {spec.get('model', 'N/A')}")
            print(f"    LOA:     {spec.get('length_overall', 'N/A')} ft  Beam: {spec.get('beam', 'N/A')} ft  Draft: {spec.get('draft', 'N/A')} ft")
            print(f"    Disp:    {spec.get('displacement', 'N/A')} lbs  Ballast: {spec.get('ballast', 'N/A')} lbs")
            print(f"    Designer: {spec.get('designer', 'N/A')}  Builder: {spec.get('builder', 'N/A')}")
            print(f"    Quality: {meta.get('extraction_quality', 0):.2f}")
            print()

    if not listings and not specs:
        print("\n  No data extracted. Ensure fixtures are captured and your LLM server is running.")

    print("=" * 90)


def _save_incremental_progress(
    listings: List[Dict[str, Any]],
    specs: List[Dict[str, Any]],
    output_dir: Path,
    completed_fixtures: Optional[List[str]] = None,
):
    """Save incremental extraction progress to disk after each successful extraction.

    This ensures that even if the pipeline crashes mid-run, all previously
    successful extractions are preserved on disk and not lost. The completed_fixtures
    list enables resume-from-progress on subsequent runs.
    """
    progress_path = output_dir / "extraction_progress.json"
    progress_data = {
        "saved_at": datetime.now(timezone.utc).isoformat(),
        "listings_count": len(listings),
        "specs_count": len(specs),
        "completed_fixtures": completed_fixtures or [],
        "listings": listings,
        "specs": specs,
    }
    output_dir.mkdir(parents=True, exist_ok=True)
    progress_path.write_text(json.dumps(progress_data, indent=2, default=str), encoding="utf-8")
    logger.debug(f"Incremental progress saved: {len(listings)} listings, {len(specs)} specs")


def _load_incremental_progress(output_dir: Path) -> Optional[Dict[str, Any]]:
    """Load incremental progress from a previous interrupted run.

    Returns the progress dict if found with completed fixtures, or None.
    """
    progress_path = output_dir / "extraction_progress.json"
    if not progress_path.exists():
        return None
    try:
        data = json.loads(progress_path.read_text(encoding="utf-8"))
        completed = data.get("completed_fixtures", [])
        if not completed:
            # Old-format progress file without completed_fixtures tracking — can't resume
            return None
        logger.info(
            f"Found progress from previous run: {data.get('listings_count', 0)} listings, "
            f"{data.get('specs_count', 0)} specs, {len(completed)} completed fixtures"
        )
        return data
    except Exception as e:
        logger.warning(f"Could not load progress file (starting fresh): {e}")
        return None


def _normalize_url_for_match(url: str) -> str:
    """Canonicalize a URL for equality matching against BoatListing.SourceUrl.

    The DB column is case-sensitive and keeps the trailing slash the scraper
    observed; fixture metadata URLs use the same capture. Still, normalize
    trailing slash + lowercase host so small drift (e.g. www vs WWW) doesn't
    cause a false miss. Path casing is preserved — some sites have
    case-sensitive listing IDs.
    """
    if not url:
        return ""
    try:
        from urllib.parse import urlsplit, urlunsplit
        parts = urlsplit(url.strip())
        host = parts.netloc.lower()
        path = parts.path.rstrip("/") or "/"
        return urlunsplit((parts.scheme.lower(), host, path, parts.query, ""))
    except Exception:
        return url.strip().rstrip("/").lower()


def _snake_to_camel_keys(obj: Any) -> Any:
    """Recursively convert dict keys from snake_case to camelCase.

    .NET's ``PropertyNamingPolicy = JsonNamingPolicy.CamelCase`` + case-
    insensitive binding accepts camelCase on the wire. Snake_case keys
    won't bind (``PropertyNameCaseInsensitive`` ignores case, not
    separators).
    """
    if isinstance(obj, dict):
        out = {}
        for k, v in obj.items():
            if isinstance(k, str) and "_" in k:
                parts = k.split("_")
                new_k = parts[0] + "".join(p.capitalize() for p in parts[1:])
            else:
                new_k = k
            out[new_k] = _snake_to_camel_keys(v)
        return out
    if isinstance(obj, list):
        return [_snake_to_camel_keys(x) for x in obj]
    return obj


__all__ = [
    "_parse_location",
    "_synthesize_title",
    "_stringify_list",
    "_coerce_numeric",
    "_FALLBACK_LOCATIONS",
    "_normalize_listing_for_seed",
    "_normalize_spec_for_seed",
    "_sanitize_listings_for_seed",
    "print_extraction_report",
    "_save_incremental_progress",
    "_load_incremental_progress",
    "_normalize_url_for_match",
    "_snake_to_camel_keys",
]
