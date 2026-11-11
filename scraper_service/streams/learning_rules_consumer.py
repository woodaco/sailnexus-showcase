"""Python-side consumer for the ``scraper:learning_rules`` stream.

.NET is the canonical writer of ``rule_deactivated`` and
``rule_metric_updated`` envelopes (the
:class:`~services.AdaptiveLearning.AdaptiveLearningOptimizer` publishes
them after every recompute). Python subscribes through its own consumer
group (``python-rules-mirror``) so the local
:class:`extraction.adaptive_rules_cache.AdaptiveRulesCache` can drop
affected entries the moment .NET decides the rule has changed — no TTL
wait, no HTTP poll.

Why a second consumer group?

The .NET side already has ``sailnexus-backend`` consuming the same
stream (it materializes rules into the DB). Each group reads
independently, so Python sees every envelope without racing .NET for
acknowledgements.

Failure policy
--------------
Cache invalidation is best-effort. A failed parse / unknown kind is
logged and ACKed (we don't want to jam the group because of a single
bad envelope). Redis connection failures back off with the same policy
as :mod:`streams.enrichment_stream_consumer`.
"""

from __future__ import annotations

import asyncio
import os
import socket
from typing import Any, Dict, List, Optional, Tuple, cast

import structlog
from pydantic import ValidationError
from redis import asyncio as aioredis
from redis.exceptions import ConnectionError as RedisConnectionError
from redis.exceptions import ResponseError
from redis.exceptions import TimeoutError as RedisTimeoutError

from extraction.adaptive_rules_cache import get_adaptive_rules_cache
from streams.schemas import (
    LearningRuleDeactivatedPayload,
    LearningRuleMetricUpdatedPayload,
)
from streams.stream_constants import STREAM_LEARNING_RULES

logger = structlog.get_logger(__name__)


CONSUMER_GROUP = "python-rules-mirror"
_BATCH_SIZE = 25
_BLOCK_MS = 5_000

_INITIAL_BACKOFF_S = 1.0
_MAX_BACKOFF_S = 30.0
_BACKOFF_MULTIPLIER = 2.0


def _consumer_name() -> str:
    return f"{socket.gethostname()}-{os.getpid()}"


def _decode(value: Any) -> str:
    if isinstance(value, bytes):
        return value.decode("utf-8", errors="replace")
    return str(value)


def _extract_envelope(fields: Dict[Any, Any]) -> Optional[Dict[str, str]]:
    """Return the envelope as a string-keyed dict.

    The .NET writer emits ``kind`` + ``payload`` (JSON string) + other
    bookkeeping fields. We only care about ``kind`` and ``payload``.
    """
    out: Dict[str, str] = {}
    for key, value in fields.items():
        out[_decode(key)] = _decode(value)
    return out or None


async def _ensure_group(redis: aioredis.Redis) -> None:
    """Create the consumer group with MKSTREAM if it doesn't exist."""
    try:
        await redis.xgroup_create(
            name=STREAM_LEARNING_RULES,
            groupname=CONSUMER_GROUP,
            id="0",
            mkstream=True,
        )
        logger.info(
            "learning_rules_consumer.group_created",
            stream=STREAM_LEARNING_RULES,
            group=CONSUMER_GROUP,
        )
    except ResponseError as exc:
        if "BUSYGROUP" not in str(exc):
            raise


async def _handle_envelope(envelope: Dict[str, str], msg_id: str) -> None:
    """Apply one envelope to the local rule cache."""
    kind = envelope.get("kind", "").strip().lower()
    payload_raw = envelope.get("payload", "")
    if not kind or not payload_raw:
        logger.debug("learning_rules_consumer.skipped_empty", msg_id=msg_id)
        return

    cache = get_adaptive_rules_cache()

    try:
        if kind == "rule_deactivated":
            payload = LearningRuleDeactivatedPayload.model_validate_json(payload_raw)
            touched = cache.invalidate_rule(payload.source_rule_id)
            logger.info(
                "learning_rules_consumer.deactivated",
                source_rule_id=payload.source_rule_id,
                touched_shards=touched,
                reason=payload.reason,
            )
        elif kind == "rule_metric_updated":
            payload = LearningRuleMetricUpdatedPayload.model_validate_json(payload_raw)
            # Drop the cached copy so the next get_rules_for_field lookup
            # re-fetches from .NET with the new metrics. Cheaper than
            # patching the in-memory entry — refresh latency is bounded
            # by the runtime-TTL anyway.
            touched = cache.invalidate_rule(payload.source_rule_id)
            logger.debug(
                "learning_rules_consumer.metric_updated",
                source_rule_id=payload.source_rule_id,
                touched_shards=touched,
            )
        else:
            # rule_proposed / rule_applied are .NET-bound only — Python
            # does not consume them. Silently ACK.
            logger.debug("learning_rules_consumer.ignored_kind", kind=kind, msg_id=msg_id)
    except ValidationError as exc:
        logger.warning(
            "learning_rules_consumer.invalid_envelope",
            kind=kind,
            msg_id=msg_id,
            error=str(exc),
        )


async def _read_batch(
    redis: aioredis.Redis, consumer: str
) -> List[Tuple[str, Dict[Any, Any]]]:
    kwargs: Dict[str, Any] = dict(
        groupname=CONSUMER_GROUP,
        consumername=consumer,
        streams={STREAM_LEARNING_RULES: ">"},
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


async def run(redis: aioredis.Redis, shutdown_event: asyncio.Event) -> None:
    """Main consumer loop. Exits cleanly when ``shutdown_event`` is set."""
    consumer = _consumer_name()
    logger.info(
        "learning_rules_consumer.starting",
        stream=STREAM_LEARNING_RULES,
        group=CONSUMER_GROUP,
        consumer=consumer,
    )

    # Tolerate Redis being down at startup with the same backoff policy
    # as the main loop.
    backoff_s = _INITIAL_BACKOFF_S
    while not shutdown_event.is_set():
        try:
            await _ensure_group(redis)
            break
        except (RedisConnectionError, RedisTimeoutError) as exc:
            logger.warning(
                "learning_rules_consumer.group_init_backoff",
                error=str(exc),
                backoff_s=backoff_s,
            )
            try:
                await asyncio.wait_for(shutdown_event.wait(), timeout=backoff_s)
                return
            except asyncio.TimeoutError:
                pass
            backoff_s = min(_MAX_BACKOFF_S, backoff_s * _BACKOFF_MULTIPLIER)

    backoff_s = _INITIAL_BACKOFF_S
    while not shutdown_event.is_set():
        try:
            batch = await _read_batch(redis, consumer)
            backoff_s = _INITIAL_BACKOFF_S  # Reset on successful read.
        except (RedisConnectionError, RedisTimeoutError) as exc:
            logger.warning(
                "learning_rules_consumer.read_backoff",
                error=str(exc),
                backoff_s=backoff_s,
            )
            try:
                await asyncio.wait_for(shutdown_event.wait(), timeout=backoff_s)
                return
            except asyncio.TimeoutError:
                pass
            backoff_s = min(_MAX_BACKOFF_S, backoff_s * _BACKOFF_MULTIPLIER)
            continue
        except Exception:
            logger.exception("learning_rules_consumer.read_failed")
            try:
                await asyncio.wait_for(shutdown_event.wait(), timeout=backoff_s)
                return
            except asyncio.TimeoutError:
                pass
            backoff_s = min(_MAX_BACKOFF_S, backoff_s * _BACKOFF_MULTIPLIER)
            continue

        for msg_id, fields in batch:
            envelope = _extract_envelope(fields)
            if envelope is not None:
                try:
                    await _handle_envelope(envelope, msg_id)
                except Exception:
                    # Cache invalidation is best-effort; never block the
                    # group on an unexpected handler error.
                    logger.exception(
                        "learning_rules_consumer.handler_failed",
                        msg_id=msg_id,
                    )
            try:
                await redis.xack(STREAM_LEARNING_RULES, CONSUMER_GROUP, msg_id)
            except Exception:
                logger.exception(
                    "learning_rules_consumer.ack_failed",
                    msg_id=msg_id,
                )

    logger.info("learning_rules_consumer.stopped")
