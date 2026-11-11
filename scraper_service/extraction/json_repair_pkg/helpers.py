"""Scalar parsing helpers + nested-field name mapping."""

import re
from typing import Any, Optional


def _parse_tank_capacity(value: Any) -> Optional[float]:
    """
    Parse tank capacity strings into gallons.
    Handles: "1 x 130 gallons", "2 x 50 gal", "130 gallons", "150 liters", "30 gal"
    Sums multiple tanks, converts liters→gallons.
    """
    if value is None:
        return None
    if isinstance(value, (int, float)):
        return float(value) if value > 0 else None

    s = str(value).strip().lower()
    if not s:
        return None

    # Check for liters/litres
    is_liters = bool(re.search(r'lit(?:er|re)s?', s))

    # Pattern: "N x M gallons" or "N x M gal" or "N x M liters"
    multi_match = re.search(r'(\d+)\s*[xX×]\s*([\d.]+)', s)
    if multi_match:
        count = int(multi_match.group(1))
        per_tank = float(multi_match.group(2))
        total = count * per_tank
        return total * 0.264172 if is_liters else total

    # Pattern: just a number with optional unit
    num_match = re.search(r'([\d.]+)', s)
    if num_match:
        total = float(num_match.group(1))
        if total <= 0:
            return None
        return total * 0.264172 if is_liters else total

    return None


def _parse_hp(value: Any) -> Optional[int]:
    """
    Parse horsepower values.
    Handles: "50hp", "50 HP", 50, "50"
    """
    if value is None:
        return None
    if isinstance(value, (int, float)):
        v = int(value)
        return v if 0 < v <= 10000 else None

    s = str(value).strip()
    match = re.search(r'([\d.]+)', s)
    if match:
        v = int(float(match.group(1)))
        return v if 0 < v <= 10000 else None
    return None


def _parse_dimension_ft(value: Any) -> Optional[float]:
    """
    Parse dimension strings to feet.
    Handles: "13ft", "40'", "12.2m" (converts m→ft), "13 ft", 13.0
    """
    if value is None:
        return None
    if isinstance(value, (int, float)):
        v = float(value)
        return v if 0 < v <= 500 else None

    s = str(value).strip().lower()
    if not s:
        return None

    is_meters = bool(re.search(r'm(?:eter|etre)?s?\b', s))
    match = re.search(r'([\d.]+)', s)
    if match:
        v = float(match.group(1))
        if is_meters:
            v = v * 3.28084
        return v if 0 < v <= 500 else None
    return None


def _parse_speed_knots(value: Any) -> Optional[float]:
    """
    Parse speed strings to knots.
    Handles: "5 knots", "7 kts", 5.0
    """
    if value is None:
        return None
    if isinstance(value, (int, float)):
        v = float(value)
        return v if 0 < v <= 100 else None

    s = str(value).strip()
    match = re.search(r'([\d.]+)', s)
    if match:
        v = float(match.group(1))
        return v if 0 < v <= 100 else None
    return None


def _is_empty(value: Any) -> bool:
    """Check if a value is effectively empty/missing."""
    if value is None:
        return True
    if isinstance(value, str) and value.strip().lower() in ('', 'none', 'null', 'n/a', 'unknown'):
        return True
    return False


def _map_nested_field_name(parent_key: str, child_key: str) -> str:
    """Map nested field names to canonical top-level equivalents."""
    parent = parent_key.lower()
    child = child_key.lower()

    ALIASES = {
        'length': 'length_overall',
        'loa': 'length_overall',
        'lwl': 'length_waterline',
    }

    # seller.seller_name → broker_name, seller.name → broker_name
    if parent in ('seller', 'seller_info', 'broker', 'dealer'):
        if child in ('seller_name', 'name'):
            return 'broker_name'
        if child in ('seller_type', 'type'):
            return 'seller_type'
        if child == 'company':
            return 'broker_company'

    # engine_and_systems.hours → engine_hours, etc.
    # CRITICAL: engine.make/model must NOT overwrite boat identity fields
    if parent in ('engine', 'engine_and_systems', 'propulsion', 'mechanical'):
        if child == 'hours':
            return 'engine_hours'
        if child in ('power', 'hp', 'horsepower'):
            return 'total_power'
        if child == 'info':
            return 'engine_info'
        if child == 'make':
            return 'engine_make'
        if child == 'model':
            return 'engine_model'
        if child in ('type', 'engine_type'):
            return 'engine_type'
        if child in ('fuel', 'fuel_type'):
            return 'fuel_type'
        if child == 'year':
            return 'engine_year'

    return ALIASES.get(child, child_key)
