"""RouterObserver — the single hook surface for LLM activity broadcasts.

The router and ``QueuedServerWorker`` call into this protocol at every
lifecycle point we care about. ``NullObserver`` (the default) makes the
hook calls free when nothing is plugged in — production uses
``RedisStreamObserver`` from ``activity_publisher.py``.

Design notes:

* Every method is ``async`` so observers can fan out to slow sinks
  (Redis, Prometheus, files) without blocking the worker. Observers
  that need to publish concurrently SHOULD enqueue onto an internal
  bounded queue and return immediately.
* Observers MUST swallow their own exceptions. The router treats
  observer failures as non-fatal — losing telemetry beats losing
  a request.
* Hook calls happen on the dispatch path and on per-worker hot paths.
  Don't add expensive work here.
"""

from __future__ import annotations

import asyncio
import logging
from collections import deque
from dataclasses import dataclass, field
from enum import Enum
from typing import TYPE_CHECKING, Any, Deque, Literal, Optional, Protocol

if TYPE_CHECKING:
    from transport.queued_server_worker import QueuedServerWorker
    from transport.router_request import RouterError, RouterRequest, RouterResult

logger = logging.getLogger(__name__)


# ── Event kind enum (wire-stable) ────────────────────────────────────


class ActivityEventKind(str, Enum):
    """String values cross the Redis stream boundary — never renumber."""

    REQUEST_QUEUED = "request_queued"
    REQUEST_CHOSEN = "request_chosen"
    REQUEST_STARTED = "request_started"
    TOKEN_CHUNK = "token_chunk"
    TOOL_CALL_STARTED = "tool_call_started"
    TOOL_CALL_COMPLETED = "tool_call_completed"
    REQUEST_COMPLETED = "request_completed"
    REQUEST_FAILED = "request_failed"
    REQUEST_CANCELLED = "request_cancelled"

    SERVER_STATE_CHANGED = "server_state_changed"
    SERVER_LOAD_UPDATE = "server_load_update"
    CIRCUIT_TRIPPED = "circuit_tripped"
    CIRCUIT_CLOSED = "circuit_closed"
    MODEL_LOADING = "model_loading"
    MODEL_READY = "model_ready"


# ── Lightweight value objects passed to hooks ────────────────────────


@dataclass(frozen=True)
class ServerLoadSnapshot:
    """Point-in-time per-server load. ``cpu``/``mem``/``gpu`` are percents.

    ``queue_depth`` and ``active`` are optional because two distinct producers
    publish load updates: the health monitor (gauges only — both None) and
    the router/worker (queue + active count). The C# consumer ignores ``active``
    in load updates entirely — the in-flight set is the authoritative active
    count — so emitting it is informational.
    """

    server_id: int
    queue_depth: Optional[int] = None
    active: Optional[int] = None
    cpu_pct: Optional[float] = None
    mem_pct: Optional[float] = None
    gpu_pct: Optional[float] = None
    vram_mb: Optional[int] = None


# ── Observer protocol ────────────────────────────────────────────────


class RouterObserver(Protocol):
    """Every hook is optional via ``NullObserver`` defaults.

    Concrete observers should override the subset they care about. The
    router calls every hook regardless of implementation — observers
    that don't care should still inherit from ``NullObserver`` or
    implement a no-op to keep the call free.
    """

    async def on_request_queued(
        self,
        req: "RouterRequest",
        caller: str,
    ) -> None: ...

    async def on_request_chosen(
        self,
        req: "RouterRequest",
        worker: "QueuedServerWorker",
        queue_wait_ms: int,
    ) -> None: ...

    async def on_request_started(
        self,
        req: "RouterRequest",
        worker: "QueuedServerWorker",
    ) -> None: ...

    async def on_token_chunk(
        self,
        req_id: str,
        server_id: int,
        delta_tokens: int,
        phase: Literal["thinking", "output"],
        tps_inst: float,
    ) -> None: ...

    async def on_tool_call_started(
        self,
        req_id: str,
        server_id: int,
        tool_name: str,
        args_preview: str,
    ) -> None: ...

    async def on_tool_call_completed(
        self,
        req_id: str,
        server_id: int,
        tool_name: str,
        duration_ms: int,
        bytes_returned: int,
    ) -> None: ...

    async def on_request_completed(
        self,
        req: "RouterRequest",
        result: "RouterResult",
        worker: Optional["QueuedServerWorker"] = None,
    ) -> None: ...

    async def on_request_failed(
        self,
        req: "RouterRequest",
        error: "RouterError",
        worker: Optional["QueuedServerWorker"] = None,
    ) -> None: ...

    async def on_request_cancelled(
        self,
        req_id: str,
        server_id: Optional[int],
        reason: str,
        at_phase: str,
    ) -> None: ...

    async def on_server_state_changed(
        self,
        server_id: int,
        from_state: str,
        to_state: str,
    ) -> None: ...

    async def on_server_load(
        self,
        snapshot: ServerLoadSnapshot,
    ) -> None: ...

    async def on_circuit_event(
        self,
        server_id: int,
        kind: Literal["tripped", "closed"],
        detail: dict[str, Any],
    ) -> None: ...

    async def on_model_loading(
        self,
        server_id: int,
        model: str,
        eta_ms: Optional[int] = None,
    ) -> None: ...

    async def on_model_ready(
        self,
        server_id: int,
        model: str,
        load_ms: Optional[int] = None,
        loaded_ctx: Optional[int] = None,
    ) -> None: ...


# ── Default no-op observer ───────────────────────────────────────────


class NullObserver:
    """Every hook is a fast no-op so dispatch pays no cost when nothing
    is plugged in. ``RouterObserver`` Protocol check is structural — this
    class satisfies it without explicit subclassing.
    """

    async def on_request_queued(self, req, caller):  # type: ignore[no-untyped-def]
        return None

    async def on_request_chosen(self, req, worker, queue_wait_ms):  # type: ignore[no-untyped-def]
        return None

    async def on_request_started(self, req, worker):  # type: ignore[no-untyped-def]
        return None

    async def on_token_chunk(self, req_id, server_id, delta_tokens, phase, tps_inst):  # type: ignore[no-untyped-def]
        return None

    async def on_tool_call_started(self, req_id, server_id, tool_name, args_preview):  # type: ignore[no-untyped-def]
        return None

    async def on_tool_call_completed(self, req_id, server_id, tool_name, duration_ms, bytes_returned):  # type: ignore[no-untyped-def]
        return None

    async def on_request_completed(self, req, result, worker=None):  # type: ignore[no-untyped-def]
        return None

    async def on_request_failed(self, req, error, worker=None):  # type: ignore[no-untyped-def]
        return None

    async def on_request_cancelled(self, req_id, server_id, reason, at_phase):  # type: ignore[no-untyped-def]
        return None

    async def on_server_state_changed(self, server_id, from_state, to_state):  # type: ignore[no-untyped-def]
        return None

    async def on_server_load(self, snapshot):  # type: ignore[no-untyped-def]
        return None

    async def on_circuit_event(self, server_id, kind, detail):  # type: ignore[no-untyped-def]
        return None

    async def on_model_loading(self, server_id, model, eta_ms=None):  # type: ignore[no-untyped-def]
        return None

    async def on_model_ready(self, server_id, model, load_ms=None, loaded_ctx=None):  # type: ignore[no-untyped-def]
        return None


# ── In-memory observer for tests ─────────────────────────────────────


@dataclass
class CapturedEvent:
    kind: ActivityEventKind
    fields: dict[str, Any] = field(default_factory=dict)


class InMemoryObserver(NullObserver):
    """Captures every hook call to a bounded deque. For tests only.

    Use ``events`` for ordered assertion or ``of_kind()`` to filter.
    """

    def __init__(self, max_events: int = 1000) -> None:
        self.events: Deque[CapturedEvent] = deque(maxlen=max_events)

    def of_kind(self, kind: ActivityEventKind) -> list[CapturedEvent]:
        return [e for e in self.events if e.kind == kind]

    def _capture(self, kind: ActivityEventKind, **fields: Any) -> None:
        self.events.append(CapturedEvent(kind=kind, fields=fields))

    async def on_request_queued(self, req, caller):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.REQUEST_QUEUED,
            request_id=getattr(req, "correlation_id", None),
            op=getattr(req, "op_name", None),
            caller=caller,
        )

    async def on_request_chosen(self, req, worker, queue_wait_ms):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.REQUEST_CHOSEN,
            request_id=getattr(req, "correlation_id", None),
            server_id=getattr(worker, "server_id", None),
            queue_wait_ms=queue_wait_ms,
        )

    async def on_request_started(self, req, worker):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.REQUEST_STARTED,
            request_id=getattr(req, "correlation_id", None),
            server_id=getattr(worker, "server_id", None),
        )

    async def on_token_chunk(self, req_id, server_id, delta_tokens, phase, tps_inst):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.TOKEN_CHUNK,
            request_id=req_id,
            server_id=server_id,
            delta=delta_tokens,
            phase=phase,
            tps=tps_inst,
        )

    async def on_tool_call_started(self, req_id, server_id, tool_name, args_preview):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.TOOL_CALL_STARTED,
            request_id=req_id,
            server_id=server_id,
            tool=tool_name,
        )

    async def on_tool_call_completed(self, req_id, server_id, tool_name, duration_ms, bytes_returned):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.TOOL_CALL_COMPLETED,
            request_id=req_id,
            server_id=server_id,
            tool=tool_name,
            duration_ms=duration_ms,
        )

    async def on_request_completed(self, req, result, worker=None):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.REQUEST_COMPLETED,
            request_id=getattr(req, "correlation_id", None),
            server_id=getattr(worker, "server_id", None) if worker else None,
            success=getattr(result, "success", False),
        )

    async def on_request_failed(self, req, error, worker=None):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.REQUEST_FAILED,
            request_id=getattr(req, "correlation_id", None),
            error_kind=getattr(getattr(error, "kind", None), "name", None),
            message=getattr(error, "message", None),
        )

    async def on_request_cancelled(self, req_id, server_id, reason, at_phase):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.REQUEST_CANCELLED,
            request_id=req_id,
            server_id=server_id,
            reason=reason,
            at_phase=at_phase,
        )

    async def on_server_state_changed(self, server_id, from_state, to_state):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.SERVER_STATE_CHANGED,
            server_id=server_id,
            from_state=from_state,
            to_state=to_state,
        )

    async def on_server_load(self, snapshot):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.SERVER_LOAD_UPDATE,
            server_id=snapshot.server_id,
            queue_depth=snapshot.queue_depth,
            active=snapshot.active,
        )

    async def on_circuit_event(self, server_id, kind, detail):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.CIRCUIT_TRIPPED if kind == "tripped" else ActivityEventKind.CIRCUIT_CLOSED,
            server_id=server_id,
            detail=detail,
        )

    async def on_model_loading(self, server_id, model, eta_ms=None):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.MODEL_LOADING,
            server_id=server_id,
            model=model,
            eta_ms=eta_ms,
        )

    async def on_model_ready(self, server_id, model, load_ms=None, loaded_ctx=None):  # type: ignore[no-untyped-def]
        self._capture(
            ActivityEventKind.MODEL_READY,
            server_id=server_id,
            model=model,
            load_ms=load_ms,
            loaded_ctx=loaded_ctx,
        )


# ── Process-wide observer registry ───────────────────────────────────


_observer_singleton: RouterObserver = NullObserver()  # type: ignore[assignment]
_observer_lock = asyncio.Lock()


def get_observer() -> RouterObserver:
    """Return the currently installed observer.

    Always returns a usable observer (``NullObserver`` if nothing has
    been installed). Callers never need to null-check.
    """
    return _observer_singleton


def set_observer(observer: Optional[RouterObserver]) -> None:
    """Install ``observer`` as the process-wide router observer.

    Pass ``None`` to revert to ``NullObserver``. Called at startup from
    ``main.py``'s lifespan after Redis becomes available.
    """
    global _observer_singleton
    _observer_singleton = observer if observer is not None else NullObserver()  # type: ignore[assignment]
    logger.debug(
        "router observer installed: %s",
        type(_observer_singleton).__name__,
    )


__all__ = [
    "ActivityEventKind",
    "CapturedEvent",
    "InMemoryObserver",
    "NullObserver",
    "RouterObserver",
    "ServerLoadSnapshot",
    "get_observer",
    "set_observer",
]
