"""Proves the resource-group gate serializes across DIFFERENT servers.

Two CPU-bound servers (e.g. the deep 122B on :8083 and the CPU multi-model on
:8082) can't both pound the host's cores/RAM at once. Putting them in one
resource group with cap 1 means: even though each worker has its own
``max_concurrent`` slots, only ONE request runs across the whole group at a time.
The GPU server (no group) is unaffected and keeps running in parallel.
"""

from __future__ import annotations

import asyncio
import time

import pytest

from transport.capability import LlmCapability
from transport.queued_server_worker import QueuedServerWorker
from transport.router.core import LlmRouter
from transport.router_request import RequestPriority, RouterRequest
from transport.strategies import SelectionStrategy


class _Resp:
    def __init__(self) -> None:
        self.error = None
        self.metadata = None
        self.success = True


class SharedProbe:
    """Counts concurrent in-flight requests across ALL workers sharing it."""

    def __init__(self) -> None:
        self.current = 0
        self.max_observed = 0
        self.gate = asyncio.Event()

    async def _execute_on_server(self, worker, request):  # noqa: ANN001
        self.current += 1
        self.max_observed = max(self.max_observed, self.current)
        try:
            await self.gate.wait()
            return _Resp()
        finally:
            self.current -= 1


def _worker(transport, sid: int, *, group: str | None, group_sem=None) -> QueuedServerWorker:
    w = QueuedServerWorker(
        server_config={
            "id": sid,
            "name": f"s{sid}",
            "url": "http://test.invalid",
            "server_type": "OpenAICompatible",
            "max_concurrent_requests": 4,  # generous per-server cap…
            "resource_group": group,
            "resource_group_max_concurrent": 1,  # …but the GROUP caps to 1
        },
        transport=transport,  # type: ignore[arg-type]
        distributed_semaphore=None,
    )
    w._group_local_sem = group_sem
    return w


def _req(op: str) -> RouterRequest:
    return RouterRequest(
        op_name=op,
        capability=LlmCapability.TEXT_GENERATION,
        priority=RequestPriority.BATCH,
        deadline_monotonic_ns=time.monotonic_ns() + 30 * 1_000_000_000,
        payload={},  # type: ignore[arg-type]
    )


@pytest.mark.asyncio
async def test_group_serializes_across_two_servers() -> None:
    probe = SharedProbe()
    group_sem = asyncio.Semaphore(1)  # shared in-process group gate, cap 1
    w1 = _worker(probe, 1, group="host-cpu", group_sem=group_sem)
    w2 = _worker(probe, 2, group="host-cpu", group_sem=group_sem)
    w1.start()
    w2.start()
    try:
        futs = [await w1.enqueue(_req(f"a{i}")) for i in range(3)]
        futs += [await w2.enqueue(_req(f"b{i}")) for i in range(3)]
        await asyncio.sleep(0.15)

        assert probe.current == 1, "group cap 1 → only ONE request across BOTH servers"
        assert probe.max_observed == 1

        probe.gate.set()
        await asyncio.wait_for(asyncio.gather(*futs), timeout=5)
        assert probe.max_observed == 1, "never exceeded 1 across the group"
    finally:
        await w1.stop()
        await w2.stop()


class GroupAwareProbe:
    """Tracks in-flight concurrency bucketed by each worker's resource group."""

    def __init__(self) -> None:
        self.cur: dict = {}
        self.maxg: dict = {}
        self.cur_total = 0
        self.max_total = 0
        self.gate = asyncio.Event()

    async def _execute_on_server(self, worker, request):  # noqa: ANN001
        g = worker.resource_group
        self.cur[g] = self.cur.get(g, 0) + 1
        self.maxg[g] = max(self.maxg.get(g, 0), self.cur[g])
        self.cur_total += 1
        self.max_total = max(self.max_total, self.cur_total)
        try:
            await self.gate.wait()
            return _Resp()
        finally:
            self.cur[g] -= 1
            self.cur_total -= 1


@pytest.mark.asyncio
async def test_router_runs_gpu_parallel_while_cpu_group_serialized() -> None:
    """End-to-end through the real LlmRouter with the live topology shape:
    a GPU server (cap 4, ungrouped) + two CPU servers in group 'host-cpu' (cap 1).
    Under a burst, the GPU saturates its 4 slots WHILE the two CPU servers share a
    single slot — so total in-flight peaks at 5 (4 GPU + 1 CPU), never more, and
    the CPU lane is never double-booked.
    """
    probe = GroupAwareProbe()
    router = LlmRouter(transport=probe, distributed_semaphore=None)  # type: ignore[arg-type]

    def _cfg(sid, name, cap, *, group=None, prio):
        return {
            "id": sid, "name": name, "url": "http://test.invalid",
            "server_type": "OpenAICompatible", "is_enabled": True,
            "max_concurrent_requests": cap, "priority": prio, "weight": 100,
            "resource_group": group, "resource_group_max_concurrent": 1,
        }

    await router.configure(
        [
            _cfg(1, "gpu", 4, group=None, prio=1),
            _cfg(2, "cpu-deep", 1, group="host-cpu", prio=2),
            _cfg(3, "cpu-embed", 1, group="host-cpu", prio=2),
        ],
        SelectionStrategy.PRIORITY_FAILOVER,
    )
    try:
        tasks = [
            asyncio.create_task(router.dispatch(_req(f"r{i}"))) for i in range(30)
        ]
        await asyncio.sleep(0.3)

        assert probe.maxg.get(None, 0) == 4, "GPU server saturates its 4 parallel slots"
        assert probe.maxg.get("host-cpu", 0) == 1, "the two CPU servers share ONE slot"
        assert probe.max_total <= 5, "peak concurrency = 4 GPU + 1 CPU, never more"

        probe.gate.set()
        await asyncio.wait_for(asyncio.gather(*tasks), timeout=10)
    finally:
        await router.shutdown()


@pytest.mark.asyncio
async def test_ungrouped_servers_run_in_parallel() -> None:
    """Control: with NO group, two servers run concurrently (the group is what
    enforces the mutex, nothing else)."""
    probe = SharedProbe()
    w1 = _worker(probe, 1, group=None)
    w2 = _worker(probe, 2, group=None)
    w1.start()
    w2.start()
    try:
        futs = [await w1.enqueue(_req("a")), await w2.enqueue(_req("b"))]
        await asyncio.sleep(0.15)
        assert probe.max_observed == 2, "ungrouped servers run in parallel"
        probe.gate.set()
        await asyncio.wait_for(asyncio.gather(*futs), timeout=5)
    finally:
        await w1.stop()
        await w2.stop()
