"""Stats, circuit breaker, slot errors, and the priority-queue item.

Split out of ``queued_server_worker.py`` so the worker class itself
stays focused on lifecycle + drain + slot acquisition.
"""

from __future__ import annotations

import asyncio
import time
from collections import deque
from dataclasses import dataclass, field
from typing import Optional

from transport.router_request import RouterRequest


# ── Slot-starvation safety rail ──────────────────────────────────────
#
# A request that never completes pins a server slot forever and starves
# every other request behind it on the distributed semaphore. The
# authoritative bound on "how long is this request allowed to run" is
# the request's own deadline (``RouterRequest.deadline_monotonic_ns``),
# resolved from the per-op configured timeout in ``LlmConfigSchema``
# (``data_extraction_timeout_seconds``, ``embedding_timeout_seconds``,
# etc.) by ``composite_transport``.
#
# This module used to carry a static per-op dict that capped some
# operations *below* their configured timeout — most painfully
# ``data_extraction`` at 180s while the configured timeout was 2700s,
# which killed every healthy long-page extraction at the 3-minute mark.
# The dict is gone; the request's deadline is the cap.
#
# For requests that arrive with no deadline (deadline_monotonic_ns=0),
# this absolute ceiling is the final safety rail so a runaway can never
# pin a slot indefinitely. One hour is comfortably above the longest
# configured per-op timeout (``LLM_DATA_EXTRACTION_TIMEOUT``: 2700s) and
# well below "forever".
NO_DEADLINE_CEILING_SECONDS: float = 3600.0


# ── Stats, circuit breaker, slot errors ──────────────────────────────


@dataclass
class ServerConnectionStats:
    """Per-server runtime statistics.

    Shape preserved from the deleted ``local_balancer.ServerConnectionStats``
    so observability endpoints and dashboards keep working.
    """

    server_id: int
    active_connections: int = 0
    total_requests: int = 0
    successful_requests: int = 0
    failed_requests: int = 0
    total_duration_ms: float = 0.0
    recent_durations: deque = field(default_factory=lambda: deque(maxlen=100))
    recent_successes: deque = field(default_factory=lambda: deque(maxlen=100))

    @property
    def avg_duration_ms(self) -> float:
        if not self.recent_durations:
            return 0.0
        return sum(self.recent_durations) / len(self.recent_durations)

    @property
    def success_rate(self) -> float:
        if not self.recent_successes:
            return 1.0
        return sum(self.recent_successes) / len(self.recent_successes)


class CircuitState:
    CLOSED = "closed"
    HALF_OPEN = "half_open"
    OPEN = "open"


@dataclass
class CircuitBreakerState:
    """Per-server circuit breaker — closed/half-open/open with thresholds.

    Thresholds match the defaults from the deleted balancer. All knobs
    are per-worker because different servers may warrant different
    tolerances (cloud provider vs local GPU).
    """

    state: str = CircuitState.CLOSED
    opened_at: Optional[float] = None
    consecutive_failures: int = 0
    consecutive_successes_in_half_open: int = 0
    failure_threshold: int = 5
    recovery_timeout_seconds: float = 30.0
    half_open_successes_to_close: int = 2

    def record_success(self) -> None:
        self.consecutive_failures = 0
        if self.state == CircuitState.HALF_OPEN:
            self.consecutive_successes_in_half_open += 1
            if self.consecutive_successes_in_half_open >= self.half_open_successes_to_close:
                self.state = CircuitState.CLOSED
                self.opened_at = None
                self.consecutive_successes_in_half_open = 0

    def record_failure(self) -> None:
        self.consecutive_failures += 1
        self.consecutive_successes_in_half_open = 0
        if self.state == CircuitState.CLOSED and self.consecutive_failures >= self.failure_threshold:
            self.state = CircuitState.OPEN
            self.opened_at = time.monotonic()
        elif self.state == CircuitState.HALF_OPEN:
            self.state = CircuitState.OPEN
            self.opened_at = time.monotonic()

    def is_admitting(self) -> bool:
        """True if the breaker currently allows new requests through."""
        if self.state == CircuitState.CLOSED:
            return True
        if self.state == CircuitState.HALF_OPEN:
            return True
        # OPEN — check if recovery timeout has elapsed
        if self.opened_at is not None:
            if time.monotonic() - self.opened_at >= self.recovery_timeout_seconds:
                self.state = CircuitState.HALF_OPEN
                self.consecutive_successes_in_half_open = 0
                return True
        return False


class DistributedSlotUnavailable(Exception):
 """Raised when the distributed semaphore could not grant a slot within the deadline."""


class DeadlineExceeded(Exception):
 """Raised by the worker when the request deadline elapses before or during execution."""


# ── Enqueued item ────────────────────────────────────────────────────


@dataclass(order=True)
class _Enqueued:
    """Wraps a ``RouterRequest`` with ordering fields for the priority queue.

    ``order=True`` + ``compare=False`` on the non-ordering fields gives
    strict lexicographic comparison on ``(priority, seq)``. The future
    and request are non-comparable so we can put arbitrary request
    payloads in the queue.
    """

    priority: int
    seq: int
    enqueued_at_ns: int = field(compare=False)
    request: RouterRequest = field(compare=False)
    future: asyncio.Future = field(compare=False)
