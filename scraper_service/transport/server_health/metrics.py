"""ServerMetrics, ServerHealthStatus, thresholds, and context-window guard."""

import logging
from collections import deque
from dataclasses import dataclass, field
from datetime import datetime, timezone
from enum import Enum
from typing import Dict, List, Optional, Any

logger = logging.getLogger(__name__)

# --- Health-status thresholds and tuning constants -------------------------
# Centralized so operators don't have to chase magic numbers through the file.
DEFAULT_DEGRADED_RESPONSE_MS: int = 5000          # API-level slow threshold
DEFAULT_UNHEALTHY_RESPONSE_MS: int = 15000        # API-level very-slow threshold
DEFAULT_UNHEALTHY_FAILURE_THRESHOLD: int = 3      # Consecutive API-level failures
GENERATION_FAILURE_DEGRADE_THRESHOLD: int = 3     # Non-timeout failures → DEGRADED
GENERATION_FAILURE_UNHEALTHY_THRESHOLD: int = 5   # Consecutive failures → UNHEALTHY
SUCCESS_RATE_UNHEALTHY: float = 0.5
SUCCESS_RATE_DEGRADED: float = 0.8
LOAD_SCORE_DEGRADED: float = 80.0
HISTORY_WINDOW: int = 50                          # Recent ring-buffer size
ASSUMED_VRAM_BYTES: int = 24 * 1024 * 1024 * 1024  # Reference for gpu_memory_percent
SPAN_KEEPALIVE_SECONDS: int = 86400               # 24h
FIRST_REPORT_WAIT_SECONDS: float = 120.0
MONITOR_LOOP_BACKOFF_SECONDS: int = 10

# Minimum context window that will be stored in ServerMetrics.detected_context_window.
# Probes that report a smaller value are ignored because:
# * Ollama's training-time default of 2048 shows up when num_ctx isn't set
# at model-load time and is never what we actually want to use.
# * llama-server without an explicit --ctx-size reports 4096 or similar
# tiny values that are never production-ready.
# If the real capability is below this threshold, the deployment is broken
# and extraction should fail loudly rather than silently clamp the budget.
MIN_TRUSTWORTHY_CONTEXT = 8192

# Track which (server_id, source) combinations we've already complained
# about. A detection that repeatedly reports the same bogus value would
# otherwise emit a WARN every 30-second health cycle forever.
_logged_small_ctx_rejections: set = set()
_logged_ctx_acceptances: set = set()


def _store_context_window(metrics: "ServerMetrics", value: int, source: str) -> None:
    """Store a detected context window on a metrics object, rejecting
    suspiciously small values before they poison downstream budget math.

    Centralizes the MIN_TRUSTWORTHY_CONTEXT guard so every detection site
    behaves identically — the old code would store 2048 from an Ollama
    default probe and then router-side budget math would clamp the
    global budget to 2K. Now the router's per-worker BudgetBuilder
    re-derives context-window per-worker via resolve_context_window, so
    dropping bad detections here keeps the DB column honest.

    Logging: first rejection per (server, source) pair logs at WARN so
    operators notice the misconfiguration. Subsequent rejections for the
    same pair drop to DEBUG to avoid filling logs across every 30-second
    health cycle.
    """
    if value is None or not isinstance(value, int):
        return
    if value < MIN_TRUSTWORTHY_CONTEXT:
        key = (int(metrics.server_id), source)
        if key in _logged_small_ctx_rejections:
            logger.debug(
                "Rejected small context window detection: %d < %d "
                "(source=%s, server=%s) — repeat",
                value, MIN_TRUSTWORTHY_CONTEXT, source, metrics.server_id,
            )
        else:
            _logged_small_ctx_rejections.add(key)
            logger.warning(
                "Rejected suspiciously small context window detection: %d < %d "
                "(source=%s, server=%s). Check server launch args "
                "(e.g. ollama: PARAMETER num_ctx; llama-server: --ctx-size). "
                "Further rejections from this source will log at DEBUG.",
                value, MIN_TRUSTWORTHY_CONTEXT, source, metrics.server_id,
            )
        return

    # Log first acceptance per (server, source) so operators can see the
    # live effective context window without grepping for absence of
    # rejections. Downstream dedup by (server, source) keeps the log quiet
    # across the 30s health cycle.
    key = (int(metrics.server_id), source)
    if key not in _logged_ctx_acceptances:
        _logged_ctx_acceptances.add(key)
        logger.info(
            "Accepted context window detection: %d (source=%s, server=%s) "
            "— this is the effective n_ctx for budget calculations.",
            value, source, metrics.server_id,
        )
    metrics.detected_context_window = value
    metrics.context_window_source = source


class ServerHealthStatus(Enum):
    """
    Health status for an LLM server.
    Matches the C# LlmServerHealthStatus enum.
    """
    UNKNOWN = 0
    HEALTHY = 1
    DEGRADED = 2
    UNHEALTHY = 3
    OFFLINE = 4
    MAINTENANCE = 5

    @classmethod
    def from_string(cls, value: str) -> 'ServerHealthStatus':
        """Convert string to enum"""
        if not value:
            return cls.UNKNOWN
        value_upper = value.upper()
        for status in cls:
            if status.name == value_upper:
                return status
        return cls.UNKNOWN

    def to_backend_value(self) -> int:
        """Get the integer value for backend communication"""
        return self.value


@dataclass
class ServerMetrics:
    """
    metrics for an LLM server instance.
    Tracks health, performance, and resource utilization.
    """
    server_id: int
    url: str

    # Connectivity
    is_reachable: bool = False
    response_time_ms: float = 0.0

    # Resource metrics (optional - may not be available from all servers)
    cpu_percent: Optional[float] = None
    memory_percent: Optional[float] = None
    gpu_memory_percent: Optional[float] = None

    # Request tracking
    active_requests: int = 0
    queue_depth: int = 0

    # Model information
    loaded_models: List[str] = field(default_factory=list)
    model_loading: bool = False
    expected_model_available: bool = True  # Whether the expected model is loaded

    # Health status
    health_status: ServerHealthStatus = ServerHealthStatus.UNKNOWN
    consecutive_failures: int = 0
    last_success: Optional[datetime] = None
    last_failure: Optional[datetime] = None
    last_check: Optional[datetime] = None

    # Recent history for trend analysis
    recent_response_times: deque = field(default_factory=lambda: deque(maxlen=HISTORY_WINDOW))
    recent_successes: deque = field(default_factory=lambda: deque(maxlen=HISTORY_WINDOW))

    # Context window (auto-detected from server)
    detected_context_window: Optional[int] = None
    context_window_source: Optional[str] = None  # "llama_props", "ollama_show"

    # Server metadata
    llm_version: Optional[str] = None
    server_name: Optional[str] = None
    tags: List[str] = field(default_factory=list)

    @property
    def success_rate(self) -> float:
        """Calculate success rate from recent history (0.0 - 1.0)"""
        if not self.recent_successes:
            return 1.0 if self.consecutive_failures == 0 else 0.0
        return sum(self.recent_successes) / len(self.recent_successes)

    @property
    def avg_response_time(self) -> float:
        """Calculate average response time from recent history"""
        if not self.recent_response_times:
            return self.response_time_ms
        return sum(self.recent_response_times) / len(self.recent_response_times)

    @property
    def load_score(self) -> float:
        """
        Calculate current load score (0-100, higher = more loaded).
        Used for load-based server selection.
        """
        # Weight factors matching C# implementation
        cpu_weight = 0.3
        memory_weight = 0.2
        queue_weight = 0.3
        response_weight = 0.2

        # CPU component (default to 0 if not available)
        cpu_score = self.cpu_percent if self.cpu_percent is not None else 0.0

        # Memory component
        memory_score = self.memory_percent if self.memory_percent is not None else 0.0

        # Queue depth component (normalize: assume 10+ is full)
        queue_score = min(100.0, (self.queue_depth + self.active_requests) * 10.0)

        # Response time component (normalize: assume 5000ms+ is slow)
        response_score = min(100.0, self.avg_response_time / 50.0)

        return (
            cpu_score * cpu_weight +
            memory_score * memory_weight +
            queue_score * queue_weight +
            response_score * response_weight
        )

    def record_success(self, response_time_ms: float):
        """Record a successful health check"""
        self.is_reachable = True
        self.response_time_ms = response_time_ms
        self.consecutive_failures = 0
        self.last_success = datetime.now(timezone.utc)
        self.last_check = datetime.now(timezone.utc)
        self.recent_response_times.append(response_time_ms)
        self.recent_successes.append(1)

    def record_failure(self):
        """Record a failed health check"""
        self.is_reachable = False
        self.consecutive_failures += 1
        self.last_failure = datetime.now(timezone.utc)
        self.last_check = datetime.now(timezone.utc)
        self.recent_successes.append(0)

    def to_dict(self) -> Dict[str, Any]:
        """Convert to dictionary for serialization"""
        return {
            'server_id': self.server_id,
            'url': self.url,
            'is_reachable': self.is_reachable,
            'response_time_ms': round(self.response_time_ms, 2),
            'cpu_percent': self.cpu_percent,
            'memory_percent': self.memory_percent,
            'gpu_memory_percent': self.gpu_memory_percent,
            'active_requests': self.active_requests,
            'queue_depth': self.queue_depth,
            'loaded_models': self.loaded_models,
            'model_loading': self.model_loading,
            'expected_model_available': self.expected_model_available,
            'health_status': self.health_status.name,
            'health_status_value': self.health_status.value,
            'consecutive_failures': self.consecutive_failures,
            'success_rate': round(self.success_rate, 3),
            'avg_response_time': round(self.avg_response_time, 2),
            'load_score': round(self.load_score, 2),
            'last_success': self.last_success.isoformat() if self.last_success else None,
            'last_failure': self.last_failure.isoformat() if self.last_failure else None,
            'last_check': self.last_check.isoformat() if self.last_check else None,
            'detected_context_window': self.detected_context_window,
            'context_window_source': self.context_window_source,
            'llm_version': self.llm_version,
            'server_name': self.server_name,
            'tags': self.tags
        }
