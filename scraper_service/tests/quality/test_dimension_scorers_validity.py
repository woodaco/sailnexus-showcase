"""DimensionScorersMixin — field-validity helper tests.

Covers ``_is_valid_price``, ``_is_valid_year``, ``_is_valid_location``,
and ``_parse_date`` on a bare ``DimensionScorersMixin`` instance.

``_is_valid_url`` is out of scope (already covered elsewhere).
"""
from __future__ import annotations

import datetime
import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from quality.scoring.dimension_scorers import DimensionScorersMixin  # noqa: E402


# ------------------------------------------------------------------
# Helpers
# ------------------------------------------------------------------

_mixin = DimensionScorersMixin()


# ------------------------------------------------------------------
# _is_valid_price
# ------------------------------------------------------------------

def test_is_valid_price_valid() -> None:
    """Price within valid range returns True."""
    assert _mixin._is_valid_price(50000) is True


def test_is_valid_price_zero() -> None:
    """Zero is out of range (strict > 0)."""
    assert _mixin._is_valid_price(0) is False


def test_is_valid_price_too_high() -> None:
    """Price above 50M is invalid."""
    assert _mixin._is_valid_price(50000001) is False


def test_is_valid_price_none() -> None:
    """None yields None from extract_numeric_value → False."""
    assert _mixin._is_valid_price(None) is False


# ------------------------------------------------------------------
# _is_valid_year
# ------------------------------------------------------------------

def test_is_valid_year_current() -> None:
    """Current year is valid."""
    now = datetime.datetime.now().year
    assert _mixin._is_valid_year(now) is True


def test_is_valid_year_past() -> None:
    """Year 1899 is below the 1900 floor."""
    assert _mixin._is_valid_year(1899) is False


def test_is_valid_year_future_too_far() -> None:
    """Year +3 beyond now exceeds the +2 allowance."""
    now = datetime.datetime.now().year
    assert _mixin._is_valid_year(now + 3) is False


# ------------------------------------------------------------------
# _is_valid_location
# ------------------------------------------------------------------

def test_is_valid_location_short() -> None:
    """Two-character location fails the 3-char minimum."""
    assert _mixin._is_valid_location("NM") is False


def test_is_valid_location_n_a() -> None:
    """'n/a' is on the blocklist (case-insensitive)."""
    assert _mixin._is_valid_location("n/a") is False


def test_is_valid_location_valid() -> None:
    """A normal location passes."""
    assert _mixin._is_valid_location("Miami, FL") is True


# ------------------------------------------------------------------
# _parse_date
# ------------------------------------------------------------------

def test_parse_date_iso() -> None:
    """ISO format YYYY-MM-DD parses correctly."""
    result = _mixin._parse_date("2024-01-15")
    assert result is not None
    assert result.year == 2024
    assert result.month == 1
    assert result.day == 15


def test_parse_date_us_slash() -> None:
    """MM/DD/YYYY matches before DD/MM/YYYY in the format list."""
    # "01/15/2024" — month=1, day=15 (matches %m/%d/%Y first)
    result = _mixin._parse_date("01/15/2024")
    assert result is not None
    assert result.year == 2024
    assert result.month == 1
    assert result.day == 15


def test_parse_date_invalid() -> None:
    """Unparseable string returns None."""
    assert _mixin._parse_date("not-a-date") is None
