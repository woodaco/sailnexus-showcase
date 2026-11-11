"""Redis-backed mid-stream cancellation signal for LLM requests.

The .NET ``LlmActivityController.Cancel`` endpoint writes
``llm:cancel:{request_id}`` (TTL 5min) when an operator clicks "cancel"
on an in-flight request in the LLM activity dashboard. The router's
worker polls this key just before kicking off the HTTP call and
abandons the request when the flag is set, emitting a
``request_cancelled`` event back through the activity stream.

Pattern mirrors ``integrations.cancellation_signal.CancellationSignal``
exactly — same lifecycle, same failure-tolerance, no new dependencies.
"""

from __future__ import annotations

import logging
from typing import Optional

import redis.asyncio as aioredis

logger = logging.getLogger(__name__)

KEY_PREFIX = "llm:cancel:"


class LlmCancellationSignal:
    """Read-only view of the per-request LLM cancellation flag set by .NET."""

    def __init__(self, redis_client: aioredis.Redis) -> None:
        self._redis = redis_client

    @staticmethod
    def _key(request_id: str) -> str:
        return f"{KEY_PREFIX}{request_id}"

    async def is_cancel_requested(self, request_id: Optional[str]) -> bool:
        """Return True iff a cancellation has been requested for ``request_id``.

        Failure-tolerant: Redis unreachable → log and return False. Blocking
        a request on a transient Redis outage is worse than running it to
        completion when nobody asked for cancel.
        """
        if not request_id:
            return False
        try:
            exists = await self._redis.exists(self._key(request_id))
            return bool(exists)
        except Exception:
            logger.debug(
                "LLM cancellation check failed for request_id=%s; treating as not cancelled",
                request_id,
                exc_info=True,
            )
            return False

    async def clear(self, request_id: str) -> None:
        """Best-effort delete of the cancel flag after acknowledgement."""
        try:
            await self._redis.delete(self._key(request_id))
        except Exception:
            logger.debug(
                "LLM cancellation clear failed for request_id=%s",
                request_id,
                exc_info=True,
            )


_instance: Optional[LlmCancellationSignal] = None


def get_llm_cancellation_signal() -> Optional[LlmCancellationSignal]:
    """Return the process-global signal, or None if uninitialized."""
    return _instance


def set_llm_cancellation_signal(signal: Optional[LlmCancellationSignal]) -> None:
    global _instance
    _instance = signal


__all__ = [
    "KEY_PREFIX",
    "LlmCancellationSignal",
    "get_llm_cancellation_signal",
    "set_llm_cancellation_signal",
]
