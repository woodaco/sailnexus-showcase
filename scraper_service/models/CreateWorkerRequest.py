"""
CreateWorkerRequest class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel
from .ScraperType import ScraperType
from .CrawlerRunConfig import CrawlerRunConfig


class CreateWorkerRequest(BaseScraperModel):
    """Request to create a worker"""
    scraper_type: ScraperType
    config: Optional[CrawlerRunConfig] = None