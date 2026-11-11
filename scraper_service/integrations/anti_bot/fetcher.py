"""
AntiBotFetcher — the ONE public entry point for fetching a page past bot
protection.

All scraper code paths (main PageNavigator, discovery, SailboatData,
enrichment, fixture tools, health checks) funnel through
`AntiBotFetcher.fetch(url, strategy)`. There are no other entry points.

Strategies:
 AUTO — adaptive learner decides. Try direct HTTP first
 on unknown domains; remember which domains need
 FlareSolverr; skip direct on known-protected.
 FORCE_FLARESOLVERR — skip direct HTTP, always go through FlareSolverr.
 Used for geo-blocked sites where we already know.
 DIRECT_ONLY — never touch FlareSolverr. Used when the admin
 UI flag explicitly disables FS for a scraper.

The fetcher composes:
 - RateLimiter — per-domain token bucket (1.5–4s delay, max 2 in-flight)
 - CircuitBreaker — per-domain per-error-class breaker
 - StrategyLearner — adaptive Layer 1 / Layer 2 cache
 - FlareSolverrClient — thin transport
 - SessionPool — per-domain session with cookie cache-back
 - ResponseClassifier — single-source OK/CLOUDFLARE/BOT/GEO/RATE/EMPTY/ERROR
 - ProxyService — current active proxy + proxy_id for learner tagging
"""
from __future__ import annotations

import logging
import time
from dataclasses import dataclass, field
from enum import Enum
from typing import List, Optional
from urllib.parse import urlparse

import httpx

from cancellation.poller import raise_if_cancelled, watchdog
from integrations.anti_bot.circuit_breaker import CircuitBreakerRegistry
from integrations.anti_bot.classifier import ResponseClass, ResponseClassifier
from integrations.anti_bot.flaresolverr_client import (
    FlareSolverrClient,
    FlareSolverrResponse,
    FlareSolverrUnavailable,
)
from integrations.anti_bot.rate_limiter import RateLimiter
from integrations.anti_bot.session_pool import Cookie, SessionPool
from integrations.anti_bot.strategy_learner import StrategyLearner

logger = logging.getLogger(__name__)


class FetchStrategy(str, Enum):
    AUTO = "auto"
    FORCE_FLARESOLVERR = "force_flaresolverr"
    DIRECT_ONLY = "direct_only"

    @classmethod
    def parse(cls, value) -> "FetchStrategy":
        """Tolerant parser — accepts enum, string, or None (→ AUTO)."""
        if value is None:
            return cls.AUTO
        if isinstance(value, cls):
            return value
        if isinstance(value, str):
            v = value.strip().lower()
            if v in ("auto", "a"):
                return cls.AUTO
            if v in ("force_flaresolverr", "force", "flaresolverr", "forceflaresolverr"):
                return cls.FORCE_FLARESOLVERR
            if v in ("direct_only", "direct", "directonly"):
                return cls.DIRECT_ONLY
        raise ValueError(f"Unknown fetch strategy: {value!r}")


# How each attempt was actually routed — used by callers (especially
# Phase 2 Crawl4AI continuation) to know which proxy + cookies to reuse.
_STRATEGY_DIRECT = "direct"
_STRATEGY_FLARESOLVERR = "flaresolverr"
_STRATEGY_FLARESOLVERR_PROXY = "flaresolverr_with_proxy"
_STRATEGY_CIRCUIT_OPEN = "circuit_open"


@dataclass(frozen=True)
class FetchResult:
    """Fetch result returned by AntiBotFetcher.fetch.

    This is the contract with the rest of the codebase. Everything the
    extractor, DOM capture, and Phase 2 continuation need is on this object.
    Frozen so downstream code can't silently mutate it.
    """
    success: bool
    url: str
    final_url: str
    html: str
    cookies: List[Cookie]
    user_agent: str
    proxy_url: Optional[str]
    strategy_used: str
    status_code: int
    response_time_ms: float
    classification: ResponseClass
    error: Optional[str] = None
    session_id: Optional[str] = None
    attempts: List[str] = field(default_factory=list)

    @property
    def is_cloudflare_challenge(self) -> bool:
        return self.classification == ResponseClass.CLOUDFLARE

    @property
    def is_bot_wall(self) -> bool:
        return self.classification == ResponseClass.BOT_DETECTION

    @property
    def is_geo_blocked(self) -> bool:
        return self.classification == ResponseClass.GEO_BLOCK


class AntiBotFetcher:
    """The one fetcher.

    Construct once during service startup (after AntiBotConfig is loaded
    and ProxyService is initialized), then reuse across the whole process.
    Thread/coroutine-safe.
    """

    def __init__(
        self,
        *,
        flaresolverr: FlareSolverrClient,
        session_pool: SessionPool,
        learner: StrategyLearner,
        circuit: CircuitBreakerRegistry,
        rate_limiter: RateLimiter,
        classifier: ResponseClassifier,
        config,
        proxy_service=None,
    ) -> None:
        self._flaresolverr = flaresolverr
        self._pool = session_pool
        self._learner = learner
        self._circuit = circuit
        self._rate_limiter = rate_limiter
        self._classifier = classifier
        self._config = config
        self._proxy_service = proxy_service

        # Default UA used for direct-HTTP attempts. Pulled from the
        # config's UA registry — no hard-coded strings anywhere in the
        # fetch path.
        self._default_ua = config.current_chrome_ua_windows

    # -- Public API ----------------------------------------------------------

    async def health_check(self) -> bool:
        """Check if FlareSolverr is reachable and responding."""
        return await self._flaresolverr.health_check()

    async def reload_concurrency(self) -> None:
        """Re-read the AntiBotConfig and resize the session pool.

        Called by the config poller after it detects a config change, so
        admin updates to ``MaxSessionsPerDomain`` propagate to the running
        fetcher without a service restart.
        """
        new_max = self._config.get_max_sessions_per_domain()
        self._pool.resize(new_max)
        logger.info("AntiBotFetcher.reload_concurrency: max_per_domain -> %d", new_max)

    async def fetch(
        self,
        url: str,
        strategy: FetchStrategy | str | None = FetchStrategy.AUTO,
        *,
        user_agent: Optional[str] = None,
        timeout_ms: Optional[int] = None,
        run_id: Optional[int] = None,
    ) -> FetchResult:
        """Fetch a URL through the anti-bot pipeline.

        Args:
        url: target URL
        strategy: FetchStrategy enum or string. None → AUTO.
        user_agent: optional UA override. Default pulls from
        AntiBotConfig.current_chrome_ua_windows.
        timeout_ms: optional per-request timeout. Default is the
        base request timeout multiplied by the domain's entry
        in AntiBotConfig.domain_timeout_multipliers.

        Always returns a FetchResult — never raises for transport errors.
        (Bad strategy values DO raise ValueError, because that's a bug.)
        """
        strategy_enum = FetchStrategy.parse(strategy)
        domain = self._domain(url)

        attempts: List[str] = []

        # 0. Honour a cancellation requested before we even begin work.
        #    Cheap Redis EXISTS, no-op when run_id is None.
        await raise_if_cancelled(run_id)

        # 1. Per-domain circuit breaker — hard stop if open.
        breaker = await self._circuit.get(domain)
        if not breaker.can_attempt():
            logger.warning(f"AntiBotFetcher[{domain}] circuit open, refusing request")
            return FetchResult(
                success=False,
                url=url,
                final_url=url,
                html="",
                cookies=[],
                user_agent="",
                proxy_url=None,
                strategy_used=_STRATEGY_CIRCUIT_OPEN,
                status_code=0,
                response_time_ms=0.0,
                classification=breaker.snapshot().last_error_class or ResponseClass.EMPTY,
                error=f"circuit breaker open for {domain}",
                attempts=attempts,
            )

        # 2. Per-domain rate limiting.
        async with self._rate_limiter.acquire(domain):
            # Rate-limiter may have parked us for several seconds — re-check
            # before committing to the (potentially 60-120s) fetch path.
            await raise_if_cancelled(run_id)
            return await self._fetch_locked(
                url=url,
                domain=domain,
                strategy=strategy_enum,
                user_agent=user_agent or self._default_ua,
                timeout_ms=timeout_ms or self._default_timeout_ms(domain),
                breaker=breaker,
                attempts=attempts,
                run_id=run_id,
            )

    # -- Inner pipeline ------------------------------------------------------

    async def _fetch_locked(
        self,
        *,
        url: str,
        domain: str,
        strategy: FetchStrategy,
        user_agent: str,
        timeout_ms: int,
        breaker,
        attempts: List[str],
        run_id: Optional[int] = None,
    ) -> FetchResult:
        """Run the strategy pipeline while holding a rate-limiter slot."""

        # 3. Decide whether to try direct HTTP first.
        should_try_direct = await self._should_try_direct(domain, strategy)

        if should_try_direct:
            attempts.append(_STRATEGY_DIRECT)
            direct_result = await self._fetch_direct(url, domain, user_agent, timeout_ms)

            if self._classifier.is_success(direct_result.classification):
                # Direct HTTP works — remember it so next time we skip FS entirely.
                await self._learner.record_success(
                    domain, needs_flaresolverr=False, use_proxy=False, proxy_id=None
                )
                breaker.record_success()
                return FetchResult(
                    success=True,
                    url=url,
                    final_url=direct_result.final_url,
                    html=direct_result.html,
                    cookies=direct_result.cookies,
                    user_agent=user_agent,
                    proxy_url=None,
                    strategy_used=_STRATEGY_DIRECT,
                    status_code=direct_result.status_code,
                    response_time_ms=direct_result.response_time_ms,
                    classification=ResponseClass.OK,
                    attempts=attempts,
                )

            # Direct HTTP didn't work. If the classification says FlareSolverr
            # can't help (pure network error), fail fast. Otherwise fall
            # through to FlareSolverr.
            if not self._classifier.is_retryable_with_flaresolverr(direct_result.classification):
                if self._classifier.is_retryable_with_proxy_rotation(direct_result.classification):
                    # Geo-block / rate-limit on direct path — FS through proxy
                    # might help, so try it anyway. Fall through.
                    pass
                else:
                    # Network error / browser error page — FS won't fix it.
                    await self._learner.record_failure(domain)
                    breaker.record_failure(direct_result.classification)
                    return FetchResult(
                        success=False,
                        url=url,
                        final_url=direct_result.final_url,
                        html=direct_result.html,
                        cookies=[],
                        user_agent=user_agent,
                        proxy_url=None,
                        strategy_used=_STRATEGY_DIRECT,
                        status_code=direct_result.status_code,
                        response_time_ms=direct_result.response_time_ms,
                        classification=direct_result.classification,
                        error=direct_result.error or direct_result.classification.value,
                        attempts=attempts,
                    )

            # Remember that this domain needs FS.
            await self._learner.record_failure(domain, needs_flaresolverr=True)

        # 4. FlareSolverr path.
        if strategy == FetchStrategy.DIRECT_ONLY:
            # Strategy says direct only, and direct already failed — return the
            # direct failure verbatim.
            return FetchResult(
                success=False,
                url=url,
                final_url=url,
                html="",
                cookies=[],
                user_agent=user_agent,
                proxy_url=None,
                strategy_used=_STRATEGY_DIRECT,
                status_code=0,
                response_time_ms=0.0,
                classification=ResponseClass.EMPTY,
                error="DIRECT_ONLY strategy and direct HTTP failed",
                attempts=attempts,
            )

        return await self._fetch_via_flaresolverr(
            url=url,
            domain=domain,
            strategy=strategy,
            user_agent=user_agent,
            timeout_ms=timeout_ms,
            breaker=breaker,
            attempts=attempts,
            run_id=run_id,
        )

    async def _fetch_via_flaresolverr(
        self,
        *,
        url: str,
        domain: str,
        strategy: FetchStrategy,
        user_agent: str,
        timeout_ms: int,
        breaker,
        attempts: List[str],
        run_id: Optional[int] = None,
    ) -> FetchResult:
        # Decide proxy strategy: known preference → try that first;
        # unknown → try WITHOUT proxy first (faster) unless the domain is
        # on the proxy-required list in config.
        learned_use_proxy = await self._learner.should_use_proxy(domain)
        domain_requires_proxy = self._domain_requires_proxy(domain)

        if learned_use_proxy is not None:
            order = [learned_use_proxy, not learned_use_proxy]
        elif domain_requires_proxy:
            order = [True, False]
        else:
            order = [False, True]

        last_response: Optional[FlareSolverrResponse] = None
        last_class = ResponseClass.EMPTY

        proxy_url = await self._current_proxy_url() if any(order) else None
        proxy_id = await self._current_proxy_id() if proxy_url else None

        for use_proxy in order:
            if use_proxy and not proxy_url:
                # Strategy wanted proxy but none configured — skip this attempt.
                continue

            attempt_proxy = proxy_url if use_proxy else None
            label = _STRATEGY_FLARESOLVERR_PROXY if use_proxy else _STRATEGY_FLARESOLVERR
            attempts.append(label)

            try:
                pooled = await self._pool.acquire(domain, attempt_proxy)
            except FlareSolverrUnavailable as e:
                logger.error(f"FlareSolverr unavailable: {e}")
                breaker.record_failure(ResponseClass.EMPTY)
                return FetchResult(
                    success=False,
                    url=url,
                    final_url=url,
                    html="",
                    cookies=[],
                    user_agent=user_agent,
                    proxy_url=attempt_proxy,
                    strategy_used=label,
                    status_code=0,
                    response_time_ms=0.0,
                    classification=ResponseClass.EMPTY,
                    error=f"FlareSolverr unavailable: {e}",
                    attempts=attempts,
                )
            except Exception as e:
                logger.error(f"SessionPool.acquire failed: {e}")
                breaker.record_failure(ResponseClass.EMPTY)
                return FetchResult(
                    success=False,
                    url=url,
                    final_url=url,
                    html="",
                    cookies=[],
                    user_agent=user_agent,
                    proxy_url=attempt_proxy,
                    strategy_used=label,
                    status_code=0,
                    response_time_ms=0.0,
                    classification=ResponseClass.EMPTY,
                    error=str(e),
                    attempts=attempts,
                )

            # Preload cached cookies (from a previous Phase 2 Crawl4AI
            # continuation, if any) so cf_clearance can be reused.
            preload_cookies = [c.to_flaresolverr() for c in pooled.cookies] if pooled.cookies else None

            # Don't pass user_agent to FlareSolverr — let its internal Chromium
            # report its real UA. Passing a UA that doesn't match FS's Chromium
            # creates JA3/TLS vs UA mismatch which is a loud bot signal.
            #
            # FlareSolverr's challenge-solver can hold the request open for
            # up to ``timeout_ms`` (60-120s). Race it against a periodic
            # cancellation poll so .NET-driven cancels are honoured mid-render
            # — otherwise we'd wait the full timeout before noticing.
            fs_response = await watchdog(
                run_id,
                lambda: self._flaresolverr.request_get(
                    url=url,
                    session_id=pooled.session_id,
                    max_timeout_ms=timeout_ms,
                    proxy_url=None,  # proxy was pinned at session creation
                    user_agent=None,
                    cookies=preload_cookies,
                ),
                label=f"flaresolverr_get[{domain}]",
            )

            cookies = [Cookie.from_flaresolverr(c) for c in fs_response.cookies]
            # Cache returned cookies on the pooled session for reuse.
            await self._pool.update_cookies(
                pooled.session_id, cookies, user_agent=fs_response.user_agent
            )

            if not fs_response.success:
                # Transport-level failure. Try the other proxy strategy.
                last_response = fs_response
                last_class = ResponseClass.EMPTY
                await self._learner.record_failure(
                    domain, needs_flaresolverr=True, use_proxy=use_proxy, proxy_id=proxy_id
                )
                continue

            classification = self._classifier.classify(
                fs_response.html, fs_response.status_code, fs_response.headers
            )

            if self._classifier.is_success(classification):
                breaker.record_success()
                await self._learner.record_success(
                    domain,
                    needs_flaresolverr=True,
                    use_proxy=use_proxy,
                    proxy_id=proxy_id,
                )
                return FetchResult(
                    success=True,
                    url=url,
                    final_url=fs_response.url,
                    html=fs_response.html,
                    cookies=cookies,
                    user_agent=fs_response.user_agent,
                    proxy_url=attempt_proxy,
                    strategy_used=label,
                    status_code=fs_response.status_code,
                    response_time_ms=fs_response.response_time_ms,
                    classification=classification,
                    session_id=pooled.session_id,
                    attempts=attempts,
                )

            # FlareSolverr returned content, but it's a challenge, bot wall,
            # geo-block, etc. Record the failure and try next strategy.
            last_response = fs_response
            last_class = classification
            breaker.record_failure(classification)
            await self._learner.record_failure(
                domain,
                needs_flaresolverr=True,
                use_proxy=use_proxy,
                proxy_id=proxy_id,
            )

            # If the problem is a geo-block or rate-limit, the OTHER proxy
            # mode won't help (same proxy pool). Stop trying.
            if classification == ResponseClass.GEO_BLOCK and not self._proxy_has_alternatives():
                break

        # All strategies exhausted.
        return FetchResult(
            success=False,
            url=url,
            final_url=last_response.url if last_response else url,
            html=last_response.html if last_response else "",
            cookies=[],
            user_agent=last_response.user_agent if last_response else user_agent,
            proxy_url=proxy_url if any(order) else None,
            strategy_used=attempts[-1] if attempts else _STRATEGY_FLARESOLVERR,
            status_code=last_response.status_code if last_response else 0,
            response_time_ms=last_response.response_time_ms if last_response else 0.0,
            classification=last_class,
            error=(last_response.error if last_response else None) or last_class.value,
            attempts=attempts,
        )

    async def _fetch_direct(
        self,
        url: str,
        domain: str,
        user_agent: str,
        timeout_ms: int,
    ) -> "_DirectResult":
        """Single direct HTTP attempt using httpx. Not a retry loop."""
        headers = {
            "User-Agent": user_agent,
            "Accept": "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8",
            "Accept-Language": "en-US,en;q=0.9",
            "Accept-Encoding": "gzip, deflate, br",
            "Connection": "keep-alive",
            "Upgrade-Insecure-Requests": "1",
            "Sec-Fetch-Dest": "document",
            "Sec-Fetch-Mode": "navigate",
            "Sec-Fetch-Site": "none",
            "Sec-Fetch-User": "?1",
        }

        proxy_url = await self._current_proxy_url()

        started = time.monotonic()
        try:
            connect_s = self._config.direct_http_connect_timeout_ms / 1000.0
            timeout = httpx.Timeout(
                connect=connect_s,
                read=timeout_ms / 1000.0,
                write=connect_s,
                pool=connect_s,
            )
            client_kwargs = dict(timeout=timeout, headers=headers, follow_redirects=True)
            if proxy_url:
                client_kwargs["proxy"] = proxy_url
            async with httpx.AsyncClient(**client_kwargs) as client:
                response = await client.get(url)
                elapsed = (time.monotonic() - started) * 1000.0
                classification = self._classifier.classify(
                    response.text, response.status_code, dict(response.headers)
                )
                return _DirectResult(
                    html=response.text,
                    status_code=response.status_code,
                    final_url=str(response.url),
                    response_time_ms=elapsed,
                    classification=classification,
                    cookies=[],
                    error=None,
                )
        except Exception as e:
            elapsed = (time.monotonic() - started) * 1000.0
            logger.debug(f"Direct HTTP failed for {url}: {e}")
            return _DirectResult(
                html="",
                status_code=0,
                final_url=url,
                response_time_ms=elapsed,
                classification=ResponseClass.EMPTY,
                cookies=[],
                error=str(e),
            )

    # -- Strategy helpers ----------------------------------------------------

    async def _should_try_direct(self, domain: str, strategy: FetchStrategy) -> bool:
        if strategy == FetchStrategy.FORCE_FLARESOLVERR:
            return False
        if strategy == FetchStrategy.DIRECT_ONLY:
            return True
        # AUTO: skip direct if the domain is on the known-protected list or
        # the learner has confirmed it needs FlareSolverr.
        # Use substring match so "yachtworld.com" in config also matches
        # "www.yachtworld.com", "m.yachtworld.com", etc.
        for protected in self._config.protected_domains:
            if protected and protected in domain:
                return False
        learned = await self._learner.needs_flaresolverr(domain)
        if learned is True:
            return False
        return True

    def _domain_requires_proxy(self, domain: str) -> bool:
        """Check AntiBotConfig.domain_proxy_requirements for residential/US hints."""
        requirements = self._config.domain_proxy_requirements or {}
        for req_domain, spec in requirements.items():
            if req_domain in domain:
                return bool(spec.get("requires_residential") or spec.get("requires_us_ip"))
        return False

    def _default_timeout_ms(self, domain: str) -> int:
        """Compute the per-domain FlareSolverr timeout.

        Base and cap are config-driven via AntiBotConfig
        (``fetch_timeout_base_ms`` / ``fetch_timeout_cap_ms``). Multipliers
        live in ``config.domain_timeout_multipliers``. The cap should
        track the FlareSolverr container's BROWSER_TIMEOUT env (default
        120000 in docker-compose).
        """
        base = int(self._config.fetch_timeout_base_ms)
        cap = int(self._config.fetch_timeout_cap_ms)
        for dom, multiplier in (self._config.domain_timeout_multipliers or {}).items():
            if dom in domain:
                return min(int(base * float(multiplier)), cap)
        return base

    @staticmethod
    def _domain(url: str) -> str:
        """Extract a normalized domain key from a URL.

        Strips a leading `www.` so learnings and circuit breaker state
        are shared between `www.yachtworld.com` and `yachtworld.com`
        (the same site with the same bot-protection profile).
        """
        netloc = urlparse(url).netloc.lower().strip()
        if netloc.startswith("www."):
            return netloc[4:]
        return netloc

    async def _current_proxy_url(self) -> Optional[str]:
        if self._proxy_service is None:
            return None
        try:
            return await self._proxy_service.get_proxy_url()
        except Exception as e:
            logger.debug(f"proxy_service.get_proxy_url failed: {e}")
            return None

    async def _current_proxy_id(self) -> Optional[int]:
        if self._proxy_service is None:
            return None
        try:
            provider = await self._proxy_service.get_active_provider()
            return getattr(provider, "id", None) if provider else None
        except Exception as e:
            logger.debug(f"proxy_service.get_active_provider failed: {e}")
            return None

    def _proxy_has_alternatives(self) -> bool:
        if self._proxy_service is None:
            return False
        providers = getattr(self._proxy_service, "_all_providers", None)
        return bool(providers and len(providers) > 1)


@dataclass
class _DirectResult:
    """Internal shape returned by _fetch_direct."""
    html: str
    status_code: int
    final_url: str
    response_time_ms: float
    classification: ResponseClass
    cookies: List[Cookie]
    error: Optional[str]
