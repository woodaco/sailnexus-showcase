"""Dataclass models used by the monitoring service.

Split out of ``services/monitoring_service.py`` so the service module
can focus on the Redis-backed orchestration logic.
"""

from dataclasses import dataclass
from datetime import datetime
from typing import Any, Dict, List, Optional


@dataclass
class SystemMetrics:
    """System performance metrics"""
    timestamp: datetime
    cpu_percent: float
    memory_percent: float
    memory_used_mb: float
    memory_available_mb: float
    disk_usage_percent: float
    disk_free_gb: float
    network_bytes_sent: int
    network_bytes_recv: int
    load_average: List[float]
    active_connections: int
    uptime_seconds: float


@dataclass
class ApplicationMetrics:
    """Application-specific metrics"""
    timestamp: datetime
    requests_processed: int
    requests_per_second: float
    average_response_time_ms: float
    active_sessions: int
    cache_hit_rate: float
    database_connections: int
    queue_depth: int
    error_count: int
    warning_count: int


@dataclass
class ErrorEntry:
    """Error tracking entry"""
    timestamp: datetime
    error_type: str
    message: str
    component: str
    stack_trace: Optional[str]
    context: Dict[str, Any]
    severity: str
    count: int = 1
