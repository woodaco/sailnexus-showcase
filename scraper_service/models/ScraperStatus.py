"""
ScraperStatus enum for the Python scraper service
"""
from enum import Enum


class ScraperStatus(Enum):
    """Scraper status - still used by worker system"""
    IDLE = "Idle"
    RUNNING = "Running"
    PAUSED = "Paused"
    ERROR = "Error"
    DISABLED = "Disabled"