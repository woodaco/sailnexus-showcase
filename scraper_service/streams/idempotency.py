"""
Redis-backed idempotency helper for stream consumers.

Mirrors the .NET ``IScraperIdempotencyService`` contract used on the
non-enrichment streams: a per-(stream, message-id) key tracks whether a
message has already been processed (or is currently being processed) so
that XAUTOCLAIM redeliveries — or worker restart re-reads — do not run
the handler twice and emit duplicate downstream side-effects.

Two markers are stored:

* ``"in_progress"`` — set via ``SET NX`` at the start of processing.
* ``"done"`` — written after a successful run.

Callers should:

1. Call :func:`begin` before handling a message. If it returns
   ``"skip_done"`` or ``"skip_in_progress"`` the message has already
   been (or is being) handled and the caller should ACK and move on
   without re-running side-effects.
2. On successful processing, call :func:`mark_done`.
3. On exception, do nothing — the ``in_progress`` marker carries the
   key's full TTL but the message stays pending in the consumer group
   until XAUTOCLAIM hands it to another worker, at which point that
   worker will see ``in_progress`` and skip. The .NET-side
   ``maxTimeout`` / AUTOCLAIM threshold is the authoritative recovery
   path; we simply refuse to double-process.
"""
from __future__ import annotations

from typing import Literal

from redis import asyncio as aioredis

# 24h — matches the TTL used by the .NET-side idempotency service.
IDEMPOTENCY_TTL_SECONDS = 24 * 60 * 60

_MARKER_IN_PROGRESS = "in_progress"
_MARKER_DONE = "done"

BeginOutcome = Literal["fresh", "skip_done", "skip_in_progress"]


def _key(stream: str, msg_id: str) -> str:
    return f"enrichment:idem:{stream}:{msg_id}"


async def begin(
    redis: aioredis.Redis, stream: str, msg_id: str
) -> BeginOutcome:
    """Reserve the idempotency key for processing.

    Returns ``"fresh"`` if the caller now owns processing, or
    ``"skip_done"`` / ``"skip_in_progress"`` if a prior worker has
    already handled (or is handling) this message.
    """
    key = _key(stream, msg_id)
    acquired = await redis.set(
        key,
        _MARKER_IN_PROGRESS,
        ex=IDEMPOTENCY_TTL_SECONDS,
        nx=True,
    )
    if acquired:
        return "fresh"

    existing = await redis.get(key)
    decoded = (
        existing.decode("utf-8", errors="replace")
        if isinstance(existing, bytes)
        else (existing or "")
    )
    if decoded == _MARKER_DONE:
        return "skip_done"
    return "skip_in_progress"


async def mark_done(
    redis: aioredis.Redis, stream: str, msg_id: str
) -> None:
    """Promote the key to the terminal-success marker."""
    await redis.set(
        _key(stream, msg_id),
        _MARKER_DONE,
        ex=IDEMPOTENCY_TTL_SECONDS,
    )


# --- Attempt counter (for DLQ routing of persistently-failing messages) ---

# 24h TTL — matches the idempotency TTL above. Long enough to cover any
# realistic XAUTOCLAIM redelivery loop, short enough that stale counters
# don't accumulate forever.
ATTEMPTS_TTL_SECONDS = 24 * 60 * 60


def _attempts_key(msg_id: str) -> str:
    return f"enrichment:attempts:{msg_id}"


async def increment_attempts(
    redis: aioredis.Redis, msg_id: str
) -> int:
    """Increment the per-message attempt counter and return the new value.

    The key is created on first INCR with a 24h TTL. Subsequent INCRs
    leave the existing TTL untouched, which is what we want — the
    counter expires relative to the *first* failure, not the most
    recent one.
    """
    key = _attempts_key(msg_id)
    value = await redis.incr(key)
    if value == 1:
        await redis.expire(key, ATTEMPTS_TTL_SECONDS)
    return int(value)


async def clear_attempts(
    redis: aioredis.Redis, msg_id: str
) -> None:
    """Drop the attempt counter (after DLQ routing or terminal success)."""
    await redis.delete(_attempts_key(msg_id))
