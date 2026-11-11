"""
WebsiteAnalysisResponse class from models.py
"""
from .BaseScraperModel import BaseScraperModel
from .WebsiteAnalysis import WebsiteAnalysis


class WebsiteAnalysisResponse(BaseScraperModel):
    """Response for website analysis"""
    success: bool
    analysis: WebsiteAnalysis