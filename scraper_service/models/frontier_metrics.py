"""
Structured frontier metrics — collected during each crawl run and surfaced
through:
 - SignalR progress events (ProgressTracker.update_progress)
 - ScraperRun completion callback (report_scraping_completed →.NET)
 - Admin calibration dashboard (frontend/src/routes/admin/url-ranking-calibration)

Fields match the ScraperRun columns added in Phase 1 migration:
 FrontierUrlsScored, FrontierLlmCallsUsed, FrontierPatternCacheHitRate
"""
from __future__ import annotations

from dataclasses import dataclass, field
from typing import Any


@dataclass
class FrontierMetrics:
    """Per-run metrics snapshot from the best-first crawl frontier.

    Collected at run completion by calling
    ``FrontierService.get_metrics_snapshot()`` and passed to the .NET
    master via the existing ``report_scraping_completed`` callback path.
    """
    # Discovery
    urls_discovered: int = 0
    urls_visited: int = 0
    urls_extracted_successfully: int = 0

    # Scoring breakdown
    urls_scored_cheap: int = 0           # tier 1: pattern cache + keyword
    urls_scored_via_pattern_cache: int = 0
    urls_scored_via_keyword: int = 0
    urls_scored_via_exclusion: int = 0
    urls_scored_llm: int = 0              # tier 2

    # Budget
    llm_calls_made: int = 0
    llm_calls_budget: int = 0

    # Cache performance
    pattern_cache_hit_rate: float = 0.0   # pattern_hits / (pattern_hits + misses)

    # Quality
    avg_score_of_visited: float = 0.0
    score_buckets_visited: dict[str, int] = field(default_factory=dict)

    # Per-domain breakdown (top N spenders)
    top_domain_spending: dict[str, int] = field(default_factory=dict)

    @staticmethod
    def from_frontier_snapshot(snapshot: dict[str, Any]) -> "FrontierMetrics":
        """Build from the dict returned by FrontierService.get_metrics_snapshot()."""
        scoring = snapshot.get("scoring", {})
        pattern_hits = scoring.get("tier1_pattern_hits", 0)
        keyword = scoring.get("tier1_keyword", 0)
        exclusion = scoring.get("tier1_exclusion", 0)
        llm_scored = scoring.get("tier2_llm_scored", 0)

        total_checked = pattern_hits + keyword + exclusion + llm_scored
        cache_hit_rate = (
            pattern_hits / total_checked if total_checked > 0 else 0.0
        )

        # Average score of visited URLs from score-bucket distribution.
        score_buckets = snapshot.get("score_buckets", {})
        total_visited = sum(score_buckets.values())
        weighted_sum = 0.0
        bucket_midpoints = {
            "0.9-1.0": 0.95,
            "0.7-0.9": 0.80,
            "0.5-0.7": 0.60,
            "0.3-0.5": 0.40,
            "0.1-0.3": 0.20,
            "0.0-0.1": 0.05,
        }
        for bucket, count in score_buckets.items():
            weighted_sum += bucket_midpoints.get(bucket, 0.5) * count
        avg_score = weighted_sum / total_visited if total_visited > 0 else 0.0

        return FrontierMetrics(
            urls_discovered=snapshot.get("discovered", 0),
            urls_visited=snapshot.get("visited", 0),
            urls_extracted_successfully=snapshot.get("extracted", 0),
            urls_scored_cheap=pattern_hits + keyword + exclusion,
            urls_scored_via_pattern_cache=pattern_hits,
            urls_scored_via_keyword=keyword,
            urls_scored_via_exclusion=exclusion,
            urls_scored_llm=llm_scored,
            llm_calls_made=scoring.get("global_llm_calls_made", 0),
            llm_calls_budget=scoring.get("global_llm_call_budget", 0),
            pattern_cache_hit_rate=round(cache_hit_rate, 4),
            avg_score_of_visited=round(avg_score, 4),
            score_buckets_visited=dict(score_buckets),
            top_domain_spending=dict(scoring.get("per_domain_calls_made", {})),
        )

    def to_callback_dict(self) -> dict[str, Any]:
        """Shape consumed by the .NET ScraperRun callback endpoint to populate
        FrontierUrlsScored, FrontierLlmCallsUsed, FrontierPatternCacheHitRate.
        """
        return {
            "frontierUrlsScored": self.urls_scored_cheap + self.urls_scored_llm,
            "frontierLlmCallsUsed": self.llm_calls_made,
            "frontierPatternCacheHitRate": self.pattern_cache_hit_rate,
        }
