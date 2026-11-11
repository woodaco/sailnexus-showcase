"""
Two-tier URL scorer — the replacement for LlmLinkSelector.

Tier 1 (cheap, always runs, no LLM):
 1. UrlPatternService.lookup(url) — cross-run learning cache
 2. KeywordRelevanceScorer.score(url, anchor) — heuristic fallback
 3. UrlExclusionService.is_excluded(url) — cheap hard-reject gate
 (4. Optional embedding fast-path — shipped in Phase 8 behind a flag)

Tier 2 (expensive, batched LLM, only when needed):
 - Called by FrontierService._maybe_llm_rerank_top_k() with a list of
 URLs the frontier needs LLM judgment on.
 - Selects top-K by (heuristic + pattern cache) score so the LLM never
 burns budget on URLs that are obviously-bad or obviously-great.
 - One grammar-constrained call via the transport layer
 (``transport.chat`` with a JSON-schema response format).
 - Writes each outcome back to UrlPatternService so the NEXT URL with
 the same template is free.

Budget is enforced globally (per run) and per-domain. On exhaustion, the
scorer falls back to tier-1 for that domain — no silent URL drops, just
explicit graceful degradation to the cheaper proxy.
"""
from __future__ import annotations

import asyncio
import logging
from dataclasses import dataclass
from typing import Any, Optional
from urllib.parse import urlparse

from adaptive.keyword_scorer import KeywordRelevanceScorer
from adaptive.url_ranking_parser import (
    URL_RANKING_SYSTEM_PROMPT,
    build_url_ranking_prompt,
    build_url_ranking_schema,
    parse_url_ranking_response,
    RankedUrl,
    UrlRankingParseError,
)
from services.url_exclusion_service import UrlExclusionService
from services.url_pattern_service import PatternHit, UrlPatternService

logger = logging.getLogger(__name__)


# Score buckets the frontier reasons about. These MUST match the LLM's
# JSON Schema enum and the .NET UrlClassificationDefaults.Category.
CATEGORY_DETAIL = "detail"
CATEGORY_LISTING = "listing"
CATEGORY_PAGINATION = "pagination"
CATEGORY_NAVIGATION = "navigation"
CATEGORY_EXCLUDED = "excluded"
CATEGORY_UNKNOWN = "unknown"


@dataclass
class ScoringResult:
    """What the scorer returns for a single URL.

    One of these is attached to each FrontierEntry after scoring. The
    frontier uses `score` for priority ordering and `category` for stage
    tracking + metrics.
    """
    url: str
    score: float
    category: str
    source: str  # "pattern_cache" | "keyword" | "exclusion" | "llm" | "budget_exhausted"
    confidence: float = 0.0
    reason: str = ""


class UrlScoringService:
    """Two-tier URL scorer — see module docstring."""

    def __init__(
        self,
        transport: Any,
        pattern_service: UrlPatternService,
        exclusion_service: UrlExclusionService,
        keyword_scorer: Optional[KeywordRelevanceScorer] = None,
        max_llm_calls_per_run: int = 20,
        max_llm_calls_per_domain: int = 10,
        llm_batch_size: int = 25,
        pattern_cache_min_confidence: float = 0.8,
        pattern_cache_min_support: int = 5,
        ambiguous_heuristic_threshold: float = 0.5,
    ):
        self._transport = transport
        self._patterns = pattern_service
        self._exclusions = exclusion_service
        self._keyword_scorer = keyword_scorer or KeywordRelevanceScorer(keywords=[])

        # Budgets — enforced per run, reset via reset_run_state().
        self._max_calls_per_run = max_llm_calls_per_run
        self._max_calls_per_domain = max_llm_calls_per_domain
        self._llm_batch_size = llm_batch_size
        self._pattern_cache_min_confidence = pattern_cache_min_confidence
        self._pattern_cache_min_support = pattern_cache_min_support
        self._ambiguous_threshold = ambiguous_heuristic_threshold

        self._global_calls_made = 0
        self._per_domain_calls_made: dict[str, int] = {}

        # Metrics exposed via get_metrics_snapshot() for Phase 7 dashboards.
        self._metrics_tier1_pattern_hits = 0
        self._metrics_tier1_keyword = 0
        self._metrics_tier1_exclusion = 0
        self._metrics_tier2_llm = 0
        self._metrics_budget_exhausted = 0

    # ── Tier 1: cheap scoring ──────────────────────────────────────────────

    async def score_cheap(
        self,
        url: str,
        anchor_text: Optional[str] = None,
    ) -> ScoringResult:
        """Return a tier-1 score for the URL without calling the LLM.

        Resolution order:
        1. Exclusion rules → score 0.0, category "excluded"
        2. Pattern cache → cached category and score_ema
        3. Keyword scorer → heuristic score, category "unknown"
        """
        if not url:
            return ScoringResult(
                url=url, score=0.0, category=CATEGORY_UNKNOWN,
                source="empty", reason="Empty URL",
            )

        # 1. Hard exclusion gate
        if await self._exclusions.is_excluded(url):
            self._metrics_tier1_exclusion += 1
            return ScoringResult(
                url=url, score=0.0, category=CATEGORY_EXCLUDED,
                source="exclusion", reason="Matched UrlExclusionRule",
            )

        # 2. Pattern cache — the cross-run learning payoff
        pattern_hit = await self._patterns.lookup(url)
        if self._is_trustworthy_pattern(pattern_hit):
            self._metrics_tier1_pattern_hits += 1
            assert pattern_hit is not None
            if pattern_hit.is_blacklisted:
                return ScoringResult(
                    url=url,
                    score=0.0,
                    category=CATEGORY_EXCLUDED,
                    source="pattern_cache",
                    confidence=pattern_hit.confidence,
                    reason="Pattern blacklisted",
                )
            return ScoringResult(
                url=url,
                score=pattern_hit.score_ema,
                category=pattern_hit.category,
                source="pattern_cache",
                confidence=pattern_hit.confidence,
                reason=f"Pattern cache ({pattern_hit.support_count} observations)",
            )

        # 3. Keyword heuristic — a rough guess when we have nothing better.
        heuristic_score = self._keyword_scorer.score(url, anchor_text)
        self._metrics_tier1_keyword += 1
        return ScoringResult(
            url=url,
            score=heuristic_score,
            category=CATEGORY_UNKNOWN,
            source="keyword",
            reason="Keyword heuristic" if heuristic_score > 0 else "No keyword match",
        )

    async def score_cheap_batch(
        self,
        urls_with_anchors: list[tuple[str, Optional[str]]],
    ) -> list[ScoringResult]:
        """Score many URLs in parallel. Exclusion checks and pattern lookups
        are already async-friendly; we just gather them."""
        tasks = [self.score_cheap(url, anchor) for url, anchor in urls_with_anchors]
        return await asyncio.gather(*tasks)

    # ── Tier 2: batched LLM scoring ────────────────────────────────────────

    async def score_with_llm(
        self,
        candidates: list[dict],
        domain_context: Optional[str] = None,
        learned_hints: Optional[list[str]] = None,
    ) -> list[ScoringResult]:
        """Rank a batch of candidates via the LLM.

        Args:
        candidates: List of dicts with keys ``url`` (required),
        ``anchor_text`` (optional), ``parent_url`` (optional),
        ``depth`` (optional). These shapes match what
        ``LlmClient.rank_urls_structured`` expects.
        domain_context: Short crawl goal blurb passed to the LLM.
        learned_hints: Optional per-domain hints from prior runs.

        Returns:
        ScoringResult per input candidate. When the budget is exhausted
        or the LLM fails, returns empty list so the caller can fall
        back to tier-1 — the frontier treats that as "try again with
        cheaper tools" rather than "abort this URL".
        """
        if not candidates:
            return []

        # Enforce budgets. If the global budget is exhausted we emit an
        # empty list and the caller falls back to tier-1.
        if self._global_calls_made >= self._max_calls_per_run:
            self._metrics_budget_exhausted += 1
            logger.debug(
                "LLM URL ranking global budget exhausted (%d/%d) — falling back to tier-1",
                self._global_calls_made, self._max_calls_per_run,
            )
            return []

        # Per-domain budget — partition candidates by domain and only LLM-rank
        # the ones whose domains still have budget.
        grouped: dict[str, list[dict]] = {}
        for entry in candidates:
            domain = _domain_of(entry.get("url", ""))
            if not domain:
                continue
            if self._per_domain_calls_made.get(domain, 0) >= self._max_calls_per_domain:
                continue
            grouped.setdefault(domain, []).append(entry)

        if not grouped:
            self._metrics_budget_exhausted += 1
            logger.debug("LLM URL ranking per-domain budgets exhausted — falling back to tier-1")
            return []

        # Flatten for a single LLM call. We include all budget-approved
        # candidates in one request to minimize token overhead.
        eligible = [entry for batch in grouped.values() for entry in batch]
        eligible = eligible[: self._llm_batch_size]

        self._global_calls_made += 1
        for domain in {_domain_of(e.get("url", "")) for e in eligible}:
            if domain:
                self._per_domain_calls_made[domain] = self._per_domain_calls_made.get(domain, 0) + 1

        try:
            ranked = await self._call_llm_ranker(
                eligible,
                domain_context=domain_context,
                learned_hints=learned_hints,
            )
        except Exception as exc:
            logger.warning("LLM URL ranking call failed: %s. Falling back to tier-1.", exc)
            return []

        if not ranked:
            return []

        self._metrics_tier2_llm += len(ranked)

        # Build result list + push outcomes to the pattern store so future
        # runs (and the rest of this run) benefit.
        results: list[ScoringResult] = []
        for item in ranked:
            ranked_url = item.url
            category = item.category
            score = item.score
            reason = item.reason

            results.append(ScoringResult(
                url=ranked_url,
                score=score,
                category=str(category),
                source="llm",
                reason=str(reason)[:200],
            ))

            # Write-back to pattern store so repeat crawls of this template
            # skip tier-2 entirely.
            try:
                success = score >= 0.5 and category not in (
                    CATEGORY_EXCLUDED, CATEGORY_NAVIGATION, CATEGORY_UNKNOWN
                )
                await self._patterns.record_local_outcome(
                    url=ranked_url,
                    category=str(category),
                    score=score,
                    success=success,
                    source="llm_scoring",
                )
            except Exception as exc:
                logger.debug(
                    "Pattern store write-back failed for %s: %s", ranked_url, exc,
                )

        return results

    # ── Budget / metrics accessors ─────────────────────────────────────────

    def reset_run_state(self) -> None:
        """Called by FrontierService at the start of each run."""
        self._global_calls_made = 0
        self._per_domain_calls_made = {}

    def can_spend_global(self) -> bool:
        return self._global_calls_made < self._max_calls_per_run

    def can_spend_for_domain(self, domain: str) -> bool:
        if not self.can_spend_global():
            return False
        return self._per_domain_calls_made.get(domain, 0) < self._max_calls_per_domain

    def get_metrics_snapshot(self) -> dict[str, Any]:
        return {
            "tier1_pattern_hits": self._metrics_tier1_pattern_hits,
            "tier1_keyword": self._metrics_tier1_keyword,
            "tier1_exclusion": self._metrics_tier1_exclusion,
            "tier2_llm_scored": self._metrics_tier2_llm,
            "budget_exhausted_events": self._metrics_budget_exhausted,
            "global_llm_calls_made": self._global_calls_made,
            "global_llm_call_budget": self._max_calls_per_run,
            "per_domain_calls_made": dict(self._per_domain_calls_made),
        }

    # ── Internals ──────────────────────────────────────────────────────────

    async def _call_llm_ranker(
        self,
        eligible: list[dict],
        *,
        domain_context: Optional[str],
        learned_hints: Optional[list[str]],
    ) -> list[RankedUrl]:
        """Issue a single grammar-constrained chat call and parse the result."""
        from transport import ChatRequest, TokenBudget
        from config import get_config

        user_prompt = build_url_ranking_prompt(
            eligible,
            domain_context=domain_context,
            learned_hints=learned_hints,
        )

        llm_cfg = get_config().llm
        cw = llm_cfg.context_window_size or 32768
        nr = llm_cfg.num_predict if (llm_cfg.num_predict and llm_cfg.num_predict > 0) else 2048
        prompt_overhead = 2000
        safety_margin = 256
        content = max(1, cw - nr - prompt_overhead - safety_margin)
        budget = TokenBudget(
            context_window=cw,
            response_tokens=nr,
            prompt_overhead=prompt_overhead,
            content_tokens=content,
            safety_margin=safety_margin,
        )

        schema = build_url_ranking_schema(strict=True)
        req = ChatRequest(
            messages=[
                {"role": "system", "content": URL_RANKING_SYSTEM_PROMPT},
                {"role": "user", "content": user_prompt},
            ],
            model=llm_cfg.model_name or "",
            budget=budget,
            operation_type="url_ranking",
            response_format={"type": "json_schema", "json_schema": schema},
            temperature=0.1,
        )

        resp = await self._transport.chat(req)
        if resp.error:
            raise RuntimeError(f"LLM URL ranking error: {resp.error}")

        try:
            return parse_url_ranking_response(
                resp.content or "",
                expected_urls=[e.get("url", "") for e in eligible],
            )
        except UrlRankingParseError as exc:
            raise RuntimeError(str(exc)) from exc

    def _is_trustworthy_pattern(self, hit: Optional[PatternHit]) -> bool:
        if hit is None:
            return False
        if hit.is_user_override:
            # Admin-locked rows are always authoritative.
            return True
        if hit.is_blacklisted:
            # Blacklist is an authoritative negative signal.
            return True
        if hit.support_count < self._pattern_cache_min_support:
            return False
        if hit.confidence < self._pattern_cache_min_confidence:
            return False
        return True


def _domain_of(url: str) -> str:
    if not url:
        return ""
    try:
        parsed = urlparse(url)
    except ValueError:
        return ""
    host = (parsed.hostname or "").lower()
    if host.startswith("www."):
        host = host[4:]
    return host
