"""
DiscoverUrlsRequest class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class DiscoverUrlsRequest(BaseScraperModel):
    """Request for URL discovery"""
    base_url: str
    source: Optional[str] = "sitemap+web"
    pattern: Optional[str] = None
    query: Optional[str] = None
    score_threshold: Optional[float] = 0.3
    max_depth: Optional[int] = 3
    concurrent_requests: Optional[int] = 10
    max_results: Optional[int] = None