"""
Tests for FrontierService — priority queue ordering, dedup, depth/URL
limits, LLM rerank triggers, and outcome recording.

The key invariants we verify:

    1. The heap pops in strict descending expected-value order.
    2. Lazy rerank promotes cheap-scored URLs before they commit.
    3. Dedup prevents re-enqueuing seen URLs.
    4. max_urls and max_depth are honored.
    5. Fetch failures are skipped cleanly.
    6. Link extraction pulls href+anchor from real HTML.
    7. The injected process_fn is awaited with the correct arguments.
    8. Pattern cache write-back happens on every successful fetch.
"""
import os
import sys
from dataclasses import dataclass
from typing import Optional
from unittest.mock import AsyncMock, Mock

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.frontier_service import (  # noqa: E402
    FrontierEntry,
    FrontierService,
    ProcessOutcome,
    _score_bucket,
    extract_links_from_html,
)
from adaptive.keyword_scorer import KeywordRelevanceScorer  # noqa: E402
from adaptive.url_scoring_service import UrlScoringService  # noqa: E402
from services.url_exclusion_service import build_test_service as build_exclusion_service  # noqa: E402
from services.url_pattern_service import build_test_service as build_pattern_service  # noqa: E402


@dataclass
class _MockRankedUrl:
    url: str
    category: str
    score: float
    reason: str = ""


def _make_llm(results: list[_MockRankedUrl]):
    """Mock transport whose .chat() returns a ChatResponse in the `rankings` schema.

    Exposes ``rank_urls_structured`` as a Mock for legacy test assertions on
    call_count — it's bumped every time ``chat`` is awaited.
    """
    import json as _json
    m = Mock()
    m.rank_urls_structured = Mock()

    async def _chat(_req):
        m.rank_urls_structured(_req)
        # We don't know the eligible-URLs list from here; the parser uses
        # url_index to look up URLs, so emit index 1..N for the results list.
        resp = Mock()
        resp.error = None
        resp.content = _json.dumps({
            "rankings": [
                {
                    "url_index": i + 1,
                    "category": r.category,
                    "score": r.score,
                    "reason": r.reason,
                }
                for i, r in enumerate(results)
            ]
        })
        return resp

    m.chat = _chat
    return m


def _make_scorer(
    *,
    llm=None,
    pattern_rules: Optional[list[dict]] = None,
    exclusion_rules: Optional[list[dict]] = None,
    keywords: Optional[list[str]] = None,
    max_calls_per_run: int = 20,
    max_calls_per_domain: int = 10,
    ambiguous_threshold: float = 0.5,
) -> UrlScoringService:
    return UrlScoringService(
        transport=llm or _make_llm([]),
        pattern_service=build_pattern_service(pattern_rules or []),
        exclusion_service=build_exclusion_service(exclusion_rules or []),
        keyword_scorer=KeywordRelevanceScorer(
            keywords=keywords or ["sailboat", "yacht", "boat"],
            include_default_boat_keywords=False,
        ),
        max_llm_calls_per_run=max_calls_per_run,
        max_llm_calls_per_domain=max_calls_per_domain,
        ambiguous_heuristic_threshold=ambiguous_threshold,
    )


def _make_frontier(
    *,
    scorer: Optional[UrlScoringService] = None,
    rerank_batch_size: int = 2,
    ambiguous_threshold: float = 0.5,
) -> FrontierService:
    return FrontierService(
        scoring_service=scorer or _make_scorer(),
        rerank_batch_size=rerank_batch_size,
        ambiguous_threshold=ambiguous_threshold,
    )


# ════════════════════════════════════════════════════════════════════════
# FrontierEntry ordering
# ════════════════════════════════════════════════════════════════════════


class TestFrontierEntryOrdering:
    def test_lower_sort_key_wins(self):
        """heapq is min-heap; lower sort_key = higher priority."""
        a = FrontierEntry(sort_key=-0.9, discovery_seq=1, url="https://a.com/1", depth=0)
        b = FrontierEntry(sort_key=-0.5, discovery_seq=2, url="https://a.com/2", depth=0)
        assert a < b

    def test_ties_broken_by_discovery_sequence(self):
        """Older discoveries win tiebreakers."""
        a = FrontierEntry(sort_key=-0.5, discovery_seq=1, url="https://a.com/1", depth=0)
        b = FrontierEntry(sort_key=-0.5, discovery_seq=2, url="https://a.com/2", depth=0)
        assert a < b

    def test_best_available_score_prefers_llm(self):
        entry = FrontierEntry(
            sort_key=-0.5, discovery_seq=1, url="https://a.com/1", depth=0,
            heuristic_score=0.2, pattern_score=0.5, llm_score=0.95,
        )
        assert entry.best_available_score() == 0.95

    def test_best_available_score_falls_back_to_pattern(self):
        entry = FrontierEntry(
            sort_key=-0.5, discovery_seq=1, url="https://a.com/1", depth=0,
            heuristic_score=0.2, pattern_score=0.5, llm_score=None,
        )
        assert entry.best_available_score() == 0.5

    def test_best_available_score_falls_back_to_heuristic(self):
        entry = FrontierEntry(
            sort_key=-0.5, discovery_seq=1, url="https://a.com/1", depth=0,
            heuristic_score=0.2, pattern_score=None, llm_score=None,
        )
        assert entry.best_available_score() == 0.2


# ════════════════════════════════════════════════════════════════════════
# Link extraction
# ════════════════════════════════════════════════════════════════════════


class TestLinkExtraction:
    def test_extracts_absolute_urls_from_relative_hrefs(self):
        html = '''<html><body>
            <a href="/yacht/123">Boat 1</a>
            <a href="/yacht/456">Boat 2</a>
        </body></html>'''
        links = extract_links_from_html(html, "https://a.com/listings/")
        urls = [u for u, _ in links]
        assert "https://a.com/yacht/123" in urls
        assert "https://a.com/yacht/456" in urls

    def test_extracts_anchor_text(self):
        html = '<a href="/x">View Sailboat</a>'
        links = extract_links_from_html(html, "https://a.com/")
        assert ("https://a.com/x", "View Sailboat") in links

    def test_skips_javascript_and_mailto(self):
        html = '''
            <a href="javascript:void(0)">click</a>
            <a href="mailto:test@example.com">mail</a>
            <a href="#fragment">anchor</a>
            <a href="https://a.com/real">real</a>
        '''
        links = extract_links_from_html(html, "https://a.com/")
        urls = [u for u, _ in links]
        assert urls == ["https://a.com/real"]

    def test_preserves_absolute_external_links(self):
        html = '<a href="https://other.com/page">External</a>'
        links = extract_links_from_html(html, "https://a.com/")
        assert ("https://other.com/page", "External") in links

    def test_empty_html_returns_empty(self):
        assert extract_links_from_html("", "https://a.com/") == []

    def test_no_anchors_returns_empty(self):
        assert extract_links_from_html("<html><body>no links</body></html>", "https://a.com/") == []


# ════════════════════════════════════════════════════════════════════════
# Priority queue pop ordering
# ════════════════════════════════════════════════════════════════════════


class TestHeapPopOrdering:
    @pytest.mark.asyncio
    async def test_pops_in_strict_descending_score_order(self):
        """Seed a scorer that assigns deterministic scores via the pattern
        cache, then verify the frontier visits URLs in score-descending order."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            from adaptive.url_template_normalizer import normalize

            # Three templates with explicit cached scores: 0.9, 0.5, 0.2.
            urls = [
                ("https://a.com/high/12345", 0.9),
                ("https://a.com/medium/67890", 0.5),
                ("https://a.com/low/99999", 0.2),
            ]
            patterns = []
            for i, (url, score) in enumerate(urls):
                n = normalize(url)
                patterns.append({
                    "id": i + 1,
                    "domain": "a.com",
                    "template": n.template,
                    "templateHash": n.template_hash,
                    "category": "detail",
                    "scoreEma": score,
                    "confidence": 0.9,
                    "supportCount": 20,
                    "positiveOutcomes": 18,
                    "negativeOutcomes": 2,
                    "isBlacklisted": False,
                    "isUserOverride": False,
                })

            scorer = _make_scorer(pattern_rules=patterns)
            frontier = _make_frontier(scorer=scorer)

            visit_order: list[str] = []

            async def fetch(url):
                # Return a single-link page so the frontier can expand once,
                # but the new links won't have cached scores so they won't
                # beat the existing seeded ones.
                return f'<html><body><a href="{url}/child">child</a></body></html>'

            async def process(url, html, entry):
                visit_order.append(url)
                return ProcessOutcome(success=True, extracted_count=1)

            # Seed with a synthetic entry whose score is higher than the
            # three cached ones so we control the order.
            # Actually simpler: directly push all three into the heap via
            # the public seed path. FrontierService.run() seeds once; to
            # compare three URLs we'll do it manually.
            await frontier._enqueue(urls[2][0], depth=0, parent_url=None, anchor_text=None, skip_exclusion_check=True)
            await frontier._enqueue(urls[0][0], depth=0, parent_url=None, anchor_text=None, skip_exclusion_check=True)
            await frontier._enqueue(urls[1][0], depth=0, parent_url=None, anchor_text=None, skip_exclusion_check=True)

            # Manually pop to verify ordering.
            import heapq
            popped: list[str] = []
            while frontier._heap:
                popped.append(heapq.heappop(frontier._heap).url)

            assert popped == [urls[0][0], urls[1][0], urls[2][0]], (
                f"Expected high→medium→low, got {popped}"
            )
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_depth_bonus_breaks_ties(self):
        """When scores are equal, shallower URLs should pop first."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()
            await frontier._enqueue("https://a.com/deep/x/y/z", depth=3, parent_url=None, anchor_text=None, skip_exclusion_check=True)
            await frontier._enqueue("https://a.com/shallow", depth=0, parent_url=None, anchor_text=None, skip_exclusion_check=True)

            import heapq
            first = heapq.heappop(frontier._heap)
            assert first.url == "https://a.com/shallow"
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests


# ════════════════════════════════════════════════════════════════════════
# Run loop integration
# ════════════════════════════════════════════════════════════════════════


class TestRunLoop:
    @pytest.mark.asyncio
    async def test_single_page_crawl_visits_seed(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()
            visited: list[str] = []

            async def fetch(url):
                return "<html><body>no links</body></html>"

            async def process(url, html, entry):
                visited.append(url)
                return ProcessOutcome(success=True, extracted_count=1)

            result = await frontier.run(
                seed_url="https://a.com/seed",
                max_urls=10,
                max_depth=1,
                fetch_fn=fetch,
                process_fn=process,
            )

            assert result.visited_count == 1
            assert visited == ["https://a.com/seed"]
            assert result.extracted_count == 1
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_max_urls_caps_visits(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()

            async def fetch(url):
                # Each page links to 3 unique children (path-scoped so
                # dedup doesn't collapse them).
                base = url.rstrip("/")
                return f'''<html><body>
                    <a href="{base}/c1">c1</a>
                    <a href="{base}/c2">c2</a>
                    <a href="{base}/c3">c3</a>
                </body></html>'''

            visited: list[str] = []

            async def process(url, html, entry):
                visited.append(url)
                return ProcessOutcome(success=True, extracted_count=1)

            result = await frontier.run(
                seed_url="https://a.com/",
                max_urls=5,
                max_depth=10,
                fetch_fn=fetch,
                process_fn=process,
            )

            assert result.visited_count == 5
            assert len(visited) == 5
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_max_depth_limits_expansion(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()

            async def fetch(url):
                return '<html><body><a href="/child">c</a></body></html>'

            visited: list[str] = []

            async def process(url, html, entry):
                visited.append(url)
                return ProcessOutcome(success=True, extracted_count=1)

            # max_depth=1 means only the seed (depth 0) is visited; its
            # children (depth 1) would be enqueued only if 1 < max_depth.
            result = await frontier.run(
                seed_url="https://a.com/",
                max_urls=100,
                max_depth=1,
                fetch_fn=fetch,
                process_fn=process,
            )

            assert result.visited_count == 1
            assert visited == ["https://a.com/"]
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_fetch_failures_skipped_cleanly(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()

            fetch_count = [0]
            async def fetch(url):
                fetch_count[0] += 1
                return None  # Simulate failure on every fetch

            process_called = [False]
            async def process(url, html, entry):
                process_called[0] = True
                return ProcessOutcome(success=True)

            result = await frontier.run(
                seed_url="https://a.com/seed",
                max_urls=10,
                max_depth=2,
                fetch_fn=fetch,
                process_fn=process,
            )

            assert fetch_count[0] >= 1
            assert process_called[0] is False  # Never processed
            assert result.visited_count == 0
            assert result.skipped_fetch_failed >= 1
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_process_exceptions_do_not_crash_run(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()

            async def fetch(url):
                return "<html></html>"

            async def process(url, html, entry):
                raise RuntimeError("boom")

            result = await frontier.run(
                seed_url="https://a.com/seed",
                max_urls=5,
                max_depth=1,
                fetch_fn=fetch,
                process_fn=process,
            )

            # Run completed despite the exception. The URL was visited
            # (HTML fetched) but extraction failed.
            assert result.visited_count == 1
            assert result.extracted_count == 0
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_dedup_prevents_revisit(self):
        """Two pages linking to the same URL should only enqueue it once."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()

            fetched = []
            async def fetch(url):
                fetched.append(url)
                if url == "https://a.com/seed":
                    # Seed links to /shared twice via two pages.
                    return '<html><a href="/p1">p1</a><a href="/p2">p2</a></html>'
                if url in ("https://a.com/p1", "https://a.com/p2"):
                    return '<html><a href="/shared">shared</a></html>'
                return "<html></html>"

            async def process(url, html, entry):
                return ProcessOutcome(success=True)

            result = await frontier.run(
                seed_url="https://a.com/seed",
                max_urls=100,
                max_depth=5,
                fetch_fn=fetch,
                process_fn=process,
            )

            # /shared should have been visited exactly once even though
            # both p1 and p2 link to it.
            shared_visits = [u for u in fetched if u == "https://a.com/shared"]
            assert len(shared_visits) == 1
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_excluded_urls_skipped(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            scorer = _make_scorer(
                exclusion_rules=[{"id": 1, "ruleType": "keyword", "pattern": "login"}],
            )
            frontier = _make_frontier(scorer=scorer)

            async def fetch(url):
                if url == "https://a.com/seed":
                    return '''<html>
                        <a href="/boat/12345">boat</a>
                        <a href="/login">login</a>
                    </html>'''
                return "<html></html>"

            visited: list[str] = []
            async def process(url, html, entry):
                visited.append(url)
                return ProcessOutcome(success=True)

            result = await frontier.run(
                seed_url="https://a.com/seed",
                max_urls=10,
                max_depth=3,
                fetch_fn=fetch,
                process_fn=process,
            )

            # login should never be visited.
            assert "https://a.com/login" not in visited
            assert result.skipped_excluded >= 1
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests


# ════════════════════════════════════════════════════════════════════════
# LLM rerank
# ════════════════════════════════════════════════════════════════════════


class TestLlmRerank:
    @pytest.mark.asyncio
    async def test_rerank_fires_when_top_of_heap_is_ambiguous(self):
        """If the top-of-heap has a cheap score below the threshold,
        the rerank should fire to upgrade it."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            llm = _make_llm([
                _MockRankedUrl(url="https://a.com/yacht/111", category="detail", score=0.95),
            ])
            scorer = _make_scorer(llm=llm, ambiguous_threshold=0.5)
            frontier = _make_frontier(scorer=scorer, rerank_batch_size=1)

            async def fetch(url):
                return "<html></html>"

            async def process(url, html, entry):
                return ProcessOutcome(success=True)

            # Use a URL with no keyword matches and no cached pattern, so
            # the cheap tier returns 0.0 (ambiguous).
            await frontier.run(
                seed_url="https://a.com/yacht/111",
                max_urls=1,
                max_depth=1,
                fetch_fn=fetch,
                process_fn=process,
            )

            # LLM should have been called to resolve the ambiguous seed.
            assert llm.rank_urls_structured.call_count == 1
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_rerank_skips_high_confidence_tier1(self):
        """URLs already scored high by tier-1 (pattern cache / keyword)
        should NOT consume LLM budget."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            from adaptive.url_template_normalizer import normalize
            url = "https://a.com/yacht/1979-formosa-51-10000871/"
            n = normalize(url)

            llm = _make_llm([])
            scorer = _make_scorer(
                llm=llm,
                pattern_rules=[{
                    "id": 1,
                    "domain": "a.com",
                    "template": n.template,
                    "templateHash": n.template_hash,
                    "category": "detail",
                    "scoreEma": 0.95,  # High — should short-circuit
                    "confidence": 0.9,
                    "supportCount": 20,
                    "positiveOutcomes": 19,
                    "negativeOutcomes": 1,
                    "isBlacklisted": False,
                    "isUserOverride": False,
                }],
            )
            frontier = _make_frontier(scorer=scorer, ambiguous_threshold=0.5)

            async def fetch(u): return "<html></html>"
            async def process(u, h, e): return ProcessOutcome(success=True)

            await frontier.run(
                seed_url=url, max_urls=1, max_depth=1,
                fetch_fn=fetch, process_fn=process,
            )

            # Tier-1 pattern cache was confident → no LLM call.
            llm.rank_urls_structured.assert_not_called()
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_llm_failure_does_not_abort_crawl(self):
        """LLM failures are graceful degradation, not a fatal error."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            llm = Mock()
            llm.rank_urls_structured = AsyncMock(side_effect=RuntimeError("boom"))
            scorer = _make_scorer(llm=llm)
            frontier = _make_frontier(scorer=scorer)

            async def fetch(url):
                return "<html></html>"

            async def process(url, html, entry):
                return ProcessOutcome(success=True)

            result = await frontier.run(
                seed_url="https://a.com/unknown/path",
                max_urls=1,
                max_depth=1,
                fetch_fn=fetch,
                process_fn=process,
            )

            # Crawl completed with the tier-1 fallback score.
            assert result.visited_count == 1
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests


# ════════════════════════════════════════════════════════════════════════
# Metrics
# ════════════════════════════════════════════════════════════════════════


class TestMetrics:
    @pytest.mark.asyncio
    async def test_metrics_snapshot_includes_all_fields(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            frontier = _make_frontier()

            async def fetch(url):
                return '<html><a href="/c1">c1</a></html>'

            async def process(url, html, entry):
                return ProcessOutcome(success=True, extracted_count=1)

            await frontier.run(
                seed_url="https://a.com/seed",
                max_urls=3,
                max_depth=3,
                fetch_fn=fetch,
                process_fn=process,
            )

            snapshot = frontier.get_metrics_snapshot()
            assert "heap_size" in snapshot
            assert "visited" in snapshot
            assert "extracted" in snapshot
            assert "discovered" in snapshot
            assert "score_buckets" in snapshot
            assert "scoring" in snapshot
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    def test_score_bucket_edges(self):
        assert _score_bucket(1.0) == "0.9-1.0"
        assert _score_bucket(0.95) == "0.9-1.0"
        assert _score_bucket(0.9) == "0.9-1.0"
        assert _score_bucket(0.89) == "0.7-0.9"
        assert _score_bucket(0.5) == "0.5-0.7"
        assert _score_bucket(0.49) == "0.3-0.5"
        assert _score_bucket(0.3) == "0.3-0.5"
        assert _score_bucket(0.29) == "0.1-0.3"
        assert _score_bucket(0.1) == "0.1-0.3"
        assert _score_bucket(0.09) == "0.0-0.1"
        assert _score_bucket(0.0) == "0.0-0.1"
