"""Post-processing, validation, and convenience entry points."""

import html
import re
from typing import Any, Dict, List, Optional, Tuple

from .parser import parse_llm_json
from .helpers import _map_nested_field_name
from .mining import _mine_arrays_for_fields

import structlog

logger = structlog.get_logger(__name__)
def post_process_extracted_data(data: Dict[str, Any]) -> Dict[str, Any]:
    """
    Post-process extracted data to clean up common issues.
    Call this after successful JSON parsing.
    """
    if not isinstance(data, dict):
        return data

    # Unwrap nested JSON from LLM output. Some models wrap their response in
    # a single top-level key like {"boat": {...}} or {"listing": {...}}.
    # Detect this pattern and promote the inner dict to the top level.
    WRAPPER_KEYS = {
        'boat', 'boatdetails', 'boat_details', 'listing', 'data', 'result',
        'details', 'vessel', 'boat_listing', 'boatlisting', 'extracted_data',
        'extraction', 'output',
    }
    if len(data) <= 3:
        for key in list(data.keys()):
            value = data[key]
            if isinstance(value, dict) and key.lower() in WRAPPER_KEYS and len(value) >= 3:
                # Inner dict has many fields — this is a wrapper. Merge any
                # sibling keys (e.g. source_url alongside the wrapper) into
                # the unwrapped result.
                unwrapped = dict(value)
                for sibling_key, sibling_value in data.items():
                    if sibling_key != key and sibling_key not in unwrapped:
                        unwrapped[sibling_key] = sibling_value
                logger.info(
                    f"Unwrapped nested JSON from '{key}' wrapper key "
                    f"({len(value)} inner fields)"
                )
                data = unwrapped
                break

    # Normalize image field names so downstream code can rely on a single key.
    # LLMs sometimes return "images" / "main_image" instead of the canonical
    # "image_urls" / "main_image_url" expected by BoatListing.
    if 'images' in data and 'image_urls' not in data:
        data['image_urls'] = data.pop('images')
    if 'main_image' in data and 'main_image_url' not in data:
        data['main_image_url'] = data.pop('main_image')

    # Flatten nested dicts that LLMs commonly produce (e.g. boat_identity,
    # dimensions, classification, engine_and_systems, seller, image_urls).
    # Promotes child keys to top level so downstream code finds them directly.
    KNOWN_NESTED_KEYS = {
        'boat_identity', 'boat_info', 'basic_info', 'identification',
        'dimensions', 'measurements', 'size',
        'classification', 'hull_info', 'hull_details',
        'engine_and_systems', 'engine', 'propulsion', 'mechanical',
        'seller', 'seller_info', 'dealer', 'broker',
        'listing_metadata', 'metadata', 'listing_info',
        'accommodations', 'interior', 'layout',
        'speed_distance', 'performance',
        'tanks', 'capacities', 'systems',
        'rigging', 'sails', 'sail_info',
        'pricing', 'price_info',
        'additional_details', 'navigation_systems',
        'mechanical_equipment', 'galley_equipment',
        'deck_and_hull_equipment',
        'location', 'location_info',
        'image_urls', 'images_data', 'media',
    }
    PRESERVE_AS_DICT = {'_extraction_metadata', 'field_confidence'}

    # Check if any flattening is needed before building a new dict
    needs_flattening = any(
        isinstance(v, dict) and k not in PRESERVE_AS_DICT and k.lower() in KNOWN_NESTED_KEYS
        for k, v in data.items()
    )
    if needs_flattening:
        flattened = {}
        for key, value in data.items():
            if key in PRESERVE_AS_DICT:
                flattened[key] = value
                continue

            if not isinstance(value, dict) or key.lower() not in KNOWN_NESTED_KEYS:
                flattened[key] = value
                continue

            # Special: location dict → string + individual fields
            if key.lower() in ('location', 'location_info'):
                parts = []
                for loc_key in ('city', 'state', 'region', 'country'):
                    loc_val = value.get(loc_key) or value.get(loc_key.capitalize())
                    if loc_val and str(loc_val).strip():
                        parts.append(str(loc_val).strip())
                        flattened[loc_key] = str(loc_val).strip()
                if parts:
                    flattened['location'] = ', '.join(parts)
                continue

            # Special: image_urls dict → extract list + main_image_url
            if key.lower() in ('image_urls', 'images_data', 'media'):
                for nk, nv in value.items():
                    if nk.lower() in ('image_urls', 'images', 'urls', 'gallery') and isinstance(nv, list):
                        flattened['image_urls'] = nv
                    elif nk.lower() in ('main_image_url', 'main_image', 'primary_image'):
                        flattened['main_image_url'] = nv
                    elif nk not in flattened:
                        flattened[nk] = nv
                continue

            # General: promote nested fields to top level
            logger.info(f"Flattening nested dict '{key}': {list(value.keys())}")
            for nk, nv in value.items():
                mapped = _map_nested_field_name(key, nk)
                if mapped not in flattened:
                    flattened[mapped] = nv

        data = flattened

    # Fallback: parse make/model/year from 'name' or 'title' when identity fields
    # are missing. LLMs sometimes return e.g. name="Beneteau Oceanis 400" without
    # separate make/model. Pattern: optional 4-digit year, then make, then model.
    _name_val = data.get('name') or data.get('title')
    if _name_val and isinstance(_name_val, str):
        _has_make = data.get('make') and str(data['make']).strip().lower() not in ('', 'none', 'null', 'n/a', 'unknown')
        _has_model = data.get('model') and str(data['model']).strip().lower() not in ('', 'none', 'null', 'n/a', 'unknown')
        if not _has_make or not _has_model:
            _name_parts = _name_val.strip().split()
            _year_found = None
            _rest_parts = []
            for _p in _name_parts:
                if not _year_found and re.match(r'^(19|20)\d{2}$', _p):
                    _year_found = int(_p)
                else:
                    _rest_parts.append(_p)

            if _year_found and not data.get('year'):
                data['year'] = _year_found

            # Find first token that looks like a manufacturer name (alphabetic),
            # skipping numeric/measurement tokens like "26'", "32ft", "40.5"
            _make_idx = 0
            for _i, _part in enumerate(_rest_parts):
                _stripped = re.sub(r"['\"\-\.ftm°]", '', _part)
                if _stripped and not _stripped.replace('.', '').isdigit():
                    _make_idx = _i
                    break

            _identity_parts = _rest_parts[_make_idx:]
            if len(_identity_parts) >= 2 and not _has_make:
                data['make'] = _identity_parts[0]
                if not _has_model:
                    data['model'] = ' '.join(_identity_parts[1:])
                logger.info(f"Parsed make/model from name '{_name_val}': make={data['make']}, model={data.get('model')}")
            elif len(_identity_parts) == 1 and not _has_make:
                data['make'] = _identity_parts[0]
                logger.info(f"Parsed make from name '{_name_val}': make={data['make']}")

    # Mine LLM array structures for flat fields the schema expects
    data = _mine_arrays_for_fields(data)

    cleaned = {}

    for key, value in data.items():
        if value is None or value == 'null' or value == '':
            cleaned[key] = None
            continue

        if isinstance(value, str):
            # Clean up string values. Decode HTML entities at ingestion so
            # storage holds the canonical unicode (`S&S 46`, not `S&amp;S 46`).
            # Frontend renderers escape on output; storing pre-encoded text
            # would render as `&amp;amp;` after Svelte/HTML escaping.
            clean_value = html.unescape(value).strip()

            # Remove literal "null" strings
            if clean_value.lower() == 'null':
                cleaned[key] = None
                continue

            # Clean description field specifically
            if key == 'description':
                # Remove newlines, collapse spaces
                clean_value = re.sub(r'[\n\r\t]+', ' ', clean_value)
                clean_value = re.sub(r'  +', ' ', clean_value)
                # Truncate if too long
                if len(clean_value) > 500:
                    clean_value = clean_value[:497] + '...'

            cleaned[key] = clean_value

        elif isinstance(value, (int, float)):
            cleaned[key] = value

        elif isinstance(value, list):
            # Clean list values (like images). Decode HTML entities in
            # string members for the same reason as scalar strings above.
            cleaned_list = []
            for item in value:
                if isinstance(item, str):
                    stripped = html.unescape(item).strip()
                    if stripped:
                        cleaned_list.append(stripped)
                elif item is not None:
                    cleaned_list.append(item)
            cleaned[key] = cleaned_list

        else:
            cleaned[key] = value

    return cleaned


def validate_boat_listing_data(data: Dict[str, Any]) -> Tuple[bool, List[str], List[str]]:
    """
    Validate extracted boat listing data.

    Returns:
    Tuple of (is_valid, errors, warnings)
    - is_valid: True if data has minimum required fields
    - errors: List of critical validation errors
    - warnings: List of non-critical issues
    """
    errors = []
    warnings = []

    if not data:
        return False, ["No data to validate"], []

    # Check for minimum required fields (need at least one of these)
    core_fields = ['title', 'make', 'model', 'price']
    has_core_field = any(data.get(f) is not None for f in core_fields)

    if not has_core_field:
        errors.append("Missing all core fields (title, make, model, price)")

    # Validate year if present
    year = data.get('year')
    if year is not None:
        if isinstance(year, str):
            try:
                year = int(year)
            except ValueError:
                warnings.append(f"Year is not a valid integer: {year}")
                year = None

        if year is not None:
            current_year = 2026  # Update as needed
            if year < 1900 or year > current_year + 1:
                warnings.append(f"Year {year} seems out of valid range (1900-{current_year + 1})")

    # Validate price if present
    price = data.get('price')
    if price is not None:
        if isinstance(price, str):
            # Try to convert string price to number
            try:
                # Remove currency symbols and commas
                price_str = re.sub(r'[$€£,]', '', str(price))
                price = float(price_str)
            except ValueError:
                warnings.append(f"Price is not a valid number: {price}")

        if isinstance(price, (int, float)):
            if price < 0:
                errors.append(f"Price cannot be negative: {price}")
            elif price == 0:
                warnings.append("Price is zero - may be incorrect")
            elif price < 100:
                warnings.append(f"Price {price} seems unusually low for a boat")
            elif price > 100000000:
                warnings.append(f"Price {price} seems unusually high")

    # Validate length if present
    length = data.get('length_overall')
    if length is not None and isinstance(length, (int, float)):
        if length < 5 or length > 500:
            warnings.append(f"Length {length} feet seems out of typical range (5-500)")

    # Check for suspicious null patterns
    null_count = sum(1 for v in data.values() if v is None)
    total_count = len(data)
    if total_count > 0 and null_count / total_count > 0.8:
        warnings.append(f"High proportion of null values ({null_count}/{total_count})")

    # Validate URLs if present
    for url_field in ['main_image', 'source_url']:
        url = data.get(url_field)
        if url and isinstance(url, str):
            if not url.startswith(('http://', 'https://', '//')):
                warnings.append(f"{url_field} doesn't look like a valid URL: {url[:50]}")

    # Validate images array
    images = data.get('images', [])
    if images and isinstance(images, list):
        invalid_images = [img for img in images if not isinstance(img, str) or not img.strip()]
        if invalid_images:
            warnings.append(f"{len(invalid_images)} invalid image entries in images array")

    is_valid = len(errors) == 0 and has_core_field
    return is_valid, errors, warnings


def repair_and_validate_boat_listing(text: str) -> Tuple[Optional[Dict[str, Any]], bool, List[str]]:
    """
    Convenience function to parse, repair, validate, and clean boat listing JSON.

    Args:
    text: Raw JSON text from LLM

    Returns:
    Tuple of (data, is_valid, messages)
    - data: Cleaned extracted data or None if parsing failed
    - is_valid: True if data passes validation
    - messages: List of all errors, warnings, and repair notes
    """
    messages = []

    # Parse the JSON with repair
    result = parse_llm_json(text)

    if result.repair_notes:
        messages.extend([f"Repair: {note}" for note in result.repair_notes])

    if not result.success:
        messages.append(f"Parse failed: {result.original_error}")
        return None, False, messages

    # Post-process the data
    cleaned_data = post_process_extracted_data(result.data)
    messages.append(f"Parsed using method: {result.method_used}")

    # Validate the data
    is_valid, errors, warnings = validate_boat_listing_data(cleaned_data)

    messages.extend([f"Error: {e}" for e in errors])
    messages.extend([f"Warning: {w}" for w in warnings])

    return cleaned_data, is_valid, messages
