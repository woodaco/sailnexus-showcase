"""Retry policy for cloud-provider calls — 429/5xx aware, Retry-After honoring.

Cloud providers return failures in-band as an ``LlmResponse``/``EmbeddingResponse``
with ``success=False`` (they don't raise), carrying ``http_status`` and
``retry_after_seconds`` when the server supplied them. This policy retries the
*transient* ones (429, 5xx, connect/timeout) with Retry-After-or-exponential
backoff + jitter, and returns *hard* failures (400/401/403/404/422, model-not-found,
context-too-large) immediately so the composite chain can fail over without delay.

Used by :class:`transport.provider_gate.ProviderGate`. Independent of any provider.
"""

from __future__ import annotations

import asyncio
import logging
import random
import time
from dataclasses import dataclass
from typing import Awaitable, Callable, Optional, TypeVar

from transport.router.error_classification import (
    _TRANSIENT_STATUS,
    is_hard_error,
    is_transient_error,
)

logger = logging.getLogger(__name__)

T = TypeVar("T")

# HTTP statuses that are the caller's fault — never worth retrying.
_HARD_STATUS = {400, 401, 403, 404, 422}


@dataclass
class CloudRetryPolicy:
    max_retries: int = 3
    base_backoff: float = 1.0
    max_backoff: float = 30.0
    jitter: float = 0.2

    async def execute(
        self,
        call: Callable[[], Awaitable[T]],
        *,
        deadline_s: Optional[float] = None,
        label: str = "cloud",
    ) -> T:
        """Run ``call``, retrying transient failures within ``deadline_s``."""
        start = time.monotonic()
        attempt = 0
        while True:
            try:
                resp = await call()
            except asyncio.CancelledError:
                raise
            except Exception as exc:  # transport-level (connect/timeout) error
                if attempt >= self.max_retries or is_hard_error(str(exc)):
                    raise
                if not await self._wait_before_retry(
                    start, attempt, None, deadline_s, label, str(exc)
                ):
                    raise
                attempt += 1
                continue

            if getattr(resp, "success", True):
                return resp

            # In-band failure response.
            status = getattr(resp, "http_status", None)
            err = getattr(resp, "error", "") or ""
            retry_after = getattr(resp, "retry_after_seconds", None)

            hard = (status in _HARD_STATUS) or is_hard_error(err)
            transient = (status in _TRANSIENT_STATUS) or (
                status is None and is_transient_error(err)
            )
            if hard or not transient or attempt >= self.max_retries:
                return resp  # give up — caller fails over to next chain entry

            if not await self._wait_before_retry(
                start, attempt, retry_after, deadline_s, label, err
            ):
                return resp
            attempt += 1

    def _backoff(self, attempt: int, retry_after: Optional[float]) -> float:
        if retry_after is not None and retry_after >= 0:
            base = retry_after
        else:
            base = min(self.base_backoff * (2 ** attempt), self.max_backoff)
        # ±jitter to de-synchronize a wide fan-out that all 429'd together.
        return max(0.0, base + base * self.jitter * (random.random() * 2 - 1))

    async def _wait_before_retry(
        self,
        start: float,
        attempt: int,
        retry_after: Optional[float],
        deadline_s: Optional[float],
        label: str,
        reason: str,
    ) -> bool:
        """Sleep the backoff and return True, or return False if a retry would
        exceed the deadline (caller then gives up)."""
        delay = self._backoff(attempt, retry_after)
        if deadline_s is not None:
            elapsed = time.monotonic() - start
            if elapsed + delay >= deadline_s:
                logger.warning(
                    "[cloud-retry] %s: not retrying — backoff %.1fs would exceed "
                    "remaining deadline %.1fs (reason=%s)",
                    label, delay, max(0.0, deadline_s - elapsed), reason[:120],
                )
                return False
        logger.info(
            "[cloud-retry] %s: transient failure, retry %d/%d in %.1fs (reason=%s)",
            label, attempt + 1, self.max_retries, delay, reason[:120],
        )
        await asyncio.sleep(delay)
        return True


__all__ = ["CloudRetryPolicy"]
