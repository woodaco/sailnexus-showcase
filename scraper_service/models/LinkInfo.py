"""
LinkInfo class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class LinkInfo(BaseScraperModel):
    """Link information from Crawl4AI"""
    url: str  # Maps from href in Crawl4AI
    text: str
    title: Optional[str] = None
    context: Optional[str] = None
    domain: Optional[str] = None
    score: Optional[float] = None
    internal: bool = True