"""Data-quality preflight for clustering.

Fixes audit defects D6 (no preflight => zero-price/zero-length boats cluster
on (0, 0) and pollute every segment) and D7 (hardcoded $1M price clip silently
collapses high-value boats together).

The preflight runs BEFORE embedding + clustering:
  1. Drops listings with missing or zero price/length (cluster-poisoning rows)
  2. Caps price at the 99.5th percentile of the input set (replaces the
     hardcoded $1M clip)
  3. Clamps year to [1900, current_year + 1]
  4. Dedupes by content_hash so the same boat isn't double-weighted

Returns the filtered list AND a metrics dict describing what was dropped or
clipped, so admins can see in the Market Map advanced drawer that, e.g.,
"40 of 1200 listings were dropped for missing price."
"""

from __future__ import annotations

import hashlib
import json
from dataclasses import dataclass, field, asdict
from datetime import datetime, timezone
from typing import Any, Dict, List, Tuple

from utils.data_utils import extract_numeric_from_dict


@dataclass
class PreflightMetrics:
    """Counts surfaced in the clustering result envelope.

    Every field is a count of rows the preflight touched, or a derived clip
    value the admin can audit.
    """
    input_count: int = 0
    output_count: int = 0
    dropped_missing_price: int = 0
    dropped_missing_length: int = 0
    dropped_dedup: int = 0
    price_cap_used: float = 0.0
    price_cap_applied_count: int = 0
    year_clamped_count: int = 0
    distinct_makes: int = 0
    distinct_locations: int = 0
    notes: List[str] = field(default_factory=list)

    def to_dict(self) -> Dict[str, Any]:
        return asdict(self)


def _content_hash(item: Dict[str, Any]) -> str:
    """Stable hash over the fields that define "the same listing" for dedup.

    URL alone is unreliable (the same boat re-listed gets a new URL). Make +
    model + year + length is the strongest cheap signal.
    """
    key = json.dumps(
        {
            "make": str(item.get("make") or "").strip().lower(),
            "model": str(item.get("model") or "").strip().lower(),
            "year": int(extract_numeric_from_dict(item, ["year", "model_year"]) or 0),
            "length": int(extract_numeric_from_dict(item, ["length", "loa"]) or 0),
            "url": str(item.get("url") or item.get("source_url") or "").strip().lower(),
        },
        sort_keys=True,
    )
    return hashlib.sha256(key.encode("utf-8")).hexdigest()


def _percentile(values: List[float], pct: float) -> float:
    """Plain-Python percentile (avoid numpy import at this layer)."""
    if not values:
        return 0.0
    sorted_vals = sorted(values)
    rank = (pct / 100.0) * (len(sorted_vals) - 1)
    lo = int(rank)
    hi = min(lo + 1, len(sorted_vals) - 1)
    frac = rank - lo
    return sorted_vals[lo] * (1 - frac) + sorted_vals[hi] * frac


def run_preflight(
    items: List[Dict[str, Any]],
    *,
    drop_zero_price: bool = True,
    drop_zero_length: bool = True,
    price_cap_percentile: float = 99.5,
    year_min: int = 1900,
    year_max: int | None = None,
) -> Tuple[List[Dict[str, Any]], PreflightMetrics]:
    """Apply quality gates before clustering.

    Args:
        items: Raw boat content items from the .NET payload.
        drop_zero_price: Drop rows where price is missing or <= 0.
        drop_zero_length: Drop rows where length is missing or <= 0.
        price_cap_percentile: Cap (not drop) rows whose price exceeds this
            percentile of the input set. Replaces the hardcoded $1M ceiling.
        year_min / year_max: Clamp window for year. Default upper bound is
            current_year + 1 so newly-listed model-year-ahead boats survive.

    Returns:
        (filtered_items, metrics) — items keep their original fields plus an
        optional "_preflight_clipped_price" marker when price was capped.
    """
    metrics = PreflightMetrics(input_count=len(items))
    current_year = datetime.now(timezone.utc).year
    effective_year_max = year_max if year_max is not None else current_year + 1

    # Stage 1: drop missing-price / missing-length rows.
    stage1: List[Dict[str, Any]] = []
    for item in items:
        price = extract_numeric_from_dict(item, ["price", "asking_price", "value"])
        length = extract_numeric_from_dict(item, ["length", "loa", "length_overall"])

        if drop_zero_price and (price is None or price <= 0):
            metrics.dropped_missing_price += 1
            continue
        if drop_zero_length and (length is None or length <= 0):
            metrics.dropped_missing_length += 1
            continue
        stage1.append(item)

    # Stage 2: dedup by content hash.
    stage2: List[Dict[str, Any]] = []
    seen_hashes: set[str] = set()
    for item in stage1:
        h = _content_hash(item)
        if h in seen_hashes:
            metrics.dropped_dedup += 1
            continue
        seen_hashes.add(h)
        # Stash the hash for downstream observability / cluster item ContentHash column.
        item["content_hash"] = h
        stage2.append(item)

    # Stage 3: compute the price cap from the surviving set, then clip.
    prices = [
        float(extract_numeric_from_dict(item, ["price", "asking_price"]) or 0)
        for item in stage2
    ]
    cap = _percentile(prices, price_cap_percentile) if prices else 0.0
    metrics.price_cap_used = cap

    for item in stage2:
        price = float(extract_numeric_from_dict(item, ["price", "asking_price"]) or 0)
        if cap > 0 and price > cap:
            item["price"] = cap
            item["asking_price"] = cap
            item["_preflight_clipped_price"] = True
            metrics.price_cap_applied_count += 1

    # Stage 4: clamp year.
    for item in stage2:
        year = extract_numeric_from_dict(item, ["year", "model_year"])
        if year is None:
            continue
        year_int = int(year)
        clamped = max(year_min, min(year_int, effective_year_max))
        if clamped != year_int:
            item["year"] = clamped
            metrics.year_clamped_count += 1

    metrics.output_count = len(stage2)
    metrics.distinct_makes = len({str(it.get("make") or "").strip().lower() for it in stage2})
    metrics.distinct_locations = len({str(it.get("location") or "").strip().lower() for it in stage2})

    if metrics.dropped_missing_price > 0:
        metrics.notes.append(
            f"dropped {metrics.dropped_missing_price} listings with missing/zero price")
    if metrics.dropped_missing_length > 0:
        metrics.notes.append(
            f"dropped {metrics.dropped_missing_length} listings with missing/zero length")
    if metrics.dropped_dedup > 0:
        metrics.notes.append(
            f"deduped {metrics.dropped_dedup} listings by (make, model, year, length, url) hash")
    if metrics.price_cap_applied_count > 0:
        metrics.notes.append(
            f"capped {metrics.price_cap_applied_count} listings above ${cap:,.0f} (p{price_cap_percentile})")
    if metrics.year_clamped_count > 0:
        metrics.notes.append(
            f"clamped year on {metrics.year_clamped_count} listings to [{year_min}, {effective_year_max}]")

    return stage2, metrics
