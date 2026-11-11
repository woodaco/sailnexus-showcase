"""
Per-domain rate limiter.

The legacy pipeline had no per-domain throttling — MAX_CONCURRENT_SCRAPERS
(default 10) meant 10 parallel requests against the same origin from the
same residential IP. The stealthiest fingerprint in the world can't hide
from "10 requests in 200 ms from one host." This module fixes that with:

1. A per-domain asyncio.Semaphore capping concurrent in-flight requests.
2. A per-domain "last request at" timestamp plus jittered min/max delays
 so consecutive requests to the same domain are naturally spaced.

All three values (max_concurrent, min_delay, max_delay) are pulled from
AntiBotConfig so they can be tuned per deployment without a code change.

Usage::

 async with rate_limiter.acquire(domain):
 result = await fetch(url)
"""
from __future__ import annotations

import asyncio
import logging
import random
import time
from contextlib import asynccontextmanager
from dataclasses import dataclass, field
from typing import AsyncIterator, Dict

logger = logging.getLogger(__name__)


@dataclass
class _DomainBucket:
    """Per-domain state: concurrency semaphore + last-request timestamp.

    The lock protects `last_request_at` so two coroutines entering the
    critical section at the same moment can't both read the stale value
    and violate the min-delay guarantee.
    """
    semaphore: asyncio.Semaphore
    last_request_at: float = 0.0
    lock: asyncio.Lock = field(default_factory=asyncio.Lock)


class RateLimiter:
    """Per-domain concurrency + delay limiter.

    Semantics:
    - At most `max_concurrent_per_domain` requests in-flight per domain.
    - Between consecutive requests to the same domain, sleep at least
    `random.uniform(min_delay_ms, max_delay_ms)` milliseconds.
    - Different domains never block each other.
    """

    def __init__(
        self,
        min_delay_ms: int,
        max_delay_ms: int,
        max_concurrent_per_domain: int,
    ) -> None:
        if min_delay_ms < 0:
            raise ValueError("min_delay_ms must be >= 0")
        if max_delay_ms < min_delay_ms:
            raise ValueError("max_delay_ms must be >= min_delay_ms")
        if max_concurrent_per_domain < 1:
            raise ValueError("max_concurrent_per_domain must be >= 1")

        self._min_delay = min_delay_ms / 1000.0
        self._max_delay = max_delay_ms / 1000.0
        self._max_concurrent = max_concurrent_per_domain

        self._buckets: Dict[str, _DomainBucket] = {}
        self._registry_lock = asyncio.Lock()

    @classmethod
    def from_config(cls, config) -> "RateLimiter":
        """Construct from an AntiBotConfig instance."""
        return cls(
            min_delay_ms=config.rate_limit_min_delay_ms,
            max_delay_ms=config.rate_limit_max_delay_ms,
            max_concurrent_per_domain=config.rate_limit_max_concurrent_per_domain,
        )

    async def _get_bucket(self, domain: str) -> _DomainBucket:
        normalized = domain.strip().lower()
        existing = self._buckets.get(normalized)
        if existing is not None:
            return existing

        async with self._registry_lock:
            existing = self._buckets.get(normalized)
            if existing is not None:
                return existing
            bucket = _DomainBucket(semaphore=asyncio.Semaphore(self._max_concurrent))
            self._buckets[normalized] = bucket
            return bucket

    @asynccontextmanager
    async def acquire(self, domain: str) -> AsyncIterator[None]:
        """Acquire a slot for `domain`, sleeping as needed to honor the
        min-delay between consecutive requests.

        Use as an async context manager so the semaphore is released
        on both success and exception paths.
        """
        bucket = await self._get_bucket(domain)

        await bucket.semaphore.acquire()
        try:
            # Sleep (if necessary) to honor the min-delay between consecutive
            # requests to this domain. Computed under lock so parallel
            # waiters don't all stampede on the same cleared timestamp.
            async with bucket.lock:
                now = time.monotonic()
                elapsed = now - bucket.last_request_at
                required = self._random_delay()
                if elapsed < required:
                    sleep_for = required - elapsed
                    logger.debug(
                        f"RateLimiter[{domain}] sleeping {sleep_for*1000:.0f}ms before next request"
                    )
                    await asyncio.sleep(sleep_for)
                bucket.last_request_at = time.monotonic()

            yield
        finally:
            bucket.semaphore.release()

    def _random_delay(self) -> float:
        if self._max_delay == self._min_delay:
            return self._min_delay
        return random.uniform(self._min_delay, self._max_delay)

    def active_domains(self) -> int:
        return len(self._buckets)

    def snapshot(self) -> Dict[str, Dict[str, float]]:
        """Observability snapshot — per-domain last-request timestamp and
        available semaphore slots."""
        now = time.monotonic()
        return {
            domain: {
                "last_request_age_s": max(0.0, now - bucket.last_request_at),
                "slots_available": bucket.semaphore._value,  # type: ignore[attr-defined]
                "slots_total": self._max_concurrent,
            }
            for domain, bucket in self._buckets.items()
        }
