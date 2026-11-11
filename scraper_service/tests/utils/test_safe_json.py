"""utils.safe_json — tolerant JSON parsing for HTTP response bodies.

Covers the full contract of ``safe_parse_response`` and ``safe_parse_text``:
valid JSON round-trips (dict / list / primitive), empty / whitespace-only
bodies returning ``None``, HTML app-shell 404 bodies short-circuiting,
malformed JSON returning ``None`` without raising, the missing-``.text``
branch, and the non-str ``.text`` (bytes) branch.

Pure functions — no network, no config loader dependency.
"""
from __future__ import annotations

import json
import os
import sys


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from utils.safe_json import (  # noqa: E402
    safe_parse_response,
    safe_parse_text,
)


class _Resp:
    """Minimal response-like stand-in: only the ``.text`` attribute is read."""

    def __init__(self, text):
        self.text = text


# --------------------------------------------------------------------------
# safe_parse_response — valid JSON
# --------------------------------------------------------------------------

def test_response_parses_dict():
    body = {"key": "value", "n": 3}
    assert safe_parse_response(_Resp(json.dumps(body))) == body


def test_response_parses_list():
    body = [1, 2, 3]
    assert safe_parse_response(_Resp(json.dumps(body))) == body


def test_response_parses_primitives():
    assert safe_parse_response(_Resp("42")) == 42
    assert safe_parse_response(_Resp("true")) is True
    assert safe_parse_response(_Resp('"hi"')) == "hi"
    assert safe_parse_response(_Resp("null")) is None


# --------------------------------------------------------------------------
# safe_parse_response — empty / whitespace bodies
# --------------------------------------------------------------------------

def test_response_empty_body_is_none():
    assert safe_parse_response(_Resp("")) is None


def test_response_whitespace_body_is_none():
    assert safe_parse_response(_Resp("   \n\t  ")) is None


# --------------------------------------------------------------------------
# safe_parse_response — HTML app-shell short-circuit
# --------------------------------------------------------------------------

def test_response_html_doctype_upper_is_none():
    assert safe_parse_response(_Resp("<!DOCTYPE html><html></html>")) is None


def test_response_html_doctype_lower_is_none():
    assert safe_parse_response(_Resp("<!doctype html><html></html>")) is None


def test_response_html_tag_is_none():
    assert safe_parse_response(_Resp("<html><body>not found</body></html>")) is None


def test_response_html_tag_uppercase_is_none():
    assert safe_parse_response(_Resp("<HTML></HTML>")) is None


def test_response_leading_whitespace_then_html_is_none():
    assert safe_parse_response(_Resp("   <!DOCTYPE html>")) is None


# --------------------------------------------------------------------------
# safe_parse_response — malformed JSON
# --------------------------------------------------------------------------

def test_response_malformed_json_is_none():
    assert safe_parse_response(_Resp("{not: valid json}")) is None


def test_response_partial_object_is_none():
    assert safe_parse_response(_Resp('{"a": 1')) is None


def test_response_trailing_garbage_is_none():
    assert safe_parse_response(_Resp('{"a": 1} trailing')) is None


# --------------------------------------------------------------------------
# safe_parse_response — .text attribute edge cases
# --------------------------------------------------------------------------

def test_response_no_text_attribute_is_none():
    class _NoText:
        pass

    assert safe_parse_response(_NoText()) is None


def test_response_bytes_text_is_decoded_and_parsed():
    body = {"a": 1}
    assert safe_parse_response(_Resp(json.dumps(body).encode("utf-8"))) == body


def test_response_context_kwarg_does_not_change_result():
    body = {"x": 1}
    assert safe_parse_response(_Resp(json.dumps(body)), context="label") == body


# --------------------------------------------------------------------------
# safe_parse_text
# --------------------------------------------------------------------------

def test_text_valid_json():
    assert safe_parse_text('{"key": "value"}') == {"key": "value"}
    assert safe_parse_text("[1, 2]") == [1, 2]


def test_text_none_is_none():
    assert safe_parse_text(None) is None


def test_text_empty_is_none():
    assert safe_parse_text("") is None


def test_text_whitespace_is_none():
    assert safe_parse_text("   ") is None


def test_text_malformed_is_none():
    assert safe_parse_text("{nope") is None


def test_text_context_kwarg_does_not_change_result():
    assert safe_parse_text('{"a": 1}', context="c") == {"a": 1}
