"""
AdaptiveScrapingResponse class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class AdaptiveScrapingResponse(BaseScraperModel):
    """Response for adaptive scraping request"""
    success: bool
    session_id: str
    message: str