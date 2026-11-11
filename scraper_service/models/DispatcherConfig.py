"""
DispatcherConfig class from models.py
"""
from pydantic import BaseModel


class DispatcherConfig(BaseModel):
    """Dispatcher configuration for batch processing"""
    dispatcher_type: str = "auto"  # auto, memory_adaptive, semaphore, fallback
    memory_threshold_percent: float = 70.0
    max_concurrent_sessions: int = 10
    memory_check_interval: float = 1.0
    dispatcher_grace_period: float = 5.0
    dispatcher_aggressive_mode: bool = False
    memory_recovery_threshold: float = 60.0
    dispatcher_burst_allowance: int = 3