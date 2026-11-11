"""Dataclasses + enums for the Redis-backed task scheduler."""

from dataclasses import dataclass, field
from datetime import datetime
from enum import Enum
from typing import Any, Dict, List, Optional


class TaskStatus(Enum):
    """Task execution status"""
    PENDING = "pending"
    RUNNING = "running"
    COMPLETED = "completed"
    FAILED = "failed"
    CANCELLED = "cancelled"
    RETRYING = "retrying"


class TaskPriority(Enum):
    """Task priority levels"""
    LOW = 1
    NORMAL = 2
    HIGH = 3
    URGENT = 4
    CRITICAL = 5


@dataclass
class ScheduledTask:
    """Represents a scheduled task"""
    task_id: str
    task_type: str
    task_name: str
    payload: Dict[str, Any]
    priority: TaskPriority
    scheduled_at: datetime
    execute_at: datetime
    status: TaskStatus = TaskStatus.PENDING

    # Execution tracking
    attempts: int = 0
    max_attempts: int = 3
    timeout_seconds: int = 300

    # Metadata
    created_by: str = "system"
    tags: List[str] = field(default_factory=list)
    dependencies: List[str] = field(default_factory=list)

    # Results
    started_at: Optional[datetime] = None
    completed_at: Optional[datetime] = None
    result: Optional[Dict[str, Any]] = None
    error_message: Optional[str] = None
    execution_time_seconds: Optional[float] = None


@dataclass
class TaskQueue:
    """Task queue configuration"""
    name: str
    max_concurrent_tasks: int
    default_priority: TaskPriority
    retry_delays: List[int] = field(default_factory=lambda: [60, 300, 900])  # 1min, 5min, 15min
    task_timeout: int = 300
