"""
Domain strategy learner — Layer 1 / Layer 2 adaptive decision cache.

Layer 1 — does this domain need FlareSolverr at all?
 True = domain has Cloudflare/anti-bot, skip direct HTTP
 False = domain works with direct HTTP, skip FlareSolverr
 None = unknown, will be probed on first request

Layer 2 — if FlareSolverr is needed, does it need a proxy?
 True = proxy IP worked
 False = direct (no proxy) worked from FlareSolverr's egress
 None = unknown

State lives in two places:
 1. In-memory dict (fast path, 1h TTL per entry)
 2..NET backend DomainStrategyCaches table (persistence across
 cold starts, 24h TTL)

On proxy rotation, ProxyService calls `clear_for_proxy(proxy_id)` so a
stale "direct works" flag learned under IP A doesn't override a fresh
probe from IP B (which may have a different reputation).
"""
from __future__ import annotations

import asyncio
import logging
import time
from dataclasses import dataclass, field
from datetime import datetime
from typing import Any, Dict, Optional
from urllib.parse import urlparse

logger = logging.getLogger(__name__)


@dataclass
class DomainStrategy:
    """In-memory learned strategy for a single domain."""
    domain: str
    needs_flaresolverr: Optional[bool] = None
    use_proxy: Optional[bool] = None
    last_proxy_id: Optional[int] = None
    success_count: int = 0
    failure_count: int = 0
    last_success_at: float = field(default_factory=time.time)
    updated_at: float = field(default_factory=time.time)

    def is_fresh(self, ttl_seconds: int) -> bool:
        return (time.time() - self.updated_at) < ttl_seconds

    def to_snapshot(self) -> dict:
        return {
            "domain": self.domain,
            "needs_flaresolverr": self.needs_flaresolverr,
            "use_proxy": self.use_proxy,
            "last_proxy_id": self.last_proxy_id,
            "success_count": self.success_count,
            "failure_count": self.failure_count,
            "last_success_at": self.last_success_at,
            "updated_at": self.updated_at,
        }


class StrategyLearner:
    """Per-domain learned fetch strategy cache.

    The learner is:
    - In-memory primary (dict protected by a single asyncio.Lock)
    - Persistence-backed via an optional backend client — if
    `aspnet_client` is supplied, successes are upserted to
    DomainStrategyCaches in the .NET backend so learnings survive
    cold starts. Failures are aggregated locally and flushed
    alongside successes to avoid chattering.

    TTL is checked on read — stale entries behave as "unknown" and
    trigger a re-probe.
    """

    def __init__(
        self,
        ttl_seconds: int = 3600,
        aspnet_client: Optional[Any] = None,
    ) -> None:
        self._ttl = ttl_seconds
        self._aspnet_client = aspnet_client
        self._cache: Dict[str, DomainStrategy] = {}
        self._lock = asyncio.Lock()
        # Hold strong refs to fire-and-forget persist tasks so the event
        # loop's weak-ref doesn't GC them mid-write. Erasing a learner
        # write would lose adaptive-learning cold-start state.
        self._background_tasks: set[asyncio.Task] = set()

    @classmethod
    def from_config(cls, config, aspnet_client: Optional[Any] = None) -> "StrategyLearner":
        return cls(
            ttl_seconds=config.strategy_learner_ttl_seconds,
            aspnet_client=aspnet_client,
        )

    # -- Read ----------------------------------------------------------------

    async def get(self, url_or_domain: str) -> Optional[DomainStrategy]:
        """Get the learned strategy for a domain, or None if unknown/stale."""
        domain = self._normalize(url_or_domain)
        if not domain:
            return None

        async with self._lock:
            entry = self._cache.get(domain)
            if entry is None:
                return None
            if not entry.is_fresh(self._ttl):
                return None
            return entry

    async def needs_flaresolverr(self, url_or_domain: str) -> Optional[bool]:
        """Layer 1 query. Returns None if unknown."""
        entry = await self.get(url_or_domain)
        return entry.needs_flaresolverr if entry else None

    async def should_use_proxy(self, url_or_domain: str) -> Optional[bool]:
        """Layer 2 query. Returns None if unknown."""
        entry = await self.get(url_or_domain)
        return entry.use_proxy if entry else None

    # -- Write ---------------------------------------------------------------

    async def record_success(
        self,
        url_or_domain: str,
        needs_flaresolverr: Optional[bool] = None,
        use_proxy: Optional[bool] = None,
        proxy_id: Optional[int] = None,
    ) -> None:
        """Record a successful fetch and the strategy that worked."""
        domain = self._normalize(url_or_domain)
        if not domain:
            return

        async with self._lock:
            entry = self._cache.get(domain) or DomainStrategy(domain=domain)
            if needs_flaresolverr is not None:
                entry.needs_flaresolverr = needs_flaresolverr
            if use_proxy is not None:
                entry.use_proxy = use_proxy
            if proxy_id is not None:
                entry.last_proxy_id = proxy_id
            entry.success_count += 1
            entry.last_success_at = time.time()
            entry.updated_at = time.time()
            self._cache[domain] = entry

        logger.info(
            f"StrategyLearner[{domain}] success "
            f"needs_fs={needs_flaresolverr} use_proxy={use_proxy} "
            f"total_successes={entry.success_count}"
        )

        # Fire-and-forget persist to backend — never block the fetch on this.
        if self._aspnet_client is not None:
            t = asyncio.create_task(
                self._persist(
                    domain=domain,
                    needs_flaresolverr=needs_flaresolverr,
                    use_proxy=use_proxy,
                    proxy_id=proxy_id,
                    success=True,
                )
            )
            self._background_tasks.add(t)
            t.add_done_callback(self._background_tasks.discard)

    async def record_failure(
        self,
        url_or_domain: str,
        needs_flaresolverr: Optional[bool] = None,
        use_proxy: Optional[bool] = None,
        proxy_id: Optional[int] = None,
    ) -> None:
        """Record a failed fetch. Failure doesn't flip the learned flags —
        a transient failure shouldn't erase what we know — but the counter
        bump lets observability surface "this domain is misbehaving."
        """
        domain = self._normalize(url_or_domain)
        if not domain:
            return

        async with self._lock:
            entry = self._cache.get(domain) or DomainStrategy(domain=domain)
            entry.failure_count += 1
            entry.updated_at = time.time()
            self._cache[domain] = entry

        if self._aspnet_client is not None:
            t = asyncio.create_task(
                self._persist(
                    domain=domain,
                    needs_flaresolverr=needs_flaresolverr,
                    use_proxy=use_proxy,
                    proxy_id=proxy_id,
                    success=False,
                )
            )
            self._background_tasks.add(t)
            t.add_done_callback(self._background_tasks.discard)

    # -- Invalidation --------------------------------------------------------

    async def forget(self, domain: str) -> bool:
        """W4-20: drop the strategy entry for a single domain.

        Public counterpart to ``clear_all`` / ``clear_for_proxy``. Callers
        used to reach into ``_lock``/``_cache`` directly (anti-bot reset
        API) to do this — they should call this method instead.

        Returns True if an entry existed and was removed, False otherwise.
        """
        if not domain:
            return False
        normalized = domain.strip().lower()
        if normalized.startswith("www."):
            normalized = normalized[4:]
        async with self._lock:
            existed = normalized in self._cache
            self._cache.pop(normalized, None)
        if existed:
            logger.info(f"StrategyLearner forgot domain={normalized}")
        return existed

    async def clear_for_proxy(self, proxy_id: int) -> int:
        """Remove all entries learned under `proxy_id`. Called by
        ProxyService on rotation."""
        if proxy_id is None:
            return 0
        async with self._lock:
            to_remove = [d for d, e in self._cache.items() if e.last_proxy_id == proxy_id]
            for d in to_remove:
                del self._cache[d]
        if to_remove:
            logger.info(f"StrategyLearner cleared {len(to_remove)} entries for proxy_id={proxy_id}")
        return len(to_remove)

    async def clear_all(self) -> int:
        async with self._lock:
            count = len(self._cache)
            self._cache.clear()
        if count:
            logger.info(f"StrategyLearner cleared all {count} entries")
        return count

    # -- Persistence ---------------------------------------------------------

    async def preload_from_backend(self) -> int:
        """Warm the in-memory cache from the persisted table. Called
        during service startup so cold starts don't re-probe every
        domain we already know."""
        if self._aspnet_client is None:
            return 0
        try:
            entries = await self._aspnet_client.get_domain_strategies()
        except Exception as e:
            logger.warning(f"StrategyLearner preload failed (non-fatal): {e}")
            return 0

        loaded = 0
        async with self._lock:
            for raw in entries or []:
                try:
                    domain = (raw.get("domain") or "").strip().lower()
                    if not domain:
                        continue
                    entry = DomainStrategy(
                        domain=domain,
                        needs_flaresolverr=raw.get("needsFlareSolverr"),
                        use_proxy=raw.get("useProxy"),
                        last_proxy_id=raw.get("lastProxyId"),
                        success_count=int(raw.get("successCount", 0)),
                        failure_count=int(raw.get("failureCount", 0)),
                        last_success_at=_parse_timestamp(raw.get("lastSuccessAt")),
                        updated_at=_parse_timestamp(raw.get("updatedAt")),
                    )
                    self._cache[domain] = entry
                    loaded += 1
                except Exception as e:
                    logger.warning(f"Skipped malformed learner row: {e}")

        logger.info(f"StrategyLearner preloaded {loaded} entries from backend")
        return loaded

    async def _persist(
        self,
        domain: str,
        needs_flaresolverr: Optional[bool],
        use_proxy: Optional[bool],
        proxy_id: Optional[int],
        success: bool,
    ) -> None:
        try:
            await self._aspnet_client.upsert_domain_strategy(
                domain=domain,
                needs_flaresolverr=needs_flaresolverr,
                use_proxy=use_proxy,
                last_proxy_id=proxy_id,
                success=success,
            )
        except Exception as e:
            logger.debug(f"StrategyLearner persist failed (non-fatal): {e}")

    # -- Observability -------------------------------------------------------

    def snapshot(self) -> Dict[str, dict]:
        return {domain: entry.to_snapshot() for domain, entry in self._cache.items()}

    # -- Helpers -------------------------------------------------------------

    @staticmethod
    def _normalize(url_or_domain: str) -> str:
        """Normalize to a canonical domain key.

        Accepts either a full URL or a bare domain. Strips `www.` so
        `www.yachtworld.com` and `yachtworld.com` share one cache entry.
        """
        if not url_or_domain:
            return ""
        if "://" in url_or_domain:
            netloc = urlparse(url_or_domain).netloc.lower().strip()
        else:
            netloc = url_or_domain.lower().strip()
        if netloc.startswith("www."):
            netloc = netloc[4:]
        return netloc


def _parse_timestamp(value: Any) -> float:
    """Tolerate ISO string or epoch float from the backend."""
    if value is None:
        return time.time()
    if isinstance(value, (int, float)):
        return float(value)
    if isinstance(value, str):
        try:
            # ISO-8601 → epoch
            dt = datetime.fromisoformat(value.replace("Z", "+00:00"))
            return dt.timestamp()
        except ValueError:
            return time.time()
    return time.time()
