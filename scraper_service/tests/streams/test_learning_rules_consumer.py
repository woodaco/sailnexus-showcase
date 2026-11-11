"""Unit tests for the Python learning_rules stream consumer.

Validates that:
- rule_deactivated envelopes invalidate the corresponding cache entry.
- rule_metric_updated envelopes also invalidate (forces re-fetch).
- rule_proposed / rule_applied envelopes are silently ignored (those
  are .NET-bound).
- Malformed JSON does not crash the handler.
- Empty / missing payload fields are skipped without errors.
"""
from __future__ import annotations

import json
import os
import sys
from typing import Any, Dict, List
from unittest.mock import MagicMock

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

import streams.learning_rules_consumer as consumer_module


class _FakeCache:
    def __init__(self):
        self.invalidated: List[str] = []
        self.cleared = 0

    def invalidate_rule(self, source_rule_id: str) -> int:
        self.invalidated.append(source_rule_id)
        return 1

    def invalidate_all(self) -> int:
        self.cleared += 1
        return 1


@pytest.fixture
def patched_cache(monkeypatch):
    cache = _FakeCache()
    monkeypatch.setattr(consumer_module, "get_adaptive_rules_cache", lambda: cache)
    return cache


@pytest.mark.asyncio
async def test_rule_deactivated_invalidates_cache(patched_cache):
    payload = json.dumps({"source_rule_id": "py:1:domain:price:rule", "reason": "test"})
    await consumer_module._handle_envelope(
        {"kind": "rule_deactivated", "payload": payload},
        msg_id="1-0",
    )
    assert patched_cache.invalidated == ["py:1:domain:price:rule"]


@pytest.mark.asyncio
async def test_rule_metric_updated_invalidates_cache(patched_cache):
    payload = json.dumps({
        "source_rule_id": "py:metric:test",
        "confidence_score": "0.9",
        "impact_score": "0.7",
        "performance_score": "0.85",
        "priority": 75,
    })
    await consumer_module._handle_envelope(
        {"kind": "rule_metric_updated", "payload": payload},
        msg_id="2-0",
    )
    assert patched_cache.invalidated == ["py:metric:test"]


@pytest.mark.asyncio
async def test_unknown_kind_is_silently_ignored(patched_cache):
    """rule_proposed / rule_applied are .NET-bound; Python ignores."""
    payload = json.dumps({"source_rule_id": "ignored", "outcome": "succeeded"})
    await consumer_module._handle_envelope(
        {"kind": "rule_applied", "payload": payload},
        msg_id="3-0",
    )
    await consumer_module._handle_envelope(
        {"kind": "rule_proposed", "payload": payload},
        msg_id="4-0",
    )
    assert patched_cache.invalidated == []


@pytest.mark.asyncio
async def test_empty_envelope_skipped_without_crash(patched_cache):
    await consumer_module._handle_envelope({"kind": "", "payload": ""}, msg_id="5-0")
    await consumer_module._handle_envelope({"kind": "rule_deactivated", "payload": ""}, msg_id="6-0")
    assert patched_cache.invalidated == []


@pytest.mark.asyncio
async def test_malformed_payload_does_not_raise(patched_cache):
    """Invalid JSON / missing required fields must be swallowed."""
    await consumer_module._handle_envelope(
        {"kind": "rule_deactivated", "payload": "{not json"},
        msg_id="7-0",
    )
    # missing source_rule_id (required by Pydantic model)
    await consumer_module._handle_envelope(
        {"kind": "rule_deactivated", "payload": json.dumps({"reason": "x"})},
        msg_id="8-0",
    )
    assert patched_cache.invalidated == []


def test_extract_envelope_decodes_bytes():
    """Stream fields can come back as bytes (raw redis driver) or str."""
    envelope = consumer_module._extract_envelope({
        b"kind": b"rule_deactivated",
        b"payload": b'{"source_rule_id": "abc", "reason": "x"}',
    })
    assert envelope is not None
    assert envelope["kind"] == "rule_deactivated"
    assert envelope["payload"] == '{"source_rule_id": "abc", "reason": "x"}'
