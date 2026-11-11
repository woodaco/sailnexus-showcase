"""
Shared helpers for writing fixture files to disk.

Used by the capture tool (`tools/capture_fixture.py`) and the promotion
pipeline (`api/fixture_pipeline_api.py`) so that a promoted fixture is
structurally indistinguishable from a manually curated one.

This module is the SINGLE source of truth for:
 - Extracting page title and external resources from HTML
 - Validating captured HTML (error detection, size checks, ground truth)
 - Writing fixture files to disk (page.html, metadata.json, resources.json)
 - Building consistent metadata dicts
"""

import hashlib
import json
import logging
import re
from datetime import datetime, timezone
from pathlib import Path
from typing import Any, Dict, List, Optional

logger = logging.getLogger(__name__)


# ── HTML parsing helpers ──────────────────────────────────────────────────


def extract_page_title(html: str) -> str:
    """Extract <title> text from an HTML document."""
    match = re.search(r"<title[^>]*>(.*?)</title>", html, re.IGNORECASE | re.DOTALL)
    if match:
        return match.group(1).strip()
    return ""


def extract_page_resources(html: str) -> Dict[str, List[str]]:
    """Extract external CSS, JS, and image URLs referenced by the page.

    The FlareSolverr-rendered HTML already contains the executed DOM, so we
    don't need to download these resources -- this is purely for documentation
    and debugging (letting anyone inspecting a fixture see what the live page
    depended on at capture time).

    Returns a dict with keys: ``stylesheets``, ``scripts``, ``images``.
    """
    resources: Dict[str, List[str]] = {
        "stylesheets": [],
        "scripts": [],
        "images": [],
    }

    # Stylesheets: <link rel="stylesheet" href="...">
    for match in re.finditer(
        r'<link[^>]+rel=["\']stylesheet["\'][^>]+href=["\']([^"\']+)["\']',
        html, re.IGNORECASE,
    ):
        href = match.group(1).strip()
        if href and href.startswith(("http://", "https://")):
            resources["stylesheets"].append(href)

    # href before rel: <link href="..." rel="stylesheet">
    for match in re.finditer(
        r'<link[^>]+href=["\']([^"\']+)["\'][^>]+rel=["\']stylesheet["\']',
        html, re.IGNORECASE,
    ):
        href = match.group(1).strip()
        if href and href.startswith(("http://", "https://")) and href not in resources["stylesheets"]:
            resources["stylesheets"].append(href)

    # Scripts: <script src="...">
    for match in re.finditer(
        r'<script[^>]+src=["\']([^"\']+)["\']',
        html, re.IGNORECASE,
    ):
        src = match.group(1).strip()
        if src and src.startswith(("http://", "https://")):
            resources["scripts"].append(src)

    # External images: <img src="...">
    for match in re.finditer(
        r'<img[^>]+src=["\']([^"\']+)["\']',
        html, re.IGNORECASE,
    ):
        src = match.group(1).strip()
        if src and src.startswith(("http://", "https://")):
            resources["images"].append(src)

    return resources


# ── Validation ────────────────────────────────────────────────────────────


# Default minimum HTML size (bytes) used when a site has no entry in
# _MIN_HTML_SIZES — anything smaller is almost certainly an error page or a
# truncated fetch.
_DEFAULT_MIN_HTML_SIZE = 5_000

# Site-specific minimum HTML sizes (bytes).
_MIN_HTML_SIZES = {
    "boattrader": 100_000,
    "yachtworld": 200_000,
    "sailboatlistings": 10_000,
    "sailboatdata": 30_000,
}

# Minimum number of sailboatdata spec indicators that must be present for the
# page to look like a real spec page (out of LOA/Beam/Displacement/Ballast/Draft).
_SAILBOATDATA_MIN_SPEC_INDICATORS = 3
_SAILBOATDATA_TOTAL_SPEC_INDICATORS = 5

# How many characters of the page title to include in the success log line.
_PAGE_TITLE_LOG_PREVIEW_LEN = 60

# Error page indicators in HTML content.
_ERROR_INDICATORS = [
    "copyright 2024 the chromium authors",
    "copyright 2017 the chromium authors",
    "this site can't be reached",
    "err_connection_refused",
    "access denied",
    "403 forbidden",
    "page not found",
    "404 not found",
    "redirected you too many times",
]


def validate_captured_html(
    html: str,
    site: str,
    ground_truth: Optional[Dict[str, Any]] = None,
) -> Dict[str, Any]:
    """Validate captured HTML against expected size thresholds and ground truth.

    Returns dict with:
    valid: bool -- whether HTML passes basic sanity checks
    warnings: List[str] -- non-blocking issues found
    """
    warnings: List[str] = []

    # Size check
    min_size = _MIN_HTML_SIZES.get(site, _DEFAULT_MIN_HTML_SIZE)
    html_size = len(html.encode("utf-8"))
    if html_size < min_size:
        warnings.append(
            f"HTML size {html_size:,} bytes is below expected minimum "
            f"{min_size:,} bytes for {site}"
        )

    # Error page indicators
    html_lower = html.lower()
    for indicator in _ERROR_INDICATORS:
        if indicator in html_lower:
            warnings.append(f"Error page indicator found: '{indicator}'")

    # Ground truth field validation
    if ground_truth:
        for field in ("make", "model"):
            value = ground_truth.get(field)
            if value and str(value).lower() not in html_lower:
                warnings.append(
                    f"Ground truth {field}='{value}' not found in HTML"
                )

        price = ground_truth.get("price")
        if price:
            price_str = str(int(price))
            price_formatted = f"{int(price):,}"
            if price_str not in html and price_formatted not in html:
                warnings.append(
                    f"Ground truth price={price} not found in HTML"
                )

        for field in ("loa_ft", "beam_ft", "engine_hp"):
            value = ground_truth.get(field)
            if value is not None:
                value_str = str(value)
                value_int = str(int(float(value))) if isinstance(value, (int, float)) else None
                found = value_str in html
                if value_int and not found:
                    found = value_int in html
                if not found:
                    warnings.append(
                        f"Ground truth {field}={value} not found in HTML"
                    )

    # Sailboatdata-specific: verify spec table indicators
    if site == "sailboatdata":
        spec_indicators = ["LOA", "Beam", "Displacement", "Ballast", "Draft"]
        found = sum(1 for ind in spec_indicators if ind.lower() in html_lower)
        if found < _SAILBOATDATA_MIN_SPEC_INDICATORS:
            warnings.append(
                f"Only {found}/{_SAILBOATDATA_TOTAL_SPEC_INDICATORS} spec "
                f"indicators found in sailboatdata HTML "
                f"(expected LOA, Beam, Displacement, Ballast, Draft)"
            )

    valid = not any("Error page indicator" in w for w in warnings)
    return {"valid": valid, "warnings": warnings}


# ── File writing ──────────────────────────────────────────────────────────


def save_fixture_files(
    fixture_dir: Path,
    html: str,
    url: str,
    site: str,
    name: str,
    *,
    capture_method: str = "auto",
    capture_tool_version: str = "4.0",
    expansion_count: int = 0,
    validation: Optional[Dict[str, Any]] = None,
    notes: str = "",
    page_title_override: Optional[str] = None,
    captured_at_override: Optional[str] = None,
    http_status: int = 200,
    fetch_strategy_used: Optional[str] = None,
    fetch_attempts: Optional[List[str]] = None,
    fetch_response_time_ms: Optional[float] = None,
    metadata_extras: Optional[Dict[str, Any]] = None,
) -> Dict[str, Any]:
    """Write a complete fixture to disk: page.html + metadata.json + resources.json.

    Handles content hashing for staleness detection, preprocessing validation,
    and resource extraction. Returns the metadata dict.

    This is the ONE function that writes fixtures to disk. Used by both the
    capture tool (tools/capture_fixture.py) and the promotion pipeline
    (api/fixture_pipeline_api.py).

    Args:
    fixture_dir: Target directory (created if missing).
    html: The fully expanded HTML content.
    url: Source URL.
    site: Site name (boattrader, yachtworld, etc.).
    name: Fixture name (e.g. 1959-sparkman-stephens-custom-46).
    capture_method: How the page was fetched. For the capture tool this is
    "auto" (the requested strategy). For promotions this is
    "promoted_from_moderation".
    capture_tool_version: Version tag for the capture tool.
    expansion_count: Number of HTML elements expanded by expand_all_content.
    validation: Result from validate_captured_html().
    notes: Freeform notes about this fixture.
    page_title_override: Use this title instead of extracting from HTML.
    captured_at_override: Use this timestamp instead of now(). For idempotent
    re-promotion that preserves the original capture time.
    http_status: HTTP status code from the fetch (default 200).
    fetch_strategy_used: The actual strategy AntiBotFetcher used (e.g.
    "flaresolverr", "direct"). Distinct from capture_method which is
    the requested strategy.
    fetch_attempts: List of strategies attempted (e.g. ["direct", "flaresolverr"]).
    fetch_response_time_ms: Total fetch response time.
    metadata_extras: Additional metadata fields merged into the metadata dict.
    Used by the promotion pipeline for origin/promotion-specific fields.
    """
    fixture_dir.mkdir(parents=True, exist_ok=True)

    # Staleness detection
    html_path = fixture_dir / "page.html"
    html_bytes = html.encode("utf-8")
    new_hash = hashlib.sha256(html_bytes).hexdigest()[:16]
    old_hash = None
    if html_path.exists():
        old_hash = hashlib.sha256(html_path.read_bytes()).hexdigest()[:16]
        if old_hash == new_hash:
            logger.info(f"  Content unchanged since last capture (hash={new_hash})")
        else:
            logger.info(f"  Content CHANGED from previous capture (old={old_hash}, new={new_hash})")

    # Write HTML
    html_path.write_text(html, encoding="utf-8")
    html_size = len(html_bytes)

    # Preprocessing validation (non-fatal)
    preprocessing_meta: Dict[str, Any] = {}
    try:
        from extraction.template_preprocessor import preprocess_html_with_template
        cleaned_html, pp_images, reduction_pct, pp_template = preprocess_html_with_template(html, url)
        preprocessing_meta = {
            "preprocessing_reduction_pct": round(reduction_pct, 1),
            "preprocessing_cleaned_size": len(cleaned_html),
            "preprocessing_images_found": len(pp_images),
            "preprocessing_template_used": pp_template.__class__.__name__ if pp_template else None,
        }
        logger.info(
            f"  Preprocessing check: {reduction_pct:.0f}% reduction, "
            f"{len(pp_images)} images, template={preprocessing_meta['preprocessing_template_used']}"
        )
    except Exception as e:
        logger.warning(f"  Preprocessing validation failed (non-fatal): {e}")

    # Page title
    page_title = page_title_override or extract_page_title(html)

    # Resources
    resources = extract_page_resources(html)
    resource_count = sum(len(v) for v in resources.values())

    # Boat images from template container selectors (if available)
    try:
        from templates.site_templates import get_template_for_url
        tmpl = get_template_for_url(url)
        container_selectors = getattr(tmpl, 'image_container_selectors', []) if tmpl else []
        if container_selectors:
            from bs4 import BeautifulSoup
            from extraction.template_preprocessor import _extract_images_from_containers
            soup = BeautifulSoup(html, 'lxml')
            resources["boat_images"] = _extract_images_from_containers(
                soup, url, container_selectors
            )
    except Exception as e:
        logger.debug(f"  Boat image extraction skipped: {e}")

    if resource_count > 0:
        resources_path = fixture_dir / "resources.json"
        resources_data = {
            "extracted_at": datetime.now(timezone.utc).isoformat(),
            "resource_count": resource_count,
            **resources,
        }
        resources_path.write_text(json.dumps(resources_data, indent=2), encoding="utf-8")

    # Build metadata
    metadata = {
        "url": url,
        "site": site,
        "name": name,
        "captured_at": captured_at_override or datetime.now(timezone.utc).isoformat(),
        "html_size_bytes": html_size,
        "http_status": http_status,
        "page_title": page_title,
        "capture_method": capture_method,
        "capture_tool_version": capture_tool_version,
        "fetch_strategy_used": fetch_strategy_used,
        "fetch_attempts": fetch_attempts,
        "fetch_response_time_ms": round(fetch_response_time_ms, 1) if fetch_response_time_ms else None,
        "html_expansion_count": expansion_count,
        "validation": validation or {"valid": True, "warnings": []},
        "resource_count": resource_count,
        "notes": notes,
        "content_hash": new_hash,
        "previous_hash": old_hash,
        "content_changed": old_hash != new_hash if old_hash else None,
        **preprocessing_meta,
    }
    if metadata_extras:
        metadata.update(metadata_extras)
    metadata_path = fixture_dir / "metadata.json"
    metadata_path.write_text(json.dumps(metadata, indent=2), encoding="utf-8")

    logger.info(
        f"  SAVED: {site}/{name} ({html_size:,} bytes, "
        f"method={capture_method}, title: {page_title[:_PAGE_TITLE_LOG_PREVIEW_LEN]})"
    )
    return metadata
