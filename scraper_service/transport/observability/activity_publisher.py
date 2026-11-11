"""RedisStreamObserver — production observer for the LLM activity stream.

Publishes every router/worker lifecycle event to the ``llm:activity``
Redis stream with ``XADD MAXLEN ~ 50000``. The .NET
``LlmActivityStreamConsumerService`` reads via ``XREADGROUP`` from the
``dotnet-llm-activity`` group.

Wire shape — every message has the same fields:

* ``v`` — schema version (``"1"`` today)
* ``id`` — ULID, idempotency key
* ``ts_ns`` — monotonic publish timestamp
* ``occurred_at`` — ISO-8601 UTC wall clock
* ``kind`` — one of ``ActivityEventKind``
* ``server_id`` — owning LlmServer id (``""`` for global events)
* ``request_id`` — correlation id (``""`` for non-request events)
* ``payload`` — kind-specific JSON object (serialized string)

Design notes:

* Hook calls return as soon as the event is enqueued on an internal
  bounded ``asyncio.Queue``. A single drainer task does the XADD.
* Drop policy is **drop oldest**: when the queue is full, the
  drainer logs once per 1000-event-drop window and the new event
  replaces the oldest pending. Token-chunk events are the highest
  volume and the least essential individual event, so losing a few
  under pressure is acceptable. Lifecycle events (queued/started/
  completed/failed) are pre-prioritized into a separate small queue
  that's drained first.
* Redis failures never crash. The drainer logs and continues.
"""

from __future__ import annotations

import asyncio
import json
import logging
import time
import uuid
from collections import deque
from dataclasses import asdict
from datetime import datetime, timezone
from typing import Any, Deque, Literal, Optional, TYPE_CHECKING

import redis.asyncio as aioredis

from .router_observer import (
    ActivityEventKind,
    NullObserver,
    ServerLoadSnapshot,
)

if TYPE_CHECKING:
    from transport.queued_server_worker import QueuedServerWorker
    from transport.router_request import RouterError, RouterRequest, RouterResult

logger = logging.getLogger(__name__)

STREAM_NAME = "llm:activity"
CONSUMER_GROUP = "dotnet-llm-activity"
MAXLEN = 50_000
SCHEMA_VERSION = "1"

# Hot path event types — drained before any token-chunk backlog.
_HIGH_PRIORITY = frozenset({
    ActivityEventKind.REQUEST_QUEUED,
    ActivityEventKind.REQUEST_CHOSEN,
    ActivityEventKind.REQUEST_STARTED,
    ActivityEventKind.REQUEST_COMPLETED,
    ActivityEventKind.REQUEST_FAILED,
    ActivityEventKind.REQUEST_CANCELLED,
    ActivityEventKind.SERVER_STATE_CHANGED,
    ActivityEventKind.CIRCUIT_TRIPPED,
    ActivityEventKind.CIRCUIT_CLOSED,
    ActivityEventKind.MODEL_LOADING,
    ActivityEventKind.MODEL_READY,
})


# W4-17: enforce GUID at publisher.
# The .NET LlmRequestLog.RequestId column is a Guid; the consumer used to
# tolerate non-GUID values by synthesising a random Guid on persist, but
# that throws away correlation. Coerce here instead: emit a deterministic
# UUIDv5 over the original string so the same correlation id always maps
# to the same GUID, and stash the raw value in payload.correlation_id so
# downstream consumers can still trace back.
_REQUEST_ID_NAMESPACE = uuid.UUID("c2cd6f1c-2ad7-4b1d-bf64-37cba9a6c8a8")


def _normalize_request_id(request_id: Optional[str]) -> str:
    """Return a GUID string (canonical hyphenated form) or "" for empty input.

    Behavior:
    - None / "" → ""  (non-request event, e.g. server-state changes)
    - Parseable UUID → canonical lowercase hyphenated form
    - Anything else → UUIDv5(_REQUEST_ID_NAMESPACE, raw) (deterministic)
    """
    if not request_id:
        return ""
    try:
        return str(uuid.UUID(request_id))
    except (ValueError, AttributeError, TypeError):
        return str(uuid.uuid5(_REQUEST_ID_NAMESPACE, str(request_id)))


def _build_payload_with_correlation(
    payload: Optional[dict[str, Any]],
    raw_request_id: Optional[str],
    normalized_request_id: str,
) -> str:
    """Serialise payload, injecting correlation_id when the raw id was non-GUID.

    Preserves any existing payload.correlation_id (caller knows best).
    Adds the raw originating id only when normalization actually changed
    the value, so audit trails can still cross-reference the originating
    subsystem's request id.
    """
    out = dict(payload or {})
    if (
        raw_request_id
        and raw_request_id != normalized_request_id
        and "correlation_id" not in out
    ):
        out["correlation_id"] = raw_request_id
    return json.dumps(out, default=_json_default)


class RedisStreamObserver(NullObserver):
    """Bounded fan-out from router hooks → Redis stream → .NET consumer.

    Subclasses ``NullObserver`` so unimplemented hooks remain free.
    Every implemented hook calls ``_enqueue`` which returns immediately
    (microseconds) and lets the drainer absorb the I/O.
    """

    def __init__(
        self,
        redis_client: aioredis.Redis,
        max_queue: int = 5000,
        max_priority_queue: int = 1000,
    ) -> None:
        self._redis = redis_client
        self._queue: Deque[dict[str, str]] = deque(maxlen=max_queue)
        self._priority_queue: Deque[dict[str, str]] = deque(
            maxlen=max_priority_queue
        )
        self._wake = asyncio.Event()
        self._stop = asyncio.Event()
        self._task: Optional[asyncio.Task[None]] = None
        self._dropped_count = 0
        self._last_drop_log_ns = 0

    # ── lifecycle ────────────────────────────────────────────────

    async def start(self) -> None:
        """Ensure the consumer group exists and start the drainer.

        Idempotent — calling multiple times is safe.
        """
        if self._task is not None and not self._task.done():
            return
        try:
            await self._redis.xgroup_create(
                name=STREAM_NAME,
                groupname=CONSUMER_GROUP,
                id="0",
                mkstream=True,
            )
            logger.info(
                "Created Redis consumer group '%s' on stream '%s'",
                CONSUMER_GROUP, STREAM_NAME,
            )
        except aioredis.ResponseError as exc:
            if "BUSYGROUP" not in str(exc):
                logger.warning("xgroup_create failed: %s", exc)

        self._stop.clear()
        loop = asyncio.get_event_loop()
        self._task = loop.create_task(self._drain(), name="RedisStreamObserver.drain")
        logger.info("RedisStreamObserver started (stream=%s, maxlen=%d)", STREAM_NAME, MAXLEN)

    async def stop(self) -> None:
        """Stop the drainer and best-effort flush remaining events."""
        self._stop.set()
        self._wake.set()
        if self._task is not None:
            try:
                await asyncio.wait_for(self._task, timeout=3.0)
            except (asyncio.TimeoutError, asyncio.CancelledError):
                if not self._task.done():
                    self._task.cancel()
        self._task = None
        # Best-effort terminal flush.
        try:
            while self._priority_queue:
                fields = self._priority_queue.popleft()
                await self._xadd_one(fields)
            while self._queue:
                fields = self._queue.popleft()
                await self._xadd_one(fields)
        except Exception:
            logger.debug("terminal flush failed", exc_info=True)

    # ── enqueue ──────────────────────────────────────────────────

    def _enqueue(
        self,
        kind: ActivityEventKind,
        *,
        server_id: Optional[int] = None,
        request_id: Optional[str] = None,
        payload: Optional[dict[str, Any]] = None,
    ) -> None:
        """Build envelope + enqueue. Never raises, never blocks."""
        try:
            normalized_request_id = _normalize_request_id(request_id)
            fields: dict[str, str] = {
                "v": SCHEMA_VERSION,
                "id": uuid.uuid4().hex,
                "ts_ns": str(time.monotonic_ns()),
                "occurred_at": datetime.now(timezone.utc).isoformat(),
                "kind": kind.value,
                "server_id": str(server_id) if server_id is not None else "",
                "request_id": normalized_request_id,
                "payload": _build_payload_with_correlation(
                    payload, request_id, normalized_request_id
                ),
            }
        except Exception:
            logger.debug("activity event build failed", exc_info=True)
            return

        target = self._priority_queue if kind in _HIGH_PRIORITY else self._queue
        if len(target) >= target.maxlen:  # type: ignore[arg-type]
            self._dropped_count += 1
            self._maybe_log_drops()
        target.append(fields)
        self._wake.set()

    def _maybe_log_drops(self) -> None:
        now_ns = time.monotonic_ns()
        # 5s rate-limited WRN — never more than once per 5s no matter the drop rate
        if now_ns - self._last_drop_log_ns < 5_000_000_000:
            return
        self._last_drop_log_ns = now_ns
        logger.warning(
            "RedisStreamObserver: dropped %d events total (queue full)",
            self._dropped_count,
        )

    # ── drainer ──────────────────────────────────────────────────

    async def _drain(self) -> None:
        try:
            while not self._stop.is_set():
                if not self._priority_queue and not self._queue:
                    try:
                        await asyncio.wait_for(self._wake.wait(), timeout=1.0)
                    except asyncio.TimeoutError:
                        continue
                    self._wake.clear()

                # Drain priority first, then bulk, in batches of up to 64.
                batch: list[dict[str, str]] = []
                while self._priority_queue and len(batch) < 64:
                    batch.append(self._priority_queue.popleft())
                while self._queue and len(batch) < 64:
                    batch.append(self._queue.popleft())

                if not batch:
                    continue

                for fields in batch:
                    await self._xadd_one(fields)
        except asyncio.CancelledError:
            return
        except Exception:
            logger.exception("RedisStreamObserver drainer crashed")

    async def _xadd_one(self, fields: dict[str, str]) -> None:
        try:
            await self._redis.xadd(
                name=STREAM_NAME,
                fields=fields,  # type: ignore[arg-type]
                maxlen=MAXLEN,
                approximate=True,
            )
        except Exception:
            # Don't spam — debug log only.
            logger.debug("XADD failed for %s", fields.get("kind"), exc_info=True)

    # ── hooks ────────────────────────────────────────────────────

    async def on_request_queued(self, req, caller):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.REQUEST_QUEUED,
            request_id=getattr(req, "correlation_id", None),
            payload={
                "op": getattr(req, "op_name", None),
                "capability": _enum_name(getattr(req, "capability", None)),
                "priority": _enum_name(getattr(req, "priority", None)),
                "model_hint": getattr(req, "model_hint", None),
                "caller": caller,
                "raw_content_tokens": getattr(req, "raw_content_tokens", 0),
            },
        )

    async def on_request_chosen(self, req, worker, queue_wait_ms):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.REQUEST_CHOSEN,
            server_id=_safe_server_id(worker),
            request_id=getattr(req, "correlation_id", None),
            payload={
                "server_name": getattr(worker, "name", None),
                "queue_wait_ms": queue_wait_ms,
            },
        )

    async def on_request_started(self, req, worker):  # type: ignore[no-untyped-def]
        payload_obj = getattr(req, "payload", None)
        prompt_preview: Optional[str] = None
        try:
            messages = getattr(payload_obj, "messages", None)
            if messages:
                last = messages[-1] if isinstance(messages, list) else None
                if last:
                    content = last.get("content") if isinstance(last, dict) else getattr(last, "content", None)
                    if isinstance(content, str):
                        prompt_preview = content[:200]
        except Exception:
            prompt_preview = None

        self._enqueue(
            ActivityEventKind.REQUEST_STARTED,
            server_id=_safe_server_id(worker),
            request_id=getattr(req, "correlation_id", None),
            payload={
                "model": getattr(payload_obj, "model", None) or getattr(req, "model_hint", None),
                "max_tokens": getattr(payload_obj, "max_tokens", None),
                "temperature": getattr(payload_obj, "temperature", None),
                "prompt_preview": prompt_preview,
            },
        )

    async def on_token_chunk(self, req_id, server_id, delta_tokens, phase, tps_inst):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.TOKEN_CHUNK,
            server_id=server_id,
            request_id=req_id,
            payload={
                "delta": delta_tokens,
                "phase": phase,
                "tps_inst": round(tps_inst, 2),
            },
        )

    async def on_tool_call_started(self, req_id, server_id, tool_name, args_preview):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.TOOL_CALL_STARTED,
            server_id=server_id,
            request_id=req_id,
            payload={
                "tool": tool_name,
                "args_preview": (args_preview or "")[:200],
            },
        )

    async def on_tool_call_completed(self, req_id, server_id, tool_name, duration_ms, bytes_returned):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.TOOL_CALL_COMPLETED,
            server_id=server_id,
            request_id=req_id,
            payload={
                "tool": tool_name,
                "duration_ms": duration_ms,
                "bytes_returned": bytes_returned,
            },
        )

    async def on_request_completed(self, req, result, worker=None):  # type: ignore[no-untyped-def]
        response = getattr(result, "response", None)
        metadata = getattr(response, "metadata", None) or {}
        usage = getattr(response, "usage", None)
        prompt_tokens = getattr(usage, "prompt_tokens", None) if usage else None
        completion_tokens = getattr(usage, "completion_tokens", None) if usage else None
        total_tokens = getattr(usage, "total_tokens", None) if usage else None

        response_text = getattr(response, "text", None) or getattr(response, "content", None)
        response_preview = response_text[:200] if isinstance(response_text, str) else None

        # ``op`` and ``model`` MUST be on every terminal payload — the
        # .NET ``LlmActivityStreamConsumerService.PersistTerminalAsync``
        # defaults missing op to "generate" and missing model to "",
        # which produces unfilterable rows in the admin UI with a fake
        # operation type. The values are available on every RouterRequest.
        payload_obj = getattr(req, "payload", None)
        op_name = getattr(req, "op_name", None) or getattr(payload_obj, "operation_type", None)
        model_name = getattr(payload_obj, "model", None) or getattr(req, "model_hint", None)

        self._enqueue(
            ActivityEventKind.REQUEST_COMPLETED,
            server_id=_safe_server_id(worker),
            request_id=getattr(req, "correlation_id", None),
            payload={
                "op": op_name,
                "model": model_name,
                "success": getattr(result, "success", False),
                "total_ms": getattr(result, "execute_ms", None),
                "queue_wait_ms": getattr(result, "queue_wait_ms", None),
                "prompt_tokens": prompt_tokens,
                "completion_tokens": completion_tokens,
                "total_tokens": total_tokens,
                "response_preview": response_preview,
                "router_chosen_workers": metadata.get("router_chosen_workers"),
                "router_failover_count": metadata.get("router_failover_count"),
            },
        )

    async def on_request_failed(self, req, error, worker=None):  # type: ignore[no-untyped-def]
        payload_obj = getattr(req, "payload", None)
        op_name = getattr(req, "op_name", None) or getattr(payload_obj, "operation_type", None)
        model_name = getattr(payload_obj, "model", None) or getattr(req, "model_hint", None)
        self._enqueue(
            ActivityEventKind.REQUEST_FAILED,
            server_id=_safe_server_id(worker),
            request_id=getattr(req, "correlation_id", None),
            payload={
                "op": op_name,
                "model": model_name,
                "kind": _enum_name(getattr(error, "kind", None)),
                "message": getattr(error, "message", None),
                "tried_workers": list(getattr(error, "tried_workers", []) or []),
                "last_status_code": getattr(error, "last_status_code", None),
            },
        )

    async def on_request_cancelled(self, req_id, server_id, reason, at_phase):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.REQUEST_CANCELLED,
            server_id=server_id,
            request_id=req_id,
            payload={"reason": reason, "at_phase": at_phase},
        )

    async def on_server_state_changed(self, server_id, from_state, to_state):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.SERVER_STATE_CHANGED,
            server_id=server_id,
            payload={"from": from_state, "to": to_state},
        )

    async def on_server_load(self, snapshot):  # type: ignore[no-untyped-def]
        # ServerLoadSnapshot dataclass.
        try:
            payload = asdict(snapshot) if isinstance(snapshot, ServerLoadSnapshot) else dict(snapshot)
        except Exception:
            payload = {}
        sid = payload.pop("server_id", None)
        self._enqueue(
            ActivityEventKind.SERVER_LOAD_UPDATE,
            server_id=sid,
            payload=payload,
        )

    async def on_circuit_event(self, server_id, kind, detail):  # type: ignore[no-untyped-def]
        evt = (
            ActivityEventKind.CIRCUIT_TRIPPED
            if kind == "tripped"
            else ActivityEventKind.CIRCUIT_CLOSED
        )
        self._enqueue(evt, server_id=server_id, payload=dict(detail or {}))

    async def on_model_loading(self, server_id, model, eta_ms=None):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.MODEL_LOADING,
            server_id=server_id,
            payload={"model": model, "eta_ms": eta_ms},
        )

    async def on_model_ready(self, server_id, model, load_ms=None, loaded_ctx=None):  # type: ignore[no-untyped-def]
        self._enqueue(
            ActivityEventKind.MODEL_READY,
            server_id=server_id,
            payload={
                "model": model,
                "load_ms": load_ms,
                "loaded_ctx": loaded_ctx,
            },
        )


# ── helpers ──────────────────────────────────────────────────────────


def _safe_server_id(worker: Any) -> Optional[int]:
    if worker is None:
        return None
    try:
        return int(getattr(worker, "server_id", 0)) or None
    except (TypeError, ValueError):
        return None


def _enum_name(value: Any) -> Optional[str]:
    if value is None:
        return None
    name = getattr(value, "name", None)
    if name:
        return name
    return str(value)


def _json_default(o: Any) -> Any:
    """Last-resort JSON serializer for unexpected payload types."""
    if isinstance(o, (set, frozenset)):
        return list(o)
    try:
        return str(o)
    except Exception:
        return None


__all__ = [
    "CONSUMER_GROUP",
    "MAXLEN",
    "RedisStreamObserver",
    "STREAM_NAME",
]
