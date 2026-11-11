"""Router envelope types: ``RouterRequest``, ``RouterResult``, ``RouterError``,
``RequestPriority``, and the ``BudgetBuilder`` protocol.

These are the only types that cross the public router surface. Internal
plumbing (``QueuedServerWorker``, ``RouterStrategy``) consumes them but
never exposes them to callers beyond this module and
``transport.router``.

Design notes:

* ``RequestPriority`` is an IntEnum so ``asyncio.PriorityQueue`` can
 compare tuples of ``(priority, seq, item)`` without custom ordering.
* ``RouterRequest`` is frozen — immutable across failover attempts. When
 a worker's ``_prepare_request`` needs to mutate the payload (e.g.
 retruncate content for a smaller window), it uses ``dataclasses.replace``
 to build a new request and returns it.
* ``BudgetBuilder`` is a runtime-checkable Protocol so extraction can
 pass its own builder without sharing an inheritance hierarchy with
 the router module. See ``scraper_service/extraction_pipeline/pipeline.py``
 for the ``ExtractionBudgetBuilder`` implementation.
"""

from __future__ import annotations

import time
from dataclasses import dataclass, field
from enum import IntEnum
from typing import Any, Optional, Protocol, TYPE_CHECKING, runtime_checkable

from transport.capability import LlmCapability

if TYPE_CHECKING:
    from transport.protocol import (
        TransportResponse,
    )
    from transport.queued_server_worker import QueuedServerWorker


class RequestPriority(IntEnum):
    """Priority tier used by the per-worker priority queue.

    Lower value = higher priority. ``asyncio.PriorityQueue`` orders
    tuples lexicographically, so the router enqueues
    ``(int(priority), seq, item)`` and INTERACTIVE always drains before
    BATCH.
    """

    INTERACTIVE = 1  # Bosun RAG, user-facing search/recommendations, vision UI
    BATCH = 2        # Fixture extraction, image analysis job, embedding batch

    @classmethod
    def from_string(cls, value: str | None) -> "RequestPriority":
        if not value:
            return cls.BATCH
        key = value.strip().upper()
        if key in ("INTERACTIVE", "INTER", "HIGH", "FG", "FOREGROUND"):
            return cls.INTERACTIVE
        return cls.BATCH


# ── BudgetBuilder protocol (parallel session integration hook) ────────


@runtime_checkable
class BudgetBuilder(Protocol):
    """Pipeline-supplied strategy for per-server token budget derivation.

    The extraction pipeline passes a concrete ``BudgetBuilder`` on each
    ``RouterRequest``. ``QueuedServerWorker._prepare_request`` invokes
    ``builder.build(worker, raw_content_tokens)`` once per acquisition
    attempt. On failover, the next worker invokes ``build`` again against
    its own context window — so each attempt gets a budget sized for the
    specific server that will run it.

    Implementations MUST be pure-ish: given the same inputs they should
    return the same ``(budget, messages)``. They may raise
    ``TokenBudgetError`` to signal that the content cannot fit on the
    given worker; the router uses this signal to skip failover to any
    worker whose context window is not strictly larger.

    The returned ``messages`` list is the *fully-assembled* chat messages
    with worker-specific content truncation already applied, ready to
    drop into the underlying ``ChatRequest.messages``. Builders that
    don't need message assembly (e.g. embedding) may return the
    original messages list unchanged and only vary the budget.

    See ``scraper_service/extraction_pipeline/pipeline.py`` for the
    ``ExtractionBudgetBuilder`` implementation that wraps
    ``token_budget.TokenBudget.derive``.
    """

    def build(
        self,
        worker: "QueuedServerWorker",
        raw_content_tokens: int,
    ) -> "tuple[TokenBudget, list[dict[str, Any]]]":
        """Return ``(budget, messages)`` for the given worker.

        Raises:
        TokenBudgetError: content cannot fit in ``worker``'s context
        window even after maximum truncation. Router treats this
        as a non-transient signal and only retries on workers
        with strictly larger windows.
        """
        ...


# ── Request envelope ──────────────────────────────────────────────────


# The underlying payload type is polymorphic across chat/embed/vision/tool.
# We keep it loosely-typed here and rely on the transport-side dispatch
# to pick the right ``LocalLlmTransport._execute_*`` path based on the
# request kind. Keeps this module free of circular imports.
RouterPayload = Any  # ChatRequest | EmbedRequest | VisionRequest | ToolRequest


@dataclass(frozen=True)
class RouterRequest:
    """One logical LLM request flowing through the router.

    Carries capability, priority, deadline, and the underlying payload
    (a ``ChatRequest``/``EmbedRequest``/``VisionRequest``/``ToolRequest``
    from ``transport.protocol``). Failover attempts re-use the same
    ``RouterRequest`` but may produce a per-worker prepared copy via
    ``BudgetBuilder`` — the original is never mutated.
    """

    op_name: str
    capability: LlmCapability
    priority: RequestPriority
    deadline_monotonic_ns: int
    payload: RouterPayload
    model_hint: Optional[str] = None
    budget_builder: Optional[BudgetBuilder] = None
    raw_content_tokens: int = 0
    correlation_id: Optional[str] = None
    metadata: dict[str, Any] = field(default_factory=dict)

    def is_expired(self) -> bool:
        """True if the request's deadline has already lapsed."""
        if self.deadline_monotonic_ns <= 0:
            return False
        return time.monotonic_ns() >= self.deadline_monotonic_ns

    def remaining_seconds(self) -> float:
        """Seconds until the deadline. Zero if no deadline was set.

        Returns a small positive floor (0.001s) when the deadline has
        already passed so ``asyncio.wait_for(timeout=...)`` does not
        raise ``ValueError`` on a negative timeout. The caller should
        still check ``is_expired()`` first — this is a safety net.
        """
        if self.deadline_monotonic_ns <= 0:
            return float("inf")
        remaining_ns = self.deadline_monotonic_ns - time.monotonic_ns()
        if remaining_ns <= 0:
            return 0.001
        return remaining_ns / 1_000_000_000

    def with_payload(self, payload: RouterPayload) -> "RouterRequest":
        """Return a copy with a new payload — used for per-worker prep."""
        from dataclasses import replace as _replace
        return _replace(self, payload=payload)


# ── Result / error envelopes ──────────────────────────────────────────


@dataclass
class RouterResult:
    """Outcome of ``LlmRouter.dispatch``.

    ``response`` is a ``TransportResponse`` when the dispatch ultimately
    succeeded; ``error`` carries the structured router-level failure
    otherwise. Exactly one of them is populated.

    ``chosen_workers``, ``total_attempts``, ``failover_count``,
    ``queue_wait_ms``, and ``execute_ms`` are observability data
    written into ``llm_request_log`` by the router.
    """

    response: Optional["TransportResponse"] = None
    error: Optional["RouterError"] = None
    chosen_workers: list[int] = field(default_factory=list)
    total_attempts: int = 0
    failover_count: int = 0
    queue_wait_ms: int = 0
    execute_ms: int = 0

    @property
    def success(self) -> bool:
        return self.response is not None and self.error is None


class RouterErrorKind(IntEnum):
    """Structured failure categories surfaced as HTTP 503 to callers."""

    NO_ELIGIBLE_SERVERS = 1  # capability/health/circuit filter emptied the list
    ALL_WORKERS_FAILED = 2   # every worker in the ordered list returned transient error
    BUDGET_EXHAUSTED = 3     # content cannot fit on any worker — non-transient
    DEADLINE_EXCEEDED = 4    # request deadline elapsed before we finished
    CLIENT_ERROR = 5         # 4xx from upstream — surfaced as-is, no retry


@dataclass
class RouterError:
    """Structured router failure. Serialized as the HTTP 503 body."""

    kind: RouterErrorKind
    message: str
    capability: Optional[LlmCapability] = None
    tried_workers: list[int] = field(default_factory=list)
    last_status_code: Optional[int] = None
    detail: dict[str, Any] = field(default_factory=dict)

    def to_dict(self) -> dict[str, Any]:
        return {
            "kind": self.kind.name,
            "message": self.message,
            "capability": self.capability.name if self.capability else None,
            "tried_workers": list(self.tried_workers),
            "last_status_code": self.last_status_code,
            "detail": dict(self.detail),
        }


# ── Helpers ──────────────────────────────────────────────────────────


def deadline_from_timeout_seconds(timeout_seconds: float) -> int:
    """Compute a monotonic deadline from a timeout-in-seconds value.

    Returns 0 if ``timeout_seconds`` is falsy, meaning "no deadline".
    """
    if timeout_seconds is None or timeout_seconds <= 0:
        return 0
    return time.monotonic_ns() + int(timeout_seconds * 1_000_000_000)


__all__ = [
    "BudgetBuilder",
    "RequestPriority",
    "RouterError",
    "RouterErrorKind",
    "RouterPayload",
    "RouterRequest",
    "RouterResult",
    "deadline_from_timeout_seconds",
]
