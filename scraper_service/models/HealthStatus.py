"""
HealthStatus class from models.py
"""
from datetime import datetime
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .HealthComponents import HealthComponents
from .SystemResources import SystemResources


class HealthStatus(BaseScraperModel):
    """Service health status"""
    service: str = "online"
    timestamp: datetime = Field(default_factory=datetime.utcnow)
    version: str = "2.0.0"
    components: HealthComponents
    overall_status: str = "healthy"
    active_scrapers: int = 0
    system_resources: SystemResources = Field(default_factory=SystemResources)