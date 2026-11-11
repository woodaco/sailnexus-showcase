"""
AdaptiveCrawlResult class from models.py
"""
from typing import List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .ProcessedCrawlResult import ProcessedCrawlResult
from .AdaptiveInsights import AdaptiveInsights


class AdaptiveCrawlResult(BaseScraperModel):
    """Result from adaptive crawling"""
    success: bool
    start_url: str
    discovered_urls: int
    relevant_urls: int
    scraped_urls: int
    results: List[ProcessedCrawlResult]
    adaptive_insights: AdaptiveInsights = Field(default_factory=AdaptiveInsights)