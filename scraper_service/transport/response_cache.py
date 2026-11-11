"""Key-based response cache used by ``CachingMiddleware``.

A dict + asyncio.Lock + TTL store. The middleware calls
:meth:`get_by_key` / :meth:`set_by_key` with pre-computed hashes that
include model + messages + response_format, so identical prompts with
different models do not collide.
"""

from __future__ import annotations

import asyncio
import logging
import time
from dataclasses import dataclass
from typing import Any, Dict, Optional

logger = logging.getLogger(__name__)

# Cache TTLs (seconds) keyed by operation_type. Used as DEFAULT_TTLS
# values and referenced from middleware via the public dict.
_TTL_30_MINUTES = 1800.0
_TTL_2_HOURS = 7200.0
_TTL_1_HOUR = 3600.0
_TTL_NEVER_CACHE = 0.0

# Default capacity of the singleton ResponseCache.
DEFAULT_MAX_ENTRIES = 1000

# Multiplier converting a [0, 1] ratio into a percentage for stats display.
_PERCENT_MULTIPLIER = 100.0


@dataclass
class _CacheEntry:
    value: Any
    expires_at: float


class ResponseCache:
    """Key-based TTL cache with simple LRU eviction.

    Thread-safe via ``asyncio.Lock``. Not model-aware by itself —
    the middleware is responsible for including ``model`` in the key
    hash. This cache is a dumb key-value store.
    """

    DEFAULT_TTLS: Dict[str, float] = {
        "default": _TTL_30_MINUTES,
        "generate": _TTL_30_MINUTES,
        "chat": _TTL_30_MINUTES,
        "embed": _TTL_2_HOURS,            # embeddings are deterministic
        "vision_analysis": _TTL_1_HOUR,
        "model_lab_eval": _TTL_NEVER_CACHE,  # Model Lab needs fresh measurements
    }

    def __init__(self, max_entries: int = DEFAULT_MAX_ENTRIES) -> None:
        self._cache: Dict[str, _CacheEntry] = {}
        self._lock = asyncio.Lock()
        self._max_entries = max_entries
        self._hits = 0
        self._misses = 0

    async def get_by_key(self, key: str) -> Optional[Any]:
        """Return the cached value for *key*, or None if missing/expired."""
        async with self._lock:
            entry = self._cache.get(key)
            if entry is None:
                self._misses += 1
                return None
            if entry.expires_at < time.monotonic():
                del self._cache[key]
                self._misses += 1
                return None
            self._hits += 1
            return entry.value

    async def set_by_key(
        self,
        key: str,
        value: Any,
        ttl_seconds: Optional[float] = None,
    ) -> None:
        """Store *value* under *key* with the given TTL.

        A TTL of 0 or negative skips caching entirely — this is how
        ``operation_type="model_lab_eval"`` opts out of caching for
        fresh measurements.
        """
        if ttl_seconds is not None and ttl_seconds <= 0:
            return
        ttl = ttl_seconds if ttl_seconds is not None else self.DEFAULT_TTLS["default"]

        async with self._lock:
            if len(self._cache) >= self._max_entries and key not in self._cache:
                try:
                    oldest = next(iter(self._cache))
                    del self._cache[oldest]
                except StopIteration:
                    pass

            self._cache[key] = _CacheEntry(
                value=value,
                expires_at=time.monotonic() + ttl,
            )

    async def clear(self) -> int:
        """Empty the cache. Returns the number of entries removed."""
        async with self._lock:
            count = len(self._cache)
            self._cache.clear()
            return count

    async def get_statistics(self) -> Dict[str, Any]:
        """Return hit/miss/size stats."""
        async with self._lock:
            total = self._hits + self._misses
            return {
                "hits": self._hits,
                "misses": self._misses,
                "total_requests": total,
                "hit_rate_percent": (self._hits / total * _PERCENT_MULTIPLIER) if total else 0.0,
                "current_entries": len(self._cache),
                "max_entries": self._max_entries,
            }


_cache_singleton: Optional[ResponseCache] = None


def get_response_cache() -> ResponseCache:
    """Return the process-wide response cache."""
    global _cache_singleton
    if _cache_singleton is None:
        _cache_singleton = ResponseCache()
        logger.info(
            "Transport response cache initialized (max_entries=%d)",
            DEFAULT_MAX_ENTRIES,
        )
    return _cache_singleton


__all__ = [
    "ResponseCache",
    "get_response_cache",
]
