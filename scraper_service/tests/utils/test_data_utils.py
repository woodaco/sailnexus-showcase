"""utils.data_utils — small numeric / text / domain extraction helpers.

Covers the full contract of ``extract_numeric_value``, ``text_similarity``,
``extract_numeric_from_dict`` and ``extract_domain``.

These run inside per-listing hot paths, so behaviour is intentionally
lenient (return ``None`` / sentinel on odd input rather than raising). No
network, no config loader dependency.
"""
from __future__ import annotations

import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from utils.data_utils import (  # noqa: E402
    UNKNOWN_DOMAIN,
    extract_domain,
    extract_numeric_from_dict,
    extract_numeric_value,
    text_similarity,
)


# --------------------------------------------------------------------------
# extract_numeric_value
# --------------------------------------------------------------------------

def test_numeric_passthrough_int():
    assert extract_numeric_value(42) == 42.0


def test_numeric_passthrough_float():
    assert extract_numeric_value(3.5) == 3.5


def test_numeric_negative():
    assert extract_numeric_value(-12) == -12.0


def test_numeric_string_plain():
    assert extract_numeric_value("75000") == 75000.0


def test_numeric_string_with_currency_and_commas():
    # comma is stripped (not a digit or dot) -> "75000"
    assert extract_numeric_value("$75,000") == 75000.0


def test_numeric_string_keeps_decimal_point():
    assert extract_numeric_value("1,234.56") == 1234.56


def test_numeric_string_whitespace_and_currency():
    assert extract_numeric_value("  $2,500,000 ") == 2500000.0


def test_numeric_letters_only_is_none():
    assert extract_numeric_value("abc") is None


def test_numeric_empty_string_is_none():
    assert extract_numeric_value("") is None


def test_numeric_multiple_dots_is_none():
    # "1.2.3" keeps the dots -> float() raises -> None
    assert extract_numeric_value("1.2.3") is None


def test_numeric_none_is_none():
    assert extract_numeric_value(None) is None


def test_numeric_dict_is_none():
    assert extract_numeric_value({"a": 1}) is None


def test_numeric_bool_is_numeric_subclass():
    # bool is an int subclass; isinstance(True, int) is True
    assert extract_numeric_value(True) == 1.0


# --------------------------------------------------------------------------
# text_similarity (Jaccard word overlap)
# --------------------------------------------------------------------------

def test_similarity_identical_is_one():
    assert text_similarity("hello world", "hello world") == 1.0


def test_similarity_case_insensitive():
    assert text_similarity("Hello World", "hello world") == 1.0


def test_similarity_disjoint_is_zero():
    assert text_similarity("alpha beta", "gamma delta") == 0.0


def test_similarity_empty_first_is_zero():
    assert text_similarity("", "hello") == 0.0


def test_similarity_empty_second_is_zero():
    assert text_similarity("hello", "") == 0.0


def test_similarity_partial_overlap():
    # {hello,world} vs {hello,there}: 1/3
    assert abs(text_similarity("hello world", "hello there") - (1 / 3)) < 1e-9


# --------------------------------------------------------------------------
# extract_numeric_from_dict (field priority)
# --------------------------------------------------------------------------

def test_from_dict_first_field_int():
    assert extract_numeric_from_dict({"price": 75000}, ["price"]) == 75000.0


def test_from_dict_string_value():
    assert extract_numeric_from_dict({"price": "$75,000"}, ["price"]) == 75000.0


def test_from_dict_falls_back_to_second_field():
    item = {"price": None, "asking_price": 80000}
    assert extract_numeric_from_dict(item, ["price", "asking_price"]) == 80000.0


def test_from_dict_skips_unparseable_field():
    # price "abc" -> None, so it falls through to x
    assert extract_numeric_from_dict({"price": "abc", "x": 5}, ["price", "x"]) == 5.0


def test_from_dict_no_match_is_none():
    assert extract_numeric_from_dict({}, ["price"]) is None


def test_from_dict_missing_fields_is_none():
    assert extract_numeric_from_dict({"other": 1}, ["price", "cost"]) is None


# --------------------------------------------------------------------------
# extract_domain
# --------------------------------------------------------------------------

def test_domain_basic():
    assert extract_domain("https://example.com/boat") == "example.com"


def test_domain_lowercases():
    assert extract_domain("https://YachtWorld.com/boat") == "yachtworld.com"


def test_domain_strips_www():
    assert extract_domain("https://www.boats.com/boat/123") == "boats.com"


def test_domain_keep_www_when_disabled():
    assert extract_domain("https://www.boats.com/", strip_www=False) == "www.boats.com"


def test_domain_unparseable_returns_unknown():
    assert extract_domain("not a url") == UNKNOWN_DOMAIN


def test_domain_default_constant_is_unknown():
    assert UNKNOWN_DOMAIN == "unknown"


def test_domain_custom_default():
    assert extract_domain("garbage", default="fallback") == "fallback"


def test_domain_bare_www_falls_back_to_default():
    # "https://www./x" -> netloc "www." -> stripped to "" -> default
    assert extract_domain("https://www./x") == UNKNOWN_DOMAIN


def test_domain_http_scheme():
    assert extract_domain("http://EXAMPLE.com/") == "example.com"
