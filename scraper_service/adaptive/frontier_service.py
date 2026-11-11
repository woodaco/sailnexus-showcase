"""
Frontier service — best-first crawl with LLM-driven priority.

Replaces the pure BFS loop that used to live in
URLDiscoveryService.discover_urls. The key architectural shift:

 BEFORE: BFS FIFO → collect all URLs → post-hoc LLM ranking → crawl
 Top-K (LLM has no influence on which URLs get visited)

 AFTER: Best-first heap → LLM scores are the priority function
 (next URL is always the one the LLM currently believes
 most likely to yield a high-value extraction)

The heap is populated with tier-1 (cheap) scores on every link
discovery, and tier-2 (LLM) rescoring happens in batches via
_maybe_llm_rerank_top_k() called once per pop cycle. Lazy scoring is
safe because heapq only needs the top entry to be correctly scored at
pop time — if a newly-discovered URL with a cheap score transiently
wins, the next rerank promotes it to the LLM before it commits.

Closed feedback loop: every fetch outcome is pushed into
UrlPatternService.record_local_outcome, which updates the in-process
EMA immediately AND posts the observation to the .NET master for
durable EMA / Wilson / auto-promote / auto-blacklist math.

The frontier owns:
 - the priority heap and dedup set
 - the cheap-score enqueue path
 - the LLM rerank trigger
 - the exclusion gate (delegated to UrlExclusionService)
 - link extraction from HTML

It does NOT own:
 - HTTP fetching → injected as fetch_fn
 - content extraction / validation → injected as process_fn
 - pattern math → delegated to UrlPatternLearningService via POST
"""
from __future__ import annotations

import heapq
import itertools
import logging
import re
from dataclasses import dataclass, field
from typing import Any, Awaitable, Callable, Optional
from urllib.parse import urljoin, urlparse

try:
    from bs4 import BeautifulSoup
    BS4_AVAILABLE = True
except ImportError:
    BS4_AVAILABLE = False
    BeautifulSoup = None  # type: ignore[assignment]

from adaptive.url_scoring_service import (
    CATEGORY_DETAIL,
    CATEGORY_EXCLUDED,
    CATEGORY_UNKNOWN,
    UrlScoringService,
)

logger = logging.getLogger(__name__)


# Weights for expected-value computation — encode the frontier's priority
# policy. Quality of score dominates, with minor tiebreakers for depth
# (prefer shallower when scores tie) and recency (prefer newer so the
# frontier doesn't starve freshly-discovered URLs).
SCORE_WEIGHT = 0.60
RECENCY_WEIGHT = 0.25
DEPTH_WEIGHT = 0.15

# How many newly-pushed (or stale) entries we LLM-rerank in a single pass.
# Amortizes the LLM cost across many discoveries per call. Matches the
# llm_batch_size used in UrlScoringService by default.
DEFAULT_RERANK_BATCH_SIZE = 25


FetchFn = Callable[[str], Awaitable[Optional[str]]]
"""Signature for the HTML fetcher injected by the orchestrator.

Takes a URL, returns the page HTML (or None on failure). Failures are
logged and treated as "skip this URL" — they do not abort the crawl.
"""


@dataclass
class ProcessOutcome:
    """Structured result returned from process_fn.

    The orchestrator populates `success` based on whether extraction
    produced usable listings, and optionally overrides category if it
    has better information than the scorer did.
    """
    success: bool
    category: Optional[str] = None
    extracted_count: int = 0
    reason: str = ""


ProcessFn = Callable[[str, str, "FrontierEntry"], Awaitable[ProcessOutcome]]
"""Signature for the content processor injected by the orchestrator.

Receives (url, html, frontier_entry) and returns a ProcessOutcome
describing whether the fetch was a success for learning purposes.
"""


ProgressFn = Callable[[dict[str, Any]], Awaitable[None]]
"""Signature for the optional progress reporter.

Called once per frontier step with a metrics snapshot. SignalR reporting
in Phase 7 wires this to the progress tracker.
"""


@dataclass
class FrontierEntry:
    """One URL in the priority heap.

    Fields annotated with ``compare=False`` are excluded from the heap
    ordering — only ``sort_key`` and ``discovery_seq`` participate in
    comparison so two entries with identical priorities sort stably by
    discovery order.
    """
    sort_key: float
    discovery_seq: int
    url: str = field(compare=False)
    depth: int = field(compare=False)
    parent_url: Optional[str] = field(compare=False, default=None)
    anchor_text: Optional[str] = field(compare=False, default=None)
    heuristic_score: float = field(compare=False, default=0.0)
    pattern_score: Optional[float] = field(compare=False, default=None)
    llm_score: Optional[float] = field(compare=False, default=None)
    category: str = field(compare=False, default=CATEGORY_UNKNOWN)
    reason: str = field(compare=False, default="")
    scored_at_seq: int = field(compare=False, default=0)

    def __lt__(self, other: "FrontierEntry") -> bool:  # type: ignore[override]
        # heapq is a min-heap; we store NEGATIVE expected_value in sort_key
        # so the entry with the HIGHEST expected value pops first. Ties fall
        # through to discovery_seq (lower = older = wins).
        if self.sort_key != other.sort_key:
            return self.sort_key < other.sort_key
        return self.discovery_seq < other.discovery_seq

    def best_available_score(self) -> float:
        """Return the highest-tier score the entry has so far.
        LLM > pattern cache > keyword heuristic."""
        if self.llm_score is not None:
            return self.llm_score
        if self.pattern_score is not None:
            return self.pattern_score
        return self.heuristic_score


@dataclass
class FrontierResult:
    """Final roll-up returned from run()."""
    seed_url: str
    visited_count: int
    extracted_count: int
    discovered_count: int
    skipped_excluded: int
    skipped_fetch_failed: int
    score_buckets: dict[str, int] = field(default_factory=dict)


class FrontierService:
    """Best-first crawl frontier — see module docstring."""

    def __init__(
        self,
        scoring_service: UrlScoringService,
        rerank_batch_size: int = DEFAULT_RERANK_BATCH_SIZE,
        ambiguous_threshold: float = 0.5,
    ):
        self._scoring = scoring_service
        self._rerank_batch_size = rerank_batch_size
        self._ambiguous_threshold = ambiguous_threshold

        # Per-run state — reset via _reset_run_state().
        self._heap: list[FrontierEntry] = []
        self._seen: set[str] = set()
        self._seq_counter = itertools.count()
        self._visited = 0
        self._extracted = 0
        self._discovered = 0
        self._skipped_excluded = 0
        self._skipped_fetch_failed = 0
        self._score_buckets: dict[str, int] = {}
        self._current_domain_context: Optional[str] = None

    # ── Public API ─────────────────────────────────────────────────────────

    async def run(
        self,
        seed_url: str,
        max_urls: int,
        max_depth: int,
        fetch_fn: FetchFn,
        process_fn: ProcessFn,
        progress_fn: Optional[ProgressFn] = None,
        domain_context: Optional[str] = None,
    ) -> FrontierResult:
        """Execute a best-first crawl starting from ``seed_url``.

        Args:
        seed_url: The URL the crawl starts from.
        max_urls: Hard cap on total URLs visited.
        max_depth: Hard cap on link-following depth (seed is depth 0).
        fetch_fn: Async callable (url) → html or None.
        process_fn: Async callable (url, html, entry) → ProcessOutcome.
        progress_fn: Optional async callable (metrics_snapshot) → None.
        domain_context: Short crawl goal passed to the LLM tier.
        """
        self._reset_run_state()
        self._current_domain_context = domain_context
        self._scoring.reset_run_state()

        # Seed the heap. The seed URL bypasses tier-1 exclusion because
        # the caller explicitly chose it — if exclusion lists filter it,
        # that's a config bug the admin should see.
        await self._enqueue(
            url=seed_url, depth=0, parent_url=None, anchor_text=None,
            skip_exclusion_check=True,
        )

        while self._heap and self._visited < max_urls:
            # Rerank top unscored entries if we have enough for a batch.
            # This is the LLM amortization point — one call per loop
            # iteration rather than one per URL.
            await self._maybe_llm_rerank_top_k()

            if not self._heap:
                break

            entry = heapq.heappop(self._heap)

            # Late exclusion re-check (rules may have changed since enqueue,
            # and seeds bypassed the check at enqueue time).
            if await self._scoring._exclusions.is_excluded(entry.url):
                self._skipped_excluded += 1
                continue

            try:
                html = await fetch_fn(entry.url)
            except Exception as exc:
                logger.warning("Fetch failed for %s: %s", entry.url, exc)
                html = None

            if not html:
                self._skipped_fetch_failed += 1
                continue

            self._visited += 1
            bucket = _score_bucket(entry.best_available_score())
            self._score_buckets[bucket] = self._score_buckets.get(bucket, 0) + 1

            outcome: ProcessOutcome
            try:
                outcome = await process_fn(entry.url, html, entry)
            except Exception as exc:
                logger.warning("process_fn raised for %s: %s", entry.url, exc)
                outcome = ProcessOutcome(success=False, reason=f"process exception: {exc}")

            if outcome.success:
                self._extracted += outcome.extracted_count or 1

            # Record the outcome in the pattern cache. The .NET master
            # owns authoritative EMA / Wilson / promote math; this updates
            # the local shadow so the current run's late-stage scoring
            # reflects the observation immediately.
            try:
                observed_category = (
                    outcome.category
                    or (entry.category if entry.category != CATEGORY_UNKNOWN else CATEGORY_DETAIL if outcome.success else CATEGORY_EXCLUDED)
                )
                await self._scoring._patterns.record_local_outcome(
                    url=entry.url,
                    category=observed_category,
                    score=entry.best_available_score() if outcome.success else 0.0,
                    success=outcome.success,
                    source="frontier_outcome",
                )
            except Exception as exc:
                logger.debug("Outcome record failed for %s: %s", entry.url, exc)

            # Expand: enqueue newly-discovered links at depth+1.
            if entry.depth + 1 < max_depth:
                for link_url, anchor in extract_links_from_html(html, entry.url):
                    await self._enqueue(
                        url=link_url,
                        depth=entry.depth + 1,
                        parent_url=entry.url,
                        anchor_text=anchor,
                    )

            if progress_fn is not None:
                try:
                    await progress_fn(self.get_metrics_snapshot())
                except Exception as exc:
                    logger.debug("progress_fn raised: %s", exc)

        return FrontierResult(
            seed_url=seed_url,
            visited_count=self._visited,
            extracted_count=self._extracted,
            discovered_count=self._discovered,
            skipped_excluded=self._skipped_excluded,
            skipped_fetch_failed=self._skipped_fetch_failed,
            score_buckets=dict(self._score_buckets),
        )

    def get_metrics_snapshot(self) -> dict[str, Any]:
        """Frontier state snapshot for the progress reporter / dashboards."""
        return {
            "heap_size": len(self._heap),
            "visited": self._visited,
            "extracted": self._extracted,
            "discovered": self._discovered,
            "skipped_excluded": self._skipped_excluded,
            "skipped_fetch_failed": self._skipped_fetch_failed,
            "score_buckets": dict(self._score_buckets),
            "scoring": self._scoring.get_metrics_snapshot(),
        }

    # ── Internals ──────────────────────────────────────────────────────────

    def _reset_run_state(self) -> None:
        self._heap = []
        self._seen = set()
        self._seq_counter = itertools.count()
        self._visited = 0
        self._extracted = 0
        self._discovered = 0
        self._skipped_excluded = 0
        self._skipped_fetch_failed = 0
        self._score_buckets = {}

    async def _enqueue(
        self,
        url: str,
        depth: int,
        parent_url: Optional[str],
        anchor_text: Optional[str],
        skip_exclusion_check: bool = False,
    ) -> None:
        """Add a URL to the heap at the given depth.

        Dedupes on exact URL. Scores cheaply (tier-1) and skips hard
        exclusions. The LLM tier happens later in ``_maybe_llm_rerank_top_k``.
        """
        if not url or url in self._seen:
            return
        self._seen.add(url)
        self._discovered += 1

        # Tier-1 scoring. If the URL is excluded we drop it now rather
        # than carrying it on the heap.
        scoring = await self._scoring.score_cheap(url, anchor_text=anchor_text)
        if scoring.source == "exclusion" and not skip_exclusion_check:
            self._skipped_excluded += 1
            return

        heuristic_score = 0.0
        pattern_score: Optional[float] = None
        category = scoring.category
        reason = scoring.reason

        if scoring.source == "pattern_cache":
            pattern_score = scoring.score
            heuristic_score = scoring.score
        else:
            heuristic_score = scoring.score

        entry = FrontierEntry(
            sort_key=0.0,  # will be filled by _recompute_sort_key
            discovery_seq=next(self._seq_counter),
            url=url,
            depth=depth,
            parent_url=parent_url,
            anchor_text=anchor_text,
            heuristic_score=heuristic_score,
            pattern_score=pattern_score,
            llm_score=None,
            category=category,
            reason=reason,
        )
        self._recompute_sort_key(entry)
        heapq.heappush(self._heap, entry)

    async def _maybe_llm_rerank_top_k(self) -> None:
        """Batch-LLM-score the top unscored entries in the heap.

        Selects entries that:
        - Have no llm_score yet
        - Have an ambiguous heuristic/pattern score (< threshold)
        - Are among the top N candidates when ordered by current best-score

        Skips entries already LLM-scored or in blacklist/high-confidence
        pattern categories (tier 1 already decided those authoritatively).
        """
        if not self._heap:
            return

        # Find all unscored ambiguous candidates. We sort them by current
        # best-score descending so the LLM evaluates the most promising
        # URLs first if the batch size limit kicks in.
        candidates: list[FrontierEntry] = []
        for entry in self._heap:
            if entry.llm_score is not None:
                continue
            if entry.category in (CATEGORY_EXCLUDED,):
                continue
            if entry.best_available_score() >= self._ambiguous_threshold:
                # Tier 1 is already confident — don't spend LLM on these.
                continue
            candidates.append(entry)

        if not candidates:
            return

        # Only rerank once we have a batch worth calling for, OR when the
        # top-of-heap is in the candidate list (prevents stalling on a
        # sparse frontier).
        top_of_heap_is_candidate = self._heap[0] in candidates
        if (
            len(candidates) < self._rerank_batch_size
            and not top_of_heap_is_candidate
        ):
            return

        candidates.sort(key=lambda e: e.best_available_score(), reverse=True)
        selected = candidates[: self._rerank_batch_size]

        llm_input = [
            {
                "url": e.url,
                "anchor_text": e.anchor_text,
                "parent_url": e.parent_url,
                "depth": e.depth,
            }
            for e in selected
        ]

        results = await self._scoring.score_with_llm(
            candidates=llm_input,
            domain_context=self._current_domain_context,
        )
        if not results:
            # Budget exhausted or LLM failed — graceful degradation.
            # The entries stay in the heap with their tier-1 scores.
            return

        # Map URL → entry for fast update.
        url_to_entry = {e.url: e for e in selected}
        for result in results:
            entry = url_to_entry.get(result.url)
            if entry is None:
                continue
            entry.llm_score = result.score
            entry.category = result.category
            entry.reason = result.reason
            entry.scored_at_seq = next(self._seq_counter)
            self._recompute_sort_key(entry)

        # Re-heapify because we mutated sort keys in place.
        heapq.heapify(self._heap)

    def _recompute_sort_key(self, entry: FrontierEntry) -> None:
        """Set ``sort_key`` to the negated expected_value so heapq's
        min-heap behaves as a max-heap over expected value."""
        best = entry.best_available_score()
        # Depth bonus: prefer shallower URLs when scores are tied. The
        # bonus decays with depth so deep URLs still get through on merit.
        depth_bonus = 1.0 / (1.0 + entry.depth)
        # Recency bonus: brand-new entries get a tiny boost so the
        # frontier doesn't starve them. Tiebreaker only.
        recency_bonus = 1.0  # All current entries are "recent enough".
        expected_value = (
            SCORE_WEIGHT * best
            + RECENCY_WEIGHT * recency_bonus
            + DEPTH_WEIGHT * depth_bonus
        )
        entry.sort_key = -expected_value


# ── Link extraction (pure helper) ─────────────────────────────────────────

_HREF_REGEX = re.compile(r'href=["\']([^"\']+)["\']', re.IGNORECASE)


def extract_links_from_html(
    html: str,
    base_url: str,
) -> list[tuple[str, Optional[str]]]:
    """Extract ``(absolute_url, anchor_text)`` pairs from an HTML document.

    Uses BeautifulSoup when available so anchor text comes out clean; falls
    back to a regex pass that returns None for anchor text otherwise.
    Same-host filtering is NOT applied here — the frontier dedups and the
    scorer filters; this helper just extracts.
    """
    if not html:
        return []

    pairs: list[tuple[str, Optional[str]]] = []

    if BS4_AVAILABLE:
        try:
            soup = BeautifulSoup(html, "html.parser")
            for anchor in soup.find_all("a", href=True):
                href = anchor.get("href", "").strip()
                if not href or href.startswith(("#", "javascript:", "mailto:", "tel:")):
                    continue
                try:
                    absolute = urljoin(base_url, href)
                except ValueError:
                    continue
                # Filter fragment-only references after join.
                parsed = urlparse(absolute)
                if not parsed.scheme or not parsed.netloc:
                    continue
                text = anchor.get_text(strip=True) or None
                pairs.append((absolute, text))
            return pairs
        except Exception as exc:
            logger.debug("BeautifulSoup link extraction failed: %s. Falling back to regex.", exc)

    # Regex fallback — no anchor text but still produces absolute URLs.
    for match in _HREF_REGEX.finditer(html):
        href = match.group(1).strip()
        if not href or href.startswith(("#", "javascript:", "mailto:", "tel:")):
            continue
        try:
            absolute = urljoin(base_url, href)
        except ValueError:
            continue
        parsed = urlparse(absolute)
        if not parsed.scheme or not parsed.netloc:
            continue
        pairs.append((absolute, None))
    return pairs


def _score_bucket(score: float) -> str:
    """Map a 0.0-1.0 score to a histogram bucket label for dashboards."""
    if score >= 0.9:
        return "0.9-1.0"
    if score >= 0.7:
        return "0.7-0.9"
    if score >= 0.5:
        return "0.5-0.7"
    if score >= 0.3:
        return "0.3-0.5"
    if score >= 0.1:
        return "0.1-0.3"
    return "0.0-0.1"
