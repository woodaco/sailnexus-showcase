"""
URL pattern learning cache — Python side.

The authoritative store lives on the .NET master in the
UrlClassificationPatterns table. This module owns the Python worker's
in-process read cache and the outcome push-back channel.

Two operations, both on the crawl hot path:

 1. ``lookup(url)`` — called by the frontier's tier-1 scorer before
 spending any LLM budget. Normalizes the URL locally, hashes the
 template, checks the cached pattern set. Sub-microsecond on cache
 hit.

 2. ``record_local_outcome(url, category, score, success)`` — called by
 the frontier when it has fetched a URL and knows whether the
 extraction succeeded. Updates an in-process EMA so the current run's
 late-stage scoring already reflects early-stage outcomes, and queues
 a POST to the .NET master for durable persistence. The .NET side
 runs the authoritative EMA / Wilson / promote / blacklist math on
 receive — the Python-local copy is a short-lived shadow, NOT a
 source of truth.

The cache is refreshed from ``GET /api/url-classification/patterns/bulk``
on startup and every CACHE_TTL_SECONDS (5 min) thereafter. Writes land on
``POST /api/url-classification/outcome``. Both use the existing API-key
auth path via the shared ``aspnet_client``.
"""
from __future__ import annotations

import asyncio
import logging
import os
from dataclasses import dataclass
from datetime import datetime
from typing import Any, Iterable, Optional

import httpx

from transport.http_pool import HttpClientKind, get_client

from adaptive.url_template_normalizer import normalize

logger = logging.getLogger(__name__)

# How long to trust a bulk fetch before refetching. Delta refresh (via
# /patterns/delta?since=...) happens half-way through this window so the
# worst-case staleness is TTL/2.
CACHE_TTL_SECONDS = 300  # 5 minutes
DELTA_REFRESH_SECONDS = 150

# Outcome posting rules — the .NET side handles all the EMA / Wilson /
# promote / blacklist math, these are just the shape constants Python
# needs to build the request body.
OUTCOME_CATEGORY_DETAIL = "detail"
OUTCOME_CATEGORY_LISTING = "listing"
OUTCOME_CATEGORY_PAGINATION = "pagination"
OUTCOME_CATEGORY_NAVIGATION = "navigation"
OUTCOME_CATEGORY_EXCLUDED = "excluded"
OUTCOME_CATEGORY_UNKNOWN = "unknown"


@dataclass
class PatternHit:
    """A cached pattern lookup result.

    Mirrors <see cref="UrlClassificationPatternDto"/> on the .NET side but
    only carries the fields the frontier needs — the full DTO with audit
    timestamps lives only in the admin UI path.
    """
    domain: str
    template_hash: str
    template: str
    category: str
    score_ema: float
    confidence: float
    support_count: int
    positive_outcomes: int
    negative_outcomes: int
    is_blacklisted: bool
    is_user_override: bool


class UrlPatternService:
    """In-process read cache + outcome push channel for URL patterns."""

    def __init__(
        self,
        backend_url: Optional[str] = None,
        api_key: Optional[str] = None,
        http_client: Optional[httpx.AsyncClient] = None,
        initial_patterns: Optional[Iterable[PatternHit]] = None,
    ):
        self._backend_url = (
            backend_url
            or os.environ.get("BACKEND_URL")
            or os.environ.get("ASPNET_BASE_URL")
            or "http://localhost:5175"
        )
        self._api_key = api_key or os.environ.get("PYTHON_SCRAPER_API_KEY", "")
        self._http_client = http_client
        self._owns_client = http_client is None

        # Keyed by (domain, template_hash) — compound so two different
        # domains that happen to share a template path stay separate.
        self._cache: dict[tuple[str, str], PatternHit] = {}
        if initial_patterns is not None:
            for p in initial_patterns:
                self._cache[(p.domain, p.template_hash)] = p

        self._last_full_fetch_monotonic: float = 0.0
        self._last_delta_cursor: Optional[datetime] = None
        self._refresh_lock = asyncio.Lock()

        # Metrics — surfaced to the admin dashboard via the frontier's
        # progress tracker in Phase 7.
        self._metrics_hits = 0
        self._metrics_misses = 0
        self._metrics_blacklist_hits = 0

    # ── Public API ────────────────────────────────────────────────────────

    async def lookup(self, url: str) -> Optional[PatternHit]:
        """Return the cached pattern for ``url``, or None on cache miss.

        Normalizes the URL locally (no network call), hashes the template,
        and looks up the cache. On TTL expiry, triggers a background
        refresh before returning.
        """
        if not url:
            return None

        normalized = normalize(url)
        if not normalized.template_hash:
            return None

        domain = _extract_domain_from_template(normalized.template)
        if not domain:
            return None

        await self._ensure_fresh()

        hit = self._cache.get((domain, normalized.template_hash))
        if hit is None:
            self._metrics_misses += 1
            return None

        if hit.is_blacklisted:
            self._metrics_blacklist_hits += 1
        # Blacklisted patterns ARE still a cache hit — the frontier
        # uses them to short-circuit without LLM scoring.
        else:
            self._metrics_hits += 1
        return hit

    async def record_local_outcome(
        self,
        url: str,
        category: str,
        score: float,
        success: bool,
        source: str = "python_scraper",
    ) -> None:
        """Record an outcome observation.

        Updates the in-process cache immediately (so the current run's
        scoring sees it) AND POSTs to the .NET master for durable
        persistence. The .NET master owns the authoritative EMA / Wilson /
        promotion math — the Python-side update is a short-lived shadow.

        Network failures are logged and swallowed — the frontier should
        continue crawling rather than stall on a transient backend issue.
        """
        if not url:
            return

        normalized = normalize(url)
        if not normalized.template_hash:
            return

        domain = _extract_domain_from_template(normalized.template)
        if not domain:
            return

        # Shadow update — the .NET master is authoritative, but the
        # Python worker should see its own recent observations mid-run so
        # the frontier doesn't keep hammering the same template.
        self._apply_local_shadow_update(
            domain=domain,
            template_hash=normalized.template_hash,
            template=normalized.template,
            category=category,
            score=score,
            success=success,
        )

        # Fire-and-forget to the .NET master. We await here rather than
        # spawning a task because the caller (frontier's process_fn) is
        # already running in a background task, so adding another level
        # of concurrency hurts more than it helps.
        try:
            await self._post_outcome_to_backend(
                url=url,
                domain=domain,
                template=normalized.template,
                template_hash=normalized.template_hash,
                category=category,
                score=score,
                success=success,
                source=source,
            )
        except Exception as exc:
            logger.warning(
                "Failed to push URL outcome to .NET master for %s: %s. "
                "Local shadow update retained; .NET master will miss this observation.",
                url, exc,
            )

    async def refresh(self, force: bool = False) -> None:
        """Force an immediate full bulk refetch of the pattern set."""
        async with self._refresh_lock:
            if force:
                self._last_full_fetch_monotonic = 0.0
            await self._load_from_backend_bulk()

    def invalidate_cache(self) -> None:
        """Drop the cache so the next :meth:`lookup` triggers a fresh fetch."""
        self._cache.clear()
        self._last_full_fetch_monotonic = 0.0
        self._last_delta_cursor = None

    def get_metrics_snapshot(self) -> dict[str, int]:
        """Return a copy of the current cache hit / miss counters."""
        return {
            "cache_hits": self._metrics_hits,
            "cache_blacklist_hits": self._metrics_blacklist_hits,
            "cache_misses": self._metrics_misses,
            "cache_size": len(self._cache),
        }

    async def close(self) -> None:
        """Release the owned HTTP client. Idempotent."""
        if self._owns_client and self._http_client is not None:
            await self._http_client.aclose()
            self._http_client = None

    # ── Internals ─────────────────────────────────────────────────────────

    async def _ensure_fresh(self) -> None:
        """Refresh the cache from the backend if TTL has expired.

        Uses a full bulk fetch on cold start and on full-TTL expiry;
        delta refreshes at the half-TTL mark to keep staleness bounded.
        """
        now = asyncio.get_event_loop().time()
        age = now - self._last_full_fetch_monotonic
        if age < DELTA_REFRESH_SECONDS:
            return

        async with self._refresh_lock:
            # Double-check after acquiring the lock.
            now = asyncio.get_event_loop().time()
            age = now - self._last_full_fetch_monotonic
            if age < DELTA_REFRESH_SECONDS:
                return

            if age >= CACHE_TTL_SECONDS or not self._cache:
                await self._load_from_backend_bulk()
            else:
                await self._load_from_backend_delta()

    async def _load_from_backend_bulk(self) -> None:
        if os.environ.get("PYTHON_TEST_MODE", "").lower() == "true":
            # Test mode — skip the HTTP fetch and rely on whatever the
            # test set up at construction time.
            self._last_full_fetch_monotonic = asyncio.get_event_loop().time()
            return

        if not self._api_key:
            logger.warning(
                "UrlPatternService has no API key; cache will stay empty. "
                "Set PYTHON_SCRAPER_API_KEY to enable pattern cache refresh."
            )
            self._last_full_fetch_monotonic = asyncio.get_event_loop().time()
            return

        client = await self._get_http_client()
        try:
            from config.service_timeouts import get_service_timeouts

            response = await client.get(
                f"{self._backend_url.rstrip('/')}/api/url-classification/patterns/bulk",
                headers={"X-API-Key": self._api_key},
                # Bulk fetch can be large — use the generic request budget.
                timeout=get_service_timeouts().generic_request_seconds,
            )
            response.raise_for_status()
            payload = response.json() or []
        except Exception as exc:
            logger.warning(
                "Failed to bulk-fetch URL patterns from backend: %s. "
                "Keeping previous snapshot (%d patterns).",
                exc, len(self._cache),
            )
            # Extend the TTL by half a cycle so we don't hammer a failing backend.
            self._last_full_fetch_monotonic = (
                asyncio.get_event_loop().time() - (CACHE_TTL_SECONDS - DELTA_REFRESH_SECONDS)
            )
            return

        self._cache = {}
        latest_updated_at: Optional[datetime] = None
        for item in payload:
            try:
                hit = _pattern_from_dto(item)
                self._cache[(hit.domain, hit.template_hash)] = hit
                updated_at = _parse_datetime(item.get("updatedAt"))
                if updated_at is not None and (
                    latest_updated_at is None or updated_at > latest_updated_at
                ):
                    latest_updated_at = updated_at
            except (KeyError, TypeError, ValueError) as exc:
                logger.warning("Skipping malformed pattern DTO: %r (%s)", item, exc)

        self._last_full_fetch_monotonic = asyncio.get_event_loop().time()
        self._last_delta_cursor = latest_updated_at
        logger.info(
            "Loaded %d URL patterns from backend (cursor=%s)",
            len(self._cache), latest_updated_at,
        )

    async def _load_from_backend_delta(self) -> None:
        if self._last_delta_cursor is None:
            # No cursor yet → fall back to a full bulk fetch.
            await self._load_from_backend_bulk()
            return

        if os.environ.get("PYTHON_TEST_MODE", "").lower() == "true":
            return
        if not self._api_key:
            return

        client = await self._get_http_client()
        since_iso = self._last_delta_cursor.isoformat()
        try:
            from config.service_timeouts import get_service_timeouts

            response = await client.get(
                f"{self._backend_url.rstrip('/')}/api/url-classification/patterns/delta",
                params={"since": since_iso},
                headers={"X-API-Key": self._api_key},
                timeout=get_service_timeouts().short_read_seconds,
            )
            response.raise_for_status()
            payload = response.json() or []
        except Exception as exc:
            logger.warning(
                "URL pattern delta fetch failed: %s. Keeping current snapshot.", exc,
            )
            return

        applied = 0
        for item in payload:
            try:
                hit = _pattern_from_dto(item)
                self._cache[(hit.domain, hit.template_hash)] = hit
                applied += 1
                updated_at = _parse_datetime(item.get("updatedAt"))
                if updated_at is not None and (
                    self._last_delta_cursor is None or updated_at > self._last_delta_cursor
                ):
                    self._last_delta_cursor = updated_at
            except (KeyError, TypeError, ValueError) as exc:
                logger.warning("Skipping malformed delta DTO: %r (%s)", item, exc)

        if applied > 0:
            logger.debug(
                "Applied %d URL pattern delta updates (cursor=%s)",
                applied, self._last_delta_cursor,
            )

    async def _post_outcome_to_backend(
        self,
        url: str,
        domain: str,
        template: str,
        template_hash: str,
        category: str,
        score: float,
        success: bool,
        source: str,
    ) -> None:
        if os.environ.get("PYTHON_TEST_MODE", "").lower() == "true":
            return
        if not self._api_key:
            return

        from config.service_timeouts import get_service_timeouts

        client = await self._get_http_client()
        response = await client.post(
            f"{self._backend_url.rstrip('/')}/api/url-classification/outcome",
            headers={"X-API-Key": self._api_key},
            json={
                "url": url,
                "domain": domain,
                "template": template,
                "templateHash": template_hash,
                "category": category,
                "score": float(score),
                "success": bool(success),
                "source": source,
            },
            timeout=get_service_timeouts().short_read_seconds,
        )
        response.raise_for_status()

    async def _get_http_client(self) -> httpx.AsyncClient:
        if self._http_client is not None:
            return self._http_client
        self._owns_client = False
        return get_client(HttpClientKind.Internal)

    def _apply_local_shadow_update(
        self,
        domain: str,
        template_hash: str,
        template: str,
        category: str,
        score: float,
        success: bool,
    ) -> None:
        """Update the in-process cache to reflect a new observation.

        This is a SHADOW of what the .NET master will compute — the real
        EMA / Wilson / promote math happens on the server. We do a
        simplified version here so mid-run scoring reflects recent
        observations without waiting for a full backend round-trip +
        refresh cycle.
        """
        alpha = 0.2  # Match .NET UrlClassificationDefaults.ScoreEmaAlpha.
        clamped = max(0.0, min(1.0, float(score)))

        existing = self._cache.get((domain, template_hash))
        if existing is None:
            self._cache[(domain, template_hash)] = PatternHit(
                domain=domain,
                template_hash=template_hash,
                template=template,
                category=category,
                score_ema=clamped,
                confidence=0.0,  # .NET will recompute Wilson lower bound
                support_count=1,
                positive_outcomes=1 if success else 0,
                negative_outcomes=0 if success else 1,
                is_blacklisted=False,
                is_user_override=False,
            )
            return

        existing.score_ema = alpha * clamped + (1 - alpha) * existing.score_ema
        existing.support_count += 1
        if success:
            existing.positive_outcomes += 1
        else:
            existing.negative_outcomes += 1


def _extract_domain_from_template(template: str) -> str:
    """Extract the domain prefix from a pipe-delimited template string.

    Templates have shape ``{domain}|{path}|[{keys}]`` — the first segment
    is the normalized host. Matches the Python normalizer's output.
    """
    if not template:
        return ""
    pipe = template.find("|")
    if pipe <= 0:
        return ""
    return template[:pipe]


def _pattern_from_dto(item: dict) -> PatternHit:
    return PatternHit(
        domain=str(item["domain"]),
        template_hash=str(item["templateHash"]),
        template=str(item.get("template") or ""),
        category=str(item.get("category") or "unknown"),
        score_ema=float(item.get("scoreEma") or 0.0),
        confidence=float(item.get("confidence") or 0.0),
        support_count=int(item.get("supportCount") or 0),
        positive_outcomes=int(item.get("positiveOutcomes") or 0),
        negative_outcomes=int(item.get("negativeOutcomes") or 0),
        is_blacklisted=bool(item.get("isBlacklisted") or False),
        is_user_override=bool(item.get("isUserOverride") or False),
    )


def _parse_datetime(value: Any) -> Optional[datetime]:
    if value is None:
        return None
    if isinstance(value, datetime):
        return value
    try:
        return datetime.fromisoformat(str(value).replace("Z", "+00:00"))
    except (TypeError, ValueError):
        return None


# ── Module-level singleton accessor ───────────────────────────────────────
_global_service: Optional[UrlPatternService] = None


def get_url_pattern_service() -> UrlPatternService:
    """Process-wide pattern service, constructed lazily."""
    global _global_service
    if _global_service is None:
        _global_service = UrlPatternService()
    return _global_service


def reset_url_pattern_service_for_tests() -> None:
    """Clear the module-level cache for deterministic tests."""
    global _global_service
    _global_service = None


def build_test_service(patterns: Iterable[dict]) -> UrlPatternService:
    """Construct a service with a hand-built pattern list for unit tests.

    Accepts the same camelCase JSON shape as the .NET bulk endpoint
    payload so tests double as integration documentation.
    """
    hits = [_pattern_from_dto(p) for p in patterns]
    service = UrlPatternService(initial_patterns=hits)
    # Pin TTL so tests don't trigger an HTTP fetch.
    service._last_full_fetch_monotonic = float("inf")
    return service
