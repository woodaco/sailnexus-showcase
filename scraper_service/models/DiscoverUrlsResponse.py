"""
DiscoverUrlsResponse class from models.py
"""
from typing import List
from .BaseScraperModel import BaseScraperModel
from .DiscoveredUrl import DiscoveredUrl


class DiscoverUrlsResponse(BaseScraperModel):
    """Response for URL discovery"""
    success: bool
    base_url: str
    total_discovered: int
    filtered_count: int
    urls: List[DiscoveredUrl]