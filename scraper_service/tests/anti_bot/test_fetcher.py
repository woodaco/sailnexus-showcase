"""Integration tests for AntiBotFetcher across the full strategy matrix.

Mocks FlareSolverrClient and httpx so the fetcher's composition of
SessionPool, StrategyLearner, CircuitBreakerRegistry, RateLimiter,
ResponseClassifier, and ProxyService is exercised without network.
"""
from unittest.mock import AsyncMock, MagicMock, patch

import pytest
import httpx

from integrations.anti_bot.classifier import ResponseClass, ResponseClassifier
from integrations.anti_bot.circuit_breaker import CircuitBreakerRegistry
from integrations.anti_bot.fetcher import (
    AntiBotFetcher,
    FetchStrategy,
)
from integrations.anti_bot.flaresolverr_client import FlareSolverrResponse
from integrations.anti_bot.rate_limiter import RateLimiter
from integrations.anti_bot.session_pool import SessionPool
from integrations.anti_bot.strategy_learner import StrategyLearner
from config import AntiBotConfigSchema
from config.test_fixtures import _anti_bot_fixture


def _make_config() -> AntiBotConfigSchema:
    return _anti_bot_fixture().model_copy(update={
        "rate_limit_min_delay_ms": 0,
        "rate_limit_max_delay_ms": 0,
        "rate_limit_max_concurrent_per_domain": 10,
        "protected_domains": {"yachtworld.com": "cloudflare"},
    })


def _make_fs_client():
    fs = MagicMock()
    counter = {"n": 0}

    async def create(proxy_url=None):
        counter["n"] += 1
        return f"sess-{counter['n']}"

    fs.create_session = AsyncMock(side_effect=create)
    fs.destroy_session = AsyncMock(return_value=True)
    fs.request_get = AsyncMock()
    return fs


def _ok_response(url: str, session_id: str) -> FlareSolverrResponse:
    return FlareSolverrResponse(
        success=True,
        status_code=200,
        url=url,
        html="<html><body>" + "x" * 5000 + "<h1>Real boat listing</h1>" + "y" * 10000 + "</body></html>",
        cookies=[{"name": "cf_clearance", "value": "abc", "domain": ".yachtworld.com"}],
        user_agent="Mozilla/5.0 ... Chrome/130",
        session_id=session_id,
        response_time_ms=1234.5,
    )


def _cloudflare_response(url: str, session_id: str) -> FlareSolverrResponse:
    return FlareSolverrResponse(
        success=True,
        status_code=200,
        url=url,
        html=(
            "<html><head><title>Just a moment</title></head><body>"
            '<div id="challenge-form"></div>'
            '<script src="/cdn-cgi/challenge-platform/h/g"></script>'
            + "x" * 600
            + "</body></html>"
        ),
        cookies=[],
        user_agent="Mozilla/5.0",
        session_id=session_id,
        response_time_ms=2500.0,
    )


def _build_fetcher(config=None, proxy_service=None, fs_client=None):
    config = config or _make_config()
    fs_client = fs_client or _make_fs_client()
    pool = SessionPool(fs_client, ttl_seconds=config.session_ttl_seconds, max_per_domain=3)
    learner = StrategyLearner(ttl_seconds=config.strategy_learner_ttl_seconds)
    circuit = CircuitBreakerRegistry.from_config(config)
    rl = RateLimiter.from_config(config)
    classifier = ResponseClassifier()
    fetcher = AntiBotFetcher(
        flaresolverr=fs_client,
        session_pool=pool,
        learner=learner,
        circuit=circuit,
        rate_limiter=rl,
        classifier=classifier,
        config=config,
        proxy_service=proxy_service,
    )
    return fetcher, fs_client, pool, learner, circuit


class TestFetchStrategyEnum:
    def test_parse_none_is_auto(self):
        assert FetchStrategy.parse(None) == FetchStrategy.AUTO

    def test_parse_strings(self):
        assert FetchStrategy.parse("auto") == FetchStrategy.AUTO
        assert FetchStrategy.parse("FORCE") == FetchStrategy.FORCE_FLARESOLVERR
        assert FetchStrategy.parse("direct") == FetchStrategy.DIRECT_ONLY

    def test_parse_enum_passthrough(self):
        assert FetchStrategy.parse(FetchStrategy.FORCE_FLARESOLVERR) == FetchStrategy.FORCE_FLARESOLVERR

    def test_parse_invalid(self):
        with pytest.raises(ValueError):
            FetchStrategy.parse("lol")


class TestAutoStrategyUnknownDomain:
    @pytest.mark.asyncio
    async def test_direct_works_skips_flaresolverr(self):
        """Unknown domain, direct HTTP returns real content → learner records
        needs_flaresolverr=False and FS is never touched."""
        fetcher, fs_client, pool, learner, _ = _build_fetcher()

        # Mock httpx response to look like a real boat page
        real_html = "<html><body>" + "y" * 5000 + "<h1>Catalina 30 For Sale</h1>" + "z" * 10000 + "</body></html>"

        async def fake_get(*_args, **_kwargs):
            return httpx.Response(
                200,
                text=real_html,
                headers={},
                request=httpx.Request("GET", "https://example.com/"),
            )

        with patch("httpx.AsyncClient.get", new=AsyncMock(side_effect=fake_get)):
            result = await fetcher.fetch("https://example.com/boat/123", strategy=FetchStrategy.AUTO)

        assert result.success
        assert result.classification == ResponseClass.OK
        assert result.strategy_used == "direct"
        fs_client.create_session.assert_not_called()
        fs_client.request_get.assert_not_called()

        learned = await learner.needs_flaresolverr("example.com")
        assert learned is False

    @pytest.mark.asyncio
    async def test_direct_returns_cloudflare_falls_back_to_flaresolverr(self):
        """Unknown domain, direct returns a CF challenge → fetcher retries
        via FlareSolverr. Learner records needs_flaresolverr=True."""
        fetcher, fs_client, pool, learner, _ = _build_fetcher()

        cf_html = (
            '<html><body><div id="challenge-form"></div>'
            '<script src="/cdn-cgi/challenge-platform/h/g"></script>'
            + "x" * 1000
            + "</body></html>"
        )
        fs_client.request_get = AsyncMock(return_value=_ok_response(
            "https://example.com/boat/123", "sess-1"
        ))

        async def fake_get(*_args, **_kwargs):
            return httpx.Response(
                200,
                text=cf_html,
                headers={},
                request=httpx.Request("GET", "https://example.com/"),
            )

        with patch("httpx.AsyncClient.get", new=AsyncMock(side_effect=fake_get)):
            result = await fetcher.fetch("https://example.com/boat/123", strategy=FetchStrategy.AUTO)

        assert result.success
        assert result.strategy_used == "flaresolverr"  # no proxy
        fs_client.create_session.assert_awaited()
        fs_client.request_get.assert_awaited()

        learned = await learner.needs_flaresolverr("example.com")
        assert learned is True


class TestAutoStrategyKnownProtected:
    @pytest.mark.asyncio
    async def test_known_protected_skips_direct(self):
        """Domain on config.protected_domains → skip direct, go straight to FS."""
        fetcher, fs_client, pool, learner, _ = _build_fetcher()
        fs_client.request_get = AsyncMock(return_value=_ok_response(
            "https://www.yachtworld.com/boat/x", "sess-1"
        ))

        # If the fetcher incorrectly tried direct, the httpx mock would be called.
        with patch("httpx.AsyncClient.get", new=AsyncMock(side_effect=RuntimeError("must not be called"))):
            result = await fetcher.fetch(
                "https://www.yachtworld.com/boat/x", strategy=FetchStrategy.AUTO
            )

        assert result.success
        assert result.strategy_used == "flaresolverr"


class TestForceStrategy:
    @pytest.mark.asyncio
    async def test_force_flaresolverr_skips_direct(self):
        fetcher, fs_client, pool, learner, _ = _build_fetcher()
        fs_client.request_get = AsyncMock(return_value=_ok_response(
            "https://example.com/", "sess-1"
        ))

        with patch("httpx.AsyncClient.get", new=AsyncMock(side_effect=RuntimeError("must not be called"))):
            result = await fetcher.fetch("https://example.com/", strategy=FetchStrategy.FORCE_FLARESOLVERR)

        assert result.success
        assert result.strategy_used == "flaresolverr"


class TestDirectOnlyStrategy:
    @pytest.mark.asyncio
    async def test_direct_only_never_calls_flaresolverr(self):
        fetcher, fs_client, pool, learner, _ = _build_fetcher()

        real_html = "<html><body>" + "z" * 12000 + "</body></html>"

        async def fake_get(*_args, **_kwargs):
            return httpx.Response(
                200,
                text=real_html,
                headers={},
                request=httpx.Request("GET", "https://example.com/"),
            )

        with patch("httpx.AsyncClient.get", new=AsyncMock(side_effect=fake_get)):
            result = await fetcher.fetch("https://example.com/", strategy=FetchStrategy.DIRECT_ONLY)

        assert result.success
        assert result.strategy_used == "direct"
        fs_client.request_get.assert_not_called()

    @pytest.mark.asyncio
    async def test_direct_only_returns_failure_on_direct_failure(self):
        fetcher, fs_client, pool, learner, _ = _build_fetcher()

        cf_html = (
            '<html><body><div id="challenge-form"></div>'
            '<script src="/cdn-cgi/challenge-platform/h/g"></script>'
            + "x" * 1000
            + "</body></html>"
        )

        async def fake_get(*_args, **_kwargs):
            return httpx.Response(
                200,
                text=cf_html,
                headers={},
                request=httpx.Request("GET", "https://example.com/"),
            )

        with patch("httpx.AsyncClient.get", new=AsyncMock(side_effect=fake_get)):
            result = await fetcher.fetch("https://example.com/", strategy=FetchStrategy.DIRECT_ONLY)

        assert not result.success
        assert result.strategy_used == "direct"
        fs_client.request_get.assert_not_called()


class TestCircuitBreakerGating:
    @pytest.mark.asyncio
    async def test_open_circuit_refuses_request(self):
        fetcher, fs_client, pool, learner, circuit = _build_fetcher()

        # Force the breaker open for this domain
        cb = await circuit.get("yachtworld.com")
        for _ in range(3):
            cb.record_failure(ResponseClass.BOT_DETECTION)

        result = await fetcher.fetch(
            "https://www.yachtworld.com/boat/x", strategy=FetchStrategy.AUTO
        )
        assert not result.success
        assert result.strategy_used == "circuit_open"
        fs_client.create_session.assert_not_called()


class TestProxyStrategy:
    @pytest.mark.asyncio
    async def test_uses_proxy_when_learned(self):
        """If the learner knows use_proxy=True for a domain, try proxy first."""
        proxy_service = MagicMock()
        proxy_service.get_proxy_url = AsyncMock(return_value="http://proxy-a:8080")
        proxy_service.get_active_provider = AsyncMock(return_value=MagicMock(id=1))
        proxy_service._all_providers = [MagicMock(id=1), MagicMock(id=2)]

        fetcher, fs_client, pool, learner, _ = _build_fetcher(proxy_service=proxy_service)
        fs_client.request_get = AsyncMock(return_value=_ok_response(
            "https://www.yachtworld.com/x", "sess-1"
        ))

        # Pre-load a learned preference
        await learner.record_success(
            "yachtworld.com", needs_flaresolverr=True, use_proxy=True, proxy_id=1
        )

        result = await fetcher.fetch(
            "https://www.yachtworld.com/x", strategy=FetchStrategy.FORCE_FLARESOLVERR
        )
        assert result.success
        assert result.strategy_used == "flaresolverr_with_proxy"
        assert result.proxy_url == "http://proxy-a:8080"

    @pytest.mark.asyncio
    async def test_falls_back_to_no_proxy_when_first_attempt_fails(self):
        """Attempt with proxy returns a CF challenge → retry without proxy."""
        proxy_service = MagicMock()
        proxy_service.get_proxy_url = AsyncMock(return_value="http://proxy-a:8080")
        proxy_service.get_active_provider = AsyncMock(return_value=MagicMock(id=1))
        proxy_service._all_providers = [MagicMock(id=1)]

        fetcher, fs_client, pool, learner, _ = _build_fetcher(proxy_service=proxy_service)

        # Pre-learn "try with proxy first"
        await learner.record_success(
            "yachtworld.com", needs_flaresolverr=True, use_proxy=True, proxy_id=1
        )

        call_count = {"n": 0}

        async def fake_request(*args, **kwargs):
            call_count["n"] += 1
            if call_count["n"] == 1:
                return _cloudflare_response(kwargs.get("url"), kwargs.get("session_id"))
            return _ok_response(kwargs.get("url"), kwargs.get("session_id"))

        fs_client.request_get = AsyncMock(side_effect=fake_request)

        result = await fetcher.fetch(
            "https://www.yachtworld.com/x", strategy=FetchStrategy.FORCE_FLARESOLVERR
        )
        assert result.success
        assert call_count["n"] == 2  # first attempt failed, second succeeded
        assert result.strategy_used == "flaresolverr"  # final winning attempt is no-proxy
        assert result.proxy_url is None


class TestAllAttemptsFail:
    @pytest.mark.asyncio
    async def test_returns_classified_failure_when_nothing_works(self):
        fetcher, fs_client, pool, learner, _ = _build_fetcher()
        fs_client.request_get = AsyncMock(return_value=_cloudflare_response(
            "https://www.yachtworld.com/x", "sess-1"
        ))

        result = await fetcher.fetch(
            "https://www.yachtworld.com/x", strategy=FetchStrategy.FORCE_FLARESOLVERR
        )
        assert not result.success
        assert result.classification == ResponseClass.CLOUDFLARE
        assert len(result.attempts) >= 1
