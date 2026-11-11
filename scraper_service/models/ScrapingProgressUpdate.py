"""
ScrapingProgressUpdate class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class ScrapingProgressUpdate(BaseScraperModel):
    """Progress update for scraping operations"""
    session_id: str
    status: str
    progress: float
    message: str
    current_url: Optional[str] = None
    urls_completed: Optional[int] = None
    urls_total: Optional[int] = None