"""Pre-extraction hook for sailboatdata.com.

Replaces (in part) the deleted
``scraper_service/services/sailboatdata_llm_extractor.py`` (789 lines).
That module hard-coded a Pydantic model and an LLM-prompt-driven path
for sailboatdata.com pages; this hook keeps only the cheap deterministic
spec-table parse and lets the regular DB-driven LLM pipeline handle
everything else.

The hook is referenced by the ``SiteProfile`` row for ``sailboatdata.com``
via ``PreExtractionHook =
'services.site_hooks.sailboatdata.extract_spec_table'``. The function is
resolved at extraction time and any fields it returns are merged into
the final result so the LLM call doesn't have to repeat work that the
structured table already gave us for free.

Phase 2 scope: just enough wiring to prove the hook plumbing works. The
fields it parses are the obvious ones from the spec table (LOA, beam,
displacement, year, designer). Phase 2e/3 can grow this to ~100 fields
once the seed data and tests are in place.
"""

from __future__ import annotations

import re
from typing import Any, Optional

import structlog

logger = structlog.get_logger(__name__)
try:
    from bs4 import BeautifulSoup
except ImportError:  # pragma: no cover - bs4 is in requirements.txt
    BeautifulSoup = None  # type: ignore[assignment,misc]


# Map of sailboatdata.com header text -> canonical field name. The
# headers come from the ``<th>`` cells in the spec table; we lowercase
# and strip both sides before matching.
_HEADER_TO_FIELD: dict[str, str] = {
    "loa": "length_overall",
    "loa (m)": "length_overall",
    "lwl": "length_waterline",
    "beam": "beam",
    "draft": "draft",
    "draft (max)": "draft",
    "displacement": "displacement",
    "ballast": "ballast",
    "first built": "year",
    "year first built": "year",
    "designer": "designer",
    "builder": "make",
    "hull type": "hull_configuration",
    "rig type": "rig_type",
    "construction": "hull_material",
    "sail area": "sail_area",
    "sail area (100% fore+main triangles)": "sail_area",
}

# Numeric fields get a length-unit strip ("32.50 ft" -> 32.5).
_NUMERIC_FIELDS: set[str] = {
    "length_overall",
    "length_waterline",
    "beam",
    "draft",
    "displacement",
    "ballast",
    "sail_area",
    "year",
}


def extract_spec_table(html: str, url: str) -> dict[str, Any]:
    """Parse the sailboatdata.com spec table out of an HTML page.

    Args:
    html: Raw HTML for the page.
    url: Source URL — accepted for symmetry with the hook signature
    but unused by this implementation.

    Returns:
    A dict mapping canonical field names to their parsed values.
    Returns an empty dict on any parse error so the LLM result is
    always the fallback. Never raises.
    """
    if not html:
        return {}
    if BeautifulSoup is None:
        logger.warning(
            "sailboatdata.extract_spec_table: BeautifulSoup not installed, skipping hook"
        )
        return {}

    try:
        soup = BeautifulSoup(html, "html.parser")
    except Exception as exc:  # pragma: no cover - defensive
        logger.warning(
            "sailboatdata.extract_spec_table: failed to parse HTML",
            error=str(exc),
        )
        return {}

    extracted: dict[str, Any] = {}

    # The page generally renders one or more spec tables with <th>/<td>
    # rows. Walk every table row in document order so the first
    # occurrence of a header wins.
    for row in soup.find_all("tr"):
        header_cell = row.find("th")
        value_cell = row.find("td")
        if header_cell is None or value_cell is None:
            continue

        header_text = _normalize_header(header_cell.get_text(" ", strip=True))
        if not header_text:
            continue
        field_name = _HEADER_TO_FIELD.get(header_text)
        if field_name is None:
            continue
        if field_name in extracted:
            continue  # First occurrence wins.

        raw_value = value_cell.get_text(" ", strip=True)
        if not raw_value:
            continue

        if field_name in _NUMERIC_FIELDS:
            parsed_numeric = _parse_numeric(raw_value)
            if parsed_numeric is not None:
                extracted[field_name] = parsed_numeric
        else:
            extracted[field_name] = raw_value

    return extracted


# ── helpers ─────────────────────────────────────────────────────────


def _normalize_header(header: str) -> str:
    """Lowercase + strip + collapse internal whitespace."""
    if not header:
        return ""
    cleaned = re.sub(r"\s+", " ", header.strip().lower())
    # Drop a trailing colon if the seed page renders ``LOA:``.
    if cleaned.endswith(":"):
        cleaned = cleaned[:-1].strip()
    return cleaned


def _parse_numeric(value: str) -> Optional[float]:
    """Strip units / commas and return a float, or None on failure."""
    if not value:
        return None
    # Grab the first numeric token (handles ``32.50 ft``, ``9,800 lbs``,
    # ``1985`` etc.).
    match = re.search(r"-?\d[\d,]*(?:\.\d+)?", value)
    if not match:
        return None
    cleaned = match.group(0).replace(",", "")
    try:
        return float(cleaned)
    except ValueError:
        return None
