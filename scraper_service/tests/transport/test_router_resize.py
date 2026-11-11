"""Router-level proof that a concurrency change is a live RESIZE, not a rebuild.

``LlmRouter.configure()`` used to ``stop()`` + reconstruct the worker when
``max_concurrent`` changed, orphaning in-flight requests + queued waiters and
resetting the circuit breaker / live stats. These tests assert the worker object
IDENTITY is preserved across a concurrency change (so nothing is orphaned) and
that the strategy instance is only rebuilt on a genuine mode change.
"""

from __future__ import annotations

import pytest

from transport.router.core import LlmRouter
from transport.strategies import SelectionStrategy


class _NoopTransport:
    async def _execute_on_server(self, worker, request):  # noqa: ANN001
        class _R:
            error = None
            metadata = None
            success = True
        return _R()


def _server(sid: int, max_concurrent: int) -> dict:
    return {
        "id": sid,
        "name": f"s{sid}",
        "url": "http://test.invalid",
        "server_type": "OpenAICompatible",
        "is_enabled": True,
        "max_concurrent_requests": max_concurrent,
        "priority": 10,
        "weight": 100,
    }


@pytest.mark.asyncio
async def test_configure_resizes_worker_in_place() -> None:
    router = LlmRouter(transport=_NoopTransport(), distributed_semaphore=None)  # type: ignore[arg-type]
    await router.configure([_server(5, 2)], SelectionStrategy.PRIORITY_FAILOVER)
    worker_before = router._workers[5]
    assert worker_before.max_concurrent == 2

    await router.configure([_server(5, 4)], SelectionStrategy.PRIORITY_FAILOVER)
    worker_after = router._workers[5]
    assert worker_after is worker_before, (
        "worker was rebuilt instead of resized — in-flight requests orphaned"
    )
    assert worker_after.max_concurrent == 4
    assert worker_after.soft_overflow == 8

    # And shrinking back, still the same worker.
    await router.configure([_server(5, 1)], SelectionStrategy.PRIORITY_FAILOVER)
    assert router._workers[5] is worker_before
    assert router._workers[5].max_concurrent == 1
    await router.shutdown()


@pytest.mark.asyncio
async def test_configure_same_mode_keeps_strategy_instance() -> None:
    router = LlmRouter(transport=_NoopTransport(), distributed_semaphore=None)  # type: ignore[arg-type]
    await router.configure([_server(1, 1)], SelectionStrategy.PRIORITY_FAILOVER)
    strat = router._strategy
    # A server-list/concurrency edit with the SAME strategy mode must not
    # rebuild the strategy (which would reset RoundRobin/WeightedRR cursors).
    await router.configure([_server(1, 2)], SelectionStrategy.PRIORITY_FAILOVER)
    assert router._strategy is strat, "strategy rebuilt on a non-mode-change"
    await router.shutdown()
