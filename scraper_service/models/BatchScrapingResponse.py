"""
BatchScrapingResponse class from models.py
"""
from .BaseScraperModel import BaseScraperModel


class BatchScrapingResponse(BaseScraperModel):
    """Response for batch scraping request"""
    success: bool
    batch_id: str
    total_urls: int
    message: str