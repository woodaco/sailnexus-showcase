"""Router strategies — one class per routing mode.

Each ``RouterStrategy`` implements ``select_queue_order(workers,
request) -> list[QueuedServerWorker]`` returning an ordered,
best-first list. The ``LlmRouter`` walks the list, enqueueing on the
first non-overflowing worker; on failure or deadline, it walks to the
next. Strategies decide *which* server's queue a request joins, not
who runs next inside a worker — that's the priority queue's job.

All seven modes are fully implemented. ``PriorityFailover`` is the
default and matches the C# ``LlmServerSelectionStrategy.PriorityFailover``
value from the DB config.
"""

from __future__ import annotations

import asyncio
import logging
import random
from enum import Enum
from typing import TYPE_CHECKING, Any, Optional

if TYPE_CHECKING:
    from transport.queued_server_worker import QueuedServerWorker
    from transport.router_request import RouterRequest
    from transport.server_health_monitor import LlmServerHealthMonitor

logger = logging.getLogger(__name__)


class SelectionStrategy(str, Enum):
    """Routing modes. String values match the C# enum names 1:1."""

    PRIORITY_FAILOVER = "PriorityFailover"
    ROUND_ROBIN = "RoundRobin"
    WEIGHTED_ROUND_ROBIN = "WeightedRoundRobin"
    LEAST_LOADED = "LeastLoaded"
    LEAST_CONNECTIONS = "LeastConnections"
    FASTEST_RESPONSE = "FastestResponse"
    RANDOM = "Random"

    @classmethod
    def from_string(cls, value: str | None) -> "SelectionStrategy":
        if not value:
            return cls.PRIORITY_FAILOVER
        key = value.strip().lower().replace("_", "").replace("-", "")
        for strat in cls:
            if strat.value.lower().replace("_", "") == key:
                return strat
            if strat.name.lower().replace("_", "") == key:
                return strat
        return cls.PRIORITY_FAILOVER


# ── Base class ───────────────────────────────────────────────────────


class RouterStrategy:
    """Abstract base. Subclasses override ``select_queue_order``.

    Strategies may hold shared state (``_rr_cursor``, ``_wrr_counters``)
    guarded by a single ``asyncio.Lock`` held only during the selection
    call. The router provides this lock on construction.
    """

    def __init__(
        self,
        *,
        health_monitor: Optional["LlmServerHealthMonitor"] = None,
        lock: Optional[asyncio.Lock] = None,
    ) -> None:
        self._health_monitor = health_monitor
        self._lock = lock or asyncio.Lock()

    def name(self) -> str:
        return type(self).__name__

    async def select_queue_order(
        self,
        workers: list["QueuedServerWorker"],
        request: "RouterRequest",
    ) -> list["QueuedServerWorker"]:
        """Return workers in best-first order for this request.

        The list has the same length as ``workers`` — strategies never
        drop workers. The router handles admission/overflow/failover
        walking after receiving the order.
        """
        raise NotImplementedError


# ── Concrete strategies ──────────────────────────────────────────────


class PriorityFailoverStrategy(RouterStrategy):
    """Sort by ``Priority`` asc, tie-break by ``server_id`` asc.

    Deterministic. The router walks this list in order: highest-priority
    first, failover to next priority tier on transient failure or if
    the current tier is overflowing.
    """

    async def select_queue_order(self, workers, request):
        return sorted(workers, key=lambda w: (w.priority, w.server_id))


class RoundRobinStrategy(RouterStrategy):
    """Rotate through workers via a shared cursor.

    Every dispatch advances the cursor by one so the *next* request
    starts from the next worker. The returned order wraps: if the
    cursor is at index 2 of 4 workers, order is ``[2, 3, 0, 1]``. On
    failure of the first pick, the router walks through the remaining
    workers in the same rotation, so a dead server doesn't absorb
    every N-th request.
    """

    def __init__(self, **kwargs: Any) -> None:
        super().__init__(**kwargs)
        self._cursor = 0

    async def select_queue_order(self, workers, request):
        if not workers:
            return []
        sorted_workers = sorted(workers, key=lambda w: w.server_id)
        async with self._lock:
            n = len(sorted_workers)
            start = self._cursor % n
            self._cursor = (self._cursor + 1) % n
        return sorted_workers[start:] + sorted_workers[:start]


class WeightedRoundRobinStrategy(RouterStrategy):
    """Weighted round-robin using per-server counters.

    For each dispatch we pick the worker with the highest remaining
    counter, append it to the order, decrement its counter, and repeat
    until every worker has been added. When a counter hits zero we
    refill it to the worker's configured weight. This produces one
    full "weighted round" worth of ordering per dispatch — the caller
    (router) enqueues on the head of that order.
    """

    def __init__(self, **kwargs: Any) -> None:
        super().__init__(**kwargs)
        self._counters: dict[int, int] = {}

    async def select_queue_order(self, workers, request):
        if not workers:
            return []
        sorted_workers = sorted(workers, key=lambda w: w.server_id)
        async with self._lock:
            # Initialize or refresh counters for any new/changed workers.
            for w in sorted_workers:
                if w.server_id not in self._counters or self._counters[w.server_id] <= 0:
                    self._counters[w.server_id] = max(1, w.weight)
            # Build the order by repeatedly picking the highest counter.
            pool = {w.server_id: w for w in sorted_workers}
            counters_snapshot = {sid: self._counters[sid] for sid in pool}
            order: list = []
            while pool:
                sid = max(pool.keys(), key=lambda k: counters_snapshot[k])
                order.append(pool.pop(sid))
                counters_snapshot[sid] -= 1
            # Decrement the actual counter for the first pick (the one
            # we'll commit to). Other picks are failover fallbacks and
            # should not burn weight budget until they run.
            if order:
                first_id = order[0].server_id
                self._counters[first_id] = max(0, self._counters[first_id] - 1)
            return order


def _local_load(worker: "QueuedServerWorker") -> float:
    """Fallback load score when the health monitor has no metrics."""
    return float(worker.active_count() + worker.queue_depth())


class LeastLoadedStrategy(RouterStrategy):
    """Sort by health-monitor load score asc.

    Falls back to ``LeastConnections`` math when metrics are missing
    for all workers — explicit fallback, not silent.
    """

    async def select_queue_order(self, workers, request):
        if not workers:
            return []

        monitor = self._health_monitor
        load_scores: dict[int, float] = {}
        if monitor is not None:
            for w in workers:
                try:
                    metrics = monitor.get_metrics(w.server_id)  # type: ignore[attr-defined]
                except Exception:
                    metrics = None
                score = getattr(metrics, "load_score", None) if metrics else None
                if score is not None:
                    load_scores[w.server_id] = float(score)

        if load_scores:
            return sorted(
                workers,
                key=lambda w: (load_scores.get(w.server_id, float("inf")), w.server_id),
            )
        # Explicit fallback — every worker lacked metrics.
        return sorted(workers, key=lambda w: (_local_load(w), w.server_id))


class LeastConnectionsStrategy(RouterStrategy):
    """Sort by local (active + queue) count asc."""

    async def select_queue_order(self, workers, request):
        return sorted(workers, key=lambda w: (_local_load(w), w.server_id))


class FastestResponseStrategy(RouterStrategy):
    """Sort by avg response time asc.

    Zero-history workers get randomized positions among themselves so
    cold servers still get exercised — otherwise they'd always land
    at the front (avg=0 < any warm value) or at the back (depending on
    the sort direction) and never accrue real stats.
    """

    async def select_queue_order(self, workers, request):
        if not workers:
            return []
        warm = [w for w in workers if w.stats.recent_durations]
        cold = [w for w in workers if not w.stats.recent_durations]
        warm.sort(key=lambda w: (w.stats.avg_duration_ms, w.server_id))
        random.shuffle(cold)
        return warm + cold


class RandomStrategy(RouterStrategy):
    """Random permutation — every worker appears exactly once in a
    random order, so on failover each worker gets tried at most once."""

    async def select_queue_order(self, workers, request):
        pool = list(workers)
        random.shuffle(pool)
        return pool


# ── Factory ──────────────────────────────────────────────────────────


_STRATEGY_REGISTRY: dict[SelectionStrategy, type[RouterStrategy]] = {
    SelectionStrategy.PRIORITY_FAILOVER: PriorityFailoverStrategy,
    SelectionStrategy.ROUND_ROBIN: RoundRobinStrategy,
    SelectionStrategy.WEIGHTED_ROUND_ROBIN: WeightedRoundRobinStrategy,
    SelectionStrategy.LEAST_LOADED: LeastLoadedStrategy,
    SelectionStrategy.LEAST_CONNECTIONS: LeastConnectionsStrategy,
    SelectionStrategy.FASTEST_RESPONSE: FastestResponseStrategy,
    SelectionStrategy.RANDOM: RandomStrategy,
}


def build_strategy(
    strategy: SelectionStrategy,
    *,
    health_monitor: Optional["LlmServerHealthMonitor"] = None,
) -> RouterStrategy:
    """Construct the ``RouterStrategy`` instance for a given mode.

    Unknown values fall back to ``PriorityFailoverStrategy`` — the safest
    default since it never depends on health-monitor metrics.
    """
    lock = asyncio.Lock()
    kwargs = {"health_monitor": health_monitor, "lock": lock}
    cls = _STRATEGY_REGISTRY.get(strategy, PriorityFailoverStrategy)
    return cls(**kwargs)


__all__ = [
    "FastestResponseStrategy",
    "LeastConnectionsStrategy",
    "LeastLoadedStrategy",
    "PriorityFailoverStrategy",
    "RandomStrategy",
    "RouterStrategy",
    "RoundRobinStrategy",
    "SelectionStrategy",
    "WeightedRoundRobinStrategy",
    "build_strategy",
]
