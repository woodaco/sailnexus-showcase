"""Single Python-side cache for the .NET ``AdaptiveLearningRule`` schema.

This replaces the duplicate ``RejectionFeedbackStore.known_rules`` dict.
Lookups happen on the hot extraction path (``ExtractionAdaptiveLearner``)
so the cache must be cheap to query and invalidated promptly when .NET
deactivates a rule.

Invalidation
------------
* TTL pulled from
  ``GET /api/SemanticIntelligence/learning/configuration/runtime`` (see
  ``AdaptiveLearningConfiguration.RuleCacheTtlMinutes``). Re-read every 5
  minutes — operators changing the knob from the admin UI take effect
  within five minutes without a service restart.
* Stream-driven via :mod:`streams.learning_rules_consumer`: when .NET
  publishes ``rule_deactivated`` or ``rule_metric_updated`` envelopes,
  the consumer calls :meth:`AdaptiveRulesCache.invalidate_rule` so the
  next extraction sees the change immediately (no TTL wait).
"""

from __future__ import annotations

import asyncio
import os
import time
from typing import Any, Dict, List, Optional

import structlog

from constants.config_keys import ConfigKeys

logger = structlog.get_logger(__name__)


# How long to trust the runtime-config TTL value before re-reading it.
_RUNTIME_CONFIG_REFRESH_S = 5 * 60

# Hard cap on cache lifetime if .NET is unreachable / config has no TTL.
# Picked > the default 15-minute TTL so admin actions still propagate
# within a single hour even when the runtime endpoint is down.
_DEFAULT_TTL_MINUTES = 15
_TTL_HARD_CAP_MINUTES = 60


class AdaptiveRulesCache:
    """Local mirror of the active ``AdaptiveLearningRule`` set.

    Single producer of rule data for the extraction pipeline. Rules are
    fetched lazily on first access per ``(domain, scraper_id)`` shard and
    invalidated by the learning_rules stream consumer.
    """

    def __init__(self):
        # Cache shards: keyed by (domain, scraper_id) so different
        # workers extracting on different sites don't share invalidations.
        # Value: dict of source_rule_id → rule dict (matches the shape
        # returned by GET /learning/rules/active).
        self._shards: Dict[tuple, Dict[str, Dict[str, Any]]] = {}
        self._shard_fetched_at: Dict[tuple, float] = {}
        self._shard_lock = asyncio.Lock()

        # Runtime config (TTL + flags). Refreshed every 5 minutes.
        self._ttl_minutes: int = _DEFAULT_TTL_MINUTES
        self._runtime_cfg_fetched_at: float = 0.0

    # ------------------------------------------------------------------
    # Public API consumed by ExtractionAdaptiveLearner
    # ------------------------------------------------------------------

    async def get_rules_for_field(
        self,
        *,
        domain: str,
        scraper_id: int,
        field_name: Optional[str] = None,
        active_only: bool = True,
    ) -> List[Dict[str, Any]]:
        """Return active rules matching ``(domain, scraper_id, field_name)``,
        ordered by priority desc then confidence desc."""
        shard_key = (self._normalize_domain(domain), int(scraper_id))
        await self._ensure_shard_fresh(shard_key, domain, scraper_id)

        shard = self._shards.get(shard_key, {})
        out: List[Dict[str, Any]] = []
        for rule in shard.values():
            if active_only and not rule.get("is_active", True):
                continue
            if field_name is not None and rule.get("field_name") not in (None, "", field_name):
                continue
            out.append(rule)
        out.sort(
            key=lambda r: (-(r.get("priority") or 0), -(float(r.get("confidence_score") or 0.0))))
        return out

    def invalidate_rule(self, source_rule_id: str) -> int:
        """Drop a rule from every shard that has it cached.

        Called by the learning_rules stream consumer when .NET publishes
        ``rule_deactivated`` / ``rule_metric_updated``. Returns the count
        of shards that contained the rule (mainly useful for tests).
        """
        touched = 0
        for key, shard in self._shards.items():
            if source_rule_id in shard:
                del shard[source_rule_id]
                touched += 1
                logger.debug(
                    "Invalidated rule from shard",
                    source_rule_id=source_rule_id,
                    shard_key=key,
                )
        return touched

    def invalidate_all(self) -> int:
        """Drop every shard. Returns the number of shards cleared."""
        n = len(self._shards)
        self._shards.clear()
        self._shard_fetched_at.clear()
        logger.info("Cleared all adaptive rule cache shards", count=n)
        return n

    def insert_proposed_rule(self, rule: Dict[str, Any]) -> None:
        """Mirror a freshly-proposed rule into the cache so the next
        ``get_rules_for_field`` lookup sees it without waiting on the
        next fetch cycle. Called by ``RejectionFeedbackStore`` after it
        publishes a ``rule_proposed`` envelope."""
        source_rule_id = str(rule.get("rule_id") or "").strip()
        if not source_rule_id:
            return
        domain = self._normalize_domain(rule.get("domain") or "")
        scraper_id = int(rule.get("scraper_id") or 0)
        shard_key = (domain, scraper_id)
        self._shards.setdefault(shard_key, {})[source_rule_id] = rule

    # ------------------------------------------------------------------
    # Internals
    # ------------------------------------------------------------------

    async def _ensure_shard_fresh(self, shard_key: tuple, domain: str, scraper_id: int) -> None:
        now = time.monotonic()
        ttl_s = await self._current_ttl_seconds()
        fetched_at = self._shard_fetched_at.get(shard_key, 0.0)
        if shard_key in self._shards and (now - fetched_at) < ttl_s:
            return

        async with self._shard_lock:
            # Re-check inside the lock — concurrent waiters dedupe.
            now = time.monotonic()
            fetched_at = self._shard_fetched_at.get(shard_key, 0.0)
            if shard_key in self._shards and (now - fetched_at) < ttl_s:
                return

            rules = await self._fetch_active_rules(domain, scraper_id)
            self._shards[shard_key] = {str(r.get("rule_id") or r.get("ruleId") or ""): r for r in rules if r.get("rule_id") or r.get("ruleId")}
            self._shard_fetched_at[shard_key] = now
            logger.debug(
                "Refreshed adaptive rules shard",
                shard_key=shard_key,
                count=len(self._shards[shard_key]),
            )

    async def _current_ttl_seconds(self) -> float:
        now = time.monotonic()
        if (now - self._runtime_cfg_fetched_at) < _RUNTIME_CONFIG_REFRESH_S:
            return self._ttl_minutes * 60.0
        await self._refresh_runtime_config()
        return self._ttl_minutes * 60.0

    async def _refresh_runtime_config(self) -> None:
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
            from config import get_config

            config = get_config().service_urls
            api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")
            if not config.backend_url or not api_key:
                self._runtime_cfg_fetched_at = time.monotonic()
                return

            client = get_aspnet_client()
            http = await client._get_client()
            url = f"{config.backend_url}/api/SemanticIntelligence/learning/configuration/runtime"
            resp = await http.get(url, headers={"X-API-Key": api_key})
            if resp.status_code == 200:
                data = resp.json() or {}
                ttl = int(data.get("ruleCacheTtlMinutes") or _DEFAULT_TTL_MINUTES)
                # Clamp so a misconfigured value can't disable caching entirely.
                self._ttl_minutes = max(1, min(_TTL_HARD_CAP_MINUTES, ttl))
            else:
                logger.debug(
                    "Runtime config endpoint returned %s; keeping previous TTL %dmin",
                    resp.status_code, self._ttl_minutes,
                )
        except Exception as exc:
            logger.debug(
                "Failed to refresh runtime config (using cached TTL %dmin): %s",
                self._ttl_minutes, exc,
            )
        finally:
            self._runtime_cfg_fetched_at = time.monotonic()

    async def _fetch_active_rules(self, domain: str, scraper_id: int) -> List[Dict[str, Any]]:
        try:
            from integrations.aspnet_http_client import get_aspnet_http_client as get_aspnet_client
            from config import get_config

            config = get_config().service_urls
            api_key = os.environ.get(ConfigKeys.PYTHON_SCRAPER_API_KEY, "")
            if not config.backend_url or not api_key:
                return []

            client = get_aspnet_client()
            http = await client._get_client()
            params: Dict[str, Any] = {"limit": 500}
            if domain:
                params["domain"] = domain
            if scraper_id:
                params["scraperId"] = scraper_id
            url = f"{config.backend_url}/api/SemanticIntelligence/learning/rules/active"
            resp = await http.get(url, headers={"X-API-Key": api_key}, params=params)
            if resp.status_code != 200:
                logger.warning(
                    "learning/rules/active returned %s for domain=%s scraper_id=%s",
                    resp.status_code, domain, scraper_id,
                )
                return []

            data = resp.json() or {}
            rules = data.get("rules") or []
            # Normalise the keys to snake_case for downstream code paths.
            normalised: List[Dict[str, Any]] = []
            for r in rules:
                normalised.append({
                    "rule_id": r.get("ruleId") or r.get("rule_id") or str(r.get("id") or ""),
                    "rule_name": r.get("ruleName") or r.get("rule_name"),
                    "rule_type": r.get("ruleType") or r.get("rule_type"),
                    "rule_category": r.get("ruleCategory") or r.get("rule_category"),
                    "domain": r.get("domain"),
                    "field_name": r.get("fieldName") or r.get("field_name"),
                    "scraper_id": r.get("scraperId") or r.get("scraper_id"),
                    "is_active": True,
                    "priority": int(r.get("priority") or 0),
                    "confidence_score": float(r.get("confidenceScore") or r.get("confidence_score") or 0.0),
                    "impact_score": float(r.get("impactScore") or r.get("impact_score") or 0.0),
                    "rule_version": int(r.get("ruleVersion") or r.get("rule_version") or 1),
                    "conditions": _maybe_parse_json(r.get("conditionsJson") or r.get("conditions")),
                    "actions": _maybe_parse_json(r.get("actionsJson") or r.get("actions")),
                })
            return normalised
        except Exception as exc:
            logger.warning("Failed to fetch active rules: %s", exc)
            return []

    @staticmethod
    def _normalize_domain(domain: str) -> str:
        domain = (domain or "").lower().strip()
        if domain.startswith("www."):
            domain = domain[4:]
        return domain


def _maybe_parse_json(value: Any) -> Any:
    """Accept either a dict/list (already parsed) or a JSON string."""
    if value is None or isinstance(value, (dict, list)):
        return value
    if isinstance(value, str):
        try:
            import json
            return json.loads(value)
        except Exception:
            return value
    return value


# Module-level singleton — matches the pattern used by LearnedRulesService.
_adaptive_rules_cache: Optional[AdaptiveRulesCache] = None


def get_adaptive_rules_cache() -> AdaptiveRulesCache:
    """Return the process-wide :class:`AdaptiveRulesCache` instance."""
    global _adaptive_rules_cache
    if _adaptive_rules_cache is None:
        _adaptive_rules_cache = AdaptiveRulesCache()
    return _adaptive_rules_cache
