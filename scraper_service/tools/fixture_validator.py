"""Fixture validation helpers — ground truth comparison + JSON-LD extraction.

Extracted from ``extract_fixtures.py`` so the main extraction tool can stay
focused on orchestration. These helpers are pure data utilities with no
dependency on the extraction pipeline itself.
"""

from __future__ import annotations

import json
from pathlib import Path
from typing import Any, Dict, Optional, Tuple

# Capture manifest for ground truth data
SCRAPER_ROOT = Path(__file__).parent.parent
CAPTURE_MANIFEST_PATH = SCRAPER_ROOT / "tools" / "capture_manifest.json"

# Ground truth comparison config — shared with test_fixture_extraction.py
from tests.integration.ground_truth_config import (  # noqa: E402  (import after path)
    MARKETPLACE_FIELD_CHECKS,
    MARKETPLACE_CRITICAL_FIELDS,
    SPEC_FIELD_CHECKS,
    SPEC_CRITICAL_FIELDS,
    compare_values,
)


def _load_ground_truth() -> Dict[str, Dict[str, Any]]:
    """Load ground truth data from capture_manifest.json.

    Returns dict keyed by "{site}/{fixture_name}" -> ground_truth dict.
    """
    if not CAPTURE_MANIFEST_PATH.exists():
        return {}
    manifest = json.loads(CAPTURE_MANIFEST_PATH.read_text(encoding="utf-8"))
    ground_truth = {}
    for site_name, site_info in manifest.get("sites", {}).items():
        for listing in site_info.get("listings", []):
            gt = listing.get("ground_truth")
            if gt:
                key = f"{site_name}/{listing['name']}"
                ground_truth[key] = {
                    "url": listing["url"],
                    "type": listing.get("type", "listing"),
                    **gt,
                }
    return ground_truth


def _compare_to_ground_truth(
    extracted_data: Dict[str, Any],
    ground_truth: Dict[str, Any],
    field_checks: Dict[str, Tuple[str, float, Dict]],
    critical_fields: set,
) -> Dict[str, Any]:
    """Compare extracted data against ground truth using shared field checks.

    Returns a structured comparison dict with per-field pass/fail info.
    """
    details = []
    fields_checked = 0
    fields_passed = 0
    critical_failures = 0

    for gt_field, (ext_field, tolerance, options) in field_checks.items():
        gt_value = ground_truth.get(gt_field)
        if gt_value is None:
            continue

        ext_value = extracted_data.get(ext_field)
        fields_checked += 1
        matched = compare_values(ext_value, gt_value, tolerance=tolerance, **options)

        if matched:
            fields_passed += 1
        elif gt_field in critical_fields:
            critical_failures += 1

        detail = {
            "field": gt_field,
            "expected": gt_value,
            "extracted": ext_value,
            "matched": matched,
        }
        if tolerance > 0:
            detail["tolerance"] = tolerance
        if gt_field in critical_fields:
            detail["critical"] = True
        details.append(detail)

    return {
        "fields_checked": fields_checked,
        "fields_passed": fields_passed,
        "fields_failed": fields_checked - fields_passed,
        "pass_rate": round(fields_passed / max(fields_checked, 1), 3),
        "critical_failures": critical_failures,
        "details": details,
    }


def _extract_json_ld_price(html: str, url: str) -> Optional[float]:
    """Extract the ground-truth price from JSON-LD structured data in the raw HTML.

    BoatTrader (and some other marketplaces) embed Product schema JSON-LD with
    accurate price data. This is more reliable than LLM extraction because the
    price is in structured data that doesn't get lost during HTML preprocessing.

    Returns the price as a float, or None if no JSON-LD price is found.
    """
    from extraction.template_preprocessor import extract_json_ld_data

    json_ld_objects = extract_json_ld_data(html)
    if not json_ld_objects:
        return None

    for obj in json_ld_objects:
        schema_type = obj.get("@type", "")
        if schema_type in ("Product", "Vehicle"):
            offers = obj.get("offers", {})
            if isinstance(offers, dict):
                price = offers.get("price")
                if price is not None:
                    try:
                        return float(price)
                    except (ValueError, TypeError):
                        pass
    return None


def _extract_json_ld_description(html: str, url: str) -> Optional[str]:
    """Extract the full listing description from JSON-LD Product schema.

    Marketplace sites like BoatTrader/YachtWorld render their detail pages as
    React SPAs. The full description lives in (1) a JSON-LD <script> block in
    the <head> and (2) the hydration payload under <body><noscript><script>.
    The visible DOM only contains a ~300-char preview behind a "Show More"
    button — expanding it reveals the rest via JS, which fixtures captured as
    static HTML don't always see.

    The JSON-LD Product schema always contains the COMPLETE description text
    in structured form. Extract it here as ground truth so we can override the
    (potentially truncated) LLM output, analogous to _extract_json_ld_price.

    Returns the description string, or None if no JSON-LD description found.
    """
    from extraction.template_preprocessor import extract_json_ld_data

    json_ld_objects = extract_json_ld_data(html)
    if not json_ld_objects:
        return None

    def _normalize(text: str) -> str:
        # Collapse newlines and excess whitespace so the final JSON string stays
        # on one line, matching the LLM prompt's formatting contract.
        import re as _re
        return _re.sub(r"\s+", " ", text).strip()

    for obj in json_ld_objects:
        schema_type = obj.get("@type", "")
        if schema_type in ("Product", "Vehicle"):
            desc = obj.get("description")
            if isinstance(desc, str) and desc.strip():
                return _normalize(desc)
    return None


__all__ = [
    "CAPTURE_MANIFEST_PATH",
    "MARKETPLACE_FIELD_CHECKS",
    "MARKETPLACE_CRITICAL_FIELDS",
    "SPEC_FIELD_CHECKS",
    "SPEC_CRITICAL_FIELDS",
    "compare_values",
    "_load_ground_truth",
    "_compare_to_ground_truth",
    "_extract_json_ld_price",
    "_extract_json_ld_description",
]
