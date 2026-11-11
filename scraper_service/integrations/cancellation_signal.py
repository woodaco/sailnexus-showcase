"""Redis-backed cancellation-signal reader for the scraper orchestrator.

.NET writes `scraper:run:{run_id}:cancel_requested` when an operator
requests cancellation. The orchestrator polls this key per URL iteration
so Python can stop work promptly without an HTTP round-trip.
"""

from __future__ import annotations

import logging
from typing import Optional

import redis.asyncio as aioredis

logger = logging.getLogger(__name__)


class CancellationSignal:
    """Read-only view of the cancellation key set by the .NET master."""

    def __init__(self, redis_client: aioredis.Redis) -> None:
        self._redis = redis_client

    @staticmethod
    def _key(run_id: int) -> str:
        return f"scraper:run:{run_id}:cancel_requested"

    async def is_cancel_requested(self, run_id: int) -> bool:
        """Return True iff a cancellation has been requested for ``run_id``.

        Failure-tolerant: if Redis is unreachable we log and return False,
        since blocking the scrape on a transient Redis outage is worse
        than one extra loop iteration.
        """
        try:
            exists = await self._redis.exists(self._key(run_id))
            return bool(exists)
        except Exception:
            logger.warning(
                "Cancellation check failed for run_id=%s; treating as not cancelled",
                run_id,
                exc_info=True,
            )
            return False

    async def acknowledge(self, run_id: int) -> None:
        """Mark the cancel as acknowledged by Python (.NET observes the value)."""
        try:
            await self._redis.set(self._key(run_id), "ack", ex=86400)
        except Exception:
            logger.warning(
                "Cancellation acknowledge failed for run_id=%s",
                run_id,
                exc_info=True,
            )


_instance: Optional[CancellationSignal] = None


def get_cancellation_signal() -> Optional[CancellationSignal]:
    """Return the process-global cancellation signal, or None if uninitialized."""
    return _instance


def set_cancellation_signal(signal: CancellationSignal) -> None:
    global _instance
    _instance = signal
