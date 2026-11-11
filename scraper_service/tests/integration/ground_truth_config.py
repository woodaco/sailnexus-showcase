"""Shared ground truth comparison configuration and comparison functions.

Used by both test_fixture_extraction.py (test assertions) and
extract_fixtures.py (extraction-time validation) to ensure consistent
tolerance thresholds and comparison logic.

Field check format:
    "ground_truth_key": ("extracted_key", numeric_tolerance, {options})

Options:
    case_insensitive: bool - compare strings case-insensitively
    substring_match: bool - allow partial string matches
"""

from typing import Any, Tuple

# ── Field Check Definitions ───────────────────────────────────────────────

# Marketplace listing field checks
# ground_truth_key -> (extracted_key, tolerance, options)
MARKETPLACE_FIELD_CHECKS = {
    "year": ("year", 0, {}),
    "make": ("make", 0, {"case_insensitive": True, "substring_match": True}),
    "model": ("model", 0, {"case_insensitive": True, "substring_match": True}),
    "price": ("price", 0.05, {}),  # 5% tolerance on price
    "length_ft": ("length", 0.1, {}),  # 10% tolerance on length
    "beam_ft": ("beam", 0.1, {}),
    "draft_ft": ("draft", 0.1, {}),
    "hull_material": ("hull_material", 0, {"case_insensitive": True, "substring_match": True}),
    "location": ("location", 0, {"case_insensitive": True, "substring_match": True}),
    "seller_name": ("seller_name", 0, {"case_insensitive": True, "substring_match": True}),
    "engine_hp": ("total_power", 0.15, {}),  # 15% tolerance on HP
    "fuel_type": ("fuel_type", 0, {"case_insensitive": True}),
}

# Critical marketplace fields that MUST match for a listing to pass
MARKETPLACE_CRITICAL_FIELDS = {"year", "make", "price"}

# SailboatData spec field checks
# ground_truth_key -> (extracted_key, tolerance, options)
SPEC_FIELD_CHECKS = {
    "boat_name": ("boat_name", 0, {"case_insensitive": True, "substring_match": True}),
    "hull_type": ("hull_type", 0, {"case_insensitive": True, "substring_match": True}),
    "rigging_type": ("rig_type", 0, {"case_insensitive": True, "substring_match": True}),
    "loa_ft": ("length_overall", 0.05, {}),
    "beam_ft": ("beam", 0.05, {}),
    "displacement_lbs": ("displacement", 0.05, {}),
    "ballast_lbs": ("ballast", 0.1, {}),
    "max_draft_ft": ("draft", 0.05, {}),
    "sail_area_sqft": ("sail_area_total", 0.1, {}),
    "construction": ("construction", 0, {"case_insensitive": True, "substring_match": True}),
    "designer": ("designer", 0, {"case_insensitive": True, "substring_match": True}),
    "builder": ("builder", 0, {"case_insensitive": True, "substring_match": True}),
    "first_built": ("first_built", 0, {}),
    "engine_make": ("engine_make", 0, {"case_insensitive": True, "substring_match": True}),
    "engine_hp": ("engine_power", 0.1, {}),
}

# Critical spec fields that MUST match
SPEC_CRITICAL_FIELDS = {"loa_ft", "beam_ft", "displacement_lbs"}


# ── Comparison Functions ──────────────────────────────────────────────────


def compare_values(
    extracted_value: Any,
    expected_value: Any,
    tolerance: float = 0.0,
    case_insensitive: bool = False,
    substring_match: bool = False,
) -> bool:
    """Core value comparison — shared by extract_fixtures.py and test assertions.

    Supports:
    - Numeric comparison with percentage tolerance
    - String comparison (exact or case-insensitive)
    - Substring matching
    - None handling (expected None = skip, extracted None = not found)

    Returns True if values match within the specified tolerances.
    """
    if expected_value is None:
        return True
    if extracted_value is None:
        return False

    # Numeric comparison
    if isinstance(expected_value, (int, float)):
        try:
            ext_num = float(extracted_value)
        except (ValueError, TypeError):
            return False
        if tolerance > 0:
            if expected_value == 0:
                return ext_num == 0
            return abs(ext_num - expected_value) / abs(expected_value) <= tolerance
        else:
            if isinstance(expected_value, int):
                return int(ext_num) == expected_value
            return abs(ext_num - expected_value) < 0.01

    # String comparison
    ext_str = str(extracted_value).strip()
    exp_str = str(expected_value).strip()
    if case_insensitive:
        ext_str = ext_str.lower()
        exp_str = exp_str.lower()
    if substring_match:
        return exp_str in ext_str or ext_str in exp_str
    return ext_str == exp_str


def assert_field_match(
    fixture_id: str,
    field_name: str,
    extracted_value: Any,
    expected_value: Any,
    tolerance: float = 0.0,
    case_insensitive: bool = False,
    substring_match: bool = False,
) -> Tuple[bool, str]:
    """Compare an extracted value against ground truth with context-aware messaging.

    Wraps compare_values() with fixture_id/field_name context for test reporting.

    Returns (matched: bool, message: str).
    """
    if expected_value is None:
        return True, f"{field_name}: ground truth is None, skipping"

    if extracted_value is None:
        return False, f"{field_name}: NOT EXTRACTED (expected: {expected_value})"

    matched = compare_values(
        extracted_value, expected_value,
        tolerance=tolerance,
        case_insensitive=case_insensitive,
        substring_match=substring_match,
    )

    # Build descriptive message
    if isinstance(expected_value, (int, float)) and isinstance(extracted_value, (int, float)):
        if matched:
            return True, f"{field_name}: {extracted_value} == {expected_value}"
        else:
            return False, f"{field_name}: {extracted_value} != {expected_value}"

    if matched:
        return True, f"{field_name}: '{extracted_value}' matches '{expected_value}'"
    else:
        return False, f"{field_name}: '{extracted_value}' != '{expected_value}'"
