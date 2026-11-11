"""AntiBotConfigSchema — rate limits, session pool, circuit breakers, UA strings."""
from __future__ import annotations

from typing import Any

from pydantic import Field, model_validator

from .helpers import StrictCamelModel


class AntiBotConfigSchema(StrictCamelModel):
    """Anti-bot / rate-limiting / circuit-breaker / session pool knobs.

    Mirrors the single-row ``AntiBotConfiguration`` .NET entity.
    """

    default_fetch_strategy: str
    enable_session_warmup: bool
    warmup_timeout_ms: int

    session_ttl_seconds: int
    max_sessions_per_domain: int

    rate_limit_min_delay_ms: int
    rate_limit_max_delay_ms: int
    rate_limit_max_concurrent_per_domain: int

    circuit_breaker_open_seconds: int
    circuit_breaker_bot_detection_open_seconds: int
    circuit_breaker_geo_block_open_seconds: int
    circuit_breaker_cloudflare_open_seconds: int
    circuit_breaker_rate_limit_open_seconds: int

    strategy_learner_ttl_seconds: int

    # Fetch Timeouts — HTTP transport
    fetch_timeout_base_ms: int
    fetch_timeout_cap_ms: int
    fetch_http_buffer_ms: int
    direct_http_connect_timeout_ms: int
    flare_solverr_create_session_timeout_ms: int
    flare_solverr_destroy_session_timeout_ms: int
    flare_solverr_list_sessions_timeout_ms: int
    flare_solverr_health_check_timeout_ms: int

    # Session Pool Background Maintenance
    session_cleanup_interval_seconds: int

    # Circuit Breaker Failure Thresholds
    circuit_breaker_generic_failure_threshold: int
    circuit_breaker_cloudflare_failure_threshold: int
    circuit_breaker_bot_detection_failure_threshold: int
    circuit_breaker_geo_block_failure_threshold: int
    circuit_breaker_rate_limit_failure_threshold: int

    domain_timeout_multipliers: dict[str, float] = Field(default_factory=dict)
    protected_domains: dict[str, str] = Field(default_factory=dict)
    domain_proxy_requirements: dict[str, dict[str, Any]] = Field(default_factory=dict)

    current_chrome_ua_windows: str
    current_chrome_ua_mac: str
    current_firefox_ua_windows: str

    @model_validator(mode="after")
    def _validate_delay_ordering(self) -> "AntiBotConfigSchema":
        """Invariant: min delay cannot exceed max delay."""
        if self.rate_limit_min_delay_ms > self.rate_limit_max_delay_ms:
            raise ValueError(
                f"rate_limit_min_delay_ms ({self.rate_limit_min_delay_ms}) "
                f"exceeds rate_limit_max_delay_ms ({self.rate_limit_max_delay_ms})"
            )
        return self

    def get_max_sessions_per_domain(self) -> int:
        """Accessor used by anti_bot.SessionPool + anti_bot.AntiBotFetcher."""
        return self.max_sessions_per_domain
