"""Tests for the clustering preflight module.

Audit defects covered:
  D6 — zero-price / zero-length poisoning rows are dropped at the source.
  D7 — hardcoded $1M price clip replaced with cohort 99.5th percentile cap.

Tests are pure-Python (no Qdrant, no embedding model, no FastAPI),
runnable under `PYTHON_TEST_MODE=true pytest tests/test_clustering_preflight.py -q`.
"""
import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from semantic.clustering.preflight import run_preflight, PreflightMetrics


def _boat(**overrides):
    base = {
        "id": "b1",
        "title": "Test boat",
        "make": "Beneteau",
        "model": "393",
        "year": 2005,
        "price": 95000,
        "length": 39,
    }
    base.update(overrides)
    return base


class TestPreflightDropsZeroPriceRows:
    def test_drops_when_price_zero(self):
        items = [_boat(price=0), _boat(id="b2", price=80000)]
        filtered, metrics = run_preflight(items)
        assert len(filtered) == 1
        assert filtered[0]["id"] == "b2"
        assert metrics.dropped_missing_price == 1

    def test_drops_when_price_missing(self):
        items = [_boat(price=None), _boat(id="b2")]
        filtered, metrics = run_preflight(items)
        assert metrics.dropped_missing_price == 1
        assert len(filtered) == 1

    def test_keeps_all_when_drop_zero_price_disabled(self):
        # Distinct hashes so dedup doesn't conflate the two rows.
        items = [_boat(id="b1", make="A", price=0), _boat(id="b2", make="B", price=80000)]
        filtered, _ = run_preflight(items, drop_zero_price=False)
        # Length check still runs; both have length so neither is dropped.
        assert len(filtered) == 2


class TestPreflightDropsZeroLengthRows:
    def test_drops_when_length_zero(self):
        items = [_boat(length=0), _boat(id="b2")]
        filtered, metrics = run_preflight(items)
        assert metrics.dropped_missing_length == 1
        assert len(filtered) == 1


class TestPreflightPriceCap:
    def test_caps_outliers_at_percentile_not_drops(self):
        # 99 distinct normal boats + 1 absurd outlier. Vary make+model to keep
        # content hashes distinct so dedup doesn't conflate rows.
        items = [
            _boat(id=f"b{i}", make=f"Make{i}", model=f"M{i}", price=80000 + i * 1000)
            for i in range(99)
        ]
        items.append(_boat(id="outlier", make="MakeOutlier", model="MOutlier", price=50_000_000))
        filtered, metrics = run_preflight(items)
        assert len(filtered) == 100  # nothing dropped
        outlier_row = next(r for r in filtered if r["id"] == "outlier")
        assert outlier_row["price"] < 50_000_000
        assert outlier_row.get("_preflight_clipped_price") is True
        assert metrics.price_cap_applied_count == 1
        assert metrics.price_cap_used > 0

    def test_cap_is_data_driven_not_hardcoded_million(self):
        # Confirms the cap is computed from the cohort (the 99.5th percentile
        # value), not the legacy hardcoded $1M ceiling. With a cohort topping
        # out under $1M, the cap is correspondingly under $1M — what mattered
        # most in audit D7 was that high-value boats stop collapsing into the
        # same normalized bucket.
        items = [
            _boat(id=f"b{i}", make=f"Make{i}", model=f"M{i}", price=50000 + i * 100)
            for i in range(50)
        ]
        _, metrics = run_preflight(items)
        # Cap is in cohort range, far below the legacy $1M hardcode.
        assert 50_000 <= metrics.price_cap_used <= 100_000


class TestPreflightDedup:
    def test_dedupes_identical_make_model_year_length(self):
        items = [_boat(id="b1"), _boat(id="b2"), _boat(id="b3")]
        filtered, metrics = run_preflight(items)
        assert len(filtered) == 1
        assert metrics.dropped_dedup == 2

    def test_distinct_listings_survive(self):
        items = [
            _boat(id="b1", make="Beneteau", model="393"),
            _boat(id="b2", make="Catalina", model="380"),
        ]
        filtered, metrics = run_preflight(items)
        assert len(filtered) == 2
        assert metrics.dropped_dedup == 0


class TestPreflightYearClamp:
    def test_clamps_absurd_future_year(self):
        items = [_boat(year=9999)]
        filtered, metrics = run_preflight(items)
        assert filtered[0]["year"] <= 2050  # any reasonable ceiling
        assert metrics.year_clamped_count == 1

    def test_clamps_absurd_past_year(self):
        items = [_boat(year=1500)]
        filtered, metrics = run_preflight(items)
        assert filtered[0]["year"] >= 1900
        assert metrics.year_clamped_count == 1


class TestPreflightMetricsDict:
    def test_metrics_dict_includes_notes(self):
        items = [_boat(price=0), _boat(id="b2")]
        _, metrics = run_preflight(items)
        d = metrics.to_dict()
        assert d["input_count"] == 2
        assert d["output_count"] == 1
        assert "dropped" in " ".join(d["notes"]).lower()
