"""
MediaCollection class from models.py
"""
from typing import List, Dict
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .MediaItem import MediaItem


class MediaCollection(BaseScraperModel):
    """Collection of media items from Crawl4AI"""
    images: List[MediaItem] = Field(default_factory=list)
    videos: List[MediaItem] = Field(default_factory=list)
    audios: List[MediaItem] = Field(default_factory=list)  # Crawl4AI uses "audios"
    tables: List[Dict] = Field(default_factory=list)  # Crawl4AI also includes tables