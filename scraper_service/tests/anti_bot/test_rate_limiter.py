"""
Unit tests for RateLimiter.

Invariants:
    - Per-domain semaphore: max_concurrent_per_domain in-flight at once.
    - Different domains don't block each other.
    - Consecutive requests to the same domain are separated by at least
      min_delay (jitter up to max_delay).
"""
import asyncio
import time

import pytest

from integrations.anti_bot.rate_limiter import RateLimiter


@pytest.mark.asyncio
async def test_min_delay_enforced():
    # 100ms min, 100ms max → exact 100ms gap
    rl = RateLimiter(min_delay_ms=100, max_delay_ms=100, max_concurrent_per_domain=1)

    async with rl.acquire("a.com"):
        pass
    started = time.monotonic()
    async with rl.acquire("a.com"):
        elapsed = (time.monotonic() - started) * 1000.0

    assert elapsed >= 95  # allow tiny scheduling slack


@pytest.mark.asyncio
async def test_jitter_within_bounds():
    rl = RateLimiter(min_delay_ms=50, max_delay_ms=150, max_concurrent_per_domain=1)

    # Run multiple acquires and check the gap is inside the [50,150]ms window
    async with rl.acquire("a.com"):
        pass
    gaps = []
    for _ in range(5):
        t0 = time.monotonic()
        async with rl.acquire("a.com"):
            gaps.append((time.monotonic() - t0) * 1000.0)

    for gap in gaps:
        assert 45 <= gap <= 300  # 300 allows for scheduling jitter


@pytest.mark.asyncio
async def test_different_domains_dont_block():
    rl = RateLimiter(min_delay_ms=200, max_delay_ms=200, max_concurrent_per_domain=1)

    async with rl.acquire("a.com"):
        pass

    # Reference: same-domain gap is ~200ms (slow)
    async with rl.acquire("a.com"):
        pass
    t_ref = time.monotonic()
    async with rl.acquire("a.com"):
        ref_elapsed = (time.monotonic() - t_ref) * 1000.0

    # Actual: different-domain gap should be much less (fast)
    async with rl.acquire("a.com"):
        pass
    started = time.monotonic()
    async with rl.acquire("b.com"):
        pass
    elapsed = (time.monotonic() - started) * 1000.0

    assert elapsed / ref_elapsed < 0.5


@pytest.mark.asyncio
async def test_concurrency_semaphore_per_domain():
    """With max_concurrent=2, the third concurrent request blocks until one releases."""
    rl = RateLimiter(min_delay_ms=0, max_delay_ms=0, max_concurrent_per_domain=2)

    in_flight = 0
    peak = 0

    async def one_request():
        nonlocal in_flight, peak
        async with rl.acquire("a.com"):
            in_flight += 1
            peak = max(peak, in_flight)
            await asyncio.sleep(0.05)
            in_flight -= 1

    await asyncio.gather(*[one_request() for _ in range(5)])
    assert peak == 2


@pytest.mark.asyncio
async def test_rejects_invalid_config():
    with pytest.raises(ValueError):
        RateLimiter(min_delay_ms=-1, max_delay_ms=100, max_concurrent_per_domain=1)
    with pytest.raises(ValueError):
        RateLimiter(min_delay_ms=200, max_delay_ms=100, max_concurrent_per_domain=1)
    with pytest.raises(ValueError):
        RateLimiter(min_delay_ms=100, max_delay_ms=200, max_concurrent_per_domain=0)


@pytest.mark.asyncio
async def test_from_config():
    from config.test_fixtures import _anti_bot_fixture

    cfg = _anti_bot_fixture().model_copy(update={
        "rate_limit_min_delay_ms": 100,
        "rate_limit_max_delay_ms": 200,
        "rate_limit_max_concurrent_per_domain": 3,
    })
    rl = RateLimiter.from_config(cfg)
    async with rl.acquire("x.com"):
        pass


@pytest.mark.asyncio
async def test_release_on_exception():
    """Exception inside the critical section must still release the slot."""
    rl = RateLimiter(min_delay_ms=0, max_delay_ms=0, max_concurrent_per_domain=1)

    with pytest.raises(RuntimeError):
        async with rl.acquire("a.com"):
            raise RuntimeError("boom")

    # Should be immediately acquirable again
    async with rl.acquire("a.com"):
        pass
