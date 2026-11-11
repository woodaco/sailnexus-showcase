"""
Tests for the Python-side UrlExclusionService.

These tests cover the hot-path `is_excluded` decision only — the backend
fetch path is covered implicitly via test-mode short-circuit and can be
exercised in integration tests once the .NET endpoint is live.
"""
import os
import sys

import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))

from services.url_exclusion_service import (  # noqa: E402
    UrlExclusionService,
    _extract_host_and_path,
    _normalize_domain,
    build_test_service,
    reset_url_exclusion_service_for_tests,
)


# Convenience: a representative rule set that mirrors the shape of the
# production seed. Keep small; exhaustive coverage of the seed itself
# happens on the .NET side.
SAMPLE_RULES = [
    {"id": 1, "ruleType": "keyword", "pattern": "login"},
    {"id": 2, "ruleType": "keyword", "pattern": "privacy"},
    {"id": 3, "ruleType": "path_pattern", "pattern": r"/about/?$"},
    {"id": 4, "ruleType": "path_pattern", "pattern": r"/forum"},
    {"id": 5, "ruleType": "regex", "pattern": r"\?utm_source="},
]


@pytest.fixture(autouse=True)
def _reset_singleton():
    """Keep the module-level singleton clean between tests."""
    reset_url_exclusion_service_for_tests()
    yield
    reset_url_exclusion_service_for_tests()


class TestKeywordMatching:
    @pytest.mark.asyncio
    async def test_keyword_in_path_excluded(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("https://boats.com/login") is True

    @pytest.mark.asyncio
    async def test_keyword_case_insensitive(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("https://boats.com/LOGIN") is True
        assert await svc.is_excluded("https://boats.com/LoGiN") is True

    @pytest.mark.asyncio
    async def test_keyword_not_in_path_not_excluded(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("https://boats.com/sailboats/1979") is False

    @pytest.mark.asyncio
    async def test_keyword_matches_substring(self):
        svc = build_test_service(SAMPLE_RULES)
        # /privacy-policy contains the "privacy" keyword.
        assert await svc.is_excluded("https://boats.com/privacy-policy") is True


class TestPathPatternMatching:
    @pytest.mark.asyncio
    async def test_bare_about_matches(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("https://boats.com/about") is True
        assert await svc.is_excluded("https://boats.com/about/") is True

    @pytest.mark.asyncio
    async def test_about_us_does_not_match_pattern(self):
        """/about/?$ is anchored — /about-us should not match it."""
        svc = build_test_service(SAMPLE_RULES)
        # But the bare "about" keyword rule *does* still match via substring —
        # that's by design; both rules together emulate the original behavior.
        # Here we just check the path pattern alone by removing the keyword rule.
        svc = build_test_service([
            {"id": 1, "ruleType": "path_pattern", "pattern": r"/about/?$"},
        ])
        assert await svc.is_excluded("https://boats.com/about") is True
        assert await svc.is_excluded("https://boats.com/about-us") is False

    @pytest.mark.asyncio
    async def test_forum_path_matches(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("https://boats.com/forum") is True
        assert await svc.is_excluded("https://boats.com/forum/thread/123") is True


class TestRegexMatching:
    @pytest.mark.asyncio
    async def test_regex_matches_full_url(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded(
            "https://boats.com/listings?utm_source=google"
        ) is True

    @pytest.mark.asyncio
    async def test_regex_does_not_match_without_query(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("https://boats.com/listings") is False


class TestDomainScoping:
    @pytest.mark.asyncio
    async def test_per_domain_rule_scoped_to_domain(self):
        svc = build_test_service([
            {"id": 1, "domain": "yachtworld.com", "ruleType": "keyword", "pattern": "advertise"},
        ])
        assert await svc.is_excluded("https://yachtworld.com/advertise") is True
        assert await svc.is_excluded("https://boats.com/advertise") is False

    @pytest.mark.asyncio
    async def test_global_rule_applies_to_all_domains(self):
        svc = build_test_service([
            {"id": 1, "ruleType": "keyword", "pattern": "login"},
        ])
        assert await svc.is_excluded("https://a.com/login") is True
        assert await svc.is_excluded("https://b.com/login") is True

    @pytest.mark.asyncio
    async def test_www_prefix_stripped_for_domain_match(self):
        svc = build_test_service([
            {"id": 1, "domain": "boats.com", "ruleType": "keyword", "pattern": "test"},
        ])
        assert await svc.is_excluded("https://www.boats.com/test") is True


class TestEdgeCases:
    @pytest.mark.asyncio
    async def test_empty_url_not_excluded(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("") is False

    @pytest.mark.asyncio
    async def test_unparseable_url_not_excluded(self):
        svc = build_test_service(SAMPLE_RULES)
        assert await svc.is_excluded("not-a-url") is False

    @pytest.mark.asyncio
    async def test_no_rules_matches_nothing(self):
        svc = build_test_service([])
        assert await svc.is_excluded("https://boats.com/login") is False

    @pytest.mark.asyncio
    async def test_invalid_regex_rule_skipped_gracefully(self):
        """A broken regex pattern should not crash the service."""
        svc = build_test_service([
            {"id": 1, "ruleType": "path_pattern", "pattern": r"[invalid("},
        ])
        # Must not raise — broken rule is logged and ignored.
        assert await svc.is_excluded("https://boats.com/whatever") is False


class TestHelpers:
    def test_extract_host_strips_www(self):
        host, path = _extract_host_and_path("https://www.boats.com/view/1")
        assert host == "boats.com"
        assert path == "/view/1"

    def test_extract_host_strips_port(self):
        host, _ = _extract_host_and_path("https://boats.com:8080/view/1")
        assert host == "boats.com"

    def test_extract_host_returns_none_on_bad_url(self):
        host, _ = _extract_host_and_path("not-a-url")
        assert host is None

    def test_normalize_domain_lowercases_and_strips_www(self):
        assert _normalize_domain("WWW.YachtWorld.COM") == "yachtworld.com"

    def test_normalize_domain_returns_none_for_empty(self):
        assert _normalize_domain(None) is None
        assert _normalize_domain("") is None
        assert _normalize_domain("   ") is None


class TestCacheInvalidation:
    @pytest.mark.asyncio
    async def test_invalidate_cache_resets_expiry(self):
        """invalidate_cache must drop the snapshot TTL so the next
        is_excluded call triggers a refetch (no-op in test mode)."""
        svc = UrlExclusionService()
        # Test mode is enabled via PYTHON_TEST_MODE in conftest; the
        # _ensure_fresh path should short-circuit without raising.
        os.environ["PYTHON_TEST_MODE"] = "true"
        try:
            await svc.is_excluded("https://example.com/x")
            assert svc._cache_expires_at > 0.0
            svc.invalidate_cache()
            assert svc._cache_expires_at == 0.0
        finally:
            await svc.close()
