"""
CentroidQualityMetricData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class CentroidQualityMetricData(BaseScraperModel):
    """Matches CentroidQualityMetric entity"""
    metric_name: str = ""
    metric_value: float = 0.0
    metric_type: str = ""
    benchmark_value: Optional[float] = None