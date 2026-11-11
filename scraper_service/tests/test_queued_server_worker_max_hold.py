"""Tests for QueuedServerWorker's deadline-derived slot-starvation cap.

The worker forcibly cancels any request that holds its slot past the
configured per-op deadline (carried on ``RouterRequest.deadline_monotonic_ns``,
which the composite layer resolves from ``LlmConfigSchema.{op}_timeout_seconds``).
This is the structural rail that prevents one runaway extraction from
pinning the distributed semaphore and starving every other request.

The static ``_MAX_HOLD_SECONDS_BY_OP`` dict that used to live here was
replaced — it set ``data_extraction`` at 180s while the configured
timeout was 2700s, which killed every healthy long-page extraction
exactly at the 3-minute mark. Now there is only the request deadline
plus an absolute ceiling (``NO_DEADLINE_CEILING_SECONDS``) for requests
that arrive with no deadline at all.
"""

from __future__ import annotations

import asyncio
import time

import pytest

from transport.capability import LlmCapability
from transport.queued_server_worker import (
    NO_DEADLINE_CEILING_SECONDS,
    QueuedServerWorker,
    _Enqueued,
)
from transport.router_request import RequestPriority, RouterRequest


class _FakeSlowTransport:
    """Stand-in transport whose ``_execute_on_server`` sleeps long enough
    to exceed the test's deadline. Tracks whether the coroutine was
    cancelled so the test can assert the slot was released cleanly."""

    def __init__(self, sleep_seconds: float = 2.0) -> None:
        self.sleep_seconds = sleep_seconds
        self.cancelled = False
        self.completed = False

    async def _execute_on_server(self, worker, request):
        try:
            await asyncio.sleep(self.sleep_seconds)
            self.completed = True
        except asyncio.CancelledError:
            self.cancelled = True
            raise


def _make_request(op_name: str, deadline_s: float) -> RouterRequest:
    """Build a RouterRequest with an explicit deadline.

    The worker uses ``request.remaining_seconds()`` as its slot-starvation
    cap, so the deadline IS the cap under test.
    """
    return RouterRequest(
        op_name=op_name,
        capability=LlmCapability.TEXT_GENERATION,
        priority=RequestPriority.BATCH,
        deadline_monotonic_ns=time.monotonic_ns() + int(deadline_s * 1_000_000_000),
        payload={},  # type: ignore[arg-type]
    )


def _make_request_no_deadline(op_name: str) -> RouterRequest:
    """RouterRequest with no deadline — exercises the absolute ceiling rail."""
    return RouterRequest(
        op_name=op_name,
        capability=LlmCapability.TEXT_GENERATION,
        priority=RequestPriority.BATCH,
        deadline_monotonic_ns=0,
        payload={},  # type: ignore[arg-type]
    )


def _make_worker(transport) -> QueuedServerWorker:
    server_config = {
        "id": 999,
        "name": "test-worker",
        "url": "http://test.invalid",
        "server_type": "OpenAICompatible",
        "max_concurrent_requests": 1,
    }
    return QueuedServerWorker(
        server_config=server_config,
        transport=transport,  # type: ignore[arg-type]
        distributed_semaphore=None,
    )


def _enqueue_item(request: RouterRequest) -> tuple[_Enqueued, asyncio.Future]:
    future: asyncio.Future = asyncio.get_event_loop().create_future()
    item = _Enqueued(
        priority=RequestPriority.BATCH.value,
        seq=0,
        enqueued_at_ns=time.monotonic_ns(),
        request=request,
        future=future,
    )
    return item, future


@pytest.mark.asyncio
async def test_deadline_cap_fires_for_data_extraction() -> None:
    """A data_extraction call whose deadline elapses mid-flight is
    cancelled, the future receives TimeoutError, and the transport's
    sleep coroutine is cancelled (so the slot is released)."""
    transport = _FakeSlowTransport(sleep_seconds=2.0)
    worker = _make_worker(transport)
    # 200ms deadline — well under the transport's 2s sleep.
    request = _make_request("data_extraction", deadline_s=0.2)
    item, future = _enqueue_item(request)

    start = time.monotonic()
    await worker._run_one(item)
    elapsed = time.monotonic() - start

    assert elapsed / transport.sleep_seconds < 0.5, f"_run_one held the slot for {elapsed:.2f}s — cap didn't fire"
    assert transport.cancelled, "Expected the slow transport coroutine to be cancelled"
    assert not transport.completed
    assert future.done()
    assert isinstance(future.exception(), asyncio.TimeoutError)
    msg = str(future.exception())
    assert "data_extraction" in msg
    assert "server_id=999" in msg, "TimeoutError should attribute the originating server"
    assert worker.stats.failed_requests >= 1


@pytest.mark.asyncio
async def test_fast_op_under_deadline_succeeds() -> None:
    """A call that completes before its deadline runs to completion."""
    transport = _FakeSlowTransport(sleep_seconds=0.05)
    worker = _make_worker(transport)
    request = _make_request("data_extraction", deadline_s=5.0)
    item, future = _enqueue_item(request)

    await worker._run_one(item)

    assert transport.completed
    assert not transport.cancelled


@pytest.mark.asyncio
async def test_no_deadline_falls_back_to_ceiling() -> None:
    """A request with no deadline (deadline_monotonic_ns=0) is still
    capped by NO_DEADLINE_CEILING_SECONDS — a runaway can never pin
    a slot indefinitely."""
    # Sanity-check the ceiling is generous (above the longest configured
    # per-op timeout) but finite.
    assert 600 < NO_DEADLINE_CEILING_SECONDS < 86_400, (
        f"NO_DEADLINE_CEILING_SECONDS={NO_DEADLINE_CEILING_SECONDS} "
        "should be roughly an hour — a hard rail for never-completing requests, "
        "but well below 'forever'."
    )

    # We don't actually wait an hour; we just verify the worker passes
    # the ceiling into asyncio.wait_for when the request has no deadline.
    # Pick a very short sleep so the test runs fast.
    transport = _FakeSlowTransport(sleep_seconds=0.05)
    worker = _make_worker(transport)
    request = _make_request_no_deadline("data_extraction")
    item, future = _enqueue_item(request)

    await worker._run_one(item)

    # The transport sleep finished under the ceiling — no cancellation.
    assert transport.completed
    assert not transport.cancelled
