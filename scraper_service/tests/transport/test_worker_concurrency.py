"""Proves the QueuedServerWorker actually runs requests concurrently up to
``max_concurrent`` slots, queues the surplus, isolates failures, and live-resizes
without orphaning in-flight work. These are the guarantees the "parallel LLM
requests / 4-slots" work depends on — exercised against the real queue + drain +
semaphore path (no GPU, no network).
"""

from __future__ import annotations

import asyncio
import time

import pytest

from transport.capability import LlmCapability
from transport.queued_server_worker import QueuedServerWorker
from transport.router_request import RequestPriority, RouterRequest


class _Resp:
    """Minimal stand-in for a TransportResponse (worker reads .error/.metadata)."""

    def __init__(self, error=None) -> None:
        self.error = error
        self.metadata = None
        self.success = error is None


class ConcurrencyProbeTransport:
    """Tracks how many requests are concurrently *inside* the transport.

    ``_execute_on_server`` runs only after a slot is acquired, so ``current``
    can never exceed the worker's ``max_concurrent`` if the gate works. Requests
    park on ``gate`` until the test releases them, so the test can assert the
    exact in-flight count while they're held.
    """

    def __init__(self) -> None:
        self.current = 0
        self.max_observed = 0
        self.completed: list[str] = []
        self.fail_ops: set[str] = set()
        self.gate = asyncio.Event()

    async def _execute_on_server(self, worker, request):  # noqa: ANN001
        self.current += 1
        self.max_observed = max(self.max_observed, self.current)
        try:
            await self.gate.wait()
            op = getattr(request, "op_name", "")
            self.completed.append(op)
            return _Resp(error="forced" if op in self.fail_ops else None)
        finally:
            self.current -= 1


def _make_worker(transport, max_concurrent: int) -> QueuedServerWorker:
    return QueuedServerWorker(
        server_config={
            "id": 999,
            "name": "test-worker",
            "url": "http://test.invalid",
            "server_type": "OpenAICompatible",
            "max_concurrent_requests": max_concurrent,
        },
        transport=transport,  # type: ignore[arg-type]
        distributed_semaphore=None,
    )


def _req(op: str, deadline_s: float = 30.0) -> RouterRequest:
    return RouterRequest(
        op_name=op,
        capability=LlmCapability.TEXT_GENERATION,
        priority=RequestPriority.BATCH,
        deadline_monotonic_ns=time.monotonic_ns() + int(deadline_s * 1_000_000_000),
        payload={},  # type: ignore[arg-type]
    )


@pytest.mark.asyncio
@pytest.mark.parametrize("max_concurrent", [1, 2, 4])
async def test_saturates_exactly_n_slots(max_concurrent: int) -> None:
    """With N slots and 2N requests, exactly N run concurrently and N queue;
    all 2N complete once released. The semaphore is never exceeded."""
    probe = ConcurrencyProbeTransport()
    worker = _make_worker(probe, max_concurrent)
    worker.start()
    try:
        futs = [await worker.enqueue(_req(f"req-{i}")) for i in range(max_concurrent * 2)]
        # Let the drain loop spawn runners and acquire slots.
        await asyncio.sleep(0.1)

        assert probe.current == max_concurrent, "exactly N should be in flight"
        assert probe.max_observed == max_concurrent, "semaphore must cap in-flight at N"
        # The drain loop eagerly dequeues every item and spawns a runner; the
        # surplus blocks on the semaphore *inside* _run_one (backpressure is at
        # the slot, not the PriorityQueue), so queue_depth() drains to ~0 here.
        # The proof the surplus isn't dropped is that all 2N complete below.

        probe.gate.set()  # release everyone
        results = await asyncio.wait_for(asyncio.gather(*futs), timeout=5)
        assert len(results) == max_concurrent * 2
        assert probe.max_observed == max_concurrent, "never exceeded N at any point"
        assert worker.stats.active_connections == 0
    finally:
        await worker.stop()


@pytest.mark.asyncio
async def test_resize_grow_admits_queued_without_orphaning() -> None:
    """Growing 2→4 mid-flight lets the 2 queued requests acquire the new
    permits, and NO in-flight future is orphaned (the old bug rebuilt the
    worker and stranded queued waiters)."""
    probe = ConcurrencyProbeTransport()
    worker = _make_worker(probe, 2)
    worker.start()
    try:
        futs = [await worker.enqueue(_req(f"req-{i}")) for i in range(4)]
        await asyncio.sleep(0.1)
        assert probe.current == 2

        await worker.resize(4)
        await asyncio.sleep(0.1)
        assert probe.current == 4, "the 2 queued requests should now be running"
        assert worker.max_concurrent == 4
        assert worker.soft_overflow == 8

        probe.gate.set()
        results = await asyncio.wait_for(asyncio.gather(*futs), timeout=5)
        assert len(results) == 4, "no request orphaned by the resize"
    finally:
        await worker.stop()


@pytest.mark.asyncio
async def test_resize_shrink_is_graceful() -> None:
    """Shrinking 4→1 never cancels in-flight requests; capacity drops only as
    they finish. soft_overflow/max_concurrent update immediately."""
    probe = ConcurrencyProbeTransport()
    worker = _make_worker(probe, 4)
    worker.start()
    try:
        futs = [await worker.enqueue(_req(f"req-{i}")) for i in range(4)]
        await asyncio.sleep(0.1)
        assert probe.current == 4

        await worker.resize(1)
        assert worker.max_concurrent == 1
        assert worker.soft_overflow == 2

        probe.gate.set()  # the 4 in-flight all complete, none cancelled
        results = await asyncio.wait_for(asyncio.gather(*futs), timeout=5)
        assert len(results) == 4
        assert all(getattr(r, "error", None) is None for r in results)

        # After the dust settles the reconciler has reclaimed 3 permits, so a
        # fresh batch only runs 1 at a time.
        probe.gate.clear()
        probe.max_observed = 0
        futs2 = [await worker.enqueue(_req(f"after-{i}")) for i in range(3)]
        await asyncio.sleep(0.2)
        assert probe.current == 1, "effective capacity is now 1"
        probe.gate.set()
        await asyncio.wait_for(asyncio.gather(*futs2), timeout=5)
    finally:
        await worker.stop()


@pytest.mark.asyncio
async def test_one_failure_does_not_poison_siblings_or_leak_a_slot() -> None:
    """An error response on one request doesn't fail the others, and every
    slot is released (active_connections back to 0, all permits returned)."""
    probe = ConcurrencyProbeTransport()
    probe.fail_ops = {"req-1"}
    worker = _make_worker(probe, 3)
    worker.start()
    try:
        futs = [await worker.enqueue(_req(f"req-{i}")) for i in range(3)]
        probe.gate.set()
        results = await asyncio.wait_for(asyncio.gather(*futs), timeout=5)
        by_op = {r.metadata.get("server_id"): r for r in results}  # noqa: F841

        errored = [r for r in results if getattr(r, "error", None)]
        ok = [r for r in results if getattr(r, "error", None) is None]
        assert len(errored) == 1, "only the one forced failure"
        assert len(ok) == 2, "siblings unaffected"
        assert worker.stats.active_connections == 0, "no slot leaked"
        assert worker._sem._value == 3, "all permits returned"
    finally:
        await worker.stop()
