"""
URL exclusion service — database-driven replacement for the hardcoded
keyword/path-pattern list that used to live in
url_discovery_service.py:_initialize_priority_rules.

Fetches the rule set from the .NET backend at
`GET /api/url-exclusion-rules/python` on startup and every 5 minutes.
Exposes `is_excluded(url)` as the hot-path check used by the crawl
frontier — matches against cached rules with compiled regexes for
path-pattern and regex rule types, and simple substring checks for
keyword rules.

The cache is process-wide via the `get_url_exclusion_service()` accessor,
mirroring the pattern used by `get_llm_config()` and friends. Tests can
construct their own instance with a custom rule list for deterministic
assertions.
"""
from __future__ import annotations

import asyncio
import logging
import os
import re
from dataclasses import dataclass, field
from typing import Iterable, Optional
from urllib.parse import urlparse

import httpx

from transport.http_pool import HttpClientKind, get_client

logger = logging.getLogger(__name__)

# How long to trust a cached rule set before refetching from .NET.
CACHE_TTL_SECONDS = 300  # 5 minutes

# Rule type constants — must match
# SailNexus.Constants.UrlClassificationDefaults.ExclusionRuleType.
RULE_TYPE_KEYWORD = "keyword"
RULE_TYPE_PATH_PATTERN = "path_pattern"
RULE_TYPE_REGEX = "regex"


@dataclass
class _Rule:
    """Lightweight in-memory representation of a UrlExclusionRule."""
    id: int
    domain: Optional[str]
    rule_type: str
    pattern: str
    reason: Optional[str]
    priority: int
    _compiled: Optional[re.Pattern] = field(default=None, repr=False)

    def compiled_regex(self) -> Optional[re.Pattern]:
        """Compile-on-demand regex for path_pattern / regex rule types."""
        if self._compiled is not None:
            return self._compiled
        if self.rule_type in (RULE_TYPE_PATH_PATTERN, RULE_TYPE_REGEX):
            try:
                self._compiled = re.compile(self.pattern, re.IGNORECASE)
            except re.error as exc:
                logger.warning(
                    "Invalid regex in UrlExclusionRule %d: %s (%s)",
                    self.id, self.pattern, exc,
                )
                self._compiled = None
        return self._compiled


class UrlExclusionService:
    """Database-driven URL exclusion filter.

    Holds a snapshot of the active rule set in memory. Refreshes from the
    .NET backend every `CACHE_TTL_SECONDS` or whenever
    :meth:`invalidate_cache` is called explicitly.
    """

    def __init__(
        self,
        backend_url: Optional[str] = None,
        api_key: Optional[str] = None,
        http_client: Optional[httpx.AsyncClient] = None,
        initial_rules: Optional[list[_Rule]] = None,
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
        self._rules: list[_Rule] = list(initial_rules or [])
        self._cache_expires_at: float = 0.0
        self._refresh_lock = asyncio.Lock()

    # ── Public API ────────────────────────────────────────────────────────

    async def is_excluded(self, url: str) -> bool:
        """Return True if the URL matches any active exclusion rule.

        Resolves the host from the URL, then scans the cached rule set for
        globals + per-domain rules. Empty / unparseable URLs return False
        (the caller decides what to do with them).
        """
        if not url:
            return False

        await self._ensure_fresh()

        host, path = _extract_host_and_path(url)
        if host is None:
            return False

        for rule in self._rules:
            if rule.domain is not None and rule.domain.lower() != host:
                continue
            if self._matches(rule, url, path):
                logger.debug(
                    "URL %s excluded by rule %d (%s: %s)",
                    url, rule.id, rule.rule_type, rule.pattern,
                )
                return True
        return False

    async def refresh(self) -> None:
        """Force an immediate refetch of rules from the backend."""
        async with self._refresh_lock:
            await self._load_from_backend()

    def invalidate_cache(self) -> None:
        """Drop the cached snapshot so the next :meth:`is_excluded` call
        triggers a fresh fetch."""
        self._cache_expires_at = 0.0

    async def close(self) -> None:
        """Release any owned HTTP client. Idempotent."""
        if self._owns_client and self._http_client is not None:
            await self._http_client.aclose()
            self._http_client = None

    # ── Internals ─────────────────────────────────────────────────────────

    async def _ensure_fresh(self) -> None:
        if asyncio.get_event_loop().time() >= self._cache_expires_at:
            async with self._refresh_lock:
                # Double-check after acquiring the lock.
                if asyncio.get_event_loop().time() >= self._cache_expires_at:
                    await self._load_from_backend()

    async def _load_from_backend(self) -> None:
        # Test mode — skip the HTTP call entirely and keep whatever rules
        # the test set up at construction time (empty list by default).
        if os.environ.get("PYTHON_TEST_MODE", "").lower() == "true":
            self._cache_expires_at = asyncio.get_event_loop().time() + CACHE_TTL_SECONDS
            return

        if not self._api_key:
            logger.warning(
                "URL exclusion service has no API key; skipping refresh. "
                "Set PYTHON_SCRAPER_API_KEY to enable database-backed exclusions."
            )
            self._cache_expires_at = asyncio.get_event_loop().time() + CACHE_TTL_SECONDS
            return

        client = await self._get_http_client()
        try:
            from config.service_timeouts import get_service_timeouts

            response = await client.get(
                f"{self._backend_url.rstrip('/')}/api/url-exclusion-rules/python",
                headers={"X-API-Key": self._api_key},
                timeout=get_service_timeouts().short_read_seconds,
            )
            response.raise_for_status()
            payload = response.json()
        except Exception as exc:
            logger.warning(
                "Failed to refresh URL exclusion rules from backend: %s. "
                "Keeping previous snapshot (%d rules).",
                exc, len(self._rules),
            )
            # Extend the TTL by one cycle so we don't hammer a failing backend.
            self._cache_expires_at = asyncio.get_event_loop().time() + CACHE_TTL_SECONDS
            return

        new_rules: list[_Rule] = []
        for item in payload or []:
            try:
                new_rules.append(_Rule(
                    id=int(item["id"]),
                    domain=_normalize_domain(item.get("domain")),
                    rule_type=str(item.get("ruleType") or RULE_TYPE_KEYWORD),
                    pattern=str(item["pattern"]),
                    reason=item.get("reason"),
                    priority=int(item.get("priority") or 100),
                ))
            except (KeyError, TypeError, ValueError) as exc:
                logger.warning("Skipping malformed exclusion rule: %r (%s)", item, exc)

        # Sort by priority ascending (lower = higher priority), then id.
        new_rules.sort(key=lambda r: (r.priority, r.id))
        self._rules = new_rules
        self._cache_expires_at = asyncio.get_event_loop().time() + CACHE_TTL_SECONDS
        logger.info(
            "Loaded %d URL exclusion rules from backend", len(new_rules),
        )

    async def _get_http_client(self) -> httpx.AsyncClient:
        # Prefer the test-injected client if provided; otherwise use the
        # shared pool (lifecycle owned by transport.http_pool.close_all()).
        if self._http_client is not None:
            return self._http_client
        self._owns_client = False
        return get_client(HttpClientKind.Internal)

    def _matches(self, rule: _Rule, full_url: str, path: str) -> bool:
        if rule.rule_type == RULE_TYPE_KEYWORD:
            return rule.pattern.lower() in path.lower()
        if rule.rule_type == RULE_TYPE_PATH_PATTERN:
            pattern = rule.compiled_regex()
            return pattern is not None and pattern.search(path) is not None
        if rule.rule_type == RULE_TYPE_REGEX:
            pattern = rule.compiled_regex()
            return pattern is not None and pattern.search(full_url) is not None
        logger.debug("Unknown rule type %r on rule %d", rule.rule_type, rule.id)
        return False


def _extract_host_and_path(url: str) -> tuple[Optional[str], str]:
    try:
        parsed = urlparse(url)
    except ValueError:
        return (None, url)
    if not parsed.netloc:
        return (None, url)
    host = parsed.netloc.lower()
    if host.startswith("www."):
        host = host[4:]
    # Strip port if present.
    if ":" in host:
        host = host.split(":", 1)[0]
    return (host, parsed.path or "/")


def _normalize_domain(value: Optional[str]) -> Optional[str]:
    if not value:
        return None
    stripped = value.strip().lower()
    if stripped.startswith("www."):
        stripped = stripped[4:]
    return stripped or None


# ── Module-level accessor (singleton-like cache) ────────────────────────
_global_service: Optional[UrlExclusionService] = None


def get_url_exclusion_service() -> UrlExclusionService:
    """Return the process-wide URL exclusion service, constructing it lazily.

    Tests that need a deterministic rule set should construct their own
    instance directly rather than using this accessor.
    """
    global _global_service
    if _global_service is None:
        _global_service = UrlExclusionService()
    return _global_service


def reset_url_exclusion_service_for_tests() -> None:
    """Clear the module-level cache so tests can inject a fresh instance."""
    global _global_service
    _global_service = None


def build_test_service(rules: Iterable[dict]) -> UrlExclusionService:
    """Construct a service with a hand-built rule list for unit tests.

    Each entry in `rules` must look like the JSON payload from the .NET
    backend (camelCase keys).
    """
    parsed: list[_Rule] = []
    for i, item in enumerate(rules):
        parsed.append(_Rule(
            id=int(item.get("id", i + 1)),
            domain=_normalize_domain(item.get("domain")),
            rule_type=str(item.get("ruleType") or RULE_TYPE_KEYWORD),
            pattern=str(item["pattern"]),
            reason=item.get("reason"),
            priority=int(item.get("priority") or 100),
        ))
    service = UrlExclusionService(initial_rules=parsed)
    # Prevent any backend fetch in tests.
    service._cache_expires_at = float("inf")
    return service
