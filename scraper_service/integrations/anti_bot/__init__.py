"""
Anti-Bot Fetch Pipeline — single canonical implementation for getting past
modern bot protection (Cloudflare, DataDome, PerimeterX, Incapsula, Akamai,
geo-blocking).

This package replaces the legacy scraper_service/integrations/flaresolverr.py
(2809 lines), scraper_service/browser/anti_detection_service.py (927 lines),
and scraper_service/browser/browser_manager.py (997 lines) with one
composable pipeline:

 AntiBotFetcher.fetch(url, strategy)
 │
 ├─ RateLimiter.acquire(domain) — per-domain token bucket
 ├─ CircuitBreakerRegistry.get(domain) — per-domain breaker
 ├─ StrategyLearner.decide(domain) — Layer 1 / Layer 2 learning
 ├─ FlareSolverrClient.request(...) — thin transport
 ├─ SessionPool.get/update(...) — per-domain cookie reuse
 └─ ResponseClassifier.classify(...) — OK / CLOUDFLARE / BOT / GEO /...

Public API:
 fetcher.AntiBotFetcher, fetcher.FetchStrategy, fetcher.FetchResult
 classifier.ResponseClass, classifier.ResponseClassifier
 circuit_breaker.CircuitBreakerRegistry
 rate_limiter.RateLimiter
 strategy_learner.StrategyLearner
 session_pool.SessionPool, session_pool.PooledSession
 flaresolverr_client.FlareSolverrClient, flaresolverr_client.FlareSolverrResponse
 warmup.warmup_domains
"""

from integrations.anti_bot.classifier import ResponseClass, ResponseClassifier
from integrations.anti_bot.circuit_breaker import (
    CircuitBreaker,
    CircuitBreakerRegistry,
    CircuitBreakerState,
    CircuitState,
)
from integrations.anti_bot.rate_limiter import RateLimiter
from integrations.anti_bot.strategy_learner import DomainStrategy, StrategyLearner
from integrations.anti_bot.session_pool import Cookie, PooledSession, SessionPool
from integrations.anti_bot.flaresolverr_client import (
    FlareSolverrClient,
    FlareSolverrResponse,
)
from integrations.anti_bot.fetcher import (
    AntiBotFetcher,
    FetchResult,
    FetchStrategy,
)
from integrations.anti_bot.builder import (
    build_anti_bot_fetcher,
    get_global_fetcher,
    reset_global_fetcher,
)
from integrations.anti_bot.warmup import warmup_domains

__all__ = [
    "AntiBotFetcher",
    "FetchResult",
    "FetchStrategy",
    "ResponseClass",
    "ResponseClassifier",
    "CircuitBreaker",
    "CircuitBreakerRegistry",
    "CircuitBreakerState",
    "CircuitState",
    "RateLimiter",
    "StrategyLearner",
    "DomainStrategy",
    "SessionPool",
    "PooledSession",
    "Cookie",
    "FlareSolverrClient",
    "FlareSolverrResponse",
    "build_anti_bot_fetcher",
    "get_global_fetcher",
    "reset_global_fetcher",
    "warmup_domains",
]
