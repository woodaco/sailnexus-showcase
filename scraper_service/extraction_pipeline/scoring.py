"""Ground-truth scoring for extraction runs.

Wraps the field-check matrices + ``compare_values`` primitive from
``tests.integration.ground_truth_config`` into a structured score that
the Model Comparison Lab can render. Also provides a single adapter
that normalizes ground truth coming from either:

* ``scraper_service/tools/capture_manifest.json`` (fixture manifest)
* A ``PromotedFixture.GroundTruthJson`` row (.NET DB, promoted capture)
* An inline payload passed via the Model Lab API

All three sources end up as a flat ``{field_name: expected_value}``
dict before scoring.
"""

from __future__ import annotations

import json
import logging
from dataclasses import asdict, dataclass, field
from pathlib import Path
from typing import Any, Dict, List, Literal, Optional, Set, Tuple

logger = logging.getLogger(__name__)


# ── Scoring dataclasses ───────────────────────────────────────────


@dataclass
class FieldScore:
    """Per-field comparison between extracted and expected values."""

    field_name: str
    extracted_value: Any
    expected_value: Any
    matched: bool
    is_critical: bool
    tolerance_used: Optional[float]
    comparison_mode: str  # numeric | string_exact | string_case_insensitive | substring | not_extracted | skipped

    def to_dict(self) -> Dict[str, Any]:
        return asdict(self)


@dataclass
class ExtractionScore:
    """Aggregate score for a single extraction result vs ground truth."""

    field_scores: List[FieldScore] = field(default_factory=list)
    fields_checked: int = 0
    fields_passed: int = 0
    fields_failed: int = 0
    critical_failures: int = 0
    critical_total: int = 0
    critical_match_pct: float = 0.0
    total_match_pct: float = 0.0
    weighted_accuracy_pct: float = 0.0
    completeness_pct: float = 0.0
    json_validity: bool = True
    notes: List[str] = field(default_factory=list)

    def to_dict(self) -> Dict[str, Any]:
        return {
            "field_scores": [f.to_dict() for f in self.field_scores],
            "fields_checked": self.fields_checked,
            "fields_passed": self.fields_passed,
            "fields_failed": self.fields_failed,
            "critical_failures": self.critical_failures,
            "critical_total": self.critical_total,
            "critical_match_pct": round(self.critical_match_pct, 2),
            "total_match_pct": round(self.total_match_pct, 2),
            "weighted_accuracy_pct": round(self.weighted_accuracy_pct, 2),
            "completeness_pct": round(self.completeness_pct, 2),
            "json_validity": self.json_validity,
            "notes": list(self.notes),
        }


# ── Field-check resolution ────────────────────────────────────────


def _resolve_field_checks(
    template_key: str,
) -> Tuple[Dict[str, Tuple[str, float, Dict[str, Any]]], Set[str]]:
    """Return the field-check dict + critical-field set for a template.

    Delegates to the existing ``ground_truth_config`` primitives rather
    than redefining the mapping. Unknown templates fall through to the
    marketplace checks (the most common case).
    """
    from tests.integration.ground_truth_config import (
        MARKETPLACE_FIELD_CHECKS,
        MARKETPLACE_CRITICAL_FIELDS,
        SPEC_FIELD_CHECKS,
        SPEC_CRITICAL_FIELDS,
    )

    normalized = (template_key or "").lower()
    if "spec" in normalized or "sailboat" in normalized:
        return SPEC_FIELD_CHECKS, SPEC_CRITICAL_FIELDS
    return MARKETPLACE_FIELD_CHECKS, MARKETPLACE_CRITICAL_FIELDS


def _comparison_mode(options: Dict[str, Any], expected_value: Any) -> str:
    """Derive a human-readable comparison mode label for UI badges."""
    if isinstance(expected_value, (int, float)):
        return "numeric"
    if options.get("substring_match"):
        return "substring"
    if options.get("case_insensitive"):
        return "string_case_insensitive"
    return "string_exact"


# ── Public API ────────────────────────────────────────────────────


def score_extraction(
    extracted_data: Optional[Dict[str, Any]],
    ground_truth: Optional[Dict[str, Any]],
    template_key: str = "boat_listing",
) -> ExtractionScore:
    """Score *extracted_data* against *ground_truth* for *template_key*.

    If ``ground_truth`` is empty, returns an :class:`ExtractionScore`
    with only the completeness field populated (no matching is
    possible). If ``extracted_data`` is None, marks the score as a
    total failure with JSON invalidity noted.
    """
    from tests.integration.ground_truth_config import compare_values

    score = ExtractionScore()

    if extracted_data is None:
        score.json_validity = False
        score.notes.append("extracted_data is None — JSON parse or LLM call failed")
        return score

    field_checks, critical_fields = _resolve_field_checks(template_key)

    # Completeness is computed over all known field keys, not just those
    # present in ground truth — this captures "how thoroughly did this
    # model fill the schema" independent of ground-truth coverage.
    known_fields = {check[0] for check in field_checks.values()}
    filled = sum(
        1 for k in known_fields
        if extracted_data.get(k) not in (None, "", [], {})
    )
    score.completeness_pct = (filled / len(known_fields) * 100.0) if known_fields else 0.0

    if not ground_truth:
        score.notes.append("No ground truth supplied — completeness-only score")
        return score

    for gt_key, (ext_key, tolerance, options) in field_checks.items():
        expected = ground_truth.get(gt_key)
        if expected is None:
            continue  # ground truth doesn't specify this field
        extracted = extracted_data.get(ext_key)
        is_critical = gt_key in critical_fields

        if extracted is None:
            score.field_scores.append(FieldScore(
                field_name=gt_key,
                extracted_value=None,
                expected_value=expected,
                matched=False,
                is_critical=is_critical,
                tolerance_used=tolerance or None,
                comparison_mode="not_extracted",
            ))
            score.fields_checked += 1
            score.fields_failed += 1
            if is_critical:
                score.critical_failures += 1
                score.critical_total += 1
            continue

        matched = compare_values(
            extracted_value=extracted,
            expected_value=expected,
            tolerance=tolerance,
            case_insensitive=options.get("case_insensitive", False),
            substring_match=options.get("substring_match", False),
        )

        score.field_scores.append(FieldScore(
            field_name=gt_key,
            extracted_value=extracted,
            expected_value=expected,
            matched=matched,
            is_critical=is_critical,
            tolerance_used=tolerance or None,
            comparison_mode=_comparison_mode(options, expected),
        ))
        score.fields_checked += 1
        if matched:
            score.fields_passed += 1
        else:
            score.fields_failed += 1

        if is_critical:
            score.critical_total += 1
            if not matched:
                score.critical_failures += 1

    if score.fields_checked > 0:
        score.total_match_pct = score.fields_passed / score.fields_checked * 100.0

    if score.critical_total > 0:
        passed_critical = score.critical_total - score.critical_failures
        score.critical_match_pct = passed_critical / score.critical_total * 100.0
    else:
        # No critical fields in ground truth — fall back to total match
        score.critical_match_pct = score.total_match_pct

    score.weighted_accuracy_pct = (
        0.7 * score.critical_match_pct + 0.3 * score.total_match_pct
    )

    return score


# ── Ground truth loader adapter ──────────────────────────────────


def load_ground_truth_for_source(
    source_type: Literal["capture", "fixture", "url"],
    source_ref: str,
    inline_override: Optional[Dict[str, Any]] = None,
    manifest_path: Optional[Path] = None,
) -> Optional[Dict[str, Any]]:
    """Resolve ground truth from any of the three supported sources.

    Priority order:
    1. ``inline_override`` (always wins — Model Lab operator input).
    2. Fixture manifest (``source_type == "fixture"`` only).
    3. None (caller falls back to soft-compare or reference-model).

    Promoted-capture ground truth lives in the .NET DB — the Python
    side receives it in the ``inline_override`` payload from
    ``ModelLabController`` rather than querying directly.
    """
    if inline_override:
        return dict(inline_override)

    if source_type == "fixture":
        return _load_ground_truth_from_manifest(source_ref, manifest_path)

    return None


def _load_ground_truth_from_manifest(
    source_ref: str,
    manifest_path: Optional[Path] = None,
) -> Optional[Dict[str, Any]]:
    """Read ground truth from ``tools/capture_manifest.json``.

    ``source_ref`` is expected to be ``"<site>/<fixture_name>"``.
    """
    if manifest_path is None:
        manifest_path = (
            Path(__file__).resolve().parents[1]
            / "tools" / "capture_manifest.json"
        )

    if not manifest_path.exists():
        logger.warning("capture_manifest.json not found at %s", manifest_path)
        return None

    if "/" not in source_ref:
        logger.warning("fixture source_ref missing '/': %r", source_ref)
        return None

    site, fixture_name = source_ref.split("/", 1)

    try:
        with open(manifest_path, "r", encoding="utf-8") as f:
            manifest = json.load(f)
    except Exception as exc:
        logger.warning("Failed to parse capture_manifest.json: %s", exc)
        return None

    sites = manifest.get("sites") or {}
    site_entry = sites.get(site)
    if not site_entry:
        return None

    for listing in site_entry.get("listings") or []:
        if listing.get("name") == fixture_name:
            gt = listing.get("ground_truth")
            return dict(gt) if gt else None
    return None


__all__ = [
    "FieldScore",
    "ExtractionScore",
    "score_extraction",
    "load_ground_truth_for_source",
]
