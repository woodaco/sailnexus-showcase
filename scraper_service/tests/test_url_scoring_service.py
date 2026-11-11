"""
Tests for UrlScoringService — tier-1 / tier-2 decision logic, budget
enforcement, and pattern cache write-back.

The scorer is the glue between the Phase-2 LLM client and the Phase-3
pattern cache, so these tests mock both dependencies and assert the
control-flow invariants:

    1. Tier 1 short-circuits when the pattern cache has a confident hit.
    2. Tier 1 short-circuits on exclusion.
    3. Tier 1 falls through to keyword heuristic on cache miss.
    4. Tier 2 batches URLs in one LLM call.
    5. Global budget is enforced.
    6. Per-domain budget is enforced.
    7. Successful tier 2 results are written back to the pattern cache.
    8. LLM failures degrade to tier-1 fallback (empty result list).
"""
import os
import sys
from dataclasses import dataclass
from typing import Any
from unittest.mock import AsyncMock, Mock

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from adaptive.keyword_scorer import KeywordRelevanceScorer  # noqa: E402
from adaptive.url_scoring_service import (  # noqa: E402
    CATEGORY_EXCLUDED,
    CATEGORY_UNKNOWN,
    UrlScoringService,
    _domain_of,
)
from services.url_exclusion_service import build_test_service as build_exclusion_service  # noqa: E402
from services.url_pattern_service import build_test_service as build_pattern_service  # noqa: E402


@dataclass
class _MockRankedUrl:
    """Match the shape of RankedUrl from url_ranking_parser without
    importing the real thing (keeps the test decoupled)."""
    url: str
    category: str
    score: float
    reason: str = ""


def _make_pattern_service(patterns: list[dict]):
    return build_pattern_service(patterns)


def _make_exclusion_service(rules: list[dict] | None = None):
    return build_exclusion_service(rules or [])


def _make_llm_mock(return_value: list[_MockRankedUrl]):
    """Mock transport with `.chat` returning ChatResponse in rankings schema.

    `rank_urls_structured` is preserved as a Mock attribute; each call to
    `.chat` parses the prompt to recover the URL list and invokes
    `rank_urls_structured(urls=[...])` so call_args.kwargs["urls"] works.
    """
    import json as _json
    import re as _re
    mock = Mock()
    mock.rank_urls_structured = Mock()

    async def _chat(req):
        # Parse the prompt to recover the numbered URL list.
        prompt = req.messages[1]["content"] if len(req.messages) > 1 else ""
        urls: list[dict] = []
        for line in prompt.splitlines():
            m = _re.match(r"^\s*(\d+)\.\s+(\S+)", line)
            if m:
                urls.append({"url": m.group(2)})
        mock.rank_urls_structured(urls=urls)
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
                for i, r in enumerate(return_value)
                if i < len(urls)
            ]
        })
        return resp

    mock.chat = _chat
    return mock


def _make_scorer(
    llm: Any = None,
    pattern_service: Any = None,
    exclusion_service: Any = None,
    keyword_scorer: Any = None,
    max_calls_per_run: int = 20,
    max_calls_per_domain: int = 10,
    min_confidence: float = 0.8,
    min_support: int = 5,
    batch_size: int = 25,
) -> UrlScoringService:
    return UrlScoringService(
        transport=llm or _make_llm_mock([]),
        pattern_service=pattern_service or _make_pattern_service([]),
        exclusion_service=exclusion_service or _make_exclusion_service(),
        keyword_scorer=keyword_scorer or KeywordRelevanceScorer(
            keywords=["sailboat", "yacht", "boat"],
            include_default_boat_keywords=False,
        ),
        max_llm_calls_per_run=max_calls_per_run,
        max_llm_calls_per_domain=max_calls_per_domain,
        llm_batch_size=batch_size,
        pattern_cache_min_confidence=min_confidence,
        pattern_cache_min_support=min_support,
    )


# ════════════════════════════════════════════════════════════════════════
# Tier 1 — cheap scoring
# ════════════════════════════════════════════════════════════════════════


class TestTier1PatternCacheShortCircuit:
    @pytest.mark.asyncio
    async def test_high_confidence_pattern_hit_returns_cached_score(self):
        from adaptive.url_template_normalizer import normalize
        url = "https://yachtworld.com/yacht/1979-formosa-51-10000871/"
        template_hash = normalize(url).template_hash

        pattern_svc = _make_pattern_service([{
            "id": 1,
            "domain": "yachtworld.com",
            "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
            "templateHash": template_hash,
            "category": "detail",
            "scoreEma": 0.92,
            "confidence": 0.85,
            "supportCount": 20,
            "positiveOutcomes": 19,
            "negativeOutcomes": 1,
            "isBlacklisted": False,
            "isUserOverride": False,
        }])
        scorer = _make_scorer(pattern_service=pattern_svc)

        result = await scorer.score_cheap(url)

        assert result.source == "pattern_cache"
        assert result.score == 0.92
        assert result.category == "detail"

    @pytest.mark.asyncio
    async def test_low_support_pattern_hit_does_not_short_circuit(self):
        from adaptive.url_template_normalizer import normalize
        url = "https://yachtworld.com/yacht/1979-formosa-51-10000871/"
        template_hash = normalize(url).template_hash

        pattern_svc = _make_pattern_service([{
            "id": 1,
            "domain": "yachtworld.com",
            "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
            "templateHash": template_hash,
            "category": "detail",
            "scoreEma": 0.92,
            "confidence": 0.85,
            "supportCount": 3,  # Below default min of 5
            "positiveOutcomes": 3,
            "negativeOutcomes": 0,
            "isBlacklisted": False,
            "isUserOverride": False,
        }])
        scorer = _make_scorer(pattern_service=pattern_svc)

        result = await scorer.score_cheap(url)

        # Falls through to keyword heuristic because support is too low.
        assert result.source == "keyword"

    @pytest.mark.asyncio
    async def test_low_confidence_pattern_hit_does_not_short_circuit(self):
        from adaptive.url_template_normalizer import normalize
        url = "https://yachtworld.com/yacht/1979-formosa-51-10000871/"
        template_hash = normalize(url).template_hash

        pattern_svc = _make_pattern_service([{
            "id": 1,
            "domain": "yachtworld.com",
            "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
            "templateHash": template_hash,
            "category": "detail",
            "scoreEma": 0.92,
            "confidence": 0.4,  # Below default min of 0.8
            "supportCount": 20,
            "positiveOutcomes": 10,
            "negativeOutcomes": 10,
            "isBlacklisted": False,
            "isUserOverride": False,
        }])
        scorer = _make_scorer(pattern_service=pattern_svc)

        result = await scorer.score_cheap(url)

        assert result.source == "keyword"

    @pytest.mark.asyncio
    async def test_user_override_always_short_circuits(self):
        """Admin-locked patterns are authoritative regardless of support/confidence."""
        from adaptive.url_template_normalizer import normalize
        url = "https://yachtworld.com/yacht/1979-formosa-51-10000871/"
        template_hash = normalize(url).template_hash

        pattern_svc = _make_pattern_service([{
            "id": 1,
            "domain": "yachtworld.com",
            "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
            "templateHash": template_hash,
            "category": "listing",  # Admin's choice
            "scoreEma": 0.5,
            "confidence": 0.1,  # Low
            "supportCount": 1,   # Low
            "positiveOutcomes": 1,
            "negativeOutcomes": 0,
            "isBlacklisted": False,
            "isUserOverride": True,
        }])
        scorer = _make_scorer(pattern_service=pattern_svc)

        result = await scorer.score_cheap(url)

        assert result.source == "pattern_cache"
        assert result.category == "listing"

    @pytest.mark.asyncio
    async def test_blacklisted_pattern_returns_zero_score(self):
        from adaptive.url_template_normalizer import normalize
        url = "https://yachtworld.com/yacht/1979-formosa-51-10000871/"
        template_hash = normalize(url).template_hash

        pattern_svc = _make_pattern_service([{
            "id": 1,
            "domain": "yachtworld.com",
            "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
            "templateHash": template_hash,
            "category": "excluded",
            "scoreEma": 0.0,
            "confidence": 0.95,
            "supportCount": 30,
            "positiveOutcomes": 0,
            "negativeOutcomes": 30,
            "isBlacklisted": True,
            "isUserOverride": False,
        }])
        scorer = _make_scorer(pattern_service=pattern_svc)

        result = await scorer.score_cheap(url)

        assert result.source == "pattern_cache"
        assert result.score == 0.0
        assert result.category == CATEGORY_EXCLUDED


class TestTier1ExclusionShortCircuit:
    @pytest.mark.asyncio
    async def test_excluded_url_returns_excluded_category(self):
        exclusion_svc = _make_exclusion_service([
            {"id": 1, "ruleType": "keyword", "pattern": "login"},
        ])
        scorer = _make_scorer(exclusion_service=exclusion_svc)

        result = await scorer.score_cheap("https://yachtworld.com/account/login")

        assert result.source == "exclusion"
        assert result.category == CATEGORY_EXCLUDED
        assert result.score == 0.0

    @pytest.mark.asyncio
    async def test_exclusion_takes_priority_over_pattern_cache(self):
        """If both an exclusion rule AND a cached pattern would match,
        the exclusion wins (hard reject is the final word)."""
        from adaptive.url_template_normalizer import normalize
        url = "https://yachtworld.com/login"

        exclusion_svc = _make_exclusion_service([
            {"id": 1, "ruleType": "keyword", "pattern": "login"},
        ])
        pattern_svc = _make_pattern_service([{
            "id": 1,
            "domain": "yachtworld.com",
            "template": normalize(url).template,
            "templateHash": normalize(url).template_hash,
            "category": "detail",  # Wrong, but the exclusion should still win
            "scoreEma": 0.95,
            "confidence": 0.9,
            "supportCount": 20,
            "positiveOutcomes": 19,
            "negativeOutcomes": 1,
            "isBlacklisted": False,
            "isUserOverride": False,
        }])
        scorer = _make_scorer(
            pattern_service=pattern_svc,
            exclusion_service=exclusion_svc,
        )

        result = await scorer.score_cheap(url)

        assert result.source == "exclusion"


class TestTier1KeywordFallback:
    @pytest.mark.asyncio
    async def test_keyword_match_returns_heuristic_score(self):
        scorer = _make_scorer(keyword_scorer=KeywordRelevanceScorer(
            keywords=["sailboat", "yacht"], include_default_boat_keywords=False,
        ))
        result = await scorer.score_cheap("https://example.com/yacht/1979-formosa-51-999")
        assert result.source == "keyword"
        assert result.score > 0.0
        assert result.category == CATEGORY_UNKNOWN  # Keyword scorer doesn't classify

    @pytest.mark.asyncio
    async def test_no_keyword_match_returns_zero(self):
        scorer = _make_scorer(keyword_scorer=KeywordRelevanceScorer(
            keywords=["sailboat", "yacht"], include_default_boat_keywords=False,
        ))
        result = await scorer.score_cheap("https://example.com/random/page")
        assert result.source == "keyword"
        assert result.score == 0.0

    @pytest.mark.asyncio
    async def test_anchor_text_influences_score(self):
        scorer = _make_scorer(keyword_scorer=KeywordRelevanceScorer(
            keywords=["sailboat"], include_default_boat_keywords=False,
        ))
        # URL has no keyword but anchor text does.
        result = await scorer.score_cheap(
            "https://example.com/item/999",
            anchor_text="View this sailboat",
        )
        assert result.score > 0.0


class TestTier1EmptyUrl:
    @pytest.mark.asyncio
    async def test_empty_url_returns_empty_result(self):
        scorer = _make_scorer()
        result = await scorer.score_cheap("")
        assert result.source == "empty"
        assert result.score == 0.0


# ════════════════════════════════════════════════════════════════════════
# Tier 2 — batched LLM scoring
# ════════════════════════════════════════════════════════════════════════


class TestTier2LlmRanking:
    @pytest.mark.asyncio
    async def test_single_batch_call_for_multiple_urls(self):
        llm = _make_llm_mock([
            _MockRankedUrl(url="https://a.com/yacht/1979-formosa-51-111/", category="detail", score=0.95),
            _MockRankedUrl(url="https://a.com/boats-for-sale/", category="listing", score=0.6),
        ])
        scorer = _make_scorer(llm=llm)

        results = await scorer.score_with_llm([
            {"url": "https://a.com/yacht/1979-formosa-51-111/"},
            {"url": "https://a.com/boats-for-sale/"},
        ])

        assert llm.rank_urls_structured.call_count == 1  # One batch
        assert len(results) == 2
        assert results[0].source == "llm"
        assert results[0].category == "detail"
        assert results[0].score == 0.95

    @pytest.mark.asyncio
    async def test_empty_candidate_list_no_llm_call(self):
        llm = _make_llm_mock([])
        scorer = _make_scorer(llm=llm)
        results = await scorer.score_with_llm([])
        assert results == []
        llm.rank_urls_structured.assert_not_called()

    @pytest.mark.asyncio
    async def test_llm_failure_returns_empty_list(self):
        llm = Mock()
        llm.rank_urls_structured = AsyncMock(side_effect=RuntimeError("boom"))
        scorer = _make_scorer(llm=llm)
        results = await scorer.score_with_llm([{"url": "https://a.com/1"}])
        assert results == []

    @pytest.mark.asyncio
    async def test_llm_empty_response_returns_empty_list(self):
        llm = _make_llm_mock([])
        scorer = _make_scorer(llm=llm)
        results = await scorer.score_with_llm([{"url": "https://a.com/1"}])
        assert results == []

    @pytest.mark.asyncio
    async def test_batch_size_limit_respected(self):
        """Only the first ``batch_size`` candidates are passed to the LLM."""
        urls = [{"url": f"https://a.com/boat/{i}"} for i in range(100)]
        llm = _make_llm_mock([])
        scorer = _make_scorer(llm=llm, batch_size=25)
        await scorer.score_with_llm(urls)

        call_args = llm.rank_urls_structured.call_args
        assert call_args is not None
        passed_urls = call_args.kwargs["urls"]
        assert len(passed_urls) <= 25


class TestTier2BudgetEnforcement:
    @pytest.mark.asyncio
    async def test_global_budget_exhausted_degrades_to_empty(self):
        llm = _make_llm_mock([
            _MockRankedUrl(url="https://a.com/1", category="detail", score=0.9),
        ])
        scorer = _make_scorer(llm=llm, max_calls_per_run=2)

        # Burn the global budget.
        await scorer.score_with_llm([{"url": "https://a.com/1"}])
        await scorer.score_with_llm([{"url": "https://a.com/2"}])

        # Third call should hit budget wall.
        llm.rank_urls_structured.reset_mock()
        results = await scorer.score_with_llm([{"url": "https://a.com/3"}])

        assert results == []
        llm.rank_urls_structured.assert_not_called()
        assert scorer.get_metrics_snapshot()["budget_exhausted_events"] >= 1

    @pytest.mark.asyncio
    async def test_per_domain_budget_partitions_candidates(self):
        """When one domain is exhausted but another isn't, the other one
        still gets served."""
        llm = _make_llm_mock([
            _MockRankedUrl(url="https://b.com/1", category="detail", score=0.9),
        ])
        scorer = _make_scorer(
            llm=llm,
            max_calls_per_run=10,
            max_calls_per_domain=1,
        )

        # Burn a.com's budget.
        await scorer.score_with_llm([{"url": "https://a.com/1"}])

        llm.rank_urls_structured.reset_mock()
        # Mix: a.com (exhausted) + b.com (still has budget)
        results = await scorer.score_with_llm([
            {"url": "https://a.com/2"},
            {"url": "https://b.com/1"},
        ])

        # LLM should have been called with only the b.com URL.
        assert llm.rank_urls_structured.call_count == 1
        call_args = llm.rank_urls_structured.call_args
        passed_urls = [e["url"] for e in call_args.kwargs["urls"]]
        assert "https://b.com/1" in passed_urls
        assert "https://a.com/2" not in passed_urls

    @pytest.mark.asyncio
    async def test_reset_run_state_clears_budget(self):
        llm = _make_llm_mock([
            _MockRankedUrl(url="https://a.com/1", category="detail", score=0.9),
        ])
        scorer = _make_scorer(llm=llm, max_calls_per_run=1)

        await scorer.score_with_llm([{"url": "https://a.com/1"}])
        assert not scorer.can_spend_global()

        scorer.reset_run_state()
        assert scorer.can_spend_global()
        assert scorer.get_metrics_snapshot()["global_llm_calls_made"] == 0


class TestTier2PatternWriteBack:
    @pytest.mark.asyncio
    async def test_successful_llm_scoring_writes_back_to_pattern_store(self):
        """After tier-2 LLM scoring, the pattern store should have a
        record_local_outcome call for each scored URL."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            llm = _make_llm_mock([
                _MockRankedUrl(
                    url="https://a.com/yacht/1979-formosa-51-111/",
                    category="detail", score=0.95, reason="Year-make-model-id slug",
                ),
                _MockRankedUrl(
                    url="https://a.com/login",
                    category="excluded", score=0.0, reason="Login page",
                ),
            ])
            pattern_svc = _make_pattern_service([])
            scorer = _make_scorer(llm=llm, pattern_service=pattern_svc)

            await scorer.score_with_llm([
                {"url": "https://a.com/yacht/1979-formosa-51-111/"},
                {"url": "https://a.com/login"},
            ])

            # The pattern service's in-process cache should now have 2 entries
            # (one per scored URL, since record_local_outcome updates the shadow).
            metrics = pattern_svc.get_metrics_snapshot()
            assert metrics["cache_size"] == 2
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests

    @pytest.mark.asyncio
    async def test_excluded_category_recorded_as_negative_outcome(self):
        """LLM-scored URLs with category 'excluded' should hit the pattern
        store as a negative observation."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            llm = _make_llm_mock([
                _MockRankedUrl(
                    url="https://a.com/login",
                    category="excluded", score=0.0,
                ),
            ])
            pattern_svc = _make_pattern_service([])
            scorer = _make_scorer(llm=llm, pattern_service=pattern_svc)

            await scorer.score_with_llm([{"url": "https://a.com/login"}])

            # Fetch the shadow entry and verify negative outcome.
            hit = await pattern_svc.lookup("https://a.com/login")
            assert hit is not None
            assert hit.positive_outcomes == 0
            assert hit.negative_outcomes == 1
        finally:
            os.environ["PYTHON_TEST_MODE"] = "true"  # restore for downstream tests


class TestHelpers:
    def test_domain_of_strips_www(self):
        assert _domain_of("https://www.yachtworld.com/yacht/1") == "yachtworld.com"

    def test_domain_of_preserves_subdomain(self):
        assert _domain_of("https://listings.yachtworld.com/x") == "listings.yachtworld.com"

    def test_domain_of_empty(self):
        assert _domain_of("") == ""

    def test_domain_of_bad_url(self):
        # urlparse is lenient; may return "" or something partial. Both OK.
        result = _domain_of("not a url")
        assert isinstance(result, str)
