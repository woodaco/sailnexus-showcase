"""
Anti-Bot status API — observability endpoints for the admin UI.

Surfaces per-domain state from the AntiBotFetcher's components:
 - Strategy learner (what the learner has decided per domain)
 - Circuit breaker registry (which domains are currently open)
 - Session pool (active sessions, proxy attribution, TTL countdown)
 - Rate limiter (per-domain concurrency + last-request timestamps)

All endpoints are scoped under `/api/v1/anti-bot`. The .NET backend
proxies these to the admin frontend via a thin caching passthrough
(`Controllers/Scrapers/AntiBotController.cs`).
"""
from __future__ import annotations

import logging

from fastapi import APIRouter, HTTPException

logger = logging.getLogger(__name__)

router = APIRouter(prefix="/api/v1/anti-bot", tags=["anti-bot"])


@router.get("/status")
async def get_anti_bot_status():
    """Return a full observability snapshot of the anti-bot pipeline.

    Returns a dict with four sub-snapshots (learner, circuit_breakers,
    session_pool, rate_limiter) plus the currently loaded configuration.
    Designed to be polled at ~10s intervals by the admin UI.
    """
    try:
        from integrations.anti_bot import get_global_fetcher
        from config import get_config
        fetcher = await get_global_fetcher()
        config = get_config().anti_bot

        return {
            "config": {
                "default_fetch_strategy": config.default_fetch_strategy,
                "enable_session_warmup": config.enable_session_warmup,
                "session_ttl_seconds": config.session_ttl_seconds,
                "rate_limit_min_delay_ms": config.rate_limit_min_delay_ms,
                "rate_limit_max_delay_ms": config.rate_limit_max_delay_ms,
                "rate_limit_max_concurrent_per_domain": config.rate_limit_max_concurrent_per_domain,
                "protected_domains": config.protected_domains,
            },
            "learner": fetcher._learner.snapshot(),
            "circuit_breakers": {
                domain: state.to_dict()
                for domain, state in fetcher._circuit.snapshot().items()
            },
            "session_pool": fetcher._pool.snapshot(),
            "rate_limiter": fetcher._rate_limiter.snapshot(),
        }
    except Exception as e:
        logger.error(f"Failed to build anti-bot status snapshot: {e}")
        raise HTTPException(status_code=500, detail="anti-bot status unavailable.")


@router.post("/reset/{domain}")
async def reset_domain(domain: str):
    """Reset the learner entry + circuit breaker for a single domain.

    Use when an operator knows a domain's learned strategy is stale
    (e.g. the target site just rotated IPs / changed bot defenses)
    and they want the learner to re-probe on the next fetch.
    """
    try:
        from integrations.anti_bot import get_global_fetcher

        fetcher = await get_global_fetcher()

        # W4-20: was reaching into StrategyLearner's private _lock/_cache;
        # now uses the public forget() primitive.
        normalized = (domain or "").strip().lower()
        if normalized.startswith("www."):
            normalized = normalized[4:]

        await fetcher._learner.forget(normalized)

        # Circuit breaker: reset just this domain
        await fetcher._circuit.reset(normalized)

        return {"ok": True, "domain": normalized, "reset": True}
    except Exception as e:
        logger.error(f"Failed to reset anti-bot state for {domain}: {e}")
        raise HTTPException(status_code=500, detail="reset failed.")


@router.post("/reset-all")
async def reset_all():
    """Clear all learner entries and reset all circuit breakers.

    Use after a major config change (e.g. rotating proxies, swapping
    FlareSolverr image versions, updating the UA registry) so stale
    learnings don't override fresh behavior.
    """
    try:
        from integrations.anti_bot import get_global_fetcher

        fetcher = await get_global_fetcher()

        cleared_learnings = await fetcher._learner.clear_all()
        await fetcher._circuit.reset_all()

        return {
            "ok": True,
            "cleared_learner_entries": cleared_learnings,
            "reset_circuit_breakers": True,
        }
    except Exception as e:
        logger.error(f"Failed to reset anti-bot state: {e}")
        raise HTTPException(status_code=500, detail="reset-all failed.")
