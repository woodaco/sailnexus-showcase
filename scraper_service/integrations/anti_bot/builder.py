"""
AntiBotFetcher builder — resolves all dependencies from DB config +
service URLs + proxy service + backend client and returns a fully
wired fetcher.

Called once per process during orchestrator initialization. The DI
container handles single-arg component construction; AntiBotFetcher
has 8 dependencies with async setup (SessionPool.start,
StrategyLearner.preload_from_backend), so it bypasses DI and uses
this builder instead.

This module also exposes a module-level singleton accessor
(`get_global_fetcher`) so components outside the orchestrator
(adaptive discovery, SailboatData navigator, enrichment service,
fixture tools, API handlers) can reach the ONE fetcher without
being wired through the orchestrator's constructor.
"""
from __future__ import annotations

import asyncio
import logging
from typing import Optional

from integrations.anti_bot.circuit_breaker import CircuitBreakerRegistry
from integrations.anti_bot.classifier import ResponseClassifier
from integrations.anti_bot.fetcher import AntiBotFetcher
from integrations.anti_bot.flaresolverr_client import FlareSolverrClient
from integrations.anti_bot.rate_limiter import RateLimiter
from integrations.anti_bot.session_pool import SessionPool
from integrations.anti_bot.strategy_learner import StrategyLearner

logger = logging.getLogger(__name__)


async def build_anti_bot_fetcher(max_concurrent_scrapers: int = 10) -> AntiBotFetcher:
    """Construct and start a fully wired AntiBotFetcher.

    Dependencies (all resolved internally):
    - AntiBotConfig (DB-driven knobs)
    - ServiceUrlConfig (FlareSolverr base URL)
    - ProxyService (active proxy provider for strategy tagging)
    - AspNetHttpClient (learner persistence)

    Side effects:
    - Starts the SessionPool cleanup loop.
    - Preloads the StrategyLearner cache from the backend.

    The returned fetcher is safe to share across the whole orchestrator.
    Shut down via `fetcher._pool.stop()` + `fetcher._flaresolverr.close()`
    (done by ScrapingOrchestrator.shutdown).
    """
    from config import get_config
    from integrations.proxy_service import get_proxy_service_async

    config = get_config().anti_bot
    service_urls = get_config().service_urls

    try:
        proxy_service = await get_proxy_service_async()
    except Exception as e:
        logger.warning(f"proxy_service unavailable at builder time: {e}")
        proxy_service = None

    try:
        from integrations.aspnet_http_client import get_aspnet_http_client
        aspnet_client = get_aspnet_http_client()
    except Exception as e:
        logger.warning(f"aspnet_client unavailable at builder time: {e}")
        aspnet_client = None

    if not service_urls.flaresolverr_url:
        raise RuntimeError(
            "FlareSolverr URL not configured — set it in ServiceUrlConfigurations"
        )

    fs_client = FlareSolverrClient.from_config(
        base_url=service_urls.flaresolverr_url,
        config=config,
    )

    session_pool = SessionPool.from_config(fs_client, config, max_concurrent_scrapers)
    await session_pool.start()

    learner = StrategyLearner.from_config(config, aspnet_client=aspnet_client)
    try:
        await learner.preload_from_backend()
    except Exception as e:
        logger.warning(f"StrategyLearner preload failed at build time (non-fatal): {e}")

    circuit = CircuitBreakerRegistry.from_config(config)
    rate_limiter = RateLimiter.from_config(config)
    classifier = ResponseClassifier()

    fetcher = AntiBotFetcher(
        flaresolverr=fs_client,
        session_pool=session_pool,
        learner=learner,
        circuit=circuit,
        rate_limiter=rate_limiter,
        classifier=classifier,
        config=config,
        proxy_service=proxy_service,
    )

    logger.info(
        "AntiBotFetcher built: max_concurrent=%d, protected_domains=%d, "
        "flaresolverr=%s",
        max_concurrent_scrapers,
        len(config.protected_domains),
        service_urls.flaresolverr_url,
    )
    return fetcher


# Module-level singleton accessor — callers outside the orchestrator
# (adaptive discovery, SailboatData navigator, enrichment service, fixture
# tools, API handlers) pull the fetcher from here. First access builds it,
# subsequent accesses reuse.

_global_fetcher: Optional["AntiBotFetcher"] = None
_global_fetcher_lock: Optional[asyncio.Lock] = None


async def get_global_fetcher() -> "AntiBotFetcher":
    """Get or build the process-global AntiBotFetcher.

    Prefer passing an explicit fetcher into constructors where possible.
    This singleton exists for legacy/one-off call sites (fixture tools,
    health probes, admin API handlers) that don't have an orchestrator
    in scope.
    """
    from config import config as runtime_config
    global _global_fetcher, _global_fetcher_lock

    if _global_fetcher_lock is None:
        _global_fetcher_lock = asyncio.Lock()

    if _global_fetcher is not None:
        return _global_fetcher

    async with _global_fetcher_lock:
        if _global_fetcher is not None:
            return _global_fetcher
        max_concurrent = runtime_config.get_int("MAX_CONCURRENT_SCRAPERS", 10)
        _global_fetcher = await build_anti_bot_fetcher(
            max_concurrent_scrapers=max_concurrent
        )
        return _global_fetcher


def reset_global_fetcher() -> None:
    """Drop the cached singleton. Used in tests and when config reloads
    require a fresh component tree."""
    global _global_fetcher
    _global_fetcher = None
