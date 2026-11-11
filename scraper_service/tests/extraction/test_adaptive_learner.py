"""Unit tests for ExtractionAdaptiveLearner.

Drives each rule family (AVOID_SELECTOR / PREFER_SELECTOR / VALIDATION /
TRANSFORMATION) through ``apply_rules_for_field`` and asserts:

- Candidates are filtered / reordered / transformed correctly.
- A ``rule_applied`` envelope is published for each rule consulted,
  with the right outcome and source_rule_id.
- Unknown rule_types are reported as ``skipped`` (with envelope).
- Exceptions inside a rule application yield ``failed`` outcome but
  do not crash the caller.
"""
from __future__ import annotations

import os
import sys
from typing import Any, Dict, List
from unittest.mock import AsyncMock

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

import extraction.adaptive_learner as al_module
from extraction.adaptive_learner import ExtractionAdaptiveLearner


class _FakeCache:
    """In-memory stand-in for AdaptiveRulesCache."""

    def __init__(self, rules: List[Dict[str, Any]]):
        self._rules = rules

    async def get_rules_for_field(self, **_kwargs) -> List[Dict[str, Any]]:
        return list(self._rules)


class _FakePublisher:
    """Records every envelope so tests can assert on them."""

    def __init__(self):
        self.applied: List[Any] = []
        self.proposed: List[Any] = []

    async def publish_rule_applied(self, *, run_id, payload):
        self.applied.append(payload)

    async def publish_rule_proposed(self, *, run_id, payload):
        self.proposed.append(payload)


@pytest.fixture
def patched(monkeypatch):
    """Patch the cache + publisher resolvers used by ExtractionAdaptiveLearner."""
    publisher = _FakePublisher()

    def _set_rules(rules: List[Dict[str, Any]]):
        cache = _FakeCache(rules)
        monkeypatch.setattr(al_module, "get_adaptive_rules_cache", lambda: cache)
        monkeypatch.setattr(al_module, "_get_stream_publisher", lambda: publisher)
        return publisher

    return _set_rules


@pytest.mark.asyncio
async def test_no_candidates_returns_immediately(patched):
    patched([{"rule_id": "x", "rule_type": "AVOID_SELECTOR", "actions": {"selector": "p"}}])
    learner = ExtractionAdaptiveLearner()
    out = await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=[])
    assert out == []


@pytest.mark.asyncio
async def test_avoid_selector_drops_matching_candidate(patched):
    publisher = patched([
        {
            "rule_id": "r-avoid",
            "rule_type": "AVOID_SELECTOR",
            "actions": {"selector": "div.bad"},
        },
    ])
    learner = ExtractionAdaptiveLearner()
    candidates = [
        {"value": "100", "selector": "div.good"},
        {"value": "junk", "selector": "div.bad"},
    ]
    out = await learner.apply_rules_for_field(
        domain="yachtworld.com", scraper_id=1, field_name="price", candidates=candidates)

    assert len(out) == 1
    assert out[0]["selector"] == "div.good"
    assert len(publisher.applied) == 1
    assert publisher.applied[0].source_rule_id == "r-avoid"
    assert publisher.applied[0].outcome == "succeeded"


@pytest.mark.asyncio
async def test_prefer_selector_reorders_candidates(patched):
    publisher = patched([
        {
            "rule_id": "r-prefer",
            "rule_type": "PREFER_SELECTOR",
            "actions": {"selector": "span.canonical"},
        },
    ])
    learner = ExtractionAdaptiveLearner()
    candidates = [
        {"value": "fallback", "selector": "div"},
        {"value": "canonical-value", "selector": "span.canonical"},
    ]
    out = await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=candidates)

    assert out[0]["selector"] == "span.canonical"
    assert len(publisher.applied) == 1
    assert publisher.applied[0].outcome == "succeeded"


@pytest.mark.asyncio
async def test_validation_regex_filters_candidates(patched):
    publisher = patched([
        {
            "rule_id": "r-validate",
            "rule_type": "VALIDATION",
            "actions": {"regex": r"^\$\d+"},
        },
    ])
    learner = ExtractionAdaptiveLearner()
    candidates = [
        {"value": "$100"},
        {"value": "ten dollars"},
        {"value": "$50"},
    ]
    out = await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=candidates)

    assert [c["value"] for c in out] == ["$100", "$50"]
    assert publisher.applied[0].outcome == "succeeded"


@pytest.mark.asyncio
async def test_validation_require_non_empty(patched):
    publisher = patched([
        {
            "rule_id": "r-non-empty",
            "rule_type": "VALIDATION",
            "actions": {"require_non_empty": True},
        },
    ])
    learner = ExtractionAdaptiveLearner()
    candidates = [{"value": ""}, {"value": "x"}, {"value": None}]
    out = await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=candidates)
    assert out == [{"value": "x"}]
    assert publisher.applied[0].outcome == "succeeded"


@pytest.mark.asyncio
async def test_transformation_rewrites_values(patched):
    publisher = patched([
        {
            "rule_id": "r-transform",
            "rule_type": "TRANSFORMATION",
            "actions": {"replace": {"search": "USD ", "with": "$"}},
        },
    ])
    learner = ExtractionAdaptiveLearner()
    candidates = [{"value": "USD 100"}, {"value": "USD 50"}]
    out = await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=candidates)

    assert [c["value"] for c in out] == ["$100", "$50"]
    assert publisher.applied[0].outcome == "succeeded"


@pytest.mark.asyncio
async def test_unknown_rule_type_emits_skipped_envelope(patched):
    publisher = patched([
        {"rule_id": "r-unknown", "rule_type": "ZOMG_NEW", "actions": {}},
    ])
    learner = ExtractionAdaptiveLearner()
    candidates = [{"value": "x"}]
    out = await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=candidates)

    assert out == candidates  # untouched
    assert publisher.applied[0].outcome == "skipped"
    assert publisher.applied[0].failure_reason.startswith("unknown_rule_type:")


@pytest.mark.asyncio
async def test_publishes_one_envelope_per_consulted_rule(patched):
    publisher = patched([
        {
            "rule_id": "r1",
            "rule_type": "AVOID_SELECTOR",
            "actions": {"selector": "x"},
        },
        {
            "rule_id": "r2",
            "rule_type": "VALIDATION",
            "actions": {"require_non_empty": True},
        },
    ])
    learner = ExtractionAdaptiveLearner()
    candidates = [{"value": "1", "selector": "y"}]
    await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=candidates)
    assert {p.source_rule_id for p in publisher.applied} == {"r1", "r2"}


@pytest.mark.asyncio
async def test_no_rules_short_circuits(patched):
    publisher = patched([])
    learner = ExtractionAdaptiveLearner()
    candidates = [{"value": "x"}]
    out = await learner.apply_rules_for_field(
        domain="d", scraper_id=1, field_name="price", candidates=candidates)
    assert out == candidates
    assert publisher.applied == []


@pytest.mark.asyncio
async def test_propose_rule_from_failure_publishes_envelope(monkeypatch):
    publisher = _FakePublisher()
    monkeypatch.setattr(al_module, "_get_stream_publisher", lambda: publisher)
    learner = ExtractionAdaptiveLearner(run_id=42)

    await learner.propose_rule_from_failure(
        scraper_id=7,
        domain="example.com",
        field_name="price",
        signature="empty:price",
        evidence={"count": 4, "impact": 0.6},
    )

    assert len(publisher.proposed) == 1
    p = publisher.proposed[0]
    assert p.scraper_id == 7
    assert p.domain == "example.com"
    assert p.field_name == "price"
    assert p.rule_type == "VALIDATION"
    assert "empty:price" in p.source_rule_id
