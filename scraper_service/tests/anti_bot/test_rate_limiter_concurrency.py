from __future__ import annotations

import asyncio
import os
import sys
import time

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from integrations.anti_bot.rate_limiter import RateLimiter


def test_rejects_invalid_config():
    with pytest.raises(ValueError):
        RateLimiter(min_delay_ms=-1, max_delay_ms=0, max_concurrent_per_domain=1)
    with pytest.raises(ValueError):
        RateLimiter(min_delay_ms=100, max_delay_ms=50, max_concurrent_per_domain=1)
    with pytest.raises(ValueError):
        RateLimiter(min_delay_ms=0, max_delay_ms=0, max_concurrent_per_domain=0)


@pytest.mark.asyncio
async def test_enforces_concurrency_limit_per_domain():
    limiter = RateLimiter(min_delay_ms=0, max_delay_ms=0, max_concurrent_per_domain=1)
    order = []

    async def work(label):
        async with limiter.acquire("example.com"):
            order.append(f"enter-{label}")
            await asyncio.sleep(0.01)
            order.append(f"leave-{label}")

    await asyncio.gather(work("A"), work("B"))
    assert order.index("leave-A") + 1 == order.index("enter-B") or \
           order.index("leave-B") + 1 == order.index("enter-A")


@pytest.mark.asyncio
async def test_different_domains_do_not_block_each_other():
    limiter = RateLimiter(min_delay_ms=0, max_delay_ms=0, max_concurrent_per_domain=1)

    # Reference: same domain → sequential (both must wait for each other)
    async def work(domain):
        async with limiter.acquire(domain):
            await asyncio.sleep(0.05)

    start_ref = time.monotonic()
    await asyncio.gather(work("a.com"), work("a.com"))
    ref_elapsed = time.monotonic() - start_ref

    # Actual: different domains → parallel
    start = time.monotonic()
    await asyncio.gather(work("a.com"), work("b.com"))
    elapsed = time.monotonic() - start

    assert elapsed / ref_elapsed < 0.6


@pytest.mark.asyncio
async def test_min_delay_enforced_between_consecutive_requests_to_same_domain():
    limiter = RateLimiter(min_delay_ms=80, max_delay_ms=80, max_concurrent_per_domain=10)
    async with limiter.acquire("ex.com"):
        pass
    t0 = time.monotonic()
    async with limiter.acquire("ex.com"):
        pass
    elapsed_ms = (time.monotonic() - t0) * 1000
    assert elapsed_ms >= 60


@pytest.mark.asyncio
async def test_lock_held_across_exception_so_semaphore_released():
    limiter = RateLimiter(min_delay_ms=0, max_delay_ms=0, max_concurrent_per_domain=1)

    async def raising():
        async with limiter.acquire("err.com"):
            raise RuntimeError("boom")

    with pytest.raises(RuntimeError):
        await raising()

    # Reference: normal acquire with sleep (slow operation)
    start_ref = time.monotonic()
    async with limiter.acquire("ref.com"):
        await asyncio.sleep(0.05)
    ref_elapsed = time.monotonic() - start_ref

    # Actual: acquire immediately after exception (fast if semaphore released)
    start = time.monotonic()
    async with limiter.acquire("err.com"):
        pass
    elapsed = time.monotonic() - start

    assert elapsed / ref_elapsed < 0.5


def test_snapshot_reports_per_domain_state():
    limiter = RateLimiter(min_delay_ms=0, max_delay_ms=0, max_concurrent_per_domain=2)
    assert limiter.snapshot() == {}
