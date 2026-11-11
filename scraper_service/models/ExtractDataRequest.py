"""
ExtractDataRequest class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel
from .CrawlerRunConfig import CrawlerRunConfig


class ExtractDataRequest(BaseScraperModel):
    """Request to extract data"""
    url: str
    content: str
    data_type: str = "generic"
    config: Optional[CrawlerRunConfig] = None