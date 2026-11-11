"""
Enrichment Stream Consumer — Python side of the .NET ↔ Python enrichment
contract.

Consumes ``EnrichmentRequestPayload`` messages from the
``enrichment:requests`` Redis stream (group ``python-enricher``), dispatches
them to :func:`services.enrichment_service.handle`, and publishes
``EnrichmentResultPayload`` messages on ``enrichment:results`` (consumed by
.NET's ``EnrichmentResultsConsumer`` on group ``dotnet-enrichment``).

Malformed payloads that can't be parsed at all are forwarded to the DLQ
stream ``enrichment:results:dlq`` and acked so the group doesn't jam.

Contract constants live in this module and MUST match
``SailNexus/Services/Enrichment/EnrichmentStreams.cs``.

Reconnect / backoff policy
--------------------------
Transient ``redis.exceptions.ConnectionError`` and
``redis.exceptions.TimeoutError`` raised from ``XREADGROUP`` are caught
distinctly from generic exceptions: we log + sleep with exponential
backoff capped at :data:`_MAX_BACKOFF_S` seconds (1s → 2s → 4s → 8s →
16s → 30s, sticks at 30s thereafter) and resume the loop using the same
``redis`` client instance. We deliberately do NOT recreate the redis
client / connection pool here — the pool's own reconnect logic handles
socket re-establishment, so a new pool per retry would only churn
file descriptors. The backoff resets to 1s on the next successful
``XREADGROUP``. ``shutdown_event`` is honored during the backoff sleep
so a stop signal during an outage exits the loop promptly.
"""
from __future__ import annotations

import asyncio
import os
import socket
import time
from typing import Any, Dict, List, Optional, Tuple, cast

from prometheus_client import Counter
from pydantic import ValidationError
from redis import asyncio as aioredis
from redis.exceptions import ConnectionError as RedisConnectionError
from redis.exceptions import ResponseError
from redis.exceptions import TimeoutError as RedisTimeoutError

import structlog

logger = structlog.get_logger(__name__)
from models.enrichment_dtos import (
    EnrichmentOutcome,
    EnrichmentRequestPayload,
    EnrichmentResultPayload,
)
from services.enrichment_service import handle
from streams.idempotency import (
    begin as idem_begin,
    clear_attempts as idem_clear_attempts,
    increment_attempts as idem_increment_attempts,
    mark_done as idem_mark_done,
)


def _env_int(name: str, default: int) -> int:
    raw = os.environ.get(name)
    if not raw:
        return default
    try:
        parsed = int(raw)
        return parsed if parsed > 0 else default
    except ValueError:
        return default


# Max redeliveries before a persistently-failing message is routed to the
# DLQ stream and ACKed so it stops cycling through XAUTOCLAIM. Overridable
# via the ``ENRICHMENT_MAX_REDELIVERIES`` env var (config:
# ``enrichment.max_redeliveries``).
MAX_REDELIVERIES = _env_int("ENRICHMENT_MAX_REDELIVERIES", 5)

# Backwards-compatible alias for tests / call sites that referenced the
# original constant name. Both point at the same int.
MAX_ATTEMPTS = MAX_REDELIVERIES

# Prometheus counter — bumped exactly once per message that is routed to
# the DLQ stream. Labeled by terminal reason class so operators can
# distinguish "we got a malformed payload" from "we ran out of retries
# trying to publish a result" without parsing free-text reasons.
ENRICHMENT_DLQ_TOTAL = Counter(
    "enrichment_dlq_total",
    "Total enrichment messages routed to the DLQ stream.",
    labelnames=("error_class",),
)

# Stream contract constants — keep in sync with ``EnrichmentStreams.cs``.
REQUESTS_STREAM = "enrichment:requests"
RESULTS_STREAM = "enrichment:results"
DLQ_STREAM = "enrichment:results:dlq"
PYTHON_CONSUMER_GROUP = "python-enricher"
MAX_STREAM_LENGTH = 100_000

_BATCH_SIZE = 10
_BLOCK_MS = 2000

# Reconnect backoff bounds (see module docstring for full policy).
_INITIAL_BACKOFF_S = 1.0
_MAX_BACKOFF_S = 30.0
_BACKOFF_MULTIPLIER = 2.0


def _consumer_name() -> str:
    return f"{socket.gethostname()}-{os.getpid()}"


async def _ensure_group(redis: aioredis.Redis) -> None:
    """Create the consumer group with MKSTREAM if it doesn't exist."""
    try:
        await redis.xgroup_create(
            name=REQUESTS_STREAM,
            groupname=PYTHON_CONSUMER_GROUP,
            id="0",
            mkstream=True,
        )
        logger.info(
            "enrichment_stream.group_created",
            stream=REQUESTS_STREAM,
            group=PYTHON_CONSUMER_GROUP,
        )
    except ResponseError as exc:
        if "BUSYGROUP" not in str(exc):
            raise


def _decode(value: Any) -> str:
    if isinstance(value, bytes):
        return value.decode("utf-8", errors="replace")
    return str(value)


def _extract_payload(fields: Dict[Any, Any]) -> Optional[str]:
    for key, value in fields.items():
        if _decode(key) == "payload":
            return _decode(value)
    return None


async def _publish_result(
    redis: aioredis.Redis, result: EnrichmentResultPayload
) -> None:
    await redis.xadd(
        name=RESULTS_STREAM,
        fields={"payload": result.model_dump_json(by_alias=True)},
        maxlen=MAX_STREAM_LENGTH,
        approximate=True,
    )


# Redis key holding the unix-millis timestamp of the first time we saw
# this message id (used so the DLQ envelope can carry an accurate
# ``first_seen_at`` even after several XAUTOCLAIM redeliveries).
_FIRST_SEEN_TTL_SECONDS = 24 * 60 * 60


def _first_seen_key(msg_id: str) -> str:
    return f"enrichment:first_seen:{msg_id}"


async def _record_first_seen(redis: aioredis.Redis, msg_id: str) -> int:
    """Record the first-seen timestamp for ``msg_id`` if not already set.

    Returns the persisted first-seen timestamp (unix ms). Idempotent —
    re-running on later redeliveries returns the original timestamp.
    """
    key = _first_seen_key(msg_id)
    now_ms = int(time.time() * 1000)
    # SET NX so concurrent workers don't clobber an existing timestamp.
    acquired = await redis.set(
        key, str(now_ms), ex=_FIRST_SEEN_TTL_SECONDS, nx=True
    )
    if acquired:
        return now_ms
    existing = await redis.get(key)
    if existing is None:
        return now_ms
    decoded = (
        existing.decode("utf-8", errors="replace")
        if isinstance(existing, bytes)
        else str(existing)
    )
    try:
        return int(decoded)
    except ValueError:
        return now_ms


async def _clear_first_seen(redis: aioredis.Redis, msg_id: str) -> None:
    await redis.delete(_first_seen_key(msg_id))


async def _publish_dlq(
    redis: aioredis.Redis,
    raw_payload: str,
    reason: str,
    msg_id: str,
    *,
    error_class: str,
    attempts: int,
) -> None:
    """Publish a structured DLQ envelope and bump the dlq counter.

    Fields emitted:

    * ``payload``           — original raw message body (best-effort string)
    * ``reason``            — human-readable failure description
    * ``error_class``       — categorical reason (``parse_error``,
      ``missing_payload``, ``publish_failed``)
    * ``error_message``     — duplicate of ``reason`` under the name the
      backlog ticket / consumers expect
    * ``attempts``          — number of processing attempts before DLQ
    * ``first_seen_at``     — unix-millis timestamp of the first observation
      of this message id
    * ``original_stream``   — source stream the message arrived on
    * ``original_id``       — source stream message id
    * ``source_stream`` / ``source_id`` — back-compat aliases for
      ``original_stream`` / ``original_id`` (kept so existing
      ``test_enrichment_stream_consumer.test_malformed_payload_goes_to_dlq``
      and any downstream tooling continues to work).
    """
    first_seen_ms = await _record_first_seen(redis, msg_id)
    await redis.xadd(
        name=DLQ_STREAM,
        fields={
            "payload": raw_payload,
            "reason": reason,
            "error_class": error_class,
            "error_message": reason,
            "attempts": str(attempts),
            "first_seen_at": str(first_seen_ms),
            "original_stream": REQUESTS_STREAM,
            "original_id": msg_id,
            # Back-compat aliases (do not remove without a coordinated
            # consumer change).
            "source_stream": REQUESTS_STREAM,
            "source_id": msg_id,
        },
        maxlen=MAX_STREAM_LENGTH,
        approximate=True,
    )
    try:
        ENRICHMENT_DLQ_TOTAL.labels(error_class=error_class).inc()
    except Exception:  # noqa: BLE001
        # Metric bumps must never crash a DLQ publish — the message has
        # already been written, and operators get the structured log
        # line below for parity.
        logger.exception(
            "enrichment_stream.dlq_metric_failed",
            msg_id=msg_id,
            error_class=error_class,
        )
    logger.error(
        "enrichment_stream.dlq_publish",
        msg_id=msg_id,
        error_class=error_class,
        attempts=attempts,
        first_seen_at=first_seen_ms,
        reason=reason,
    )


def _error_result(
    request: Optional[EnrichmentRequestPayload],
    reason: str,
) -> Optional[EnrichmentResultPayload]:
    if request is None:
        return None
    return EnrichmentResultPayload(
        correlation_id=request.correlation_id,
        job_id=request.job_id,
        outcome=EnrichmentOutcome.Error,
        matches=[],
        failure_reason=reason,
    )


async def _handle_message(
    redis: aioredis.Redis,
    msg_id: str,
    fields: Dict[Any, Any],
) -> None:
    """Parse, dispatch, publish, and ack a single message.

    Never raises — all exceptions are converted into either a result with
    outcome=Error (if we have a correlation id) or a DLQ publish (if we
    don't).
    """
    idem_outcome = await idem_begin(redis, REQUESTS_STREAM, msg_id)
    if idem_outcome != "fresh":
        logger.info(
            "enrichment_stream.idempotent_skip",
            msg_id=msg_id,
            outcome=idem_outcome,
        )
        await redis.xack(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP, msg_id)
        return

    raw = _extract_payload(fields)
    if raw is None:
        logger.error("enrichment_stream.missing_payload", msg_id=msg_id)
        await _publish_dlq(
            redis,
            "",
            "missing payload field",
            msg_id,
            error_class="missing_payload",
            attempts=1,
        )
        await _clear_first_seen(redis, msg_id)
        await redis.xack(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP, msg_id)
        return

    try:
        request = EnrichmentRequestPayload.model_validate_json(raw)
    except ValidationError as exc:
        # Schema-violating / unparseable JSON is *not* retriable — every
        # redelivery will produce the same ValidationError. Route it
        # straight to DLQ on the first observation to keep the stream
        # moving. We still record first_seen / attempts for downstream
        # consumers that want to distinguish "instant DLQ" from "DLQ
        # after retries".
        logger.error(
            "enrichment_stream.invalid_payload",
            msg_id=msg_id,
            error=str(exc),
        )
        await _publish_dlq(
            redis,
            raw,
            f"validation error: {exc}",
            msg_id,
            error_class="parse_error",
            attempts=1,
        )
        await _clear_first_seen(redis, msg_id)
        await redis.xack(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP, msg_id)
        return

    try:
        result = await handle(request)
    except Exception as exc:  # noqa: BLE001 — last-chance safety net
        logger.exception(
            "enrichment_stream.handler_exception",
            msg_id=msg_id,
            correlation_id=request.correlation_id,
        )
        fallback = _error_result(request, f"handler crashed: {exc}")
        assert fallback is not None
        result = fallback

    # Stamp first-seen on the first delivery — `_publish_dlq` will reuse
    # this timestamp if we later route to DLQ, so an operator sees how
    # long the message has been stuck in the redelivery loop.
    await _record_first_seen(redis, msg_id)

    try:
        await _publish_result(redis, result)
    except Exception as exc:  # noqa: BLE001
        logger.exception(
            "enrichment_stream.publish_failed",
            msg_id=msg_id,
            correlation_id=request.correlation_id,
        )
        attempts = await idem_increment_attempts(redis, msg_id)
        if attempts >= MAX_REDELIVERIES:
            await _publish_dlq(
                redis,
                raw,
                f"max attempts exceeded ({attempts}): publish failed: {exc}",
                msg_id,
                error_class="publish_failed",
                attempts=attempts,
            )
            await idem_clear_attempts(redis, msg_id)
            await _clear_first_seen(redis, msg_id)
            await idem_mark_done(redis, REQUESTS_STREAM, msg_id)
            await redis.xack(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP, msg_id)
            return
        # Below the cap: deliberately do NOT ack so the pending entry
        # can be retried. The idempotency key remains at "in_progress";
        # XAUTOCLAIM-driven redelivery to another worker will see it and
        # skip, while this worker's next attempt (after the publish
        # failure recovers) is also gated. The .NET-side AUTOCLAIM
        # threshold owns recovery.
        return

    await idem_clear_attempts(redis, msg_id)
    await _clear_first_seen(redis, msg_id)
    await idem_mark_done(redis, REQUESTS_STREAM, msg_id)
    await redis.xack(REQUESTS_STREAM, PYTHON_CONSUMER_GROUP, msg_id)


async def _read_batch(
    redis: aioredis.Redis, consumer: str
) -> List[Tuple[str, Dict[Any, Any]]]:
    """XREADGROUP one batch. Returns a flat list of (id, fields)."""
    # block<=0 means "don't send BLOCK" (non-blocking poll). In prod we
    # always block for _BLOCK_MS so XREADGROUP wakes on new data. In
    # tests against fakeredis (whose async socket deadlocks when BLOCK
    # is set) we patch _BLOCK_MS to 0 to take the non-blocking path.
    kwargs: Dict[str, Any] = dict(
        groupname=PYTHON_CONSUMER_GROUP,
        consumername=consumer,
        streams={REQUESTS_STREAM: ">"},
        count=_BATCH_SIZE,
    )
    if _BLOCK_MS > 0:
        kwargs["block"] = _BLOCK_MS
    response = await redis.xreadgroup(**kwargs)
    if not response:
        return []
    out: List[Tuple[str, Dict[Any, Any]]] = []
    for _stream, entries in response:
        for entry in entries:
            msg_id, fields = entry
            out.append((_decode(msg_id), cast(Dict[Any, Any], fields)))
    return out


async def run(
    redis: aioredis.Redis,
    shutdown_event: asyncio.Event,
) -> None:
    """Main consumer loop.

    Exits cleanly when ``shutdown_event`` is set, including mid-XREADGROUP
    (because ``block`` returns after ``_BLOCK_MS`` and we re-check the
    event each iteration).
    """
    consumer = _consumer_name()
    logger.info(
        "enrichment_stream.starting",
        stream=REQUESTS_STREAM,
        group=PYTHON_CONSUMER_GROUP,
        consumer=consumer,
    )

    # _ensure_group must also tolerate Redis being down at startup —
    # back off using the same policy as the main read loop instead of
    # crashing the consumer task.
    backoff_s = _INITIAL_BACKOFF_S
    while not shutdown_event.is_set():
        try:
            await _ensure_group(redis)
            break
        except (RedisConnectionError, RedisTimeoutError) as exc:
            logger.warning(
                "enrichment_stream.ensure_group_redis_down",
                error=str(exc),
                backoff_s=backoff_s,
            )
            try:
                await asyncio.wait_for(
                    shutdown_event.wait(), timeout=backoff_s
                )
            except asyncio.TimeoutError:
                pass
            backoff_s = min(
                backoff_s * _BACKOFF_MULTIPLIER, _MAX_BACKOFF_S
            )

    backoff_s = _INITIAL_BACKOFF_S
    while not shutdown_event.is_set():
        try:
            batch = await _read_batch(redis, consumer)
            # Successful read — reset backoff for the next outage.
            backoff_s = _INITIAL_BACKOFF_S
        except (RedisConnectionError, RedisTimeoutError) as exc:
            # Transient Redis disconnect: log distinctly, back off, and
            # keep looping on the SAME redis client (its pool handles
            # reconnect). Do not crash the consumer task.
            logger.warning(
                "enrichment_stream.redis_connection_error",
                error=str(exc),
                error_type=type(exc).__name__,
                backoff_s=backoff_s,
            )
            try:
                await asyncio.wait_for(
                    shutdown_event.wait(), timeout=backoff_s
                )
            except asyncio.TimeoutError:
                pass
            backoff_s = min(
                backoff_s * _BACKOFF_MULTIPLIER, _MAX_BACKOFF_S
            )
            continue
        except Exception:  # noqa: BLE001
            logger.exception("enrichment_stream.read_failed")
            # Back off briefly so a broken Redis doesn't spin us hot.
            try:
                await asyncio.wait_for(
                    shutdown_event.wait(), timeout=1.0
                )
            except asyncio.TimeoutError:
                pass
            continue

        for msg_id, fields in batch:
            if shutdown_event.is_set():
                break
            try:
                await _handle_message(redis, msg_id, fields)
            except (RedisConnectionError, RedisTimeoutError) as exc:
                # Per-message Redis disconnect (e.g. mid-XACK / mid-XADD).
                # Bail out of the batch loop and let the outer loop's
                # backoff handle reconnection. The message stays in
                # PEL so XAUTOCLAIM or the next XREADGROUP will redeliver.
                logger.warning(
                    "enrichment_stream.redis_connection_error_in_handler",
                    msg_id=msg_id,
                    error=str(exc),
                    error_type=type(exc).__name__,
                )
                break

        # In non-blocking mode (tests), yield to avoid pegging the loop
        # when the stream is idle. In prod mode (_BLOCK_MS > 0)
        # XREADGROUP itself provides the wait, so this is a no-op tick.
        if _BLOCK_MS <= 0 and not batch:
            try:
                await asyncio.wait_for(
                    shutdown_event.wait(), timeout=0.01
                )
            except asyncio.TimeoutError:
                pass

    logger.info("enrichment_stream.stopped", consumer=consumer)
