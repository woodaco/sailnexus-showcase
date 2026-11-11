"""Proves the cloud path is now gated + retry-aware (provider-agnostic concurrency).

Before this, CloudLlmTransport fired every fan-out request at the provider with no
concurrency cap and no 429 handling. These tests cover the retry policy (429/5xx
retried, Retry-After honored, hard errors not retried) and the provider gate's
instantaneous concurrency ceiling.
"""

from __future__ import annotations

import asyncio
import time

import pytest

from transport.cloud_retry import CloudRetryPolicy
from transport.provider_gate import ProviderGate, derive_max_concurrent
from transport.provider_rate_limiter import ProviderRateLimiter, TokenBucket


class _R:
    def __init__(self, success, status=None, err=None, retry_after=None) -> None:
        self.success = success
        self.http_status = status
        self.error = err
        self.retry_after_seconds = retry_after


def _seq_caller(responses):
    it = iter(responses)
    calls = {"n": 0}

    async def call():
        calls["n"] += 1
        return next(it)

    return call, calls


@pytest.mark.asyncio
async def test_retries_transient_429_then_succeeds() -> None:
    call, calls = _seq_caller([_R(False, 429, "rate limited"), _R(True)])
    policy = CloudRetryPolicy(max_retries=3, base_backoff=0.01, max_backoff=0.05, jitter=0)
    resp = await policy.execute(call)
    assert resp.success
    assert calls["n"] == 2, "one retry after the 429"


@pytest.mark.asyncio
async def test_hard_error_is_not_retried() -> None:
    call, calls = _seq_caller([_R(False, 400, "bad request")])
    policy = CloudRetryPolicy(max_retries=3, base_backoff=0.01, jitter=0)
    resp = await policy.execute(call)
    assert not resp.success
    assert calls["n"] == 1, "400 is the caller's fault — fail over immediately"


@pytest.mark.asyncio
async def test_gives_up_after_max_retries() -> None:
    call, calls = _seq_caller([_R(False, 503, "unavailable")] * 10)
    policy = CloudRetryPolicy(max_retries=2, base_backoff=0.01, max_backoff=0.02, jitter=0)
    resp = await policy.execute(call)
    assert not resp.success
    assert calls["n"] == 3, "initial + 2 retries"


@pytest.mark.asyncio
async def test_retry_after_header_is_honored() -> None:
    call, _ = _seq_caller([_R(False, 429, "slow down", retry_after=0.15), _R(True)])
    policy = CloudRetryPolicy(max_retries=2, base_backoff=5.0, jitter=0)  # base would be huge
    start = time.monotonic()
    resp = await policy.execute(call)
    elapsed = time.monotonic() - start
    assert resp.success
    assert 0.1 <= elapsed < 1.0, "waited ~Retry-After (0.15s), not the 5s base backoff"


@pytest.mark.asyncio
async def test_deadline_caps_retry() -> None:
    call, calls = _seq_caller([_R(False, 503, "unavailable")] * 5)
    policy = CloudRetryPolicy(max_retries=5, base_backoff=10.0, jitter=0)
    resp = await policy.execute(call, deadline_s=0.05)  # no time to back off
    assert not resp.success
    assert calls["n"] == 1, "backoff would exceed the deadline → no retry"


@pytest.mark.asyncio
async def test_provider_gate_caps_concurrency() -> None:
    state = {"current": 0, "max": 0}
    gate_evt = asyncio.Event()

    async def call():
        state["current"] += 1
        state["max"] = max(state["max"], state["current"])
        try:
            await gate_evt.wait()
            return _R(True)
        finally:
            state["current"] -= 1

    gate = ProviderGate(
        provider_id=1, max_concurrent=2, rate_limiter=None,
        retry=CloudRetryPolicy(max_retries=0),
    )
    tasks = [asyncio.create_task(gate.run(call)) for _ in range(5)]
    await asyncio.sleep(0.05)
    assert state["max"] == 2, "never more than 2 concurrent provider calls"
    gate_evt.set()
    await asyncio.wait_for(asyncio.gather(*tasks), timeout=5)


def test_derive_max_concurrent() -> None:
    assert derive_max_concurrent(7, None) == 7           # explicit wins
    assert derive_max_concurrent(None, 600) == 10        # rpm/60, bounded
    assert derive_max_concurrent(None, 100000) == 32     # capped
    assert derive_max_concurrent(None, None) == 8        # default


@pytest.mark.asyncio
async def test_rate_limiter_noop_when_unconfigured() -> None:
    rl = ProviderRateLimiter(None, None)
    assert rl.active is False
    await rl.admit(1000)  # returns immediately, no error


@pytest.mark.asyncio
async def test_token_bucket_throttles() -> None:
    # 10 tokens/sec, capacity 2 → the 3rd token must wait ~0.1s.
    bucket = TokenBucket(rate_per_sec=10.0, capacity=2)
    await bucket.acquire(2)  # drains the bucket
    start = time.monotonic()
    await bucket.acquire(1)  # must wait for refill
    assert time.monotonic() - start >= 0.05
