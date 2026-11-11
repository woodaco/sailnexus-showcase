"""
StopScrapingResponse class from models.py
"""
from typing import Union, Optional
from .BaseScraperModel import BaseScraperModel


class StopScrapingResponse(BaseScraperModel):
    """Response from stop scraping"""
    success: bool
    run_id: Union[int, str]  # Match flexible run_id format
    message: str
    session_id: Optional[str] = None