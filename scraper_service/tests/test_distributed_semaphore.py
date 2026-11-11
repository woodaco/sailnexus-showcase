"""Tests for transport/distributed_semaphore.DistributedServerSemaphore.

Uses a small in-memory fake of the subset of the redis.asyncio API we
consume (``set(nx=, px=)``, ``get``, ``delete``, ``pexpire``,
``ping``). This keeps the tests hermetic — no network, no real Redis
— while exercising the exact ownership + TTL semantics production
depends on.
"""

from __future__ import annotations

import asyncio
import time
from typing import Any, Optional

import pytest

from transport.distributed_semaphore import (
    DistributedServerSemaphore,
    build_distributed_semaphore,
)


class _FakeRedis:
    """Minimal redis.asyncio stand-in for unit tests.

    Keys carry (value, expires_at_monotonic_ns). On every access we evict
    expired keys so tests can simulate TTL lapse with a short sleep.
    """

    def __init__(self) -> None:
        self._store: dict[str, tuple[bytes, Optional[int]]] = {}

    def _evict(self) -> None:
        now_ns = time.monotonic_ns()
        expired = [k for k, (_, exp) in self._store.items() if exp is not None and exp <= now_ns]
        for k in expired:
            self._store.pop(k, None)

    async def ping(self) -> bool:
        return True

    async def set(
        self,
        key: str,
        value: Any,
        *,
        nx: bool = False,
        px: Optional[int] = None,
    ) -> Optional[bool]:
        self._evict()
        if nx and key in self._store:
            return None
        if isinstance(value, str):
            value_b = value.encode()
        elif isinstance(value, (bytes, bytearray)):
            value_b = bytes(value)
        else:
            value_b = str(value).encode()
        expires_at_ns = (time.monotonic_ns() + px * 1_000_000) if px else None
        self._store[key] = (value_b, expires_at_ns)
        return True

    async def get(self, key: str) -> Optional[bytes]:
        self._evict()
        entry = self._store.get(key)
        return entry[0] if entry else None

    async def delete(self, key: str) -> int:
        return 1 if self._store.pop(key, None) else 0

    async def pexpire(self, key: str, px_ms: int) -> bool:
        self._evict()
        if key not in self._store:
            return False
        value, _ = self._store[key]
        self._store[key] = (value, time.monotonic_ns() + px_ms * 1_000_000)
        return True


# ── acquire / release ──────────────────────────────────────────────────


@pytest.mark.asyncio
async def test_acquire_returns_slot_index_on_first_free():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis)

    idx = await sem.acquire(server_id=1, max_concurrent=3, timeout_ms=500)
    assert idx is not None
    assert 0 <= idx < 3


@pytest.mark.asyncio
async def test_acquire_all_slots_then_block():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis)

    # Take all 2 slots
    idx_a = await sem.acquire(server_id=1, max_concurrent=2, timeout_ms=500)
    idx_b = await sem.acquire(server_id=1, max_concurrent=2, timeout_ms=500)
    assert {idx_a, idx_b} == {0, 1}

    # Third acquire must time out — no slots available
    idx_c = await sem.acquire(server_id=1, max_concurrent=2, timeout_ms=200)
    assert idx_c is None


@pytest.mark.asyncio
async def test_acquire_succeeds_after_peer_releases():
    redis = _FakeRedis()

    # Two independent semaphores with different owner tokens to simulate
    # two processes sharing the same Redis.
    sem_a = DistributedServerSemaphore(redis)
    sem_b = DistributedServerSemaphore(redis)
    assert sem_a._owner_token != sem_b._owner_token

    idx = await sem_a.acquire(server_id=7, max_concurrent=1, timeout_ms=500)
    assert idx == 0

    # Peer can't acquire while A holds
    blocked = await sem_b.acquire(server_id=7, max_concurrent=1, timeout_ms=100)
    assert blocked is None

    # A releases; B succeeds
    await sem_a.release(server_id=7, slot_index=idx)
    idx_b = await sem_b.acquire(server_id=7, max_concurrent=1, timeout_ms=500)
    assert idx_b == 0


@pytest.mark.asyncio
async def test_release_refuses_to_delete_foreign_owner():
    """If TTL expires and a peer takes the slot, the original owner's
    delete must not evict the peer's lock."""
    redis = _FakeRedis()
    sem_a = DistributedServerSemaphore(redis, default_ttl_seconds=600)
    sem_b = DistributedServerSemaphore(redis, default_ttl_seconds=600)

    idx = await sem_a.acquire(server_id=1, max_concurrent=1, timeout_ms=500)
    assert idx == 0

    # Simulate TTL expiry by directly poking the fake store
    key = f"llm_slot:1:{idx}"
    del redis._store[key]

    # Peer acquires what is now effectively a fresh slot
    idx_b = await sem_b.acquire(server_id=1, max_concurrent=1, timeout_ms=500)
    assert idx_b == 0

    # Original owner's release must NOT evict peer's lock
    await sem_a.release(server_id=1, slot_index=idx)
    current = await redis.get(key)
    assert current is not None
    assert current.decode() == sem_b._owner_token


@pytest.mark.asyncio
async def test_release_noop_on_missing_key():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis)
    # Releasing a slot we never acquired must not raise
    await sem.release(server_id=1, slot_index=0)


# ── extend / heartbeat ─────────────────────────────────────────────────


@pytest.mark.asyncio
async def test_extend_refreshes_ttl_for_owner():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(
        redis, default_ttl_seconds=1, heartbeat_seconds=1,
    )

    idx = await sem.acquire(server_id=2, max_concurrent=1, timeout_ms=500)
    assert idx == 0

    # Sleep past half the TTL, then extend. Re-check after the original
    # TTL would have lapsed; the slot must still be held.
    await asyncio.sleep(0.6)
    await sem.extend(server_id=2, slot_index=idx)
    await asyncio.sleep(0.6)

    # Without the extend, key would be gone by now.
    key = f"llm_slot:2:{idx}"
    current = await redis.get(key)
    assert current is not None
    assert current.decode() == sem._owner_token


@pytest.mark.asyncio
async def test_extend_noop_on_expired_slot():
    """If the TTL already lapsed before the heartbeat fires, extend
    must not recreate the lock."""
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis)

    idx = await sem.acquire(server_id=3, max_concurrent=1, timeout_ms=500)
    assert idx == 0

    # Simulate TTL lapse
    del redis._store[f"llm_slot:3:{idx}"]

    await sem.extend(server_id=3, slot_index=idx)
    # Key should still be absent
    assert await redis.get(f"llm_slot:3:{idx}") is None


# ── factory ────────────────────────────────────────────────────────────


@pytest.mark.asyncio
async def test_build_returns_none_on_empty_redis_url():
    sem = await build_distributed_semaphore("")
    assert sem is None


@pytest.mark.asyncio
async def test_build_returns_none_when_redis_unreachable():
    # Use a URL that cannot resolve → ping fails → factory returns None
    sem = await build_distributed_semaphore("redis://nope.invalid.local:6379")
    assert sem is None


# ── heartbeat interval ─────────────────────────────────────────────────


def test_heartbeat_interval_returns_configured_value():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, heartbeat_seconds=45)
    assert sem.heartbeat_interval_seconds() == 45.0


# ── edge cases ─────────────────────────────────────────────────────────


@pytest.mark.asyncio
async def test_acquire_with_zero_max_concurrent_returns_none():
    """Caller bug: requesting 0 slots is nonsensical. Log + return None
    rather than infinite-looping on an empty index list."""
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis)
    assert await sem.acquire(server_id=1, max_concurrent=0, timeout_ms=100) is None
