"""Per-provider RPM/TPM admission control via token buckets.

A wide concurrent fan-out to a cloud provider would otherwise fire all requests
at once and eat a wall of 429s. These buckets *proactively* smooth the burst
across the minute so we stay under the provider's requests-per-minute and
tokens-per-minute budgets; the retry policy (``cloud_retry``) is the reactive
backstop when the provider 429s anyway (e.g. shared org limits).

In-process (per worker process). Multi-process deployments over-admit slightly —
the retry/backoff absorbs the overflow. A Redis-backed bucket (mirroring
``distributed_semaphore``) is the cross-process hardening follow-up.

``rate_limit_rpm``/``rate_limit_tpm`` are nullable per provider; when both are
None the limiter is a pass-through (today's behavior — no admission delay).
"""

from __future__ import annotations

import asyncio
import time
from typing import Optional


class TokenBucket:
    """Classic token bucket: ``capacity`` tokens, refilling ``rate``/sec."""

    def __init__(self, rate_per_sec: float, capacity: float) -> None:
        self.rate = max(1e-9, rate_per_sec)
        self.capacity = max(1.0, capacity)
        self._tokens = self.capacity
        self._last = time.monotonic()
        self._lock = asyncio.Lock()

    async def acquire(self, n: float) -> None:
        # A single request larger than the whole bucket is admitted at full
        # cost rather than deadlocking forever.
        need = min(float(n), self.capacity)
        while True:
            async with self._lock:
                now = time.monotonic()
                self._tokens = min(
                    self.capacity, self._tokens + (now - self._last) * self.rate
                )
                self._last = now
                if self._tokens >= need:
                    self._tokens -= need
                    return
                deficit = need - self._tokens
                wait = deficit / self.rate
            await asyncio.sleep(min(max(wait, 0.005), 1.0))


class ProviderRateLimiter:
    """RPM + TPM admission for one provider. No-op when neither is configured."""

    def __init__(self, rpm: Optional[int], tpm: Optional[int]) -> None:
        self._rpm = TokenBucket(rpm / 60.0, rpm) if rpm and rpm > 0 else None
        self._tpm = TokenBucket(tpm / 60.0, tpm) if tpm and tpm > 0 else None

    @property
    def active(self) -> bool:
        return self._rpm is not None or self._tpm is not None

    async def admit(self, est_tokens: int) -> None:
        """Block until one request + ``est_tokens`` fit the per-minute budgets."""
        if self._rpm is not None:
            await self._rpm.acquire(1)
        if self._tpm is not None and est_tokens > 0:
            await self._tpm.acquire(est_tokens)


__all__ = ["TokenBucket", "ProviderRateLimiter"]
