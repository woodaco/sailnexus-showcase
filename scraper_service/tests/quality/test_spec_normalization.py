"""Tests for `quality/spec_normalization.py` unit-edge-case hardening.

Covers T-0274:
  1. Length forms ("12'6\"", "12 ft 6 in", "12.5 ft") all yield 12.5.
  2. Weight forms ("5,400 lbs", "5400lbs", "5400 pounds", "5.4k lbs") yield 5400.
  3. Empty / whitespace / "Unknown" / "N/A" -> None (not 0).
  4. Negative values -> None (not stored as -100).
  5. Out-of-range sanity checks (length > 200ft -> None + log warning).
"""
import logging

import pytest

from quality.spec_normalization import (
    LENGTH_MAX_FEET,
    WEIGHT_MAX_LBS,
    normalize_length_feet,
    normalize_optional_numeric,
    normalize_weight_lbs,
)


# ---------------------------------------------------------------------------
# 1. Length parser equivalence
# ---------------------------------------------------------------------------

@pytest.mark.parametrize(
    "raw",
    [
        "12'6\"",
        "12'6''",
        "12 ft 6 in",
        "12 feet 6 inches",
        "12ft 6in",
        "12.5 ft",
        "12.5 feet",
        "12.5",
        12.5,
    ],
)
def test_length_forms_collapse_to_same_feet(raw):
    result = normalize_length_feet(raw)
    assert result == pytest.approx(12.5, abs=1e-3)


def test_length_meters_conversion():
    # 3.81 m ~ 12.5 ft
    assert normalize_length_feet("3.81 m") == pytest.approx(12.5, abs=0.01)


def test_length_inches_only():
    assert normalize_length_feet("150 in") == pytest.approx(12.5, abs=1e-3)


def test_length_centimeters():
    # 381 cm ~ 12.5 ft
    assert normalize_length_feet("381 cm") == pytest.approx(12.5, abs=0.01)


# ---------------------------------------------------------------------------
# 2. Weight parser equivalence
# ---------------------------------------------------------------------------

@pytest.mark.parametrize(
    "raw",
    [
        "5,400 lbs",
        "5400lbs",
        "5400 pounds",
        "5400 lb",
        "5400#",
        "5.4k lbs",
        5400,
        5400.0,
        "5400",
    ],
)
def test_weight_forms_collapse_to_same_lbs(raw):
    result = normalize_weight_lbs(raw)
    assert result == pytest.approx(5400.0, abs=0.5)


def test_weight_kg_conversion():
    # 1000 kg ~ 2204.6 lbs
    assert normalize_weight_lbs("1000 kg") == pytest.approx(2204.6, abs=0.5)


def test_weight_metric_tonnes():
    # 1 t ~ 2204.6 lbs
    assert normalize_weight_lbs("1 t") == pytest.approx(2204.6, abs=0.5)
    assert normalize_weight_lbs("2.5 tonnes") == pytest.approx(5511.6, abs=0.5)


# ---------------------------------------------------------------------------
# 3. Sentinel / empty handling
# ---------------------------------------------------------------------------

@pytest.mark.parametrize(
    "raw",
    ["", "   ", "\t\n", None, "Unknown", "unknown", "N/A", "n/a",
     "NA", "None", "null", "-", "--", "?", "TBD", "tba", "varies",
     "Not Specified", "not listed", "not available"],
)
def test_sentinels_return_none_for_length(raw):
    assert normalize_length_feet(raw) is None


@pytest.mark.parametrize(
    "raw",
    ["", "   ", None, "Unknown", "N/A", "TBD", "varies", "-"],
)
def test_sentinels_return_none_for_weight(raw):
    assert normalize_weight_lbs(raw) is None


def test_sentinels_never_become_zero():
    """Critical: 'Unknown' must not be silently coerced to 0.0."""
    assert normalize_length_feet("Unknown") != 0
    assert normalize_length_feet("Unknown") is None
    assert normalize_weight_lbs("N/A") != 0
    assert normalize_weight_lbs("N/A") is None


# ---------------------------------------------------------------------------
# 4. Negative values
# ---------------------------------------------------------------------------

@pytest.mark.parametrize("raw", [-100, -1.5, "-100", "-100 ft", "-12.5", "-100 lbs"])
def test_negative_length_returns_none(raw):
    assert normalize_length_feet(raw) is None


@pytest.mark.parametrize("raw", [-100, "-100 lbs", "-1 kg", "-5400"])
def test_negative_weight_returns_none(raw):
    assert normalize_weight_lbs(raw) is None


def test_negative_never_persisted():
    """Negative numerics must not round-trip as -100."""
    for raw in [-100, "-100", "-100 ft"]:
        result = normalize_length_feet(raw)
        assert result != -100
        assert result is None


# ---------------------------------------------------------------------------
# 5. Out-of-range sanity ceiling
# ---------------------------------------------------------------------------

def test_length_above_ceiling_returns_none(caplog):
    caplog.set_level(logging.WARNING)
    result = normalize_length_feet(f"{LENGTH_MAX_FEET + 50} ft")
    assert result is None


def test_length_at_ceiling_passes():
    assert normalize_length_feet(f"{LENGTH_MAX_FEET} ft") == LENGTH_MAX_FEET


def test_length_just_under_ceiling_passes():
    assert normalize_length_feet(f"{LENGTH_MAX_FEET - 1} ft") == LENGTH_MAX_FEET - 1


def test_weight_above_ceiling_returns_none(caplog):
    caplog.set_level(logging.WARNING)
    result = normalize_weight_lbs(f"{WEIGHT_MAX_LBS + 1000} lbs")
    assert result is None


def test_extreme_length_string_returns_none():
    # "5000 ft" is clearly an OCR / unit error.
    assert normalize_length_feet("5000 ft") is None


# ---------------------------------------------------------------------------
# 6. normalize_optional_numeric helper
# ---------------------------------------------------------------------------

def test_optional_numeric_sentinels():
    assert normalize_optional_numeric("Unknown") is None
    assert normalize_optional_numeric("") is None
    assert normalize_optional_numeric(None) is None


def test_optional_numeric_negative():
    assert normalize_optional_numeric(-5) is None
    assert normalize_optional_numeric("-5") is None


def test_optional_numeric_above_max_returns_none():
    assert normalize_optional_numeric(150, maximum=100) is None


def test_optional_numeric_within_range():
    assert normalize_optional_numeric("42.5", minimum=0, maximum=100) == 42.5


# ---------------------------------------------------------------------------
# 7. _standardize_numeric_field integration
# ---------------------------------------------------------------------------

def test_pipeline_standardize_length():
    from quality.spec_normalization import DataEnrichmentPipeline
    p = DataEnrichmentPipeline()
    assert p._standardize_numeric_field("length", "12'6\"") == pytest.approx(12.5, abs=1e-3)
    assert p._standardize_numeric_field("length", "Unknown") is None
    assert p._standardize_numeric_field("length", -100) is None
    assert p._standardize_numeric_field("length", "5000 ft") is None


def test_pipeline_standardize_weight():
    from quality.spec_normalization import DataEnrichmentPipeline
    p = DataEnrichmentPipeline()
    assert p._standardize_numeric_field("displacement", "5,400 lbs") == pytest.approx(5400.0, abs=0.5)
    assert p._standardize_numeric_field("ballast", "5.4k lbs") == pytest.approx(5400.0, abs=0.5)
    assert p._standardize_numeric_field("weight", "N/A") is None
    assert p._standardize_numeric_field("weight", -50) is None
