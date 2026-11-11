"""Shared imports, enums, and dataclasses for the production optimizer sub-package."""

from dataclasses import dataclass, field
from datetime import datetime
from enum import Enum
from typing import Any, List, Optional

import structlog

logger = structlog.get_logger(__name__)
class OptimizationStrategy(Enum):
    """Optimization strategies for different scenarios"""
    THROUGHPUT_FOCUSED = "throughput_focused"
    LATENCY_FOCUSED = "latency_focused"
    RESOURCE_CONSERVATIVE = "resource_conservative"
    QUALITY_FOCUSED = "quality_focused"
    BALANCED = "balanced"


class ResourceType(Enum):
    """Types of system resources to optimize"""
    CPU = "cpu"
    MEMORY = "memory"
    NETWORK = "network"
    DISK_IO = "disk_io"
    CONNECTIONS = "connections"
    THREADS = "threads"


class PerformanceMode(Enum):
    """Performance optimization modes"""
    DEVELOPMENT = "development"
    TESTING = "testing"
    STAGING = "staging"
    PRODUCTION = "production"
    HIGH_LOAD = "high_load"


@dataclass
class ResourceMetrics:
    """Resource utilization metrics"""
    cpu_percent: float = 0.0
    memory_percent: float = 0.0
    disk_io_rate: float = 0.0
    network_io_rate: float = 0.0
    active_connections: int = 0
    thread_count: int = 0

    # Performance indicators
    avg_response_time: float = 0.0
    throughput_per_second: float = 0.0
    error_rate: float = 0.0
    queue_depth: int = 0

    # Timestamp
    timestamp: datetime = field(default_factory=datetime.utcnow)


@dataclass
class OptimizationConfig:
    """Configuration for optimization parameters"""
    strategy: OptimizationStrategy
    performance_mode: PerformanceMode

    # Resource limits
    max_cpu_percent: float = 80.0
    max_memory_percent: float = 85.0
    max_concurrent_tasks: int = 50
    max_requests_per_second: int = 100

    # Performance targets
    target_response_time: float = 2.0
    target_throughput: float = 10.0
    target_error_rate: float = 0.05

    # Optimization parameters
    auto_scaling_enabled: bool = True
    adaptive_tuning_enabled: bool = True
    resource_monitoring_interval: int = 10
    optimization_interval: int = 60

    # Quality vs Performance trade-offs
    quality_weight: float = 0.6
    performance_weight: float = 0.4


@dataclass
class OptimizationAction:
    """Represents an optimization action taken by the system"""
    action_id: str
    action_type: str  # 'scale_up', 'scale_down', 'tune_parameter', etc.
    component: str

    # Action details
    parameter: str
    old_value: Any
    new_value: Any
    reason: str

    # Expected impact
    expected_improvement: float
    impact_metrics: List[str]

    # Execution
    executed_at: datetime = field(default_factory=datetime.utcnow)
    success: bool = False
    actual_improvement: Optional[float] = None
