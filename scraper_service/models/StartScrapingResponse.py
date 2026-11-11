"""
StartScrapingResponse class from models.py
"""
from typing import Optional, Union, Dict, Any, List
from .BaseScraperModel import BaseScraperModel
from .CrawlMetadata import CrawlMetadata


class StartScrapingResponse(BaseScraperModel):
    """Response from start scraping"""
    success: bool
    run_id: Union[int, str]  # Match flexible run_id format
    message: str
    session_id: Optional[str] = None
    url: Optional[str] = None
    duration: Optional[float] = None
    error_message: Optional[str] = None
    extracted_content: Optional[Union[Dict[str, Any], str, List[Dict[str, Any]]]] = None
    markdown: Optional[Dict[str, Any]] = None
    html: Optional[str] = None
    links: Optional[Dict[str, List[Dict[str, Any]]]] = None
    media: Optional[Dict[str, List[Dict[str, Any]]]] = None
    metadata: Optional[CrawlMetadata] = None
    screenshot: Optional[str] = None  # Base64 encoded screenshot
    pdf: Optional[str] = None  # Base64 encoded PDF
    mhtml: Optional[str] = None  # MHTML capture