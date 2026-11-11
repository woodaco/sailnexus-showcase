"""LocalLlmTransport tags unattended (BATCH) work ``X-Fleet-Class: batch``.

The estate's fleet-scheduler gate ranks requests by that header so
background extraction / enrichment / embedding batches wait behind someone
watching a cursor. INTERACTIVE work sends no header (the gate's default
class), and the class never leaks between concurrently executing requests.
"""

from __future__ import annotations

import asyncio
import time
from types import SimpleNamespace

import pytest

from transport.capability import LlmCapability
from transport.local_transport import (
    FLEET_CLASS_HEADER,
    LocalLlmTransport,
    _auth_headers,
    fleet_class_for,
)
from transport.router_request import RequestPriority, RouterRequest


def _req(priority: RequestPriority) -> RouterRequest:
    return RouterRequest(
        op_name="data_extraction",
        capability=LlmCapability.TEXT_GENERATION,
        priority=priority,
        deadline_monotonic_ns=time.monotonic_ns() + 30_000_000_000,
        payload={},  # type: ignore[arg-type]
    )


class _HeaderCapturingTransport(LocalLlmTransport):
    """Replaces the HTTP paths with one that records the headers it would send."""

    def __init__(self, delay: float = 0.0) -> None:
        super().__init__()
        self.delay = delay

    async def _dispatch_payload(self, worker, payload):  # type: ignore[override]
        await asyncio.sleep(self.delay)
        return _auth_headers(worker)


def test_batch_maps_to_batch_and_interactive_sends_nothing() -> None:
    assert fleet_class_for(RequestPriority.BATCH) == "batch"
    assert fleet_class_for(RequestPriority.INTERACTIVE) is None
    assert fleet_class_for(None) is None


@pytest.mark.asyncio
async def test_batch_request_carries_header_alongside_bearer() -> None:
    worker = SimpleNamespace(api_key="k", url="http://gate")
    headers = await _HeaderCapturingTransport()._execute_on_server(worker, _req(RequestPriority.BATCH))  # type: ignore[arg-type]
    assert headers == {"Authorization": "Bearer k", FLEET_CLASS_HEADER: "batch"}


@pytest.mark.asyncio
async def test_interactive_request_has_no_fleet_class() -> None:
    worker = SimpleNamespace(api_key="", url="http://gate")
    headers = await _HeaderCapturingTransport()._execute_on_server(worker, _req(RequestPriority.INTERACTIVE))  # type: ignore[arg-type]
    assert headers == {}


@pytest.mark.asyncio
async def test_class_does_not_leak_between_concurrent_requests_or_after() -> None:
    transport = _HeaderCapturingTransport(delay=0.01)
    worker = SimpleNamespace(api_key="", url="http://gate")
    batch, interactive = await asyncio.gather(
        transport._execute_on_server(worker, _req(RequestPriority.BATCH)),  # type: ignore[arg-type]
        transport._execute_on_server(worker, _req(RequestPriority.INTERACTIVE)),  # type: ignore[arg-type]
    )
    assert batch == {FLEET_CLASS_HEADER: "batch"}
    assert interactive == {}
    # Outside any request the header is never sent (health / model listing).
    assert _auth_headers(worker) == {}  # type: ignore[arg-type]
