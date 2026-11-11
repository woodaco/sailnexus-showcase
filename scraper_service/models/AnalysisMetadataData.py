"""
AnalysisMetadataData class from models.py
"""
from typing import Optional
from .BaseScraperModel import BaseScraperModel


class AnalysisMetadataData(BaseScraperModel):
    """Matches AnalysisMetadata entity"""
    key: str
    value: Optional[str] = None
    value_type: str = "string"
    category: Optional[str] = None
    description: Optional[str] = None