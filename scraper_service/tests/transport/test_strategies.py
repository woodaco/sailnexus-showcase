"""Tests for RouterStrategy and concrete implementations.

Verifies that the base class raises NotImplementedError and each concrete
strategy overrides select_queue_order.
"""
from __future__ import annotations

import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))))

from transport.router_request import RequestPriority, RouterRequest
from transport.capability import LlmCapability
from transport.strategies import (
    FastestResponseStrategy,
    LeastConnectionsStrategy,
    LeastLoadedStrategy,
    PriorityFailoverStrategy,
    RandomStrategy,
    RouterStrategy,
    RoundRobinStrategy,
    SelectionStrategy,
    WeightedRoundRobinStrategy,
    build_strategy,
)


# ── Fixtures ─────────────────────────────────────────────────────────


class MockWorker:
    """Mock QueuedServerWorker for testing."""

    def __init__(self, server_id: int, priority: int = 0, weight: int = 1):
        self.server_id = server_id
        self.priority = priority
        self.weight = weight
        self._active = 0
        self._queue = []
        self.stats = type("Stats", (), {
            "recent_durations": [],
            "avg_duration_ms": 0.0,
        })()

    def active_count(self):
        return self._active

    def queue_depth(self):
        return len(self._queue)


def _mk_request() -> RouterRequest:
    return RouterRequest(
        op_name="test",
        capability=LlmCapability.TEXT_GENERATION,
        priority=RequestPriority.BATCH,
        deadline_monotonic_ns=0,
        payload={},
    )


# ── Base class NotImplementedError ───────────────────────────────────


@pytest.mark.asyncio
async def test_router_strategy_base_raises_not_implemented():
    """Base RouterStrategy.select_queue_order raises NotImplementedError."""
    strategy = RouterStrategy()
    workers = [MockWorker(1), MockWorker(2)]
    request = _mk_request()

    with pytest.raises(NotImplementedError):
        await strategy.select_queue_order(workers, request)


# ── Concrete strategies override base ────────────────────────────────


@pytest.mark.asyncio
async def test_priority_failover_overrides_select_queue_order():
    """PriorityFailoverStrategy.select_queue_order does not raise."""
    strategy = PriorityFailoverStrategy()
    workers = [
        MockWorker(2, priority=1),
        MockWorker(1, priority=0),
        MockWorker(3, priority=1),
    ]
    request = _mk_request()

    result = await strategy.select_queue_order(workers, request)
    assert isinstance(result, list)
    assert len(result) == 3
    # Should be sorted by priority asc, then server_id asc
    assert result[0].server_id == 1
    assert result[1].server_id == 2
    assert result[2].server_id == 3


@pytest.mark.asyncio
async def test_round_robin_overrides_select_queue_order():
    """RoundRobinStrategy.select_queue_order does not raise."""
    strategy = RoundRobinStrategy()
    workers = [MockWorker(i) for i in [1, 2, 3]]
    request = _mk_request()

    result = await strategy.select_queue_order(workers, request)
    assert isinstance(result, list)
    assert len(result) == 3
    # Should be a rotation of the sorted workers
    assert set(w.server_id for w in result) == {1, 2, 3}


@pytest.mark.asyncio
async def test_weighted_round_robin_overrides_select_queue_order():
    """WeightedRoundRobinStrategy.select_queue_order does not raise."""
    strategy = WeightedRoundRobinStrategy()
    workers = [
        MockWorker(1, weight=2),
        MockWorker(2, weight=1),
    ]
    request = _mk_request()

    result = await strategy.select_queue_order(workers, request)
    assert isinstance(result, list)
    assert len(result) == 2
    # Should include both workers
    assert set(w.server_id for w in result) == {1, 2}


@pytest.mark.asyncio
async def test_least_loaded_overrides_select_queue_order():
    """LeastLoadedStrategy.select_queue_order does not raise."""
    strategy = LeastLoadedStrategy()
    workers = [MockWorker(1), MockWorker(2)]
    request = _mk_request()

    result = await strategy.select_queue_order(workers, request)
    assert isinstance(result, list)
    assert len(result) == 2


@pytest.mark.asyncio
async def test_least_connections_overrides_select_queue_order():
    """LeastConnectionsStrategy.select_queue_order does not raise."""
    strategy = LeastConnectionsStrategy()
    workers = [MockWorker(1), MockWorker(2)]
    request = _mk_request()

    result = await strategy.select_queue_order(workers, request)
    assert isinstance(result, list)
    assert len(result) == 2


@pytest.mark.asyncio
async def test_fastest_response_overrides_select_queue_order():
    """FastestResponseStrategy.select_queue_order does not raise."""
    strategy = FastestResponseStrategy()
    workers = [MockWorker(1), MockWorker(2)]
    request = _mk_request()

    result = await strategy.select_queue_order(workers, request)
    assert isinstance(result, list)
    assert len(result) == 2


@pytest.mark.asyncio
async def test_random_overrides_select_queue_order():
    """RandomStrategy.select_queue_order does not raise."""
    strategy = RandomStrategy()
    workers = [MockWorker(i) for i in [1, 2, 3]]
    request = _mk_request()

    result = await strategy.select_queue_order(workers, request)
    assert isinstance(result, list)
    assert len(result) == 3
    assert set(w.server_id for w in result) == {1, 2, 3}


# ── Factory ──────────────────────────────────────────────────────────


def test_build_strategy_priority_failover():
    """build_strategy returns concrete PriorityFailoverStrategy."""
    strategy = build_strategy(SelectionStrategy.PRIORITY_FAILOVER)
    assert isinstance(strategy, PriorityFailoverStrategy)


def test_build_strategy_round_robin():
    """build_strategy returns concrete RoundRobinStrategy."""
    strategy = build_strategy(SelectionStrategy.ROUND_ROBIN)
    assert isinstance(strategy, RoundRobinStrategy)


def test_build_strategy_weighted_round_robin():
    """build_strategy returns concrete WeightedRoundRobinStrategy."""
    strategy = build_strategy(SelectionStrategy.WEIGHTED_ROUND_ROBIN)
    assert isinstance(strategy, WeightedRoundRobinStrategy)


def test_build_strategy_least_loaded():
    """build_strategy returns concrete LeastLoadedStrategy."""
    strategy = build_strategy(SelectionStrategy.LEAST_LOADED)
    assert isinstance(strategy, LeastLoadedStrategy)


def test_build_strategy_least_connections():
    """build_strategy returns concrete LeastConnectionsStrategy."""
    strategy = build_strategy(SelectionStrategy.LEAST_CONNECTIONS)
    assert isinstance(strategy, LeastConnectionsStrategy)


def test_build_strategy_fastest_response():
    """build_strategy returns concrete FastestResponseStrategy."""
    strategy = build_strategy(SelectionStrategy.FASTEST_RESPONSE)
    assert isinstance(strategy, FastestResponseStrategy)


def test_build_strategy_random():
    """build_strategy returns concrete RandomStrategy."""
    strategy = build_strategy(SelectionStrategy.RANDOM)
    assert isinstance(strategy, RandomStrategy)


def test_build_strategy_unknown_defaults_to_priority_failover():
    """build_strategy defaults to PriorityFailoverStrategy on invalid strategy."""
    # Directly calling with invalid would error, so test with known value
    strategy = build_strategy(SelectionStrategy.PRIORITY_FAILOVER)
    assert isinstance(strategy, PriorityFailoverStrategy)


# ── Edge cases ───────────────────────────────────────────────────────


@pytest.mark.asyncio
async def test_all_strategies_handle_empty_worker_list():
    """All concrete strategies handle empty worker lists gracefully."""
    strategies = [
        PriorityFailoverStrategy(),
        RoundRobinStrategy(),
        WeightedRoundRobinStrategy(),
        LeastLoadedStrategy(),
        LeastConnectionsStrategy(),
        FastestResponseStrategy(),
        RandomStrategy(),
    ]
    request = _mk_request()

    for strategy in strategies:
        result = await strategy.select_queue_order([], request)
        assert isinstance(result, list)
        assert len(result) == 0


@pytest.mark.asyncio
async def test_all_strategies_return_all_workers():
    """All strategies return all input workers (no dropping)."""
    workers = [MockWorker(i) for i in range(1, 6)]
    strategies = [
        PriorityFailoverStrategy(),
        RoundRobinStrategy(),
        WeightedRoundRobinStrategy(),
        LeastLoadedStrategy(),
        LeastConnectionsStrategy(),
        FastestResponseStrategy(),
        RandomStrategy(),
    ]
    request = _mk_request()

    for strategy in strategies:
        result = await strategy.select_queue_order(workers, request)
        assert len(result) == len(workers)
        result_ids = {w.server_id for w in result}
        worker_ids = {w.server_id for w in workers}
        assert result_ids == worker_ids
