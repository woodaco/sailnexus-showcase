"""Quality scorer: completeness math, density-vs-completeness weighting,
spam/cleanliness via description repetition, null-vs-empty handling,
invalid weights JSON fallback, weight clamping into [0,1].
"""
from __future__ import annotations

import os
import sys
from dataclasses import dataclass
from typing import Optional

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from extraction_pipeline.quality_scorer import QualityScorer


@dataclass
class _FieldSchema:
    id: int
    field_name: str
    required: bool = False
    data_type: str = "string"
    aliases_json: Optional[str] = None
    min_value: Optional[float] = None
    max_value: Optional[float] = None
    enum_mapping_group_id: Optional[int] = None
    description: Optional[str] = None
    display_order: int = 0


@dataclass
class _Template:
    id: int
    key: str
    quality_weights_json: Optional[str]
    field_schemas: list


def _tpl(weights=None, fields=None):
    # Use `is None` (not `or`) so an explicit `fields=[]` doesn't get
    # replaced with the default four-field list.
    if fields is None:
        fields = [
            _FieldSchema(id=1, field_name="title", required=True),
            _FieldSchema(id=2, field_name="price", required=True),
            _FieldSchema(id=3, field_name="description"),
            _FieldSchema(id=4, field_name="images"),
        ]
    return _Template(
        id=1, key="boat_listing",
        quality_weights_json=weights,
        field_schemas=fields,
    )


def test_empty_data_is_zero_score():
    assert QualityScorer().score({}, _tpl()) == 0.0


def test_fully_populated_scores_near_one():
    data = {
        "title": "2013 Beneteau Oceanis 45",
        "price": 289000,
        "description": "Unique prose with diverse vocabulary describing the yacht in detail "
                       "and covering every aspect from rigging to interior finishes nicely.",
        "images": ["a.jpg", "b.jpg"],
    }
    score = QualityScorer().score(data, _tpl())
    assert score >= 0.95


def test_missing_required_tanks_density():
    """A populated optional field doesn't save the score when required
    fields are null."""
    data = {"title": None, "price": None, "description": "x", "images": []}
    score = QualityScorer().score(data, _tpl())
    # Completeness is 1/4 = 0.25; density is 0/2 = 0; cleanliness is 1
    # (short descr). weighted: 0.5*0.25 + 0.3*0 + 0.2*1 = 0.325
    assert score < 0.4


def test_null_and_empty_are_not_populated():
    data = {"title": "", "price": None, "description": "   ", "images": {}}
    assert QualityScorer().score(data, _tpl()) < 0.3


def test_invalid_weights_json_falls_back_to_defaults():
    data = {"title": "X", "price": 1, "description": "abc def ghi jkl mno", "images": ["a"]}
    score_default = QualityScorer().score(data, _tpl(weights=None))
    score_bad = QualityScorer().score(data, _tpl(weights="not json{"))
    # Bad JSON should silently fall back, producing the same score.
    assert score_default == score_bad


def test_partial_weights_override_merges_with_defaults():
    """Overriding only `completeness` keeps the other two at defaults."""
    data = {"title": "X", "price": 1, "description": "", "images": []}
    score_custom = QualityScorer().score(data, _tpl(weights='{"completeness": 0.9}'))
    score_default = QualityScorer().score(data, _tpl(weights=None))
    # Custom is heavier on completeness, which is 0.5 (2/4) here.
    # Default weights: 0.5*0.5 + 0.3*1 + 0.2*1 = 0.75
    # Custom weights: 0.9*0.5 + 0.3*1 + 0.2*1 = 0.95 (clamped)
    assert score_custom > score_default
    assert score_custom <= 1.0


def test_weights_clamp_into_unit_interval():
    """If weights sum to >1 the total still clamps at 1.0."""
    data = {"title": "X", "price": 1, "description": "diverse wordy rich prose content here",
            "images": ["a"]}
    score = QualityScorer().score(data, _tpl(weights='{"completeness": 2, "density": 2, "spam_penalty": 2}'))
    assert score == 1.0


def test_spammy_description_lowers_score():
    """A highly repetitive description knocks the cleanliness rating
    down, which lowers the overall score."""
    repetitive = ("boat " * 40).strip()
    diverse = (
        "The cockpit opens to a spacious cabin with teak detailing. "
        "Upgraded rigging includes new standing shrouds and halyards. "
        "Well-maintained engine hours and recent bottom paint."
    )
    data_spam = {"title": "X", "price": 1, "description": repetitive, "images": ["a"]}
    data_clean = {"title": "X", "price": 1, "description": diverse, "images": ["a"]}
    s_spam = QualityScorer().score(data_spam, _tpl())
    s_clean = QualityScorer().score(data_clean, _tpl())
    assert s_clean > s_spam


def test_very_short_description_skips_spam_check():
    """< 10 words can't be scored for repetition reliably."""
    data = {"title": "X", "price": 1, "description": "Short text", "images": ["a"]}
    # Cleanliness returns 1.0 for short descriptions.
    score = QualityScorer().score(data, _tpl())
    assert score > 0.6  # completeness 4/4 = 1.0 dominates


def test_no_field_schemas_returns_zero():
    data = {"anything": "goes"}
    score = QualityScorer().score(data, _tpl(fields=[]))
    assert score == 0.0


def test_no_required_fields_uses_completeness_as_density():
    fields = [
        _FieldSchema(id=1, field_name="a", required=False),
        _FieldSchema(id=2, field_name="b", required=False),
    ]
    data = {"a": "present", "b": "present"}
    score = QualityScorer().score(data, _tpl(fields=fields))
    # Both populated → completeness=1, density=completeness=1 → max score.
    assert score == pytest.approx(1.0, rel=1e-3)
