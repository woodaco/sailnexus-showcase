"""
ScrapingResponse class from models.py
"""
from typing import Optional, Dict, List
from pydantic import Field
from .BaseScraperModel import BaseScraperModel
from .CrawlMetadata import CrawlMetadata
from .LinkInfo import LinkInfo
from .MediaCollection import MediaCollection


class ScrapingResponse(BaseScraperModel):
    """Response from scraping operation"""
    success: bool
    url: str
    session_id: Optional[str] = "default"
    extracted_at: Optional[str] = None
    metadata: Optional[CrawlMetadata] = None
    data: Optional[Dict[str, str]] = None  # Extracted data fields
    extraction_method: str = "none"
    extracted_content: Optional[str] = None  # Raw extracted content from LLM
    markdown: Optional[str] = None
    screenshot: Optional[str] = None
    pdf: Optional[str] = None
    links: List[LinkInfo] = Field(default_factory=list)
    media: MediaCollection = Field(default_factory=MediaCollection)
    error_message: Optional[str] = None
    duration: Optional[float] = None
    processing_time_ms: Optional[float] = None