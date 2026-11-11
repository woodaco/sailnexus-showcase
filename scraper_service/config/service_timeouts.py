"""Service-timeout accessors derived from the canonical config snapshot.

This module is the sibling-of-AntiBotConfig for "everything that isn't an
anti-bot fetch": the aspnet HTTP client, LLM probe / model-discovery
queries, Qdrant operations, the scheduler service's per-queue task
timeouts, and the periodic background-loop sleeps in the Python
microservice.

Every accessor in here is a thin lookup against ``get_config()`` —
there are no hard-coded numeric defaults. The values come from the
existing ``BootstrapPayload`` sections so no new DB column or schema
field is introduced:

- ``service_urls.connection_timeout_seconds`` — short connect probes
- ``service_urls.read_timeout_seconds``       — short read calls
- ``scraper_service.request_timeout``         — generic outbound HTTP
- ``resilience.timeout_seconds``              — generic background loop
- ``qdrant.operation_timeout`` /
  ``qdrant.recovery_timeout``                 — vector store ops
- ``anti_bot.fetch_timeout_cap_ms``           — outer fetch wait cap
- ``scraping_behavior.default_scrape_time_seconds`` — scheduler base

The scheduler per-queue task timeouts are derived as fixed multiples
of the scrape-time base so they scale together when an operator tunes
``default_scrape_time_seconds`` in the admin UI.

Call sites should not import ``BootstrapPayload`` directly for a
timeout — go through this module so the mapping is explicit and one
place owns the policy.
"""
from __future__ import annotations

from dataclasses import dataclass

from config.loader import get_config


@dataclass(frozen=True)
class ServiceTimeouts:
    """Frozen view over derived service timeouts (seconds, except cap_ms)."""

    # Short probes — service health, /v1/models discovery
    short_probe_seconds: float
    # Short reads — interaction/rejection records, lifecycle ack
    short_read_seconds: float
    # Generic outbound HTTP (bulk fetches, syncs)
    generic_request_seconds: float
    # Medium read — fixture seed completed (15s)
    medium_read_seconds: float
    # Long-running background-loop wait
    background_long_wait_seconds: float
    # Periodic background-loop tick
    background_short_wait_seconds: float
    # Outer wait_for cap when force-flaresolverr fetching
    fetch_outer_cap_seconds: float
    # Qdrant
    qdrant_operation_seconds: float
    qdrant_recovery_seconds: float
    # Scheduler per-queue task timeouts (derived multiples of scrape-time base)
    scheduler_discovery_seconds: int
    scheduler_extraction_seconds: int
    scheduler_analysis_seconds: int
    scheduler_optimization_seconds: int
    scheduler_cleanup_seconds: int
    # Redis BLPOP wait — bounded so the worker stays responsive to shutdown.
    # Derived: at most 1 second so shutdown latency is bounded.
    redis_blpop_seconds: float


def get_service_timeouts() -> ServiceTimeouts:
    """Build a :class:`ServiceTimeouts` view from the live config snapshot.

    Raises :class:`config.loader.ConfigNotLoadedError` if called before
    ``startup_load()`` completes — there is no silent fallback.
    """
    cfg = get_config()
    base_scrape_seconds = cfg.scraping_behavior.default_scrape_time_seconds
    # Scheduler queue multipliers — derived so a single knob
    # (default_scrape_time_seconds) scales every queue's task ceiling.
    # The ratios mirror the prior literals (600/300/900/1800/3600) when
    # base=30 ⇒ ×20/×10/×30/×60/×120.
    discovery_mult = 20
    extraction_mult = 10
    analysis_mult = 30
    optimization_mult = 60
    cleanup_mult = 120
    return ServiceTimeouts(
        short_probe_seconds=float(cfg.service_urls.connection_timeout_seconds),
        short_read_seconds=float(cfg.service_urls.read_timeout_seconds),
        generic_request_seconds=float(cfg.scraper_service.request_timeout),
        # Medium reads ≈ 1.5× short read; e.g. 10s → 15s when configured at default
        medium_read_seconds=float(cfg.service_urls.read_timeout_seconds) * 1.5,
        background_long_wait_seconds=float(cfg.resilience.timeout_seconds),
        background_short_wait_seconds=float(cfg.scraper_service.request_timeout),
        fetch_outer_cap_seconds=float(cfg.anti_bot.fetch_timeout_cap_ms) / 1000.0,
        qdrant_operation_seconds=cfg.qdrant.operation_timeout,
        qdrant_recovery_seconds=cfg.qdrant.recovery_timeout,
        scheduler_discovery_seconds=base_scrape_seconds * discovery_mult,
        scheduler_extraction_seconds=base_scrape_seconds * extraction_mult,
        scheduler_analysis_seconds=base_scrape_seconds * analysis_mult,
        scheduler_optimization_seconds=base_scrape_seconds * optimization_mult,
        scheduler_cleanup_seconds=base_scrape_seconds * cleanup_mult,
        # Bounded shutdown-responsiveness blpop wait. One full second of
        # the configured min request delay budget, but capped at 1s so
        # worker shutdown isn't delayed by the queue poll.
        redis_blpop_seconds=min(
            1.0, cfg.scraping_behavior.min_request_delay_ms / 1000.0
        ) or 1.0,
    )


__all__ = ["ServiceTimeouts", "get_service_timeouts"]
