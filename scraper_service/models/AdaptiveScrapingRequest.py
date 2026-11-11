"""
AdaptiveScrapingRequest class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel
from .CrawlerRunConfig import CrawlerRunConfig
from .BrowserConfig import BrowserConfig


class AdaptiveScrapingRequest(BaseScraperModel):
    """Request for adaptive scraping that learns patterns"""
    session_id: str
    start_url: str
    query: str
    confidence_threshold: Optional[float] = 0.7
    max_depth: Optional[int] = 5
    max_pages: Optional[int] = 100
    strategy: Optional[str] = "statistical"
    config: Optional[CrawlerRunConfig] = None
    data_type: str = "generic"
    browser_config: Optional[BrowserConfig] = None