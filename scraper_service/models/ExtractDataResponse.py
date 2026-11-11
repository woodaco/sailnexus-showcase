"""
ExtractDataResponse class from models.py
"""
from typing import Optional, Dict
from .BaseScraperModel import BaseScraperModel


class ExtractDataResponse(BaseScraperModel):
    """Response from data extraction"""
    success: bool
    data: Optional[Dict[str, str]] = None
    error: Optional[str] = None