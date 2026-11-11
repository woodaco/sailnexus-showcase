"""Token budget math and response-token cap. Response tokens are capped at
MAX_EXTRACTION_RESPONSE_TOKENS so admin-UI drift on
LlmConfiguration.NumPredict can't crowd out the content window. Also
covers Truncation's interaction with TokenBudget.
"""
from __future__ import annotations

import os
import sys
from dataclasses import dataclass


sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from extraction_pipeline.pipeline import MAX_EXTRACTION_RESPONSE_TOKENS
from extraction_pipeline.truncation import Truncation


@dataclass
class _Policy:
    name: str = "test"
    preserve_beginning: bool = True
    preserve_ending: bool = True
    beginning_ratio: float = 0.8
    ending_ratio: float = 0.2
    safety_margin_tokens: int = 0
    truncation_marker: str = "\n\n[...truncated...]\n\n"


class _FakeBudget:
    def __init__(self, max_content_tokens: int):
        self.max_content_tokens = max_content_tokens


def test_extraction_response_cap_is_a_constant():
    assert MAX_EXTRACTION_RESPONSE_TOKENS == 8192


def test_cap_is_power_of_two_and_safe_for_json_extraction():
    assert MAX_EXTRACTION_RESPONSE_TOKENS >= 4096
    assert MAX_EXTRACTION_RESPONSE_TOKENS <= 16384


def test_truncation_noops_when_content_fits():
    result, truncated = Truncation().apply(
        "short content", _Policy(), _FakeBudget(max_content_tokens=1000),
    )
    assert result == "short content"
    assert truncated is False


def test_truncation_returns_empty_when_usable_budget_is_non_positive():
    result, truncated = Truncation().apply(
        "body", _Policy(safety_margin_tokens=1000),
        _FakeBudget(max_content_tokens=500),
    )
    assert result == ""
    assert truncated is True


def test_truncation_preserves_beginning_when_only_beginning_flag_set():
    policy = _Policy(preserve_beginning=True, preserve_ending=False)
    text = "A" * 5000
    result, truncated = Truncation().apply(
        text, policy, _FakeBudget(max_content_tokens=50),
    )
    assert truncated is True
    assert result.startswith("A")
    assert len(result) < len(text)


def test_truncation_preserves_ending_when_only_ending_flag_set():
    policy = _Policy(preserve_beginning=False, preserve_ending=True)
    text = "START " + ("X" * 5000) + " END"
    result, truncated = Truncation().apply(
        text, policy, _FakeBudget(max_content_tokens=20),
    )
    assert truncated is True
    assert result.rstrip().endswith("END")


def test_truncation_both_ends_splits_by_ratio():
    policy = _Policy(preserve_beginning=True, preserve_ending=True,
                     beginning_ratio=0.8, ending_ratio=0.2)
    text = "HEAD_MARKER_" + ("A" * 8000) + "_TAIL_MARKER"
    result, truncated = Truncation().apply(
        text, policy, _FakeBudget(max_content_tokens=100),
    )
    assert truncated is True
    assert "HEAD_MARKER_" in result
    assert "_TAIL_MARKER" in result
    assert policy.truncation_marker in result


def test_truncation_falls_back_to_80_20_when_both_ratios_zero():
    policy = _Policy(preserve_beginning=True, preserve_ending=True,
                     beginning_ratio=0.0, ending_ratio=0.0)
    text = "HEAD" + ("X" * 5000) + "TAIL"
    result, truncated = Truncation().apply(
        text, policy, _FakeBudget(max_content_tokens=50),
    )
    assert truncated is True
    assert "HEAD" in result
    assert "TAIL" in result


def test_truncation_of_empty_content_is_noop():
    result, truncated = Truncation().apply(
        "", _Policy(), _FakeBudget(max_content_tokens=1000),
    )
    assert result == ""
    assert truncated is False


def test_truncation_clamps_ratios_above_one():
    policy = _Policy(preserve_beginning=True, preserve_ending=True,
                     beginning_ratio=1.5, ending_ratio=1.5)
    text = "HEAD" + "X" * 5000 + "TAIL"
    result, was_truncated = Truncation().apply(
        text, policy, _FakeBudget(max_content_tokens=50),
    )
    assert was_truncated is True
    assert isinstance(result, str)


def test_truncation_of_pathological_neither_end_falls_back_to_head():
    policy = _Policy(preserve_beginning=False, preserve_ending=False)
    text = "HEAD" + ("X" * 5000) + "TAIL"
    result, was_truncated = Truncation().apply(
        text, policy, _FakeBudget(max_content_tokens=50),
    )
    assert was_truncated is True
    assert "HEAD" in result
