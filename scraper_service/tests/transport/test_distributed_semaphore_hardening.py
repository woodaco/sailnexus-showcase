"""Distributed semaphore failure modes: Redis outages, concurrent acquire,
TTL expiry during hold, foreign owner token release, dead-owner reaping.
"""
from __future__ import annotations

import asyncio
import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from transport.distributed_semaphore import (
    DistributedServerSemaphore,
    build_distributed_semaphore,
)


class _FakeRedis:
    """In-memory Redis substitute implementing the subset the semaphore uses."""

    def __init__(self):
        self._store: dict[str, tuple] = {}  # key -> (value, expires_at)
        self.down = False

    async def set(self, key, value, *, nx=False, px=None):
        if self.down:
            raise RuntimeError("redis down")
        now = asyncio.get_event_loop().time()
        if nx and self._alive(key, now):
            return None
        self._store[key] = (value, now + (px / 1000.0) if px else None)
        return True

    async def get(self, key):
        if self.down:
            raise RuntimeError("redis down")
        now = asyncio.get_event_loop().time()
        if not self._alive(key, now):
            self._store.pop(key, None)
            return None
        return self._store[key][0]

    async def delete(self, key):
        if self.down:
            raise RuntimeError("redis down")
        existed = 1 if key in self._store else 0
        self._store.pop(key, None)
        return existed

    async def pexpire(self, key, ms):
        if self.down:
            raise RuntimeError("redis down")
        if key not in self._store:
            return 0
        val, _ = self._store[key]
        now = asyncio.get_event_loop().time()
        self._store[key] = (val, now + ms / 1000.0)
        return 1

    async def scan_iter(self, match="*"):
        if self.down:
            raise RuntimeError("redis down")
        import fnmatch
        for key in list(self._store.keys()):
            if fnmatch.fnmatch(key, match):
                yield key

    async def ping(self):
        if self.down:
            raise RuntimeError("redis down")
        return True

    def _alive(self, key, now):
        if key not in self._store:
            return False
        _, exp = self._store[key]
        if exp is not None and now >= exp:
            self._store.pop(key, None)
            return False
        return True


@pytest.mark.asyncio
async def test_acquire_returns_slot_index_on_success():
    sem = DistributedServerSemaphore(_FakeRedis(), default_ttl_seconds=60)
    idx = await sem.acquire(server_id=1, max_concurrent=3, timeout_ms=500)
    assert idx in (0, 1, 2)


@pytest.mark.asyncio
async def test_acquire_returns_none_when_all_slots_held_by_others():
    redis = _FakeRedis()
    # Pre-fill all slots with foreign owner tokens so nothing is free.
    for idx in range(3):
        key = f"llm_slot:7:{idx}"
        await redis.set(key, "other-owner", nx=True, px=60_000)
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    idx = await sem.acquire(server_id=7, max_concurrent=3, timeout_ms=150)
    assert idx is None


@pytest.mark.asyncio
async def test_acquire_rejects_nonpositive_max_concurrent():
    sem = DistributedServerSemaphore(_FakeRedis())
    assert await sem.acquire(server_id=1, max_concurrent=0, timeout_ms=100) is None
    assert await sem.acquire(server_id=1, max_concurrent=-1, timeout_ms=100) is None


@pytest.mark.asyncio
async def test_release_does_not_clobber_foreign_token():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    # Foreign process owns slot 0.
    await redis.set("llm_slot:1:0", "foreign-owner", nx=True, px=60_000)
    # We call release anyway — must not delete the foreign key.
    await sem.release(server_id=1, slot_index=0)
    assert await redis.get("llm_slot:1:0") == "foreign-owner"


@pytest.mark.asyncio
async def test_release_of_already_expired_slot_is_silent_noop():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    # Nothing in redis — release must not raise.
    await sem.release(server_id=1, slot_index=0)


@pytest.mark.asyncio
async def test_extend_does_not_create_a_new_lock():
    """If our TTL already expired, extend must not re-create our lock
    because a peer may have acquired the slot in the meantime."""
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    # Caller calls extend with no prior acquire — key is absent.
    await sem.extend(server_id=1, slot_index=0)
    # No key should have been created.
    assert await redis.get("llm_slot:1:0") is None


@pytest.mark.asyncio
async def test_extend_updates_ttl_only_when_we_own_slot():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    # Acquire then extend — should succeed silently.
    idx = await sem.acquire(server_id=1, max_concurrent=1, timeout_ms=500)
    assert idx == 0
    await sem.extend(server_id=1, slot_index=0)
    assert await redis.get("llm_slot:1:0") == sem.owner_token


@pytest.mark.asyncio
async def test_extend_does_nothing_when_peer_owns_slot():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    # Peer owns it.
    await redis.set("llm_slot:1:0", "peer", nx=True, px=60_000)
    await sem.extend(server_id=1, slot_index=0)
    # Peer's token preserved.
    assert await redis.get("llm_slot:1:0") == "peer"


@pytest.mark.asyncio
async def test_redis_down_on_acquire_returns_none_eventually():
    """A Redis outage must yield a timeout (None) — never a silent
    successful acquire on an imaginary slot."""
    redis = _FakeRedis()
    redis.down = True
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    idx = await sem.acquire(server_id=1, max_concurrent=1, timeout_ms=100)
    assert idx is None


@pytest.mark.asyncio
async def test_release_all_owned_reclaims_only_our_slots():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    # Grab 2, leave 1 for peer.
    i1 = await sem.acquire(server_id=1, max_concurrent=3, timeout_ms=500)
    i2 = await sem.acquire(server_id=1, max_concurrent=3, timeout_ms=500)
    assert i1 is not None and i2 is not None
    # Peer takes remaining slot.
    remaining = {0, 1, 2} - {i1, i2}
    peer_idx = remaining.pop()
    await redis.set(f"llm_slot:1:{peer_idx}", "peer-token", nx=True, px=60_000)
    # Cleanup — only our 2 slots reclaimed.
    released = await sem.release_all_owned()
    assert released == 2
    assert await redis.get(f"llm_slot:1:{peer_idx}") == "peer-token"


@pytest.mark.asyncio
async def test_reap_dead_owners_leaves_our_tokens_alone():
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    await sem.acquire(server_id=1, max_concurrent=1, timeout_ms=500)
    # Our slot must NOT be reaped.
    reaped = await sem.reap_dead_owners()
    assert reaped == 0


@pytest.mark.asyncio
async def test_reap_dead_owners_skips_unknown_token_shapes():
    """Tokens not matching the expected {pid}-{ts}-{hex} shape must be
    left alone — they could be a future version's token scheme."""
    redis = _FakeRedis()
    sem = DistributedServerSemaphore(redis, default_ttl_seconds=60)
    await redis.set("llm_slot:1:0", "garbage", nx=True, px=60_000)
    reaped = await sem.reap_dead_owners()
    assert reaped == 0
    assert await redis.get("llm_slot:1:0") == "garbage"


@pytest.mark.asyncio
async def test_build_returns_none_on_empty_url():
    out = await build_distributed_semaphore(None)
    assert out is None
    out = await build_distributed_semaphore("")
    assert out is None
