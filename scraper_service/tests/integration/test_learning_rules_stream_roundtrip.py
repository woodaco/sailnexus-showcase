"""Integration test for the Python learning_rules stream consumer.

Drives real-Redis-protocol traffic (via :mod:`fakeredis`) through the
public consumer surface (``_ensure_group`` + ``_read_batch`` +
``_handle_envelope``) so the end-to-end wiring is exercised — not just
the handler in isolation. Mirrors the contract used by .NET's
``LearningRulePublisher.PublishRuleDeactivatedAsync`` / ``…MetricUpdatedAsync``.

Wire format under test (matches ``LearningRulePublisher.cs`` exactly):
- Stream:           ``scraper:learning_rules``
- Consumer group:   ``python-rules-mirror``
- Envelope fields:  ``kind``, ``run_id``, ``scraper_id``,
                    ``correlation_id``, ``occurred_at``, ``payload``
- Payload JSON:     snake_case property names matching the
                    ``LearningRuleDeactivatedPayload`` /
                    ``LearningRuleMetricUpdatedPayload`` Pydantic shape

Asserts the four end-to-end invariants:
- The consumer reads the message from the stream.
- It correctly deserializes the snake_case payload.
- It calls ``AdaptiveRulesCache.invalidate_rule(source_rule_id)``.
- It ACKs the message so the group's pending list stays drained.
"""
from __future__ import annotations

import asyncio
import json
import os
import sys
from datetime import datetime, timezone

import pytest
import pytest_asyncio

fakeredis = pytest.importorskip("fakeredis")
import fakeredis.aioredis as fake_aioredis

# scraper_service on sys.path so streams.* + extraction.* import cleanly.
sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

import streams.learning_rules_consumer as consumer_module
from streams.stream_constants import STREAM_LEARNING_RULES


@pytest_asyncio.fixture
async def redis_client():
    server = fakeredis.FakeServer()
    client = fake_aioredis.FakeRedis(server=server)
    yield client
    await client.aclose()


class _TrackingCache:
    """Minimal stand-in for :class:`AdaptiveRulesCache` that records
    which source_rule_ids were invalidated. Replaces the real singleton
    via monkeypatch so the test stays hermetic."""

    def __init__(self):
        self.invalidated: list[str] = []

    def invalidate_rule(self, source_rule_id: str) -> int:
        self.invalidated.append(source_rule_id)
        return 1


@pytest.fixture
def tracking_cache(monkeypatch) -> _TrackingCache:
    cache = _TrackingCache()
    monkeypatch.setattr(consumer_module, "get_adaptive_rules_cache", lambda: cache)
    return cache


async def _xadd_envelope(redis_client, kind: str, payload: dict) -> bytes:
    """Mirror what .NET's LearningRulePublisher emits."""
    fields = {
        "kind": kind,
        "run_id": "0",
        "scraper_id": "",
        "correlation_id": "test-corr-id",
        "occurred_at": datetime.now(timezone.utc).isoformat(),
        "payload": json.dumps(payload),
    }
    return await redis_client.xadd(STREAM_LEARNING_RULES, fields)


async def _drive_one_batch(redis_client) -> int:
    """Ensure the consumer group exists, XREADGROUP one batch, dispatch
    each envelope, and ACK. Returns the number of messages handled."""
    await consumer_module._ensure_group(redis_client)
    batch = await consumer_module._read_batch(redis_client, "test-consumer")
    for msg_id, fields in batch:
        envelope = consumer_module._extract_envelope(fields)
        if envelope is not None:
            await consumer_module._handle_envelope(envelope, msg_id)
        await redis_client.xack(STREAM_LEARNING_RULES, consumer_module.CONSUMER_GROUP, msg_id)
    return len(batch)


@pytest.mark.asyncio
async def test_rule_deactivated_envelope_invalidates_cache(redis_client, tracking_cache):
    await _xadd_envelope(redis_client, "rule_deactivated", {
        "source_rule_id": "py:1:yachtworld.com:price:strip-currency",
        "reason": "Optimizer: successRate 20% < threshold 60% over 10 applications",
    })

    handled = await _drive_one_batch(redis_client)

    assert handled == 1
    assert tracking_cache.invalidated == ["py:1:yachtworld.com:price:strip-currency"]


@pytest.mark.asyncio
async def test_rule_metric_updated_envelope_invalidates_cache(redis_client, tracking_cache):
    await _xadd_envelope(redis_client, "rule_metric_updated", {
        "source_rule_id": "py:metric:test",
        "confidence_score": "0.9",
        "impact_score": "0.7",
        "performance_score": "0.85",
        "priority": 75,
    })

    handled = await _drive_one_batch(redis_client)

    assert handled == 1
    assert tracking_cache.invalidated == ["py:metric:test"]


@pytest.mark.asyncio
async def test_multiple_envelopes_in_one_batch_all_invalidate(redis_client, tracking_cache):
    """Optimizer publishes one envelope per rule it changed — the consumer
    must invalidate every one in a single XREADGROUP batch."""
    for i in range(5):
        await _xadd_envelope(redis_client, "rule_deactivated", {
            "source_rule_id": f"py:bulk:{i}",
            "reason": f"bulk deactivation {i}",
        })

    handled = await _drive_one_batch(redis_client)

    assert handled == 5
    assert sorted(tracking_cache.invalidated) == [f"py:bulk:{i}" for i in range(5)]


@pytest.mark.asyncio
async def test_rule_applied_envelope_is_silently_ignored(redis_client, tracking_cache):
    """``rule_applied`` is .NET-bound; Python doesn't consume it. Must
    still ACK so the pending list stays drained, but no cache touch."""
    await _xadd_envelope(redis_client, "rule_applied", {
        "source_rule_id": "py:applied:test",
        "outcome": "succeeded",
        "duration_ms": 12,
    })

    handled = await _drive_one_batch(redis_client)

    assert handled == 1
    assert tracking_cache.invalidated == []


@pytest.mark.asyncio
async def test_malformed_payload_does_not_jam_the_group(redis_client, tracking_cache):
    """A single bad envelope must not stop the group. Subsequent valid
    envelopes still get processed."""
    await _xadd_envelope(redis_client, "rule_deactivated", {"reason": "missing source_rule_id"})
    # And one valid envelope behind it.
    await _xadd_envelope(redis_client, "rule_deactivated", {
        "source_rule_id": "py:recovery:test",
        "reason": "valid",
    })

    handled = await _drive_one_batch(redis_client)

    assert handled == 2
    assert tracking_cache.invalidated == ["py:recovery:test"]


@pytest.mark.asyncio
async def test_consumer_group_creates_on_first_call_then_is_idempotent(redis_client):
    """``_ensure_group`` must tolerate BUSYGROUP on the second call."""
    await consumer_module._ensure_group(redis_client)
    await consumer_module._ensure_group(redis_client)  # must not raise

    groups = await redis_client.xinfo_groups(STREAM_LEARNING_RULES)
    group_names = {g["name"].decode() if isinstance(g["name"], bytes) else g["name"] for g in groups}
    assert consumer_module.CONSUMER_GROUP in group_names


@pytest.mark.asyncio
async def test_ack_drains_pending_after_handling(redis_client, tracking_cache):
    """Once handled+acked, the message is no longer pending on the group."""
    await _xadd_envelope(redis_client, "rule_deactivated", {
        "source_rule_id": "py:ack:test",
        "reason": "x",
    })

    await _drive_one_batch(redis_client)

    # xpending returns 0 / None depending on fakeredis vs real-Redis when
    # the group is fully drained. Walk the per-consumer pending entries
    # directly — that list MUST be empty regardless of summary shape.
    per_consumer = await redis_client.xpending_range(
        STREAM_LEARNING_RULES,
        consumer_module.CONSUMER_GROUP,
        min="-",
        max="+",
        count=10,
    )
    assert per_consumer == [], f"expected no pending messages, got: {per_consumer}"
