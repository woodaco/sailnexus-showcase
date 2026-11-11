"""
ScraperRunDetails class from models.py
"""
from typing import Optional
from datetime import datetime
from .BaseScraperModel import BaseScraperModel
from .ScrapingResponse import ScrapingResponse


class ScraperRunDetails(BaseScraperModel):
    """Detailed information about a scraper run"""
    session_id: str
    status: str
    started_at: datetime
    completed_at: Optional[datetime] = None
    duration: Optional[float] = None
    results: Optional[ScrapingResponse] = None
    error: Optional[str] = None