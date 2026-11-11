"""
Per-domain FlareSolverr session pool with cookie cache-back.

Fixes two legacy bugs in one module:

1. Session TTL was 5 min while cf_clearance cookie TTL is ~30 min. Every
 5 min of idle dropped the session, forcing a new browser + new challenge
 solve. TTL is now configurable (default 25 min per AntiBotConfig).

2. Cookies from Phase 2 (Crawl4AI expansion) were never written back. Next
 request to the same domain re-solved from scratch. `update_cookies()`
 now caches Phase 2 cookies on the PooledSession so subsequent fetches
 pre-load them via request.get's `cookies` parameter.

Sessions are keyed by (domain, proxy_url) — a session created through
proxy A cannot be reused for a request that needs proxy B. Max sessions
per domain is an absolute setting via `AntiBotConfig.get_max_sessions_per_domain()`.
"""
from __future__ import annotations

import asyncio
import logging
import time
from dataclasses import dataclass, field
from typing import Dict, List, Optional

from prometheus_client import Counter

from integrations.anti_bot.flaresolverr_client import FlareSolverrClient

logger = logging.getLogger(__name__)


# Prometheus metrics — module-level so the global default registry picks
# them up and they are exposed via /metrics regardless of which SessionPool
# instance does the work. Labelled by domain so operators can spot which
# sites are getting cf_clearance reuse vs. paying for a fresh challenge
# solve every fetch.
SESSION_CACHE_HIT_TOTAL = Counter(
    "anti_bot_session_cache_hit_total",
    "FlareSolverr session pool reuses (existing session matched (domain, proxy))",
    ["domain"],
)
SESSION_CACHE_MISS_TOTAL = Counter(
    "anti_bot_session_cache_miss_total",
    "FlareSolverr session pool misses (new session created or evicted+recreated)",
    ["domain"],
)


@dataclass
class Cookie:
    """Canonical cookie representation. FlareSolverr returns dicts;
    Playwright wants its own shape; the rest of the pipeline prefers
    a typed object. This is the one shape the anti_bot package uses
    internally."""
    name: str
    value: str
    domain: str
    path: str = "/"
    secure: bool = True
    http_only: bool = False
    same_site: str = "None"
    expires: Optional[float] = None

    @classmethod
    def from_flaresolverr(cls, raw: dict) -> "Cookie":
        return cls(
            name=raw.get("name", ""),
            value=raw.get("value", ""),
            domain=raw.get("domain", ""),
            path=raw.get("path", "/"),
            secure=bool(raw.get("secure", True)),
            http_only=bool(raw.get("httpOnly", False)),
            same_site=raw.get("sameSite") or "None",
            expires=_coerce_float(raw.get("expiry") or raw.get("expires")),
        )

    def to_flaresolverr(self) -> dict:
        """Cookie format accepted by FlareSolverr's request.get `cookies` field."""
        return {
            "name": self.name,
            "value": self.value,
            "domain": self.domain,
            "path": self.path,
            "secure": self.secure,
            "httpOnly": self.http_only,
            "sameSite": self.same_site,
            **({"expiry": self.expires} if self.expires is not None else {}),
        }

    def to_playwright(self) -> dict:
        """Cookie format accepted by Playwright's BrowserContext.add_cookies /
        storage_state."""
        return {
            "name": self.name,
            "value": self.value,
            "domain": self.domain,
            "path": self.path,
            "secure": self.secure,
            "httpOnly": self.http_only,
            "sameSite": self.same_site,
            "expires": self.expires if self.expires is not None else -1,
        }


def _coerce_float(v) -> Optional[float]:
    if v is None:
        return None
    try:
        return float(v)
    except (TypeError, ValueError):
        return None


@dataclass
class PooledSession:
    """A single FlareSolverr session tracked by the pool."""
    session_id: str
    domain: str
    proxy_url: Optional[str]
    user_agent: str = ""
    cookies: List[Cookie] = field(default_factory=list)
    created_at: float = field(default_factory=time.time)
    last_used_at: float = field(default_factory=time.time)
    request_count: int = 0

    def age_seconds(self) -> float:
        return time.time() - self.created_at

    def idle_seconds(self) -> float:
        return time.time() - self.last_used_at

    def mark_used(self) -> None:
        self.last_used_at = time.time()
        self.request_count += 1


class SessionPool:
    """Per-domain FlareSolverr session pool.

    Lifecycle:
    - `acquire(domain, proxy_url)` returns a compatible pooled session,
    creating one if the per-domain cap isn't reached, or evicting the
    oldest if it is.
    - `update_cookies(session_id, cookies, user_agent)` caches Phase 2
    cookies on the session for cf_clearance reuse.
    - `invalidate(session_id)` destroys a session that's known bad.
    - `cleanup_for_proxy(proxy_url)` is called by ProxyService on rotation.
    - `start_cleanup_loop()` / `stop_cleanup_loop()` run a background task
    that evicts sessions idle longer than TTL.

    Concurrency:
    All mutations go through a single asyncio.Lock. HTTP calls
    (create_session, destroy_session) happen OUTSIDE the lock to keep
    the pool responsive while a slow FlareSolverr is solving a challenge.
    """

    def __init__(
        self,
        flaresolverr: FlareSolverrClient,
        ttl_seconds: int = 1500,
        max_per_domain: int = 3,
        cleanup_interval_seconds: int = 60,
    ) -> None:
        self._flaresolverr = flaresolverr
        self._ttl = ttl_seconds
        self._max_per_domain = max_per_domain
        self._cleanup_interval = cleanup_interval_seconds

        self._by_domain: Dict[str, List[PooledSession]] = {}
        self._by_id: Dict[str, PooledSession] = {}
        self._lock = asyncio.Lock()
        self._cleanup_task: Optional[asyncio.Task] = None
        self._running = False
        # Strong refs for the race-loss destroy_session tasks so the loop's
        # weak-ref doesn't GC them mid-call — losing one leaks a Chrome
        # process inside FlareSolverr for the full 25-min TTL window.
        self._background_tasks: set[asyncio.Task] = set()

    @classmethod
    def from_config(
        cls,
        flaresolverr: FlareSolverrClient,
        config,
        max_concurrent_scrapers: int = 0,
    ) -> "SessionPool":
        return cls(
            flaresolverr=flaresolverr,
            ttl_seconds=config.session_ttl_seconds,
            max_per_domain=config.get_max_sessions_per_domain(),
            cleanup_interval_seconds=config.session_cleanup_interval_seconds,
        )

    def resize(self, new_max_per_domain: int) -> None:
        """Update the per-domain session cap. In-flight sessions stay;
        new acquires use the new cap. Lazy-built per-domain semaphores
        pick up the new value automatically on next domain access."""
        old = self._max_per_domain
        self._max_per_domain = max(1, new_max_per_domain)
        if old != self._max_per_domain:
            logger.info("SessionPool resized: max_per_domain %d -> %d", old, self._max_per_domain)

    # -- Lifecycle -----------------------------------------------------------

    async def start(self) -> None:
        if self._running:
            return
        self._running = True
        self._cleanup_task = asyncio.create_task(self._cleanup_loop())
        logger.info("SessionPool started")

    async def stop(self) -> None:
        self._running = False
        if self._cleanup_task is not None:
            self._cleanup_task.cancel()
            try:
                await self._cleanup_task
            except asyncio.CancelledError:
                pass
            self._cleanup_task = None
        await self.cleanup_all()
        logger.info("SessionPool stopped")

    # -- Acquire / Release ---------------------------------------------------

    async def acquire(self, domain: str, proxy_url: Optional[str]) -> PooledSession:
        """Get or create a pooled session for (domain, proxy_url)."""
        normalized = domain.strip().lower()

        # Fast path: reuse an existing compatible session
        async with self._lock:
            sessions = self._by_domain.get(normalized, [])
            for session in sessions:
                if session.proxy_url == proxy_url and session.idle_seconds() < self._ttl:
                    session.mark_used()
                    SESSION_CACHE_HIT_TOTAL.labels(domain=normalized).inc()
                    logger.debug(
                        f"SessionPool reused {session.session_id[:8]}… for {normalized} "
                        f"(#{session.request_count})"
                    )
                    return session

        # Slow path: evict oldest if at cap, then create a new session
        evict_session_id: Optional[str] = None
        async with self._lock:
            sessions = self._by_domain.setdefault(normalized, [])
            if len(sessions) >= self._max_per_domain:
                oldest = min(sessions, key=lambda s: s.last_used_at)
                evict_session_id = oldest.session_id
                sessions.remove(oldest)
                self._by_id.pop(oldest.session_id, None)
                logger.info(
                    f"SessionPool evicting {oldest.session_id[:8]}… for {normalized} "
                    f"(pool full, max={self._max_per_domain})"
                )

        # Destroy evicted session OUTSIDE the lock (HTTP call)
        if evict_session_id:
            await self._flaresolverr.destroy_session(evict_session_id)

        # Create new session OUTSIDE the lock
        session_id = await self._flaresolverr.create_session(proxy_url=proxy_url)

        # Register under lock
        pooled = PooledSession(
            session_id=session_id,
            domain=normalized,
            proxy_url=proxy_url,
        )
        async with self._lock:
            # Double-check for race: another coroutine may have created a
            # compatible session between our create_session and this lock.
            existing = [
                s for s in self._by_domain.get(normalized, [])
                if s.proxy_url == proxy_url and s.idle_seconds() < self._ttl
            ]
            if existing:
                # Use the other one, destroy ours in the background.
                other = existing[0]
                other.mark_used()
                _destroy = asyncio.create_task(self._flaresolverr.destroy_session(session_id))
                self._background_tasks.add(_destroy)
                _destroy.add_done_callback(self._background_tasks.discard)
                SESSION_CACHE_HIT_TOTAL.labels(domain=normalized).inc()
                logger.debug(f"SessionPool race: using concurrent {other.session_id[:8]}…")
                return other

            self._by_domain.setdefault(normalized, []).append(pooled)
            self._by_id[session_id] = pooled
            pooled.mark_used()
            SESSION_CACHE_MISS_TOTAL.labels(domain=normalized).inc()
            logger.info(
                f"SessionPool created {session_id[:8]}… for {normalized} proxy={'yes' if proxy_url else 'no'}"
            )
            return pooled

    async def update_cookies(
        self,
        session_id: str,
        cookies: List[Cookie],
        user_agent: str = "",
    ) -> None:
        """Cache Phase 2 cookies + UA on the pooled session for reuse."""
        async with self._lock:
            session = self._by_id.get(session_id)
            if session is None:
                return
            session.cookies = list(cookies)
            if user_agent:
                session.user_agent = user_agent
            session.mark_used()

    async def invalidate(self, session_id: str) -> None:
        """Remove a session from the pool and destroy it server-side."""
        async with self._lock:
            session = self._by_id.pop(session_id, None)
            if session is not None:
                domain_sessions = self._by_domain.get(session.domain, [])
                if session in domain_sessions:
                    domain_sessions.remove(session)
                if not domain_sessions:
                    self._by_domain.pop(session.domain, None)
        if session is not None:
            await self._flaresolverr.destroy_session(session_id)

    # -- Cleanup -------------------------------------------------------------

    async def cleanup_for_proxy(self, proxy_url: Optional[str]) -> int:
        """Remove all sessions tied to a specific proxy URL. Called by
        ProxyService on rotation."""
        if proxy_url is None:
            return 0

        to_destroy: List[str] = []
        async with self._lock:
            for domain, sessions in list(self._by_domain.items()):
                keep = [s for s in sessions if s.proxy_url != proxy_url]
                drop = [s for s in sessions if s.proxy_url == proxy_url]
                if drop:
                    self._by_domain[domain] = keep
                    if not keep:
                        self._by_domain.pop(domain, None)
                    for s in drop:
                        self._by_id.pop(s.session_id, None)
                        to_destroy.append(s.session_id)

        for session_id in to_destroy:
            await self._flaresolverr.destroy_session(session_id)

        if to_destroy:
            logger.info(f"SessionPool cleanup_for_proxy destroyed {len(to_destroy)} sessions")
        return len(to_destroy)

    async def cleanup_expired(self) -> int:
        """Remove sessions idle longer than TTL."""
        to_destroy: List[str] = []
        async with self._lock:
            for domain, sessions in list(self._by_domain.items()):
                fresh = [s for s in sessions if s.idle_seconds() < self._ttl]
                expired = [s for s in sessions if s.idle_seconds() >= self._ttl]
                if expired:
                    self._by_domain[domain] = fresh
                    if not fresh:
                        self._by_domain.pop(domain, None)
                    for s in expired:
                        self._by_id.pop(s.session_id, None)
                        to_destroy.append(s.session_id)

        for session_id in to_destroy:
            await self._flaresolverr.destroy_session(session_id)

        if to_destroy:
            logger.info(f"SessionPool cleaned up {len(to_destroy)} expired sessions")
        return len(to_destroy)

    async def cleanup_all(self) -> int:
        to_destroy: List[str] = []
        async with self._lock:
            to_destroy = list(self._by_id.keys())
            self._by_domain.clear()
            self._by_id.clear()

        for session_id in to_destroy:
            await self._flaresolverr.destroy_session(session_id)

        if to_destroy:
            logger.info(f"SessionPool cleaned up all {len(to_destroy)} sessions")
        return len(to_destroy)

    async def _cleanup_loop(self) -> None:
        while self._running:
            try:
                await asyncio.sleep(self._cleanup_interval)
                await self.cleanup_expired()
            except asyncio.CancelledError:
                break
            except Exception as e:
                logger.warning(f"SessionPool cleanup loop error (non-fatal): {e}")

    # -- Observability -------------------------------------------------------

    def snapshot(self) -> Dict[str, dict]:
        cache_stats = self._cache_stats_by_domain()
        return {
            "total_sessions": len(self._by_id),
            "domains": len(self._by_domain),
            "max_per_domain": self._max_per_domain,
            "ttl_seconds": self._ttl,
            "cache_stats_by_domain": cache_stats,
            "sessions_by_domain": {
                domain: [
                    {
                        "session_id": s.session_id[:8] + "…",
                        "proxy": bool(s.proxy_url),
                        "request_count": s.request_count,
                        "idle_s": round(s.idle_seconds(), 1),
                        "age_s": round(s.age_seconds(), 1),
                    }
                    for s in sessions
                ]
                for domain, sessions in self._by_domain.items()
            },
        }

    @staticmethod
    def _cache_stats_by_domain() -> Dict[str, dict]:
        """Read current Counter values out of the prometheus_client default
        registry so the admin status payload can render hit-rate per domain
        without an extra scrape of /metrics. Counter values live on the
        internal `_metrics` dict keyed by the label value tuple."""
        stats: Dict[str, dict] = {}
        for counter, key in (
            (SESSION_CACHE_HIT_TOTAL, "hits"),
            (SESSION_CACHE_MISS_TOTAL, "misses"),
        ):
            # `_metrics` maps label-value-tuple -> child metric. Public
            # alternatives (collect()) work too but allocate Sample objects
            # per scrape; the internal dict is a documented attribute on
            # MetricWrapperBase used in prometheus_client's own tests.
            for labels, child in counter._metrics.items():  # type: ignore[attr-defined]
                domain = labels[0]
                bucket = stats.setdefault(domain, {"hits": 0, "misses": 0})
                bucket[key] = int(child._value.get())  # type: ignore[attr-defined]
        for bucket in stats.values():
            total = bucket["hits"] + bucket["misses"]
            bucket["hit_rate"] = round(bucket["hits"] / total, 3) if total else 0.0
        return stats
