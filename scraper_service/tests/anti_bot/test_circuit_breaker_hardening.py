from __future__ import annotations

import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from integrations.anti_bot.circuit_breaker import (
    CircuitBreaker,
    CircuitBreakerRegistry,
    CircuitState,
    _OpenDurations,
)
from integrations.anti_bot.classifier import ResponseClass


def _breaker(domain="example.com"):
    return CircuitBreaker(domain, _OpenDurations(
        generic=60, cloudflare=120, bot_detection=300, geo_block=0, rate_limit=180,
    ))


def test_starts_closed_and_can_attempt():
    b = _breaker()
    assert b.snapshot().state == CircuitState.CLOSED
    assert b.can_attempt() is True


def test_geo_block_trips_after_two_failures():
    b = _breaker()
    b.record_failure(ResponseClass.GEO_BLOCK)
    assert b.can_attempt() is True
    b.record_failure(ResponseClass.GEO_BLOCK)
    assert b.snapshot().state == CircuitState.OPEN
    assert b.can_attempt() is False


def test_geo_block_open_is_manual_reset():
    b = _breaker()
    b.record_failure(ResponseClass.GEO_BLOCK)
    b.record_failure(ResponseClass.GEO_BLOCK)
    snap = b.snapshot()
    assert snap.state == CircuitState.OPEN
    assert snap.reopen_at is None
    b.reset()
    assert b.snapshot().state == CircuitState.CLOSED


def test_bot_detection_trips_after_three():
    b = _breaker()
    for _ in range(2):
        b.record_failure(ResponseClass.BOT_DETECTION)
    assert b.can_attempt() is True
    b.record_failure(ResponseClass.BOT_DETECTION)
    assert b.snapshot().state == CircuitState.OPEN


def test_generic_error_trips_after_five():
    b = _breaker()
    for _ in range(4):
        b.record_failure(ResponseClass.EMPTY)
    assert b.can_attempt() is True
    b.record_failure(ResponseClass.EMPTY)
    assert b.snapshot().state == CircuitState.OPEN


def test_success_decays_failure_count():
    b = _breaker()
    b.record_failure(ResponseClass.EMPTY)
    b.record_failure(ResponseClass.EMPTY)
    assert b.snapshot().failure_count == 2
    b.record_success()
    assert b.snapshot().failure_count == 1


def test_success_never_drives_count_negative():
    b = _breaker()
    for _ in range(5):
        b.record_success()
    assert b.snapshot().failure_count == 0


@pytest.mark.asyncio
async def test_registry_creates_one_breaker_per_domain():
    reg = CircuitBreakerRegistry(_OpenDurations())
    a = await reg.get("example.com")
    b = await reg.get("example.com")
    c = await reg.get("other.com")
    assert a is b
    assert a is not c


@pytest.mark.asyncio
async def test_registry_normalises_domain():
    reg = CircuitBreakerRegistry(_OpenDurations())
    a = await reg.get("EXAMPLE.COM")
    b = await reg.get("example.com")
    assert a is b


@pytest.mark.asyncio
async def test_registry_rejects_empty_domain():
    reg = CircuitBreakerRegistry(_OpenDurations())
    with pytest.raises(ValueError):
        await reg.get("")


@pytest.mark.asyncio
async def test_concurrent_record_failure_settles_open_exactly_once():
    """asyncio.gather over many record_failure calls on the same breaker
    must end in OPEN with a deterministic failure_count, not racing past
    the threshold or double-incrementing.

    record_failure is sync (no awaits), so on a single event loop each
    call runs to completion before the next coroutine resumes — this
    test pins that guarantee.
    """
    import asyncio
    b = _breaker()
    # Schedule 20 concurrent failures; threshold for GEO_BLOCK is 2.
    await asyncio.gather(*(
        asyncio.to_thread(b.record_failure, ResponseClass.GEO_BLOCK)
        for _ in range(20)
    ))
    snap = b.snapshot()
    assert snap.state == CircuitState.OPEN
    # failure_count is monotonic on failures (no decay between record_failure
    # calls), so all 20 must have been counted.
    assert snap.failure_count == 20


@pytest.mark.asyncio
async def test_registry_get_under_concurrent_gather_returns_one_breaker():
    """Same domain hammered from many gather coroutines must collapse
    to a single CircuitBreaker — the registry's asyncio.Lock guards
    the create-if-absent path.
    """
    import asyncio
    reg = CircuitBreakerRegistry(_OpenDurations())
    results = await asyncio.gather(*(
        reg.get("contended.example") for _ in range(50)
    ))
    first = results[0]
    assert all(b is first for b in results)


@pytest.mark.asyncio
async def test_reset_all_geo_blocks_only_touches_geo_breakers():
    reg = CircuitBreakerRegistry(_OpenDurations(
        generic=60, cloudflare=120, bot_detection=300, geo_block=0, rate_limit=180,
    ))
    geo = await reg.get("geo.example")
    bot = await reg.get("bot.example")
    geo.record_failure(ResponseClass.GEO_BLOCK)
    geo.record_failure(ResponseClass.GEO_BLOCK)
    for _ in range(3):
        bot.record_failure(ResponseClass.BOT_DETECTION)
    assert geo.snapshot().state == CircuitState.OPEN
    assert bot.snapshot().state == CircuitState.OPEN
    await reg.reset_all_geo_blocks()
    assert geo.snapshot().state == CircuitState.CLOSED
    assert bot.snapshot().state == CircuitState.OPEN
