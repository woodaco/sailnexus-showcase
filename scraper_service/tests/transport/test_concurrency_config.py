"""Config-contract + cold-start single-flight guarantees for the parallel-LLM work.

- ``_coerce_max_concurrent`` is the single clamp shared by the worker ctor and the
  router resize: a missing/invalid value floors to 1 (never an optimistic guess).
- ``_ensure_running_singleflight`` coalesces concurrent cold-start ensure-running
  calls for one managed instance onto a single backend round-trip.
"""

from __future__ import annotations

import asyncio

import pytest

from transport.queued_server_worker import _coerce_max_concurrent
from transport.router.cold_start import _ensure_running_singleflight


@pytest.mark.parametrize(
    "raw, expected",
    [
        ({}, 1),                 # key missing → floor 1
        ({"max_concurrent_requests": None}, 1),
        ({"max_concurrent_requests": 0}, 1),
        ({"max_concurrent_requests": -2}, 1),
        ({"max_concurrent_requests": "3"}, 3),  # numeric string coerces
        ({"max_concurrent_requests": 4}, 4),
        ({"max_concurrent_requests": "bogus"}, 1),
    ],
)
def test_coerce_max_concurrent_floors_to_one(raw, expected) -> None:
    assert _coerce_max_concurrent(raw, server_id=1, name="t") == expected


class _FakeClient:
    def __init__(self, gate: asyncio.Event) -> None:
        self.calls = 0
        self._gate = gate

    async def ensure_managed_instance_running(self, instance_id: int) -> bool:
        self.calls += 1
        await self._gate.wait()
        return True


@pytest.mark.asyncio
async def test_cold_start_ensure_running_is_single_flight() -> None:
    gate = asyncio.Event()
    client = _FakeClient(gate)

    # 5 concurrent requests hit the same stopped instance.
    tasks = [
        asyncio.create_task(_ensure_running_singleflight(client, 7)) for _ in range(5)
    ]
    await asyncio.sleep(0.05)
    assert client.calls == 1, "all 5 coalesced onto one ensure-running call"

    gate.set()
    results = await asyncio.wait_for(asyncio.gather(*tasks), timeout=5)
    assert all(results), "every waiter gets the leader's result"

    # A fresh call after the in-flight one resolved issues a new round-trip.
    await _ensure_running_singleflight(client, 7)
    assert client.calls == 2

    # A different instance is deduped independently, not globally.
    await _ensure_running_singleflight(client, 8)
    assert client.calls == 3
