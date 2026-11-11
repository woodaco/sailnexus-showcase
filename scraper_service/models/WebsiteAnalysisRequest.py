"""
WebsiteAnalysisRequest class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class WebsiteAnalysisRequest(BaseScraperModel):
    """Request for website structure analysis"""
    url: str
    deep_analysis: Optional[bool] = False