"""
Tests for the Python UrlPatternService — cache lookup, shadow updates,
outcome push shape, and metrics.

The .NET authoritative math (EMA, Wilson, auto-promote, auto-blacklist)
is covered by UrlPatternLearningServiceTests on the C# side. Here we
verify the Python shadow cache keeps the hot path consistent and the
wire shapes match what the .NET controller expects.
"""
import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from services.url_pattern_service import (  # noqa: E402
    CACHE_TTL_SECONDS,
    DELTA_REFRESH_SECONDS,
    _extract_domain_from_template,
    _pattern_from_dto,
    build_test_service,
    reset_url_pattern_service_for_tests,
)


@pytest.fixture(autouse=True)
def _reset_singleton():
    reset_url_pattern_service_for_tests()
    yield
    reset_url_pattern_service_for_tests()


# Compute a real template hash for the test URLs so the service can
# actually find them on lookup. Using the module function guarantees
# the test stays correct if the normalizer evolves.
def _hash_for(url: str) -> str:
    from adaptive.url_template_normalizer import normalize
    return normalize(url).template_hash


def _sample_url_yachtworld() -> str:
    return "https://yachtworld.com/yacht/1979-formosa-51-10000871/"


def _sample_url_sailboatlistings() -> str:
    return "https://sailboatlistings.com/view/12345"


class TestCacheLookupHit:
    @pytest.mark.asyncio
    async def test_lookup_returns_cached_pattern(self):
        svc = build_test_service([
            {
                "id": 1,
                "domain": "yachtworld.com",
                "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
                "templateHash": _hash_for(_sample_url_yachtworld()),
                "category": "detail",
                "scoreEma": 0.95,
                "confidence": 0.8,
                "supportCount": 20,
                "positiveOutcomes": 19,
                "negativeOutcomes": 1,
                "isBlacklisted": False,
                "isUserOverride": False,
            }
        ])
        hit = await svc.lookup(_sample_url_yachtworld())
        assert hit is not None
        assert hit.category == "detail"
        assert hit.score_ema == 0.95
        assert hit.support_count == 20

    @pytest.mark.asyncio
    async def test_lookup_miss_returns_none(self):
        svc = build_test_service([])
        hit = await svc.lookup("https://never-seen.com/view/12345")
        assert hit is None

    @pytest.mark.asyncio
    async def test_lookup_is_template_scoped_not_url_scoped(self):
        """Two URLs with the same template hit the same cache row."""
        svc = build_test_service([
            {
                "id": 1,
                "domain": "yachtworld.com",
                "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
                "templateHash": _hash_for(_sample_url_yachtworld()),
                "category": "detail",
                "scoreEma": 0.95,
                "confidence": 0.8,
                "supportCount": 1,
                "positiveOutcomes": 1,
                "negativeOutcomes": 0,
                "isBlacklisted": False,
                "isUserOverride": False,
            }
        ])
        hit1 = await svc.lookup(_sample_url_yachtworld())
        hit2 = await svc.lookup("https://yachtworld.com/yacht/2005-beneteau-oceanis-40-9988123/")
        # Both URLs share the same template, so they share the same row.
        assert hit1 is not None and hit2 is not None
        assert hit1.template_hash == hit2.template_hash
        assert hit1.category == hit2.category == "detail"

    @pytest.mark.asyncio
    async def test_lookup_empty_url_returns_none(self):
        svc = build_test_service([])
        assert await svc.lookup("") is None

    @pytest.mark.asyncio
    async def test_lookup_unparseable_url_returns_none(self):
        svc = build_test_service([])
        assert await svc.lookup("not-a-url") is None


class TestBlacklist:
    @pytest.mark.asyncio
    async def test_blacklisted_pattern_still_returns_hit(self):
        """Blacklist is a positive signal — we want the frontier to
        short-circuit on it."""
        svc = build_test_service([
            {
                "id": 1,
                "domain": "yachtworld.com",
                "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
                "templateHash": _hash_for(_sample_url_yachtworld()),
                "category": "excluded",
                "scoreEma": 0.05,
                "confidence": 0.9,
                "supportCount": 10,
                "positiveOutcomes": 0,
                "negativeOutcomes": 10,
                "isBlacklisted": True,
                "isUserOverride": False,
            }
        ])
        hit = await svc.lookup(_sample_url_yachtworld())
        assert hit is not None
        assert hit.is_blacklisted is True
        # Metrics should count this as a blacklist hit, not a regular hit.
        metrics = svc.get_metrics_snapshot()
        assert metrics["cache_blacklist_hits"] == 1
        assert metrics["cache_hits"] == 0


class TestShadowUpdates:
    @pytest.mark.asyncio
    async def test_record_outcome_updates_shadow_cache(self):
        """Calling record_local_outcome should update the in-process
        cache immediately so mid-run scoring sees it."""
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            svc = build_test_service([])
            await svc.record_local_outcome(
                _sample_url_yachtworld(),
                category="detail",
                score=0.9,
                success=True,
            )
            hit = await svc.lookup(_sample_url_yachtworld())
            assert hit is not None
            assert hit.support_count == 1
            assert hit.positive_outcomes == 1
            assert hit.negative_outcomes == 0
            assert hit.score_ema == 0.9
        finally:
            # Keep PYTHON_TEST_MODE=true for the rest of the suite; popping
            # it here lets later tests fall through to real backend POSTs
            # (DNS lookup → 15s timeout) when they call record_local_outcome
            # transitively.
            os.environ["PYTHON_TEST_MODE"] = "true"

    @pytest.mark.asyncio
    async def test_shadow_ema_converges_on_multiple_observations(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            svc = build_test_service([])
            # Start at 1.0
            await svc.record_local_outcome(
                "https://yachtworld.com/yacht/1979-formosa-51-10000871/",
                "detail", score=1.0, success=True,
            )
            # 10 observations at score 0 — EMA should converge toward 0.
            for i in range(10):
                await svc.record_local_outcome(
                    f"https://yachtworld.com/yacht/2020-make-model-{100 + i}-999999/",
                    "detail", score=0.0, success=False,
                )
            hit = await svc.lookup("https://yachtworld.com/yacht/1979-formosa-51-10000871/")
            assert hit is not None
            assert hit.support_count == 11
            assert hit.positive_outcomes == 1
            assert hit.negative_outcomes == 10
            # 0.8^10 ≈ 0.107
            assert hit.score_ema < 0.15
        finally:
            # Keep PYTHON_TEST_MODE=true for the rest of the suite; popping
            # it here lets later tests fall through to real backend POSTs
            # (DNS lookup → 15s timeout) when they call record_local_outcome
            # transitively.
            os.environ["PYTHON_TEST_MODE"] = "true"

    @pytest.mark.asyncio
    async def test_shadow_clamps_score_to_unit_interval(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            svc = build_test_service([])
            await svc.record_local_outcome(
                _sample_url_yachtworld(), "detail", score=1.5, success=True,
            )
            hit = await svc.lookup(_sample_url_yachtworld())
            assert hit is not None
            assert hit.score_ema == 1.0
        finally:
            # Keep PYTHON_TEST_MODE=true for the rest of the suite; popping
            # it here lets later tests fall through to real backend POSTs
            # (DNS lookup → 15s timeout) when they call record_local_outcome
            # transitively.
            os.environ["PYTHON_TEST_MODE"] = "true"

    @pytest.mark.asyncio
    async def test_record_outcome_empty_url_is_noop(self):
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            svc = build_test_service([])
            await svc.record_local_outcome("", "detail", 0.9, True)
            # Nothing added to the cache.
            assert len(svc._cache) == 0
        finally:
            # Keep PYTHON_TEST_MODE=true for the rest of the suite; popping
            # it here lets later tests fall through to real backend POSTs
            # (DNS lookup → 15s timeout) when they call record_local_outcome
            # transitively.
            os.environ["PYTHON_TEST_MODE"] = "true"


class TestMetrics:
    @pytest.mark.asyncio
    async def test_metrics_track_hits_and_misses(self):
        svc = build_test_service([
            {
                "id": 1,
                "domain": "yachtworld.com",
                "template": "yachtworld.com|/yacht/{year-make-model-id}/|[]",
                "templateHash": _hash_for(_sample_url_yachtworld()),
                "category": "detail",
                "scoreEma": 0.9,
                "confidence": 0.8,
                "supportCount": 5,
                "positiveOutcomes": 5,
                "negativeOutcomes": 0,
                "isBlacklisted": False,
                "isUserOverride": False,
            }
        ])
        await svc.lookup(_sample_url_yachtworld())  # hit
        await svc.lookup(_sample_url_yachtworld())  # hit (different URL, same template)
        await svc.lookup("https://never-seen.com/whatever/12345")  # miss

        metrics = svc.get_metrics_snapshot()
        assert metrics["cache_hits"] == 2
        assert metrics["cache_misses"] == 1
        assert metrics["cache_size"] == 1  # one pattern in cache


class TestCacheControl:
    @pytest.mark.asyncio
    async def test_invalidate_cache_clears_store(self):
        svc = build_test_service([
            {
                "id": 1,
                "domain": "a.com",
                "template": "a.com|/x|[]",
                "templateHash": "a" * 32,
                "category": "detail",
                "scoreEma": 0.9,
                "confidence": 0.5,
                "supportCount": 1,
                "positiveOutcomes": 1,
                "negativeOutcomes": 0,
                "isBlacklisted": False,
                "isUserOverride": False,
            }
        ])
        assert len(svc._cache) == 1
        svc.invalidate_cache()
        assert len(svc._cache) == 0


class TestHelpers:
    def test_extract_domain_from_template(self):
        assert _extract_domain_from_template(
            "yachtworld.com|/yacht/{year-make-model-id}/|[]"
        ) == "yachtworld.com"

    def test_extract_domain_empty_template(self):
        assert _extract_domain_from_template("") == ""

    def test_extract_domain_no_pipe(self):
        assert _extract_domain_from_template("no-pipes-here") == ""

    def test_pattern_from_dto_handles_missing_fields(self):
        """Missing optional fields should fall back to sensible defaults."""
        hit = _pattern_from_dto({
            "domain": "a.com",
            "templateHash": "x" * 32,
        })
        assert hit.category == "unknown"
        assert hit.score_ema == 0.0
        assert hit.confidence == 0.0
        assert hit.support_count == 0
        assert hit.is_blacklisted is False
        assert hit.is_user_override is False


class TestConstants:
    def test_cache_ttl_is_reasonable(self):
        assert CACHE_TTL_SECONDS == 300  # 5 minutes
        assert DELTA_REFRESH_SECONDS == 150  # half of TTL
        assert DELTA_REFRESH_SECONDS < CACHE_TTL_SECONDS
