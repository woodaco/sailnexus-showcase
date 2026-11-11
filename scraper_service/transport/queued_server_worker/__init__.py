"""``transport.queued_server_worker`` package — re-exports the legacy module surface.

Submodules: ``state`` (stats / circuit / errors / queue item / slot-starvation
ceiling) and ``worker`` (the ``QueuedServerWorker`` class itself).
"""

from .state import (
    NO_DEADLINE_CEILING_SECONDS,
    CircuitBreakerState,
    CircuitState,
    DeadlineExceeded,
    DistributedSlotUnavailable,
    ServerConnectionStats,
    _Enqueued,
)
from .worker import QueuedServerWorker, _coerce_max_concurrent

__all__ = [
    "CircuitBreakerState",
    "CircuitState",
    "DeadlineExceeded",
    "DistributedSlotUnavailable",
    "NO_DEADLINE_CEILING_SECONDS",
    "QueuedServerWorker",
    "ServerConnectionStats",
    "_coerce_max_concurrent",
]
