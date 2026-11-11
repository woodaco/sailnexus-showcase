"""
Unit tests for CircuitBreaker + CircuitBreakerRegistry.

Key invariants:
    - Per-domain isolation: a failure cluster on yachtworld.com cannot
      open boats.com's breaker.
    - Per-error-class thresholds: geo-block opens in 2, bot-detection in 3,
      generic in 5.
    - Half-open probe: after reopen_at, one request is allowed; success
      closes, failure re-opens.
    - Geo-block with duration 0 stays open until reset() is called
      (proxy rotation).
"""
import time

import pytest

from integrations.anti_bot.circuit_breaker import (
    CircuitBreaker,
    CircuitBreakerRegistry,
    CircuitState,
    _OpenDurations,
)
from integrations.anti_bot.classifier import ResponseClass


@pytest.fixture
def durations():
    return _OpenDurations(
        generic=60,
        cloudflare=120,
        bot_detection=300,
        geo_block=0,  # 0 = manual reset
        rate_limit=180,
    )


@pytest.fixture
def short_durations():
    """Short durations for auto-recovery timing tests."""
    return _OpenDurations(generic=1, cloudflare=1, bot_detection=1, geo_block=1, rate_limit=1)


class TestThresholds:
    def test_generic_threshold_5(self, durations):
        cb = CircuitBreaker("example.com", durations)
        for _ in range(4):
            cb.record_failure(ResponseClass.EMPTY)
            assert cb.can_attempt()
        cb.record_failure(ResponseClass.EMPTY)
        assert not cb.can_attempt()

    def test_bot_detection_threshold_3(self, durations):
        cb = CircuitBreaker("example.com", durations)
        cb.record_failure(ResponseClass.BOT_DETECTION)
        cb.record_failure(ResponseClass.BOT_DETECTION)
        assert cb.can_attempt()
        cb.record_failure(ResponseClass.BOT_DETECTION)
        assert not cb.can_attempt()

    def test_geo_block_threshold_2(self, durations):
        cb = CircuitBreaker("example.com", durations)
        cb.record_failure(ResponseClass.GEO_BLOCK)
        assert cb.can_attempt()
        cb.record_failure(ResponseClass.GEO_BLOCK)
        assert not cb.can_attempt()

    def test_rate_limit_threshold_2(self, durations):
        cb = CircuitBreaker("example.com", durations)
        cb.record_failure(ResponseClass.RATE_LIMIT)
        cb.record_failure(ResponseClass.RATE_LIMIT)
        assert not cb.can_attempt()


class TestStates:
    def test_geo_block_stays_open_until_reset(self, durations):
        cb = CircuitBreaker("example.com", durations)
        cb.record_failure(ResponseClass.GEO_BLOCK)
        cb.record_failure(ResponseClass.GEO_BLOCK)
        assert not cb.can_attempt()

        # Sleep past any sensible timeout — should still be open
        time.sleep(0.1)
        assert not cb.can_attempt()

        cb.reset()
        assert cb.can_attempt()
        assert cb.snapshot().state == CircuitState.CLOSED

    def test_half_open_after_timeout(self, short_durations):
        cb = CircuitBreaker("example.com", short_durations)
        # Generic failures → uses generic=1s
        for _ in range(5):
            cb.record_failure(ResponseClass.EMPTY)
        assert not cb.can_attempt()

        # Wait past reopen_at
        time.sleep(1.1)
        # First can_attempt transitions OPEN → HALF_OPEN
        assert cb.can_attempt()
        assert cb.snapshot().state == CircuitState.HALF_OPEN

    def test_half_open_success_closes(self, short_durations):
        cb = CircuitBreaker("example.com", short_durations)
        for _ in range(5):
            cb.record_failure(ResponseClass.EMPTY)
        time.sleep(1.1)
        cb.can_attempt()  # → HALF_OPEN
        cb.record_success()
        assert cb.snapshot().state == CircuitState.CLOSED

    def test_half_open_failure_reopens(self, short_durations):
        cb = CircuitBreaker("example.com", short_durations)
        for _ in range(5):
            cb.record_failure(ResponseClass.EMPTY)
        time.sleep(1.1)
        cb.can_attempt()  # → HALF_OPEN
        cb.record_failure(ResponseClass.EMPTY)
        assert cb.snapshot().state == CircuitState.OPEN

    def test_success_streak_decays_failure_count(self, durations):
        cb = CircuitBreaker("example.com", durations)
        cb.record_failure(ResponseClass.EMPTY)
        cb.record_failure(ResponseClass.EMPTY)
        snap1 = cb.snapshot()
        assert snap1.failure_count == 2

        cb.record_success()
        snap2 = cb.snapshot()
        assert snap2.failure_count == 1


class TestRegistry:
    @pytest.mark.asyncio
    async def test_per_domain_isolation(self, durations):
        registry = CircuitBreakerRegistry(durations)
        yw = await registry.get("yachtworld.com")
        bt = await registry.get("boats.com")

        # Fill yachtworld's breaker with bot-detection failures → opens
        for _ in range(3):
            yw.record_failure(ResponseClass.BOT_DETECTION)

        assert not yw.can_attempt()
        # boats.com completely unaffected
        assert bt.can_attempt()

    @pytest.mark.asyncio
    async def test_get_returns_same_breaker_for_same_domain(self, durations):
        registry = CircuitBreakerRegistry(durations)
        a = await registry.get("Boats.COM")
        b = await registry.get("boats.com")
        c = await registry.get("  boats.com  ")
        assert a is b is c

    @pytest.mark.asyncio
    async def test_reset_single_domain(self, durations):
        registry = CircuitBreakerRegistry(durations)
        yw = await registry.get("yachtworld.com")
        yw.record_failure(ResponseClass.GEO_BLOCK)
        yw.record_failure(ResponseClass.GEO_BLOCK)
        assert not yw.can_attempt()
        await registry.reset("yachtworld.com")
        assert yw.can_attempt()

    @pytest.mark.asyncio
    async def test_reset_all_geo_blocks_only(self, durations):
        registry = CircuitBreakerRegistry(durations)
        yw = await registry.get("yachtworld.com")
        sl = await registry.get("sailboatlistings.com")

        # yachtworld tripped on bot detection
        for _ in range(3):
            yw.record_failure(ResponseClass.BOT_DETECTION)
        # sailboatlistings tripped on geo block
        sl.record_failure(ResponseClass.GEO_BLOCK)
        sl.record_failure(ResponseClass.GEO_BLOCK)

        assert not yw.can_attempt()
        assert not sl.can_attempt()

        await registry.reset_all_geo_blocks()

        # Geo-block breaker reset, bot-detection breaker untouched
        assert sl.can_attempt()
        assert not yw.can_attempt()

    @pytest.mark.asyncio
    async def test_rejects_empty_domain(self, durations):
        registry = CircuitBreakerRegistry(durations)
        with pytest.raises(ValueError):
            await registry.get("")

    @pytest.mark.asyncio
    async def test_from_config_constructs(self):
        from config.test_fixtures import _anti_bot_fixture

        cfg = _anti_bot_fixture()
        registry = CircuitBreakerRegistry.from_config(cfg)
        cb = await registry.get("test.com")
        assert cb is not None
