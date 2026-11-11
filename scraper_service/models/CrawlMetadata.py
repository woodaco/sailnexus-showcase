"""
CrawlMetadata class from models.py
"""
from typing import Optional, Dict
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class CrawlMetadata(BaseScraperModel):
    """Metadata from crawling"""
    status_code: Optional[int] = None
    content_type: Optional[str] = None
    content_length: Optional[int] = None
    crawl_time: Optional[float] = None
    response_headers: Dict[str, str] = Field(default_factory=dict)
    final_url: Optional[str] = None
    # Additional fields from intelligent orchestrator
    url: Optional[str] = None
    error: Optional[str] = None
    quality_score: Optional[float] = None
    validation_score: Optional[float] = None
    processing_time_ms: Optional[float] = None
    engine_version: Optional[str] = None