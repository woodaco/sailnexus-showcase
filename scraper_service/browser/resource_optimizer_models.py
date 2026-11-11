"""Enums, dataclasses and tunable constants for the resource optimizer.

Split out of ``browser/resource_optimizer.py`` and re-exported there so
existing import paths (used by tests and the orchestrator) keep working.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from datetime import datetime
from enum import Enum


# Bytes-per-MB conversion for psutil byte counters.
_BYTES_PER_MB = 1024 * 1024

# How many recent metrics to keep when computing performance summaries.
_RECENT_METRICS_WINDOW = 10

# Sliding window of optimization actions returned by get_optimization_history.
_OPTIMIZATION_HISTORY_LIMIT = 50

# Idle thresholds for closing browser sessions (minutes).
_IDLE_AGGRESSIVE_MINUTES = 5
_IDLE_NORMAL_MINUTES = 10

# Cache freshness window used by _cleanup_old_cache_entries.
_DEFAULT_CACHE_MAX_AGE_MINUTES = 30

# Idle threshold for closing pages during browser cleanup.
_IDLE_PAGE_MINUTES = 15


class ResourceType(Enum):
    MEMORY = "memory"
    CPU = "cpu"
    NETWORK = "network"
    DISK = "disk"
    BROWSER = "browser"


class OptimizationLevel(Enum):
    MINIMAL = 1
    BALANCED = 2
    AGGRESSIVE = 3
    MAXIMUM = 4


@dataclass
class ResourceThreshold:
    """Resource usage thresholds"""
    warning_percent: float
    critical_percent: float
    action: str
    cooldown_seconds: int = 30


@dataclass
class ResourceMetrics:
    """Current resource usage metrics"""
    memory_used_mb: float
    memory_percent: float
    cpu_percent: float
    network_bytes_sent: int
    network_bytes_recv: int
    browser_sessions: int
    active_pages: int
    timestamp: datetime = field(default_factory=datetime.utcnow)
