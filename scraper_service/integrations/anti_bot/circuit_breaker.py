"""
Per-domain circuit breaker.

Each domain gets its own breaker so a failure cluster on
sailboatlistings.com (geo-blocked, needs residential US proxy) can't
freeze yachtworld.com, boats.com, and boattrader.com. The legacy code
used a single global breaker, which is fixed here.

Thresholds are differentiated by error class: geo-blocks trip in 2, bot
detection in 3, rate-limits in 2, generic connection errors in 5. When
the breaker opens, it returns the configured open-duration for that
error class (geo-block open-duration of 0 means "stay open until proxy
rotation clears the learner").
"""
from __future__ import annotations

import asyncio
import logging
import time
from dataclasses import dataclass, field
from enum import Enum
from typing import Dict, Optional

from integrations.anti_bot.classifier import ResponseClass

logger = logging.getLogger(__name__)


class CircuitState(str, Enum):
    CLOSED = "closed"
    OPEN = "open"
    HALF_OPEN = "half_open"


# Default failure thresholds per error class — how many failures of a
# given class we tolerate before opening. Lower = trip faster, which is
# what we want for hostile signals like geo-block and rate-limit because
# retrying fast just burns more of the proxy's reputation. The default
# values are used when no per-domain breaker is provided thresholds at
# construction (e.g., in tests); production paths pull thresholds out
# of AntiBotConfig via ``CircuitBreakerRegistry.from_config``.
_DEFAULT_FAILURE_THRESHOLDS: Dict[ResponseClass, int] = {
    ResponseClass.EMPTY: 5,
    ResponseClass.ERROR_PAGE: 5,
    ResponseClass.CLOUDFLARE: 5,
    ResponseClass.BOT_DETECTION: 3,
    ResponseClass.GEO_BLOCK: 2,
    ResponseClass.RATE_LIMIT: 2,
}


@dataclass
class CircuitBreakerState:
    """Snapshot of a single domain's breaker for observability."""
    domain: str
    state: CircuitState
    failure_count: int
    success_count: int
    last_failure_at: Optional[float]
    reopen_at: Optional[float]
    last_error_class: Optional[ResponseClass]
    error_counts: Dict[ResponseClass, int] = field(default_factory=dict)

    def to_dict(self) -> dict:
        return {
            "domain": self.domain,
            "state": self.state.value,
            "failure_count": self.failure_count,
            "success_count": self.success_count,
            "last_failure_at": self.last_failure_at,
            "reopen_at": self.reopen_at,
            "last_error_class": self.last_error_class.value if self.last_error_class else None,
            "error_counts": {k.value: v for k, v in self.error_counts.items()},
        }


@dataclass
class _FailureThresholds:
    """Per-class failure thresholds, fetched from AntiBotConfig. Mirrors
    ``_OpenDurations`` so the breaker reads both vectors of behaviour
    from one config-driven source."""
    generic: int = 5
    cloudflare: int = 5
    bot_detection: int = 3
    geo_block: int = 2
    rate_limit: int = 2

    def for_class(self, cls: ResponseClass) -> int:
        if cls == ResponseClass.CLOUDFLARE:
            return self.cloudflare
        if cls == ResponseClass.BOT_DETECTION:
            return self.bot_detection
        if cls == ResponseClass.GEO_BLOCK:
            return self.geo_block
        if cls == ResponseClass.RATE_LIMIT:
            return self.rate_limit
        return self.generic


@dataclass
class _OpenDurations:
    """Open-circuit durations per error class, fetched from AntiBotConfig."""
    generic: int = 60
    cloudflare: int = 120
    bot_detection: int = 300
    geo_block: int = 0  # 0 = stay open until proxy rotation
    rate_limit: int = 180

    def for_class(self, cls: Optional[ResponseClass]) -> int:
        if cls == ResponseClass.CLOUDFLARE:
            return self.cloudflare
        if cls == ResponseClass.BOT_DETECTION:
            return self.bot_detection
        if cls == ResponseClass.GEO_BLOCK:
            return self.geo_block
        if cls == ResponseClass.RATE_LIMIT:
            return self.rate_limit
        return self.generic


class CircuitBreaker:
    """A single domain's circuit breaker.

    State transitions:
    CLOSED → OPEN when a per-class threshold is crossed
    OPEN → HALF_OPEN when reopen_at is in the past
    HALF_OPEN → CLOSED on first successful request
    HALF_OPEN → OPEN on first failed request (reset reopen_at)
    """

    def __init__(
        self,
        domain: str,
        durations: _OpenDurations,
        half_open_success_threshold: int = 1,
        thresholds: Optional["_FailureThresholds"] = None,
    ) -> None:
        self.domain = domain
        self._durations = durations
        self._thresholds = thresholds or _FailureThresholds(
            generic=_DEFAULT_FAILURE_THRESHOLDS[ResponseClass.EMPTY],
            cloudflare=_DEFAULT_FAILURE_THRESHOLDS[ResponseClass.CLOUDFLARE],
            bot_detection=_DEFAULT_FAILURE_THRESHOLDS[ResponseClass.BOT_DETECTION],
            geo_block=_DEFAULT_FAILURE_THRESHOLDS[ResponseClass.GEO_BLOCK],
            rate_limit=_DEFAULT_FAILURE_THRESHOLDS[ResponseClass.RATE_LIMIT],
        )
        self._half_open_success_threshold = half_open_success_threshold

        self._state = CircuitState.CLOSED
        self._failure_count = 0
        self._success_count = 0
        self._last_failure_at: Optional[float] = None
        self._reopen_at: Optional[float] = None
        self._last_error_class: Optional[ResponseClass] = None
        self._error_counts: Dict[ResponseClass, int] = {}

    # -- State queries -------------------------------------------------------

    def can_attempt(self) -> bool:
        """True iff a request can be sent right now."""
        if self._state == CircuitState.CLOSED:
            return True
        if self._state == CircuitState.OPEN:
            if self._reopen_at is not None and time.time() >= self._reopen_at:
                self._state = CircuitState.HALF_OPEN
                self._success_count = 0
                logger.info(f"CircuitBreaker[{self.domain}] → HALF_OPEN")
                return True
            return False
        # HALF_OPEN: single probe in flight allowed
        return True

    def snapshot(self) -> CircuitBreakerState:
        return CircuitBreakerState(
            domain=self.domain,
            state=self._state,
            failure_count=self._failure_count,
            success_count=self._success_count,
            last_failure_at=self._last_failure_at,
            reopen_at=self._reopen_at,
            last_error_class=self._last_error_class,
            error_counts=dict(self._error_counts),
        )

    # -- State mutators ------------------------------------------------------

    def record_success(self) -> None:
        if self._state == CircuitState.HALF_OPEN:
            self._success_count += 1
            if self._success_count >= self._half_open_success_threshold:
                self._close()
        elif self._state == CircuitState.CLOSED:
            # Slowly decay accumulated failure count on a streak of
            # successes so a transient failure cluster doesn't linger
            # forever. Never goes negative.
            if self._failure_count > 0:
                self._failure_count -= 1

    def record_failure(self, error_class: ResponseClass) -> None:
        self._last_error_class = error_class
        self._last_failure_at = time.time()
        self._failure_count += 1
        self._error_counts[error_class] = self._error_counts.get(error_class, 0) + 1

        if self._state == CircuitState.HALF_OPEN:
            # Probe failed — re-open with the same class's duration
            self._open(error_class)
            return

        threshold = self._thresholds.for_class(error_class)
        if self._error_counts[error_class] >= threshold:
            self._open(error_class)

    def reset(self) -> None:
        """Force back to CLOSED. Called by ProxyService on rotation so
        geo-block breakers can re-attempt through a new IP."""
        if self._state != CircuitState.CLOSED:
            logger.info(f"CircuitBreaker[{self.domain}] reset → CLOSED")
        self._close()

    # -- Internal ------------------------------------------------------------

    def _open(self, error_class: ResponseClass) -> None:
        duration = self._durations.for_class(error_class)
        self._state = CircuitState.OPEN
        self._success_count = 0
        if duration > 0:
            self._reopen_at = time.time() + duration
            logger.warning(
                f"CircuitBreaker[{self.domain}] → OPEN (reason={error_class.value}, reopen_in={duration}s)"
            )
        else:
            # 0 duration = stay open until external reset (proxy rotation)
            self._reopen_at = None
            logger.warning(
                f"CircuitBreaker[{self.domain}] → OPEN (reason={error_class.value}, reopen=manual)"
            )

    def _close(self) -> None:
        self._state = CircuitState.CLOSED
        self._failure_count = 0
        self._success_count = 0
        self._reopen_at = None
        self._error_counts.clear()
        self._last_error_class = None


class CircuitBreakerRegistry:
    """Registry of per-domain breakers, created lazily on first access.

    Thread/coroutine-safe: a single asyncio.Lock guards the create-if-absent
    race. Individual breakers don't need locks because they're only
    accessed from within the fetch loop for that one request.
    """

    def __init__(
        self,
        durations: _OpenDurations,
        thresholds: Optional[_FailureThresholds] = None,
    ) -> None:
        self._durations = durations
        self._thresholds = thresholds or _FailureThresholds()
        self._breakers: Dict[str, CircuitBreaker] = {}
        self._lock = asyncio.Lock()

    @classmethod
    def from_config(cls, config) -> "CircuitBreakerRegistry":
        """Construct from an AntiBotConfig instance."""
        durations = _OpenDurations(
            generic=config.circuit_breaker_open_seconds,
            cloudflare=config.circuit_breaker_cloudflare_open_seconds,
            bot_detection=config.circuit_breaker_bot_detection_open_seconds,
            geo_block=config.circuit_breaker_geo_block_open_seconds,
            rate_limit=config.circuit_breaker_rate_limit_open_seconds,
        )
        thresholds = _FailureThresholds(
            generic=config.circuit_breaker_generic_failure_threshold,
            cloudflare=config.circuit_breaker_cloudflare_failure_threshold,
            bot_detection=config.circuit_breaker_bot_detection_failure_threshold,
            geo_block=config.circuit_breaker_geo_block_failure_threshold,
            rate_limit=config.circuit_breaker_rate_limit_failure_threshold,
        )
        return cls(durations, thresholds)

    async def get(self, domain: str) -> CircuitBreaker:
        """Get or create the breaker for `domain`. Domain is normalized."""
        normalized = (domain or "").strip().lower()
        if not normalized:
            raise ValueError("domain is required")

        # Fast path — existing breaker, no lock needed (dict read is atomic
        # for this access pattern in CPython).
        existing = self._breakers.get(normalized)
        if existing is not None:
            return existing

        # Slow path — create under lock to avoid duplicate breakers for
        # the same domain.
        async with self._lock:
            existing = self._breakers.get(normalized)
            if existing is not None:
                return existing
            breaker = CircuitBreaker(normalized, self._durations, thresholds=self._thresholds)
            self._breakers[normalized] = breaker
            return breaker

    async def reset(self, domain: str) -> None:
        normalized = (domain or "").strip().lower()
        breaker = self._breakers.get(normalized)
        if breaker is not None:
            breaker.reset()

    async def reset_all(self) -> None:
        async with self._lock:
            for breaker in self._breakers.values():
                breaker.reset()

    async def reset_all_geo_blocks(self) -> None:
        """Called by ProxyService on rotation — only resets breakers whose
        most recent failure was a geo-block, since those are the ones
        rotation can actually help."""
        async with self._lock:
            for breaker in self._breakers.values():
                snap = breaker.snapshot()
                if snap.last_error_class == ResponseClass.GEO_BLOCK:
                    breaker.reset()

    def snapshot(self) -> Dict[str, CircuitBreakerState]:
        """Read-only snapshot of all breakers for observability."""
        return {d: b.snapshot() for d, b in self._breakers.items()}
