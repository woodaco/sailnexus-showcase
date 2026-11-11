"""
LearningPerformanceMetricsData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class LearningPerformanceMetricsData(BaseScraperModel):
    """Matches LearningPerformanceMetrics entity"""
    response_time_ms: int = 0
    processing_time_ms: int = 0
    memory_usage_mb: Optional[float] = None
    cpu_usage_percent: Optional[float] = None
    accuracy_score: float = 0.0
    error_rate: float = 0.0