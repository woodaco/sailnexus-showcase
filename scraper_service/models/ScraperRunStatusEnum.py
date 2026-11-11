"""
ScraperRunStatusEnum for the Python scraper service
"""
from enum import Enum


class ScraperRunStatusEnum(Enum):
    """Run status enum"""
    RUNNING = "Running"
    COMPLETED = "Completed"
    FAILED = "Failed"
    CANCELLED = "Cancelled"