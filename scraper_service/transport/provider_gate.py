"""``ProviderGate`` — the cloud realization of :class:`ConcurrencyGate`.

Composes, in order:
  1. ``ProviderRateLimiter`` — RPM/TPM admission (proactive burst smoothing).
  2. ``asyncio.Semaphore`` — instantaneous concurrency ceiling.
  3. ``CloudRetryPolicy`` — 429/Retry-After/5xx backoff (reactive).

One gate per provider. The concurrency ceiling comes from the provider's
``max_concurrent_requests`` when set, else is derived from RPM (capped), else a
safe default — so a 50-100-wide fan-out can never fire 100 simultaneous HTTP
requests at a provider regardless of config completeness.
"""

from __future__ import annotations

import asyncio
import logging
from typing import Any, Awaitable, Callable, Optional, TypeVar

from transport.cloud_retry import CloudRetryPolicy
from transport.concurrency import ConcurrencyGate
from transport.provider_rate_limiter import ProviderRateLimiter

logger = logging.getLogger(__name__)

T = TypeVar("T")

# Bounds for the concurrency ceiling when we have to derive it.
_DEFAULT_CONCURRENCY = 8
_MAX_DERIVED_CONCURRENCY = 32


def derive_max_concurrent(
    explicit: Optional[int], rpm: Optional[int]
) -> int:
    """Pick an instantaneous concurrency ceiling for a provider."""
    if explicit and explicit > 0:
        return explicit
    if rpm and rpm > 0:
        # Roughly one in-flight per second of the per-minute budget, bounded.
        return max(4, min(rpm // 60 or 4, _MAX_DERIVED_CONCURRENCY))
    return _DEFAULT_CONCURRENCY


class ProviderGate(ConcurrencyGate):
    def __init__(
        self,
        *,
        provider_id: Any,
        max_concurrent: int,
        rate_limiter: Optional[ProviderRateLimiter] = None,
        retry: Optional[CloudRetryPolicy] = None,
    ) -> None:
        self.provider_id = provider_id
        self.max_concurrent = max(1, max_concurrent)
        self._sem = asyncio.Semaphore(self.max_concurrent)
        self._rate_limiter = rate_limiter
        self._retry = retry or CloudRetryPolicy()

    @classmethod
    def from_config(cls, config: Any, *, retry: Optional[CloudRetryPolicy] = None) -> "ProviderGate":
        rpm = getattr(config, "rate_limit_rpm", None)
        tpm = getattr(config, "rate_limit_tpm", None)
        explicit = getattr(config, "max_concurrent_requests", None)
        max_retries = getattr(config, "max_retries", 3) or 3
        limiter = ProviderRateLimiter(rpm, tpm)
        return cls(
            provider_id=getattr(config, "id", None),
            max_concurrent=derive_max_concurrent(explicit, rpm),
            rate_limiter=limiter if limiter.active else None,
            retry=retry or CloudRetryPolicy(max_retries=max_retries),
        )

    async def run(
        self,
        call: Callable[[], Awaitable[T]],
        *,
        est_tokens: int = 0,
        deadline_s: Optional[float] = None,
    ) -> T:
        if self._rate_limiter is not None:
            await self._rate_limiter.admit(est_tokens)
        async with self._sem:
            return await self._retry.execute(
                call, deadline_s=deadline_s, label=f"provider:{self.provider_id}"
            )


__all__ = ["ProviderGate", "derive_max_concurrent"]
