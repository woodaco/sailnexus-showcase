"""
WebsiteAnalysis class from models.py
"""
from typing import Dict
from pydantic import Field
from .BaseScraperModel import BaseScraperModel


class WebsiteAnalysis(BaseScraperModel):
    """Website structure analysis"""
    page_type: str
    has_pagination: bool
    estimated_pages: int
    data_density: float
    recommended_strategy: str
    selectors: Dict[str, str] = Field(default_factory=dict)