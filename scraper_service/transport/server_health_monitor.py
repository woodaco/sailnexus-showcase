"""
LLM Server Health Monitoring System

 health monitoring for multi-server LLM deployments.
Provides real-time health checks, metrics collection, and status reporting
to the ASP.NET backend for load balancing decisions.
"""

from typing import Any, Dict, List, Optional

from .server_health import (
    ServerHealthStatus,
    ServerMetrics,
    LlmServerHealthChecker,
    LlmServerHealthMonitor,
    _store_context_window,
    _logged_small_ctx_rejections,
    _logged_ctx_acceptances,
    DEFAULT_DEGRADED_RESPONSE_MS,
    DEFAULT_UNHEALTHY_RESPONSE_MS,
    DEFAULT_UNHEALTHY_FAILURE_THRESHOLD,
    GENERATION_FAILURE_DEGRADE_THRESHOLD,
    GENERATION_FAILURE_UNHEALTHY_THRESHOLD,
    SUCCESS_RATE_UNHEALTHY,
    SUCCESS_RATE_DEGRADED,
    LOAD_SCORE_DEGRADED,
    HISTORY_WINDOW,
    ASSUMED_VRAM_BYTES,
    SPAN_KEEPALIVE_SECONDS,
    FIRST_REPORT_WAIT_SECONDS,
    MONITOR_LOOP_BACKOFF_SECONDS,
    MIN_TRUSTWORTHY_CONTEXT,
)


# Global monitor instance
_llm_health_monitor: Optional[LlmServerHealthMonitor] = None


def get_llm_health_monitor() -> LlmServerHealthMonitor:
    """Get or create the global health monitor instance"""
    global _llm_health_monitor
    if _llm_health_monitor is None:
        _llm_health_monitor = LlmServerHealthMonitor()
    return _llm_health_monitor


async def start_llm_health_monitoring(
    servers: List[Dict[str, Any]],
    expected_model: Optional[str] = None,
    check_interval: float = 30.0
):
    """
    Start global LLM health monitoring.

    Args:
    servers: List of server configurations
    expected_model: Model that should be available
    check_interval: Seconds between health checks
    """
    global _llm_health_monitor
    if _llm_health_monitor is None:
        _llm_health_monitor = LlmServerHealthMonitor(check_interval=check_interval)

    await _llm_health_monitor.start(servers, expected_model)


async def stop_llm_health_monitoring():
    """Stop global LLM health monitoring"""
    if _llm_health_monitor:
        await _llm_health_monitor.stop()


__all__ = [
    "ServerHealthStatus",
    "ServerMetrics",
    "LlmServerHealthChecker",
    "LlmServerHealthMonitor",
    "_store_context_window",
    "_logged_small_ctx_rejections",
    "_logged_ctx_acceptances",
    "_llm_health_monitor",
    "get_llm_health_monitor",
    "start_llm_health_monitoring",
    "stop_llm_health_monitoring",
    "DEFAULT_DEGRADED_RESPONSE_MS",
    "DEFAULT_UNHEALTHY_RESPONSE_MS",
    "DEFAULT_UNHEALTHY_FAILURE_THRESHOLD",
    "GENERATION_FAILURE_DEGRADE_THRESHOLD",
    "GENERATION_FAILURE_UNHEALTHY_THRESHOLD",
    "SUCCESS_RATE_UNHEALTHY",
    "SUCCESS_RATE_DEGRADED",
    "LOAD_SCORE_DEGRADED",
    "HISTORY_WINDOW",
    "ASSUMED_VRAM_BYTES",
    "SPAN_KEEPALIVE_SECONDS",
    "FIRST_REPORT_WAIT_SECONDS",
    "MONITOR_LOOP_BACKOFF_SECONDS",
    "MIN_TRUSTWORTHY_CONTEXT",
]
