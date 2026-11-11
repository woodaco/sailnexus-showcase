"""
ProcessedCrawlResult class from models.py
"""
from typing import Optional, Dict, List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .CrawlMetadata import CrawlMetadata
from .LinkInfo import LinkInfo
from .MediaCollection import MediaCollection


class ProcessedCrawlResult(BaseScraperModel):
    """Processed result from Crawl4AI scraping"""
    success: bool
    session_id: str
    url: str
    extracted_at: str
    metadata: 'CrawlMetadata'
    data: Optional[Dict[str, str]] = None  # Extracted data fields
    extraction_method: str = "none"
    markdown: Optional[str] = None
    screenshot: Optional[str] = None
    pdf: Optional[str] = None
    links: List['LinkInfo'] = Field(default_factory=list)
    media: 'MediaCollection' = Field(default_factory=MediaCollection)
    error: Optional[str] = None
    error_type: Optional[str] = None
    partial_error: Optional[str] = None