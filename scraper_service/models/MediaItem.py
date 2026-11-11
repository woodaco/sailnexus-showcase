"""
MediaItem class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class MediaItem(BaseScraperModel):
    """Media item information from Crawl4AI"""
    url: str  # Maps from src in Crawl4AI
    alt: Optional[str] = None
    title: Optional[str] = None
    desc: Optional[str] = None
    type: str
    score: Optional[float] = None
    group_id: Optional[int] = None
    format: Optional[str] = None
    width: Optional[int] = None
    height: Optional[int] = None
    size: Optional[int] = None